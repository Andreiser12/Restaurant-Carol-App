using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Application.Mapping;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize] // every action requires a logged-in user; each one then restricts the roles
public class OrdersController : ControllerBase
{
    private readonly OrderContext _orderContext;

    public OrdersController(OrderContext orderContext)
    {
        _orderContext = orderContext;
    }

    // ---------------------------------------------------------------- client

    [HttpPost("quote")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<Envelope<OrderQuoteDto>>> Quote([FromBody] List<OrderItemRequest> items,
                                                                  [FromQuery] bool redeemPoints = false) =>
        this.OkEnvelope(await _orderContext.QuoteAsync(User.GetUserId(), items, redeemPoints));

    /// <summary>The customer's loyalty points and how they are used (the points window on the menu).</summary>
    [HttpGet("points")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<Envelope<LoyaltyInfoDto>>> GetPoints() =>
        this.OkEnvelope(await _orderContext.GetLoyaltyInfoAsync(User.GetUserId()));

    [HttpPost]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<Envelope<OrderDto>>> Place([FromBody] PlaceOrderRequest request)
    {
        var order = await _orderContext.PlaceOrderAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(GetMine), null, Envelope.Ok(order));
    }

    [HttpGet("mine")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<Envelope<List<OrderDto>>>> GetMine() =>
        this.OkEnvelope(await _orderContext.GetCustomerOrdersAsync(User.GetUserId()));

    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = Roles.Customer)]
    public async Task<ActionResult<Envelope<OrderDto>>> Cancel(int id) =>
        this.OkEnvelope(await _orderContext.CancelByCustomerAsync(User.GetUserId(), id));

    // ---------------------------------------------------------------- kitchen (chef, manager)

    [HttpGet]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<Envelope<List<OrderDto>>>> GetAll([FromQuery] bool activeOnly = true) =>
        this.OkEnvelope(await _orderContext.GetAllAsync(activeOnly));

    // Only the chef moves the orders forward; the manager only follows them (read only, on the dashboard).
    [HttpPut("{id:int}/status")]
    [Authorize(Roles = Roles.Chef)]
    public async Task<ActionResult<Envelope<OrderDto>>> ChangeStatus(int id, [FromBody] UpdateOrderStatusRequest request) =>
        this.OkEnvelope(await _orderContext.ChangeStatusByStaffAsync(id, DtoMapper.ToDomain(request.Status)));

    // ---------------------------------------------------------------- delivery (delivery driver)

    [HttpGet("delivery")]
    [Authorize(Roles = Roles.Delivery)]
    public async Task<ActionResult<Envelope<List<OrderDto>>>> GetForDelivery() =>
        this.OkEnvelope(await _orderContext.GetOutForDeliveryAsync());

    [HttpPost("{id:int}/deliver")]
    [Authorize(Roles = Roles.Delivery)]
    public async Task<ActionResult<Envelope<OrderDto>>> ConfirmDelivery(int id) =>
        this.OkEnvelope(await _orderContext.ConfirmDeliveryAsync(id));
}
