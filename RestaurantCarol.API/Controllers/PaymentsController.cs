using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.API.Services;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.DTOs.Orders;

namespace RestaurantCarol.API.Controllers;

/// <summary>
/// Online card payment (Stripe Checkout), in two steps:
///   1. POST checkout-session -> the address of the Stripe payment page, where the site sends the customer
///   2. POST confirm          -> after returning from Stripe: checks the payment and creates the order
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = Roles.Customer)]
public class PaymentsController : ControllerBase
{
    private readonly OrderService _orderService;
    private readonly IConfiguration _configuration;

    public PaymentsController(OrderService orderService, IConfiguration configuration)
    {
        _orderService = orderService;
        _configuration = configuration;
    }

    [HttpPost("checkout-session")]
    public async Task<ActionResult<CheckoutSessionDto>> CreateCheckoutSession([FromBody] PlaceOrderRequest request)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var url = await _orderService.StartOnlinePaymentAsync(User.GetUserId(), email, request, GetClientBaseUrl());
        return Ok(new CheckoutSessionDto { Url = url });
    }

    [HttpPost("confirm")]
    public async Task<ActionResult<OrderDto>> Confirm([FromBody] ConfirmPaymentRequest request) =>
        Ok(await _orderService.ConfirmOnlinePaymentAsync(User.GetUserId(), request.SessionId));

    /// <summary>
    /// The address of the Blazor site, where Stripe sends the customer after paying.
    /// It is taken from the request's Origin header (the site that made it) or, if missing, from the configuration.
    /// </summary>
    private string GetClientBaseUrl()
    {
        var origin = Request.Headers.Origin.ToString();
        if (Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri.GetLeftPart(UriPartial.Authority);

        return _configuration["ClientBaseUrl"]
            ?? throw new ValidationBadRequestException("The site address for returning from the payment cannot be determined.");
    }
}
