using System.ComponentModel.DataAnnotations;
using RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Shared.DTOs.Orders;

public class UpdateOrderStatusRequest
{
    [EnumDataType(typeof(OrderStatus), ErrorMessage = "Invalid status.")]
    public OrderStatus Status { get; set; }
}
