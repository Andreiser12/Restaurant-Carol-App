using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using RestaurantCarol.Client.Auth;
using RestaurantCarol.Client.Services;
using RestaurantCarol.Infrastructure.ResponseHandling;
using RestaurantCarol.Infrastructure.Security;
using RestaurantCarol.Shared.DTOs.Auth;
using RestaurantCarol.Shared.DTOs.Menu;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.Tests;

/// <summary>The Envelope itself: what it holds on success and on error.</summary>
public class EnvelopeTests
{
    [Fact]
    public void Ok_HoldsTheData_AndNoError()
    {
        var before = DateTime.UtcNow;
        var envelope = Envelope.Ok(new AddressDto { Id = 3, Text = "Main Street 1" });

        Assert.Equal(3, envelope.Result!.Id);
        Assert.Null(envelope.ErrorMessage);
        Assert.InRange(envelope.TimeGenerated, before, DateTime.UtcNow);
    }

    [Fact]
    public void Error_HoldsTheMessage_AndNoData()
    {
        var envelope = Envelope.Error<AddressDto>("The address does not exist.");

        Assert.Null(envelope.Result);
        Assert.Equal("The address does not exist.", envelope.ErrorMessage);
    }

    [Fact]
    public void Ok_WithoutData_IsAnEmptySuccess()
    {
        var envelope = Envelope.Ok();

        Assert.Null(envelope.Result);
        Assert.Null(envelope.ErrorMessage);
    }

    [Fact]
    public void Serialized_HasTheThreeFields_InCamelCase()
    {
        // ASP.NET Core serializes the responses with the "Web" defaults (camelCase).
        var json = JsonSerializer.Serialize(Envelope.Error("Too many requests."), EnvelopeContractTests.Web);
        using var doc = JsonDocument.Parse(json);
        var names = doc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();

        Assert.Equal(new[] { "errorMessage", "result", "timeGenerated" }, names);
    }

    [Fact]
    public void OkEnvelope_InAController_Returns200_WithTheEnvelope()
    {
        var result = new TestController().OkEnvelope(new List<int> { 1, 2 });

        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
        Assert.Equal(new List<int> { 1, 2 }, Assert.IsType<Envelope<List<int>>>(result.Value).Result);
    }

    [Fact]
    public void ErrorEnvelope_InAController_UsesTheGivenStatusCode()
    {
        var result = new TestController().ErrorEnvelope("The dish does not exist.", StatusCodes.Status404NotFound);

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.Equal("The dish does not exist.", Assert.IsType<Envelope>(result.Value).ErrorMessage);
    }

    private sealed class TestController : ControllerBase { }
}

/// <summary>
/// The other error sources answer with an Envelope too: automatic model validation and CSRF
/// (the exception middleware and the rate limiter are tested in their own classes).
/// </summary>
public class EnvelopeErrorSourcesTests
{
    [Fact]
    public void InvalidModel_IsAnswered_With400_AndAllTheMessages()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Text", "The address is required.");
        modelState.AddModelError("Text", "The address cannot contain the characters < or >.");
        var context = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor(), modelState);

        var result = Assert.IsType<BadRequestObjectResult>(EnvelopeValidation.CreateInvalidModelStateResponse(context));
        var envelope = Assert.IsType<Envelope>(result.Value);

        Assert.Null(envelope.Result);
        Assert.Equal("The address is required. The address cannot contain the characters < or >.", envelope.ErrorMessage);
    }

    [Fact]
    public async Task CsrfBlock_IsAnswered_WithAnEnvelope()
    {
        var middleware = new CsrfProtectionMiddleware(
            _ => Task.CompletedTask,
            new AllowedOrigins(new[] { "https://localhost:7284" }),
            NullLoggerFactory.Instance);

        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Headers.Origin = "https://attacker-site.com";
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("result").ValueKind);
        Assert.Contains("blocked", json.RootElement.GetProperty("errorMessage").GetString());
    }
}

/// <summary>
/// The contract between the two sides: what the API writes (Envelope, server) is read
/// correctly by the Blazor client (ApiEnvelope and the HTTP clients).
/// </summary>
public class EnvelopeContractTests
{
    internal static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>Answers every request with the given status code and the server's Envelope, serialized like ASP.NET Core does.</summary>
    private sealed class FakeApi : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _json;

        public FakeApi(HttpStatusCode status, object envelope)
        {
            _status = status;
            _json = JsonSerializer.Serialize(envelope, envelope.GetType(), Web);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json")
            });
    }

    /// <summary>The browser's localStorage is not needed in these tests.</summary>
    private sealed class FakeJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            ValueTask.FromResult(default(TValue)!);
    }

    private static HttpClient Http(HttpStatusCode status, object envelope) =>
        new(new FakeApi(status, envelope)) { BaseAddress = new Uri("http://localhost/") };

    private static AddressHttpClient AddressClient(HttpStatusCode status, object envelope)
    {
        var http = Http(status, envelope);
        return new AddressHttpClient(http, new CustomAuthStateProvider(new FakeJs(), http));
    }

    [Fact]
    public async Task ApiEnvelope_ReadsWhatTheServerEnvelopeWrites()
    {
        var server = Envelope.Ok(new AddressDto { Id = 7, Text = "Main Street 1", IsDefault = true });
        using var content = new StringContent(JsonSerializer.Serialize(server, Web), Encoding.UTF8, "application/json");

        var client = await content.ReadEnvelopeAsync<AddressDto>();

        Assert.Equal(7, client!.Result!.Id);
        Assert.Equal("Main Street 1", client.Result.Text);
        Assert.True(client.Result.IsDefault);
        Assert.Null(client.ErrorMessage);
        Assert.Equal(server.TimeGenerated, client.TimeGenerated.ToUniversalTime());
    }

    [Fact]
    public async Task ApiClient_Success_GivesTheDataFromResult()
    {
        var client = AddressClient(HttpStatusCode.OK, Envelope.Ok(new List<AddressDto> { new() { Id = 1, Text = "Main Street 1" } }));

        var result = await client.GetMyAddressesAsync();

        Assert.True(result.Success);
        Assert.Equal("Main Street 1", Assert.Single(result.Data!).Text);
    }

    [Fact]
    public async Task ApiClient_EmptySuccess_ForADelete_IsASuccess()
    {
        var client = AddressClient(HttpStatusCode.OK, Envelope.Ok());

        var result = await client.DeleteAsync(1);

        Assert.True(result.Success);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "The address must have between 5 and 500 characters.")]
    [InlineData(HttpStatusCode.NotFound, "The address does not exist.")]
    [InlineData(HttpStatusCode.TooManyRequests, "Too many requests. Try again in 30 seconds.")]
    [InlineData(HttpStatusCode.InternalServerError, "An unexpected error occurred. Please try again.")]
    public async Task ApiClient_Error_ShowsTheErrorMessageFromTheEnvelope(HttpStatusCode status, string message)
    {
        var client = AddressClient(status, Envelope.Error(message));

        var result = await client.AddAsync(new AddressRequest { Text = "x" });

        Assert.False(result.Success);
        Assert.Equal(message, result.Error);
    }

    [Fact]
    public async Task ApiClient_ErrorWithoutEnvelope_ShowsAGenericMessage()
    {
        var http = new HttpClient(new FakeHtml()) { BaseAddress = new Uri("http://localhost/") };
        var client = new AddressHttpClient(http, new CustomAuthStateProvider(new FakeJs(), http));

        var result = await client.GetMyAddressesAsync();

        Assert.False(result.Success);
        Assert.Contains("502", result.Error);
    }

    /// <summary>A proxy in front of the API answering with an HTML page, not with an envelope.</summary>
    private sealed class FakeHtml : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent("<html><body>Bad Gateway</body></html>", Encoding.UTF8, "text/html")
            });
    }

    [Fact]
    public async Task MenuClient_GivesTheDishesFromResult()
    {
        var menu = new MenuHttpClient(Http(HttpStatusCode.OK,
            Envelope.Ok(new List<DishDto> { new() { Id = 5, Name = "Hummus", Price = 32.5m } })));

        var dishes = await menu.GetDishesAsync();

        var dish = Assert.Single(dishes);
        Assert.Equal("Hummus", dish.Name);
        Assert.Equal(32.5m, dish.Price);
    }

    [Fact]
    public async Task AuthClient_FailedLogin_ShowsTheErrorMessageFromTheEnvelope()
    {
        var http = Http(HttpStatusCode.Unauthorized, Envelope.Error<AuthResponse>("Invalid email or password."));
        var auth = new AuthHttpClient(http, new CustomAuthStateProvider(new FakeJs(), http));

        var response = await auth.LoginAsync(new LoginRequest { Email = "a@b.ro", Password = "x" });

        Assert.False(response.Success);
        Assert.Equal("Invalid email or password.", response.Message);
    }

    [Fact]
    public async Task AuthClient_SuccessfulLogin_TakesTheTokenFromResult_AndSignsIn()
    {
        // a well-formed JWT (header.payload.signature); the client only reads the payload
        static string Part(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var token = $"{Part("{\"alg\":\"HS256\"}")}.{Part("{\"email\":\"a@b.ro\",\"role\":\"Customer\"}")}.signature";

        var http = Http(HttpStatusCode.OK, Envelope.Ok(new AuthResponse { Success = true, Message = "Authentication successful.", Token = token }));
        var auth = new AuthHttpClient(http, new CustomAuthStateProvider(new FakeJs(), http));

        var response = await auth.LoginAsync(new LoginRequest { Email = "a@b.ro", Password = "x" });

        Assert.True(response.Success);
        Assert.Equal(token, response.Token);
        // signed in: the next requests carry the token
        Assert.Equal(token, http.DefaultRequestHeaders.Authorization?.Parameter);
    }

    [Fact]
    public async Task AuthClient_CaptchaConfig_ComesFromResult()
    {
        var http = Http(HttpStatusCode.OK, Envelope.Ok(new CaptchaConfigDto { Enabled = true, SiteKey = "public-key" }));
        var auth = new AuthHttpClient(http, new CustomAuthStateProvider(new FakeJs(), http));

        var config = await auth.GetCaptchaConfigAsync();

        Assert.True(config!.Enabled);
        Assert.Equal("public-key", config.SiteKey);
    }
}

/// <summary>The bodiless answers of ASP.NET Core (unknown address, unsupported method) get an Envelope on /api.</summary>
public class EnvelopeStatusCodePagesTests
{
    private static async Task<IHost> StartAsync() =>
        await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .Configure(app =>
                {
                    app.UseEnvelopeStatusCodePages();
                    app.Run(context =>
                    {
                        // stands in for routing: /api/menu answers only GET, everything else does not exist
                        if (context.Request.Path == "/api/menu" && context.Request.Method != "GET")
                            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                        else
                            context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return Task.CompletedTask;
                    });
                }))
            .StartAsync();

    private static async Task<string?> ErrorMessageAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("result").ValueKind);
        return json.RootElement.GetProperty("errorMessage").GetString();
    }

    [Fact]
    public async Task UnknownApiAddress_Returns404_WithAnEnvelope()
    {
        using var host = await StartAsync();
        var response = await host.GetTestClient().GetAsync("/api/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("The requested address does not exist on the server.", await ErrorMessageAsync(response));
    }

    [Fact]
    public async Task UnsupportedMethod_Returns405_WithAnEnvelope()
    {
        using var host = await StartAsync();
        var response = await host.GetTestClient().DeleteAsync("/api/menu");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("This operation is not supported at this address.", await ErrorMessageAsync(response));
    }

    [Fact]
    public async Task AddressOutsideTheApi_KeepsAnEmptyAnswer()
    {
        using var host = await StartAsync();
        var response = await host.GetTestClient().GetAsync("/uploads/missing.png");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(string.Empty, await response.Content.ReadAsStringAsync());
    }
}
