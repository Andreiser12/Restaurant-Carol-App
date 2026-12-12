using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Orders;

public class AddressRequest
{
    [Required(ErrorMessage = "The address is required.")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "The address must have between 5 and 500 characters.")]
    [NoHtml(ErrorMessage = "The address cannot contain the characters < or >.")]
    public string Text { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
}
