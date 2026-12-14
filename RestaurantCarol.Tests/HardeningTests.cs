using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Rewrite;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantCarol.API.Controllers;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Captcha;
using RestaurantCarol.Infrastructure.Security;
using RestaurantCarol.Shared.DTOs.Auth;
using RestaurantCarol.Web;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.Tests;

/// <summary>Tests for the grade 10 security requirements.</summary>
public class RateLimitingTests
{
    private static async Task<IHost> StartAsync()
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services => services.AddApiRateLimiting())
                .Configure(app =>
                {
                    app.UseRateLimiter();
                    app.Run(context => context.Response.WriteAsync("ok"));
                }))
            .StartAsync();
        return host;
    }

    [Fact]
    public async Task First100Requests_Pass_The101st_IsBlockedWith429AndRetryAfter()
    {
        using var host = await StartAsync();
        var client = host.GetTestClient();

        for (int i = 1; i <= RateLimitingSetup.PermitLimit; i++)
        {
            var ok = await client.GetAsync("/api/menu/categories");
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var blocked = await client.GetAsync("/api/menu/categories");
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.RetryAfter?.Delta?.TotalSeconds is > 0 and <= 60);
        // the 429 answer is an Envelope too, with the message in errorMessage
        using var json = System.Text.Json.JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        Assert.Contains("Too many requests", json.RootElement.GetProperty("errorMessage").GetString());
    }

    [Fact]
    public async Task StaticFiles_AreNotCounted()
    {
        using var host = await StartAsync();
        var client = host.GetTestClient();

        for (int i = 0; i < RateLimitingSetup.PermitLimit + 20; i++)
        {
            var response = await client.GetAsync("/uploads/upload-image.png");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}

public class CaptchaTests
{
    private sealed class FakeGoogle : HttpMessageHandler
    {
        private readonly string _json;
        public int Calls;
        public string? LastBody;
        public FakeGoogle(string json) => _json = json;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_json, Encoding.UTF8, "application/json") };
        }
    }

    private static RecaptchaVerifier Verifier(FakeGoogle google, bool enabled = true) =>
        new(new HttpClient(google), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Recaptcha:Enabled"] = enabled.ToString(),
            ["Recaptcha:SiteKey"] = "public-key",
            ["Recaptcha:SecretKey"] = "secret-key"
        }).Build());

    [Fact]
    public async Task TokenAcceptedByGoogle_IsValid_AndSecretIsSentToGoogle()
    {
        var google = new FakeGoogle("""{"success": true}""");
        Assert.True(await Verifier(google).VerifyAsync("good-token", "127.0.0.1"));
        Assert.Contains("secret=secret-key", google.LastBody);
        Assert.Contains("response=good-token", google.LastBody);
    }

    [Fact]
    public async Task TokenRejectedByGoogle_IsInvalid()
    {
        var google = new FakeGoogle("""{"success": false, "error-codes": ["invalid-input-response"]}""");
        Assert.False(await Verifier(google).VerifyAsync("fake-token", null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingToken_IsInvalid_WithoutAskingGoogle(string? token)
    {
        var google = new FakeGoogle("""{"success": true}""");
        Assert.False(await Verifier(google).VerifyAsync(token, null));
        Assert.Equal(0, google.Calls);
    }

    [Fact]
    public async Task DisabledCaptcha_AcceptsEverything()
    {
        var google = new FakeGoogle("""{"success": false}""");
        Assert.True(await Verifier(google, enabled: false).VerifyAsync(null, null));
    }

    private sealed class FakeCaptcha : ICaptchaVerifier
    {
        private readonly bool _valid;
        public FakeCaptcha(bool valid) => _valid = valid;
        public bool IsEnabled => true;
        public string SiteKey => "public-key";
        public Task<bool> VerifyAsync(string? token, string? remoteIp) => Task.FromResult(_valid);
    }

    private sealed class FakeAuthContext : IAuthContext
    {
        public int Calls;
        public Task<AuthResponse> LoginAsync(LoginRequest request) { Calls++; return Task.FromResult(new AuthResponse { Success = true }); }
        public Task<AuthResponse> RegisterAsync(RegisterRequest request) { Calls++; return Task.FromResult(new AuthResponse { Success = true }); }
        public Task<UserDto?> GetUserByIdAsync(int userId) => Task.FromResult<UserDto?>(null);
    }

    private static AuthController Controller(bool captchaValid, FakeAuthContext auth) =>
        new(auth, new FakeCaptcha(captchaValid), NullLoggerFactory.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

    [Fact]
    public async Task Login_WithFailedCaptcha_IsRejected_BeforeCheckingThePassword()
    {
        var auth = new FakeAuthContext();
        var result = await Controller(false, auth).Login(new LoginRequest { Email = "a@b.ro", Password = "x" });

        AssertCaptchaRejected(result);
        Assert.Equal(0, auth.Calls);
    }

    [Fact]
    public async Task Register_WithFailedCaptcha_IsRejected()
    {
        var auth = new FakeAuthContext();
        var result = await Controller(false, auth).Register(new RegisterRequest());

        AssertCaptchaRejected(result);
        Assert.Equal(0, auth.Calls);
    }

    /// <summary>400 with the reCAPTCHA message in the envelope (and no data).</summary>
    private static void AssertCaptchaRejected(IActionResult result)
    {
        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
        var envelope = Assert.IsType<Envelope<AuthResponse>>(objectResult.Value);
        Assert.Null(envelope.Result);
        Assert.Contains("robot", envelope.ErrorMessage);
    }

    [Fact]
    public async Task Login_WithValidCaptcha_Continues()
    {
        var auth = new FakeAuthContext();
        var result = await Controller(true, auth).Login(new LoginRequest { Email = "a@b.ro", Password = "x", CaptchaToken = "t" });

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.True(Assert.IsType<Envelope<AuthResponse>>(ok.Value).Result!.Success);
        Assert.Equal(1, auth.Calls);
    }
}

public class SteganographyTests
{
    private static byte[] MakePng(int width = 40, int height = 30, bool withExif = false)
    {
        using var image = new Image<Rgba32>(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                image[x, y] = new Rgba32((byte)(x * 6), (byte)(y * 8), 120, 255);
        if (withExif)
        {
            image.Metadata.ExifProfile = new ExifProfile();
            image.Metadata.ExifProfile.SetValue(ExifTag.ImageDescription, "secret message hidden in the metadata");
        }
        using var stream = new MemoryStream();
        image.SaveAsPng(stream);
        return stream.ToArray();
    }

    private static async Task<(byte[] Clean, ImageSanitizeReport Report)> SanitizeAsync(byte[] data, string extension = ".png")
    {
        using var output = new MemoryStream();
        var report = await ImageSanitizer.SanitizeAsync(data, extension, output);
        return (output.ToArray(), report);
    }

    [Fact]
    public async Task CleanImage_IsAccepted_AndKeepsItsSize()
    {
        var (clean, report) = await SanitizeAsync(MakePng());

        Assert.False(report.Suspicious);
        using var image = Image.Load<Rgba32>(clean);
        Assert.Equal(40, image.Width);
        Assert.Equal(30, image.Height);
    }

    [Fact]
    public async Task DataAppendedAfterTheImage_IsDetected_AndRemoved()
    {
        var secret = "PK\u0003\u0004 archive hidden after the end of the image"u8.ToArray();
        var original = MakePng().Concat(secret).ToArray();

        var (clean, report) = await SanitizeAsync(original);

        Assert.Equal(secret.Length, report.TrailingBytesRemoved);
        Assert.True(report.Suspicious);
        Assert.Equal(0, ImageSanitizer.CountTrailingBytes(clean, ".png"));
        Assert.Equal(-1, clean.AsSpan().IndexOf("archive hidden"u8));
    }

    [Fact]
    public async Task Metadata_IsRemoved()
    {
        var original = MakePng(withExif: true);
        Assert.NotEqual(-1, original.AsSpan().IndexOf("secret message"u8));

        var (clean, report) = await SanitizeAsync(original);

        Assert.True(report.MetadataRemoved);
        Assert.Equal(-1, clean.AsSpan().IndexOf("secret message"u8));
        using var image = Image.Load(clean);
        Assert.Null(image.Metadata.ExifProfile);
    }

    [Fact]
    public async Task MessageHiddenInTheLeastSignificantBits_IsDestroyed_ButTheImageLooksTheSame()
    {
        // Hide a classic LSB message: one bit in the red channel of every pixel.
        var message = Encoding.ASCII.GetBytes("Password: carol123! Message hidden in the pixels.");
        using var stego = Image.Load<Rgba32>(MakePng(60, 60));
        int bit = 0;
        for (int y = 0; y < 60 && bit < message.Length * 8; y++)
            for (int x = 0; x < 60 && bit < message.Length * 8; x++, bit++)
            {
                var p = stego[x, y];
                int value = (message[bit / 8] >> (7 - bit % 8)) & 1;
                p.R = (byte)((p.R & 0xFE) | value);
                stego[x, y] = p;
            }
        using var stegoFile = new MemoryStream();
        stego.SaveAsPng(stegoFile);

        var (clean, _) = await SanitizeAsync(stegoFile.ToArray());

        using var result = Image.Load<Rgba32>(clean);
        var recovered = new byte[message.Length];
        int maxDifference = 0;
        bit = 0;
        for (int y = 0; y < 60 && bit < message.Length * 8; y++)
            for (int x = 0; x < 60 && bit < message.Length * 8; x++, bit++)
            {
                recovered[bit / 8] |= (byte)((result[x, y].R & 1) << (7 - bit % 8));
                maxDifference = Math.Max(maxDifference, Math.Abs(result[x, y].R - stego[x, y].R));
            }

        Assert.NotEqual(message, recovered);  // the message can no longer be read
        Assert.True(maxDifference <= 1);      // the colours differ by at most 1/255: invisible
    }

    [Fact]
    public async Task NotAnImage_IsRejected()
    {
        var fake = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.Concat(Encoding.ASCII.GetBytes("MZ not an image")).ToArray();
        await Assert.ThrowsAsync<ValidationBadRequestException>(() => SanitizeAsync(fake));
    }

    /// <summary>
    /// A real image in a format that is not allowed (TIFF, BMP) is rejected before a decoder reads it:
    /// the known vulnerabilities of ImageSharp 3.1 are in the TIFF decoder, which the sanitizer never uses.
    /// </summary>
    [Theory]
    [InlineData("tiff")]
    [InlineData("bmp")]
    public async Task OtherImageFormats_AreRejected(string format)
    {
        using var image = new Image<Rgba32>(20, 20);
        using var file = new MemoryStream();
        if (format == "tiff") image.SaveAsTiff(file); else image.SaveAsBmp(file);

        await Assert.ThrowsAsync<ValidationBadRequestException>(() => SanitizeAsync(file.ToArray(), ".png"));
    }

    [Fact]
    public async Task HugeDimensions_AreRejected()
    {
        var big = MakePng(ImageSanitizer.MaxDimension + 1, 1);
        await Assert.ThrowsAsync<ValidationBadRequestException>(() => SanitizeAsync(big));
    }

    [Fact]
    public void JpegAndWebp_TrailingData_IsMeasured()
    {
        var jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 0xFF, 0xD9, 9, 9, 9 };
        Assert.Equal(3, ImageSanitizer.CountTrailingBytes(jpeg, ".jpg"));

        var webp = "RIFF"u8.ToArray().Concat(BitConverter.GetBytes(4u)).Concat("WEBP"u8.ToArray()).Concat(new byte[] { 7, 7 }).ToArray();
        Assert.Equal(2, ImageSanitizer.CountTrailingBytes(webp, ".webp"));
    }
}

public class HtaccessAndHeadersTests
{
    private static async Task<HttpClient> ServerWithAsync(string htaccess, bool siteHeaders = false)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "htaccess", htaccess);
        var host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .Configure(app =>
                {
                    if (siteHeaders) app.UseMiddleware<SiteSecurityHeadersMiddleware>();
                    using (var rules = File.OpenText(path))
                        app.UseRewriter(new RewriteOptions().AddApacheModRewrite(rules));
                    app.Run(context => context.Response.WriteAsync("content"));
                }))
            .StartAsync();
        return host.GetTestClient();
    }

    [Theory]
    [InlineData("/.git/config")]
    [InlineData("/.env")]
    [InlineData("/.htaccess")]
    [InlineData("/css/.hidden")]
    [InlineData("/Program.cs")]
    [InlineData("/RestaurantCarol.Web.csproj")]
    [InlineData("/web.config")]
    [InlineData("/backup.BAK")]
    [InlineData("/database.sql")]
    [InlineData("/error.log")]
    [InlineData("/sample-data/weather.json")]
    public async Task Site_ProtectedFiles_AreForbidden(string url)
    {
        var client = await ServerWithAsync("web.htaccess");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/menu")]
    [InlineData("/css/app.css")]
    [InlineData("/_framework/blazor.webassembly.js")]
    [InlineData("/_framework/blazor.boot.json")]
    [InlineData("/appsettings.json")]
    [InlineData("/images/carol_logo.png")]
    public async Task Site_NormalFiles_AreServed(string url)
    {
        var client = await ServerWithAsync("web.htaccess");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("/uploads/upload-x.exe")]
    [InlineData("/uploads/upload-x.html")]
    [InlineData("/uploads/upload-x.png.php")]
    [InlineData("/logs/activity-20261212.log")]
    [InlineData("/appsettings.json")]
    [InlineData("/appsettings.Development.json")]
    [InlineData("/.git/HEAD")]
    public async Task Api_ProtectedFiles_AreForbidden(string url)
    {
        var client = await ServerWithAsync("api.htaccess");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("/uploads/upload-abc.png")]
    [InlineData("/uploads/upload-abc.JPG")]
    [InlineData("/uploads/upload-abc.webp")]
    [InlineData("/api/menu/categories")]
    [InlineData("/api/logs?day=2026-12-12")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task Api_NormalRequests_AreServed(string url)
    {
        var client = await ServerWithAsync("api.htaccess");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Site_SendsAllSecurityHeaders_EvenOnForbiddenResponses()
    {
        var client = await ServerWithAsync("web.htaccess", siteHeaders: true);

        foreach (var url in new[] { "/", "/.env" })
        {
            var response = await client.GetAsync(url);
            var headers = response.Headers;
            Assert.Contains("frame-ancestors 'none'", headers.GetValues("Content-Security-Policy").Single());
            Assert.Contains("https://www.google.com/recaptcha/", headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal("DENY", headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("nosniff", headers.GetValues("X-Content-Type-Options").Single());
            Assert.True(headers.Contains("Referrer-Policy"));
            Assert.True(headers.Contains("Permissions-Policy"));
        }
    }
}
