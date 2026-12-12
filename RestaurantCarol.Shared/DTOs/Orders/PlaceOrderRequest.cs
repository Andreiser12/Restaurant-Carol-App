using System.ComponentModel.DataAnnotations;

namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>
/// Clientul trimite DOAR ce produse vrea si in ce cantitate.
/// Preturile, discountul si transportul se calculeaza pe server, din baza de date:
/// un pret venit din browser ar putea fi modificat de oricine.
/// </summary>
public class PlaceOrderRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Alege o adresa de livrare.")]
    public int AddressId { get; set; }

    [Required]
    [MinLength(1, ErrorMessage = "Cosul este gol.")]
    [MaxLength(50, ErrorMessage = "O comanda poate avea maxim 50 de produse diferite.")]
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderItemRequest
{
    [Range(1, int.MaxValue)]
    public int DishId { get; set; }

    [Range(1, 50, ErrorMessage = "Cantitatea trebuie sa fie intre 1 si 50.")]
    public int Quantity { get; set; }
}
