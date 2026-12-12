using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Services;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.Logging;
using RestaurantCarol.Shared.DTOs.Auth;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ICaptchaVerifier _captcha;
    private readonly ILogger _activityLog;

    public AuthController(IAuthService authService, ICaptchaVerifier captcha, ILoggerFactory loggerFactory)
    {
        _authService = authService;
        _captcha = captcha;
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    /// <summary>The public reCAPTCHA key, so the page can show the "I'm not a robot" box.</summary>
    [HttpGet("captcha")]
    public ActionResult<CaptchaConfigDto> GetCaptchaConfig() =>
        Ok(new CaptchaConfigDto { Enabled = _captcha.IsEnabled, SiteKey = _captcha.SiteKey });

    /// <summary>
    /// Checks the CAPTCHA before login / registration, so an automated program (bot)
    /// cannot try thousands of passwords or create accounts in bulk.
    /// </summary>
    private async Task<IActionResult?> RejectIfCaptchaFailsAsync(string? token, string email)
    {
        if (await _captcha.VerifyAsync(token, HttpContext.Connection.RemoteIpAddress?.ToString()))
            return null;

        _activityLog.LogWarning("Invalid or missing CAPTCHA on {Path} for {Email}", Request.Path.Value, email);
        return BadRequest(new AuthResponse
        {
            Success = false,
            Message = "Confirm that you are not a robot (tick the reCAPTCHA box) and try again."
        });
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponse
            {
                Success = false,
                Message = "Invalid request payload."
            });
        }

        if (await RejectIfCaptchaFailsAsync(request.CaptchaToken, request.Email) is { } captchaError)
            return captchaError;

        var response = await _authService.LoginAsync(request);
        if (!response.Success)
        {
            return Unauthorized(response);
        }

        return Ok(response);
    }

    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new AuthResponse
            {
                Success = false,
                Message = "Invalid form input."
            });
        }

        if (await RejectIfCaptchaFailsAsync(request.CaptchaToken, request.Email) is { } captchaError)
            return captchaError;

        var response = await _authService.RegisterAsync(request);
        if (!response.Success)
        {
            return BadRequest(response);
        }

        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (idClaim == null || !int.TryParse(idClaim, out var userId))
        {
            return Unauthorized();
        }

        var user = await _authService.GetUserByIdAsync(userId);
        if (user == null)
        {
            return NotFound(new { message = "User not found." });
        }

        return Ok(user);
    }

    [HttpGet("customer-only")]
    [Authorize(Roles = Roles.Customer)]
    public IActionResult CustomerOnly()
    {
        return Ok(new { message = "Access granted to Customer role!" });
    }

    [HttpGet("chef-only")]
    [Authorize(Roles = Roles.Chef)]
    public IActionResult ChefOnly()
    {
        return Ok(new { message = "Access granted to Chef role!" });
    }

    [HttpGet("delivery-only")]
    [Authorize(Roles = Roles.DeliveryDriver)]
    public IActionResult DeliveryOnly()
    {
        return Ok(new { message = "Access granted to Delivery Driver role!" });
    }

    [HttpGet("manager-only")]
    [Authorize(Roles = Roles.Manager)]
    public IActionResult ManagerOnly()
    {
        return Ok(new { message = "Access granted to Manager role!" });
    }
}
