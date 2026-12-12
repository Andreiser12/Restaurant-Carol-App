using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.API.Services;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize] // every action requires a logged-in user; each one then restricts the roles
public class OrdersController : ControllerBase
{
    private readonly OrderService _orderService;

    public OrdersController(OrderService orderService)
    {
        _orderService = orderService;
    }

    // ---------------------------------------------------------------- client

    [HttpPost("quote")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<OrderQuoteDto>> Quote([FromBody] List<OrderItemRequest> items) =>
        Ok(await _orderService.QuoteAsync(User.GetUserId(), items));

    [HttpPost]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<OrderDto>> Place([FromBody] PlaceOrderRequest request)
    {
        var order = await _orderService.PlaceOrderAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMine), null, order);
    }

    [HttpGet("mine")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<List<OrderDto>>> GetMine() =>
        Ok(await _orderService.GetCustomerOrdersAsync(User.GetUserId()));

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<OrderDto>> Cancel(int id) =>
        Ok(await _orderService.CancelByCustomerAsync(User.GetUserId(), id));

    // ---------------------------------------------------------------- kitchen (chef, manager)

    [HttpGet]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<List<OrderDto>>> GetAll([FromQuery] bool activeOnly = true) =>
        Ok(await _orderService.GetAllAsync(activeOnly));

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<OrderDto>> ChangeStatus(int id, [FromBody] UpdateOrderStatusRequest request) =>
        Ok(await _orderService.ChangeStatusByStaffAsync(
            id, DtoMapper.ToDomain(request.Status), isManager: User.IsInRole(Roles.Manager)));

    // ---------------------------------------------------------------- delivery (delivery driver, manager)

    [HttpGet("delivery")]
    [Authorize(Roles = Roles.Delivery)]
    public async Task<ActionResult<List<OrderDto>>> GetForDelivery() =>
        Ok(await _orderService.GetOutForDeliveryAsync());

    [HttpPost("{id:int}/deliver")]
    [Authorize(Roles = Roles.Delivery)]
    public async Task<ActionResult<OrderDto>> ConfirmDelivery(int id) =>
        Ok(await _orderService.ConfirmDeliveryAsync(id));
}
