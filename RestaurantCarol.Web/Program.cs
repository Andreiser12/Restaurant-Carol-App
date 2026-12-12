using Microsoft.AspNetCore.Rewrite;
using RestaurantCarol.Web;

// Serverul site-ului: livreaza aplicatia Blazor WebAssembly (proiectul RestaurantCarol.Client)
// cu antete HTTP de securitate si cu regulile de acces din .htaccess.
var builder = WebApplication.CreateBuilder(args);

// Antetul "Server: Kestrel" ar spune unui atacator ce tehnologie foloseste site-ul.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var app = builder.Build();

// 1. Antetele de securitate, pe orice raspuns (inclusiv 403 / 404).
app.UseMiddleware<SiteSecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging(); // depanarea codului Blazor din Visual Studio
}

// 2. http://localhost:5052 -> https://localhost:7284
app.UseHttpsRedirection();

// 3. Regulile din .htaccess (format Apache mod_rewrite): blocheaza accesul la fisiere ascunse,
//    cod sursa, configurari si date de test, inainte ca fisierele statice sa fie servite.
using (var htaccess = File.OpenText(Path.Combine(app.Environment.ContentRootPath, ".htaccess")))
{
    app.UseRewriter(new RewriteOptions().AddApacheModRewrite(htaccess));
}

// 4. Fisierele aplicatiei Blazor (_framework/...) si cele din wwwroot (css, imagini, js).
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

// Orice alta adresa (ex: /menu, /orders) e o pagina a aplicatiei: o deseneaza routerul Blazor.
app.MapFallbackToFile("index.html");

app.Run();
