using Microsoft.AspNetCore.Rewrite;
using RestaurantCarol.Web;

// The site server: delivers the Blazor WebAssembly application (the RestaurantCarol.Client project)
// with HTTP security headers and with the access rules from .htaccess.
var builder = WebApplication.CreateBuilder(args);

// The "Server: Kestrel" header would tell an attacker which technology the site uses.
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var app = builder.Build();

// 1. The security headers, on every response (403 / 404 included).
app.UseMiddleware<SiteSecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging(); // debugging the Blazor code from Visual Studio
}

// 2. http://localhost:5052 -> https://localhost:7284
app.UseHttpsRedirection();

// 3. The rules from .htaccess (Apache mod_rewrite format): block access to hidden files,
//    source code, configuration and test data, before the static files are served.
using (var htaccess = File.OpenText(Path.Combine(app.Environment.ContentRootPath, ".htaccess")))
{
    app.UseRewriter(new RewriteOptions().AddApacheModRewrite(htaccess));
}

// 4. The Blazor application files (_framework/...) and the ones in wwwroot (css, images, js).
//    index.html, css and js: the browser checks every time if there is a new version (see SiteCaching).
app.UseBlazorFrameworkFiles();
app.UseStaticFiles(SiteCaching.StaticFileOptions);

// Any other address (e.g. /menu, /orders) is a page of the application: the Blazor router draws it.
app.MapFallbackToFile("index.html", SiteCaching.StaticFileOptions);

app.Run();
