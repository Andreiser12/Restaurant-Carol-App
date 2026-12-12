using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Infrastructure.Security;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Tests;

/// <summary>Validarea fisierelor incarcate: 12 MB, extensii permise, continut real.</summary>
public class ImageFileValidatorTests
{
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0 };
    private static readonly byte[] Webp = "RIFF\0\0\0\0WEBP"u8.ToArray();

    [Theory]
    [InlineData("poza.png", ".png")]
    [InlineData("POZA.PNG", ".png")]
    public void ValidPng_IsAccepted(string fileName, string expectedExtension)
    {
        Assert.Equal(expectedExtension, ImageFileValidator.Validate(fileName, 1000, Png));
    }

    [Fact]
    public void ValidJpegAndWebp_AreAccepted_AndJpegIsNormalized()
    {
        Assert.Equal(".jpg", ImageFileValidator.Validate("poza.jpeg", 1000, Jpeg));
        Assert.Equal(".webp", ImageFileValidator.Validate("poza.webp", 1000, Webp));
    }

    [Fact]
    public void FileOf12MegabytesExactly_IsAccepted()
    {
        Assert.Equal(".png", ImageFileValidator.Validate("poza.png", FileUploadRules.MaxFileSizeBytes, Png));
    }

    [Fact]
    public void FileLargerThan12Megabytes_IsRejected()
    {
        var ex = Assert.Throws<ValidationBadRequestException>(
            () => ImageFileValidator.Validate("poza.png", FileUploadRules.MaxFileSizeBytes + 1, Png));

        Assert.Contains("12 MB", ex.Message);
    }

    [Fact]
    public void EmptyFile_IsRejected()
    {
        Assert.Throws<ValidationBadRequestException>(() => ImageFileValidator.Validate("poza.png", 0, Png));
    }

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("pagina.html")]
    [InlineData("script.svg")]
    [InlineData("arhiva.zip")]
    [InlineData("fara_extensie")]
    [InlineData("poza.png.exe")]
    public void ForbiddenExtension_IsRejected(string fileName)
    {
        var ex = Assert.Throws<ValidationBadRequestException>(() => ImageFileValidator.Validate(fileName, 1000, Png));

        Assert.Contains("nu este permis", ex.Message);
    }

    [Fact]
    public void ExecutableRenamedToPng_IsRejected_ByContentCheck()
    {
        byte[] windowsExecutable = { 0x4D, 0x5A, 0x90, 0x00, 0, 0, 0, 0, 0, 0, 0, 0 }; // "MZ"

        var ex = Assert.Throws<ValidationBadRequestException>(
            () => ImageFileValidator.Validate("poza.png", 1000, windowsExecutable));

        Assert.Contains("nu este o imagine", ex.Message);
    }

    [Fact]
    public void PngContentWithJpgExtension_IsRejected()
    {
        Assert.Throws<ValidationBadRequestException>(() => ImageFileValidator.Validate("poza.jpg", 1000, Png));
    }
}

/// <summary>Protectia XSS la intrare: textele cu etichete HTML sunt respinse.</summary>
public class NoHtmlAttributeTests
{
    private readonly NoHtmlAttribute _attribute = new();

    [Theory]
    [InlineData("Str. Lalelelor 5, Bucuresti")]
    [InlineData("Pizza \"Carol\" & paste")]
    [InlineData("")]
    [InlineData(null)]
    public void NormalText_IsValid(string? text)
    {
        Assert.True(_attribute.IsValid(text));
    }

    [Theory]
    [InlineData("<script>alert('xss')</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("Strada 1 <b>")]
    public void TextWithHtml_IsInvalid(string text)
    {
        Assert.False(_attribute.IsValid(text));
    }

    [Fact]
    public void AddressRequest_WithScript_FailsValidation()
    {
        var request = new AddressRequest { Text = "<script>document.location='https://atacator.ro'</script>" };
        var results = new List<ValidationResult>();

        bool valid = Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(AddressRequest.Text)));
    }
}

/// <summary>Protectia CSRF: cererile de modificare venite de pe alte site-uri sunt blocate.</summary>
public class CsrfProtectionMiddlewareTests
{
    private const string OurSite = "https://localhost:7284";

    private static async Task<(int Status, bool ReachedApi)> SendAsync(string method, string? origin = null, string? referer = null)
    {
        bool reached = false;
        var middleware = new CsrfProtectionMiddleware(
            _ => { reached = true; return Task.CompletedTask; },
            new AllowedOrigins(new[] { OurSite }),
            NullLoggerFactory.Instance);

        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost", 5248);
        context.Request.Path = "/api/orders";
        if (origin is not null) context.Request.Headers.Origin = origin;
        if (referer is not null) context.Request.Headers.Referer = referer;
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);
        return (context.Response.StatusCode, reached);
    }

    [Fact]
    public async Task PostFromOurSite_IsAllowed()
    {
        var (_, reached) = await SendAsync("POST", origin: OurSite);
        Assert.True(reached);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task ModifyingRequestFromForeignSite_IsBlocked(string method)
    {
        var (status, reached) = await SendAsync(method, origin: "https://site-atacator.ro");

        Assert.False(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, status);
    }

    [Fact]
    public async Task ForeignReferer_WithoutOrigin_IsBlocked()
    {
        var (status, reached) = await SendAsync("POST", referer: "https://site-atacator.ro/pagina-capcana");

        Assert.False(reached);
        Assert.Equal(StatusCodes.Status403Forbidden, status);
    }

    [Fact]
    public async Task GetFromForeignSite_IsAllowed_BecauseItChangesNothing()
    {
        var (_, reached) = await SendAsync("GET", origin: "https://site-atacator.ro");
        Assert.True(reached);
    }

    [Fact]
    public async Task SwaggerOnTheApiItself_IsAllowed()
    {
        var (_, reached) = await SendAsync("POST", origin: "http://localhost:5248");
        Assert.True(reached);
    }
}

public class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task ApiResponses_GetSecurityHeaders()
    {
        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/menu/dishes";

        await middleware.InvokeAsync(context);

        var headers = context.Response.Headers;
        Assert.Equal("nosniff", headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", headers["X-Frame-Options"]);
        Assert.Contains("default-src 'none'", headers["Content-Security-Policy"].ToString());
    }
}
