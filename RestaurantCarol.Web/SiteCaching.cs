using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace RestaurantCarol.Web;

/// <summary>
/// Browser cache rules for the site's own files (wwwroot).
///
/// Without a Cache-Control header the browser guesses by itself how long it may reuse a file without asking
/// the server. After a new version of the site, it kept showing the old index.html, which asked for the old
/// app.css (e.g. the search bar stayed white until Ctrl+F5).
///
/// "no-cache" does NOT mean "do not store": the browser keeps the file, but asks the server every time whether
/// it changed (If-None-Match / ETag). If not, the answer is a short "304 Not Modified"; if yes, it gets the new file.
/// Only for the files that change with the code (html, css, js, json); the images keep the normal caching.
/// The Blazor files (_framework/...) already have their own rules.
/// </summary>
public static class SiteCaching
{
    private static readonly string[] AlwaysCheckExtensions = { ".html", ".css", ".js", ".json" };

    public static StaticFileOptions StaticFileOptions => new()
    {
        OnPrepareResponse = context => Apply(context.Context.Response, context.File.Name)
    };

    public static void Apply(HttpResponse response, string fileName)
    {
        if (AlwaysCheckExtensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase))
            response.Headers[HeaderNames.CacheControl] = "no-cache";
    }
}
