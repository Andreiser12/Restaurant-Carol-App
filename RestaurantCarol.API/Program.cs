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

// Fara antetul "Server: Kestrel": nu spunem unui atacator ce tehnologie folosim.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// ---------------------------------------------------------------------------
// Logging (Serilog): pe langa consola, scriem in fisiere text, cate unul pe zi:
//   logs/activitate-AAAAMMZZ.log - actiunile utilizatorilor (categoria UserActivity)
//   logs/erori-AAAAMMZZ.log      - avertismente si erori ale aplicatiei
// Fisierele se pastreaza 30 de zile si pot fi consultate de manager din site (pagina /logs).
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
        Path.Combine(logFolder, "erori-.log"),
        restrictedToMinimumLevel: LogEventLevel.Warning,
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        shared: true,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger cu suport pentru JWT (butonul "Authorize" din pagina Swagger)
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
// Inregistrarea serviciilor (Dependency Injection), pe straturi.
//   Singleton = o singura instanta pentru toata aplicatia
//   Scoped    = o instanta noua pentru fiecare cerere HTTP
// ---------------------------------------------------------------------------

// 1. Persistence: doar retine connection string-ul, deci poate fi Singleton.
builder.Services.AddSingleton<RestaurantCarolDbContext>();

// 2. Gateway: repository-uri (acces la date) + servicii externe
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IMenuRepository, MenuRepository>();
builder.Services.AddScoped<IAddressRepository, AddressRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IPaymentGateway, StripePaymentGateway>();
// HttpClient gestionat de framework (refolosirea conexiunilor), cu limita de timp pentru apelul la Google.
builder.Services.AddHttpClient<ICaptchaVerifier, RecaptchaVerifier>(client => client.Timeout = TimeSpan.FromSeconds(10));

// 3. Infrastructure: token JWT, hash parole
builder.Services.AddInfrastructureServices();

// 4. API: servicii cu regulile aplicatiei
var orderSettings = builder.Configuration.GetSection(OrderSettings.SectionName).Get<OrderSettings>() ?? new OrderSettings();
builder.Services.AddSingleton(orderSettings);
builder.Services.AddSingleton<OrderPricingCalculator>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<DishService>();
builder.Services.AddScoped<AddressService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<ImageUploadService>();

// CORS: browserul permite site-ului Blazor (alt port = alta "origine") sa apeleze API-ul.
// Doar site-urile din lista (Cors:AllowedOrigins), nu oricare: un site strain nu poate citi
// raspunsurile API-ului. Aceeasi lista e folosita si de protectia CSRF.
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
// Autentificare JWT
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection("Jwt");
var secretKey = jwtSettings["Key"]
    ?? throw new InvalidOperationException(
        "JWT Key is missing. Set 'Jwt:Key' in appsettings.Development.json or the 'Jwt__Key' environment variable.");

// HMAC-SHA256 are nevoie de o cheie de minim 256 de biti (32 de octeti).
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

// Limitarea cererilor: maxim 100 de cereri pe minut pentru fiecare client (vezi RateLimitingSetup).
builder.Services.AddApiRateLimiting();

var app = builder.Build();

// ---------------------------------------------------------------------------
// Pipeline-ul HTTP: ordinea conteaza, fiecare cerere trece prin verigi in ordine.
// ---------------------------------------------------------------------------
app.UseMiddleware<SecurityHeadersMiddleware>(); // antete de securitate pe orice raspuns, inclusiv erori
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts(); // browserul va folosi doar HTTPS pentru API
}

// Regulile de acces din .htaccess (format Apache mod_rewrite): fisiere ascunse, jurnale,
// configurari si orice fisier din /uploads care nu e imagine -> 403.
using (var htaccess = File.OpenText(Path.Combine(app.Environment.ContentRootPath, ".htaccess")))
{
    app.UseRewriter(new RewriteOptions().AddApacheModRewrite(htaccess));
}

// Imaginile incarcate (wwwroot/uploads) sunt servite ca fisiere statice, la adresa /uploads/...
// Doar acest folder este expus (nu tot proiectul), iar extensiile sunt deja filtrate la incarcare.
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
app.UseRateLimiter(); // dupa CORS: si raspunsul 429 primeste antetele CORS, deci site-ul poate citi mesajul
app.UseMiddleware<CsrfProtectionMiddleware>(); // blocheaza cererile de modificare venite de pe alte site-uri

app.UseAuthentication(); // cine esti? (citeste si verifica tokenul)
app.UseMiddleware<UserActivityMiddleware>(); // jurnalul de activitate (dupa autentificare: stim cine e)
app.UseAuthorization();  // ai voie? (verifica [Authorize] si rolurile)

app.MapControllers();

app.Run();
