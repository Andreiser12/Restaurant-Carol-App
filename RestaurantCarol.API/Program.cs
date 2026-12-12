using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using RestaurantCarol.API.Services;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Payment;
using RestaurantCarol.Gateway.Repositories;
using RestaurantCarol.Infrastructure;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Persistence;

var builder = WebApplication.CreateBuilder(args);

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

// CORS: browserul permite site-ului Blazor (alt port = alta "origine") sa apeleze API-ul
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazorClient", policy =>
    {
        policy.AllowAnyOrigin()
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

var app = builder.Build();

// ---------------------------------------------------------------------------
// Pipeline-ul HTTP: ordinea conteaza, fiecare cerere trece prin verigi in ordine.
// ---------------------------------------------------------------------------
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Restaurant Carol API v1");
    });
}

app.UseCors("AllowBlazorClient");

app.UseAuthentication(); // cine esti? (citeste si verifica tokenul)
app.UseAuthorization();  // ai voie? (verifica [Authorize] si rolurile)

app.MapControllers();

app.Run();
