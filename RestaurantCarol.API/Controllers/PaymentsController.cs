using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Infrastructure.ResponseHandling;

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
    private readonly OrderContext _orderContext;
    private readonly IConfiguration _configuration;

    public PaymentsController(OrderContext orderContext, IConfiguration configuration)
    {
        _orderContext = orderContext;
        _configuration = configuration;
    }

    [HttpPost("checkout-session")]
    public async Task<ActionResult<Envelope<CheckoutSessionDto>>> CreateCheckoutSession([FromBody] PlaceOrderRequest request)
    {
        var email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var url = await _orderContext.StartOnlinePaymentAsync(User.GetUserId(), email, request, GetClientBaseUrl());
        return this.OkEnvelope(new CheckoutSessionDto { Url = url });
    }

    [HttpPost("confirm")]
    public async Task<ActionResult<Envelope<OrderDto>>> Confirm([FromBody] ConfirmPaymentRequest request) =>
        this.OkEnvelope(await _orderContext.ConfirmOnlinePaymentAsync(User.GetUserId(), request.SessionId));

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
