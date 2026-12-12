using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Auth;

public class LoginRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email address format.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>Tokenul primit de la widget-ul reCAPTCHA ("Nu sunt robot"), verificat pe server.</summary>
    [StringLength(4000)]
    public string? CaptchaToken { get; set; }
}
