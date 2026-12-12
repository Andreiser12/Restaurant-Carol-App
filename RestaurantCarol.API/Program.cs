using System.Text;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using RestaurantCarol.API.Services;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Captcha;
using RestaurantCarol.Gateway.Payment;
using RestaurantCarol.Gateway.Repositories;
using RestaurantCarol.Infrastructure;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Infrastructure.Security;
using RestaurantCarol.Persistence;
using Serilog;
using Serilog.Events;
using Serilog.Filters;

var builder = WebApplication.CreateBuilder(args);

// Without the "Server: Kestrel" header: an attacker is not told which technology is used.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// ---------------------------------------------------------------------------
// Logging (Serilog): besides the console, plain text files are written, one per day:
//   logs/activity-YYYYMMDD.log - the users' actions (UserActivity category)
//   logs/errors-YYYYMMDD.log   - warnings and errors of the application
// The files are kept for 30 days and the manager can read them on the site (the /logs page).
// ---------------------------------------------------------------------------
var logFolder = Path.Combine(builder.Environment.ContentRootPath, ActivityLog.Folder);
builder.Host.UseSerilog((context, logger) => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.Logger(activity => activity
        .Filter.ByIncludingOnly(Matching.FromSource(ActivityLog.Category))
        .WriteTo.File(
            Path.Combine(logFolder, ActivityLog.FilePrefix + ".log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            shared: true,
            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}"))
    .WriteTo.File(
        Path.Combine(logFolder, "errors-.log"),
        restrictedToMinimumLevel: LogEventLevel.Warning,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        shared: true,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger with JWT support (the "Authorize" button on the Swagger page)
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Restaurant Carol REST API",
        Version = "v1",
        Description = "RESTful API with 6-Layer Clean Architecture"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter 'Bearer' [space] and then your token. Example: 'Bearer eyJhbGciOi...'"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// ---------------------------------------------------------------------------
// Service registration (Dependency Injection), by layer.
//   Singleton = a single instance for the whole application
//   Scoped    = a new instance for every HTTP request
// ---------------------------------------------------------------------------

// 1. Persistence: it only keeps the connection string, so it can be a Singleton.
builder.Services.AddSingleton<RestaurantCarolDbContext>();

// 2. Gateway: repositories (data access) + external services
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IMenuRepository, MenuRepository>();
builder.Services.AddScoped<IAddressRepository, AddressRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IPaymentGateway, StripePaymentGateway>();
// HttpClient managed by the framework (connection reuse), with a time limit for the call to Google.
builder.Services.AddHttpClient<ICaptchaVerifier, RecaptchaVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));

// 3. Infrastructure: JWT token, password hashing
builder.Services.AddInfrastructureServices();

// 4. API: services with the application rules
var orderSettings = builder.Configuration.GetSection(OrderSettings.SectionName).Get<OrderSettings>() ?? new OrderSettings();
builder.Services.AddSingleton(orderSettings);
builder.Services.AddSingleton<OrderPricingCalculator>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<DishService>();
builder.Services.AddScoped<AddressService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<ImageUploadService>();

// CORS: the browser lets the Blazor site (another port = another "origin") call the API.
// Only the sites in the list (Cors:AllowedOrigins), not any site: a foreign site cannot read
// the API responses. The same list is used by the CSRF protection.
var allowedOrigins = new AllowedOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>());
builder.Services.AddSingleton(allowedOrigins);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.WithOrigins(allowedOrigins.Origins.ToArray())
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// ---------------------------------------------------------------------------
// JWT authentication
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection("Jwt");
var secretKey = jwtSettings["Key"]
    ?? throw new InvalidOperationException(
        "JWT Key is missing. Set 'Jwt:Key' in appsettings.Development.json or the 'Jwt__Key' environment variable.");

// HMAC-SHA256 needs a key of at least 256 bits (32 bytes).
if (Encoding.UTF8.GetByteCount(secretKey) < 32)
    throw new InvalidOperationException("JWT Key must be at least 32 bytes long.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSettings["Audience"],
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();

// Rate limiting: at most 100 requests per minute for each client (see RateLimitingSetup).
builder.Services.AddApiRateLimiting();

var app = builder.Build();

// ---------------------------------------------------------------------------
// HTTP pipeline: the order matters, every request goes through the links in order.
// ---------------------------------------------------------------------------
app.UseMiddleware<SecurityHeadersMiddleware>(); // security headers on every response, errors included
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts(); // the browser will use only HTTPS for the API
}

// The access rules from .htaccess (Apache mod_rewrite format): hidden files, logs,
// configuration and any file in /uploads that is not an image -> 403.
using (var htaccess = File.OpenText(Path.Combine(app.Environment.ContentRootPath, ".htaccess")))
{
    app.UseRewriter(new RewriteOptions().AddApacheModRewrite(htaccess));
}

// Uploaded images (wwwroot/uploads) are served as static files, at /uploads/...
// Only this folder is exposed (not the whole project), and the extensions are already filtered on upload.
var uploadsFolder = Path.Combine(app.Environment.ContentRootPath, "wwwroot", ImageUploadService.FolderName);
Directory.CreateDirectory(uploadsFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsFolder),
    RequestPath = "/" + ImageUploadService.FolderName
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Restaurant Carol API v1");
    });
}

app.UseCors("AllowBlazorClient");
app.UseRateLimiter(); // after CORS: the 429 response gets the CORS headers too, so the site can read the message
app.UseMiddleware<CsrfProtectionMiddleware>(); // blocks modifying requests coming from other sites

app.UseAuthentication(); // who are you? (reads and checks the token)
app.UseMiddleware<UserActivityMiddleware>(); // activity log (after authentication: we know who it is)
app.UseAuthorization();  // are you allowed? (checks [Authorize] and the roles)

app.MapControllers();

app.Run();
