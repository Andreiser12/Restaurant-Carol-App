using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Application.Logging;
using RestaurantCarol.Shared.DTOs.Auth;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthContext _authContext;
    private readonly ICaptchaVerifier _captcha;
    private readonly ILogger _activityLog;

    public AuthController(IAuthContext authContext, ICaptchaVerifier captcha, ILoggerFactory loggerFactory)
    {
        _authContext = authContext;
        _captcha = captcha;
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    /// <summary>The public reCAPTCHA key, so the page can show the "I'm not a robot" box.</summary>
    [HttpGet("captcha")]
    public ActionResult<Envelope<CaptchaConfigDto>> GetCaptchaConfig() =>
        this.OkEnvelope(new CaptchaConfigDto { Enabled = _captcha.IsEnabled, SiteKey = _captcha.SiteKey });

    /// <summary>
    /// Checks the CAPTCHA before login / registration, so an automated program (bot)
    /// cannot try thousands of passwords or create accounts in bulk.
    /// </summary>
    private async Task<ObjectResult?> RejectIfCaptchaFailsAsync(string? token, string email)
    {
        if (await _captcha.VerifyAsync(token, HttpContext.Connection.RemoteIpAddress?.ToString()))
            return null;

        _activityLog.LogWarning("Invalid or missing CAPTCHA on {Path} for {Email}", Request.Path.Value, email);
        return this.ErrorEnvelope<AuthResponse>(
            "Confirm that you are not a robot (tick the reCAPTCHA box) and try again.");
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(Envelope<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Envelope<AuthResponse>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Envelope<AuthResponse>), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
            return this.ErrorEnvelope<AuthResponse>("Invalid request payload.");

        if (await RejectIfCaptchaFailsAsync(request.CaptchaToken, request.Email) is { } captchaError)
            return captchaError;

        var response = await _authContext.LoginAsync(request);
        if (!response.Success)
            return this.ErrorEnvelope<AuthResponse>(response.Message, StatusCodes.Status401Unauthorized);

        return this.OkEnvelope(response);
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(Envelope<AuthResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(Envelope<AuthResponse>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
            return this.ErrorEnvelope<AuthResponse>("Invalid form input.");

        if (await RejectIfCaptchaFailsAsync(request.CaptchaToken, request.Email) is { } captchaError)
            return captchaError;

        var response = await _authContext.RegisterAsync(request);
        if (!response.Success)
            return this.ErrorEnvelope<AuthResponse>(response.Message);

        return this.OkEnvelope(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<Envelope<UserDto>>> GetCurrentUser()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (idClaim == null || !int.TryParse(idClaim, out var userId))
        {
            return this.ErrorEnvelope<UserDto>("The session is not valid. Please log in again.", StatusCodes.Status401Unauthorized);
        }

        var user = await _authContext.GetUserByIdAsync(userId);
        if (user == null)
        {
            return this.ErrorEnvelope<UserDto>("User not found.", StatusCodes.Status404NotFound);
        }

        return this.OkEnvelope(user);
    }

    [HttpGet("customer-only")]
    [Authorize(Roles = Roles.Customer)]
    public IActionResult CustomerOnly()
    {
        return this.OkEnvelope("Access granted to Customer role!");
    }

    [HttpGet("chef-only")]
    [Authorize(Roles = Roles.Chef)]
    public IActionResult ChefOnly()
    {
        return this.OkEnvelope("Access granted to Chef role!");
    }

    [HttpGet("delivery-only")]
    [Authorize(Roles = Roles.DeliveryDriver)]
    public IActionResult DeliveryOnly()
    {
        return this.OkEnvelope("Access granted to Delivery Driver role!");
    }

    [HttpGet("manager-only")]
    [Authorize(Roles = Roles.Manager)]
    public IActionResult ManagerOnly()
    {
        return this.OkEnvelope("Access granted to Manager role!");
    }
}
