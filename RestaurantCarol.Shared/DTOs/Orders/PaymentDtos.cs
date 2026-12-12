using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>Raspunsul la crearea unei plati: adresa paginii de plata Stripe.</summary>
public class CheckoutSessionDto
{
    public string Url { get; set; } = string.Empty;
}

/// <summary>Trimis de site dupa intoarcerea de la Stripe, ca serverul sa verifice plata.</summary>
public class ConfirmPaymentRequest
{
    [Required]
    [StringLength(255)]
    public string SessionId { get; set; } = string.Empty;
}
