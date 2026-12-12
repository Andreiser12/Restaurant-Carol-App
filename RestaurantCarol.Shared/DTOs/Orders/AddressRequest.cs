using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Orders;

public class AddressRequest
{
    [Required(ErrorMessage = "Adresa este obligatorie.")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "Adresa trebuie sa aiba intre 5 si 500 de caractere.")]
    public string Text { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
}
