using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Auth;

/// <summary>
/// The data sent on registration. It intentionally does NOT contain the role: every account created
/// by registration is a customer account. If the role came from the client, anyone could
/// send (from Postman/Swagger) "role": 3 and become Manager.
/// </summary>
public class RegisterRequest
{
    [Required(ErrorMessage = "First name is required.")]
    [StringLength(50, ErrorMessage = "First name cannot exceed 50 characters.")]
    [NoHtml(ErrorMessage = "First name cannot contain < or >.")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(50, ErrorMessage = "Last name cannot exceed 50 characters.")]
    [NoHtml(ErrorMessage = "Last name cannot contain < or >.")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email format.")]
    [StringLength(200, ErrorMessage = "Email cannot exceed 200 characters.")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Invalid phone number format.")]
    [StringLength(20, ErrorMessage = "Phone number cannot exceed 20 characters.")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(72, MinimumLength = 8, ErrorMessage = "Password must have between 8 and 72 characters.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>The token from the reCAPTCHA widget ("I'm not a robot"), checked on the server.</summary>
    [StringLength(4000)]
    public string? CaptchaToken { get; set; }
}
