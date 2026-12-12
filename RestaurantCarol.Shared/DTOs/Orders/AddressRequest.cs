using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Validation;

namespace RestaurantCarol.Shared.DTOs.Orders;

public class AddressRequest
{
    [Required(ErrorMessage = "Adresa este obligatorie.")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Adresa trebuie sa aiba intre 5 si 500 de caractere.")]
    [NoHtml(ErrorMessage = "Adresa nu poate contine caracterele < sau >.")]
    public string Text { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
}
