using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>The response to creating a payment: the address of the Stripe payment page.</summary>
public class CheckoutSessionDto
{
    public string Url { get; set; } = string.Empty;
}

/// <summary>Sent by the site after returning from Stripe, so the server checks the payment.</summary>
public class ConfirmPaymentRequest
{
    [Required]
    [StringLength(255)]
    public string SessionId { get; set; } = string.Empty;
}
