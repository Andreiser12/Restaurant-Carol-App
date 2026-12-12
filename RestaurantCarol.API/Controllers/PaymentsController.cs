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
/// Plata online cu cardul (Stripe Checkout), in doi pasi:
///   1. POST checkout-session -> adresa paginii de plata Stripe, unde site-ul trimite clientul
///   2. POST confirm          -> dupa intoarcerea de la Stripe: verifica plata si creeaza comanda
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
    /// Adresa site-ului Blazor, unde Stripe trimite clientul dupa plata.
    /// Se ia din antetul Origin al cererii (site-ul care a facut-o) sau, in lipsa lui, din configurare.
    /// </summary>
    private string GetClientBaseUrl()
    {
        var origin = Request.Headers.Origin.ToString();
        if (Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri.GetLeftPart(UriPartial.Authority);

        return _configuration["ClientBaseUrl"]
            ?? throw new ValidationBadRequestException("Nu se poate determina adresa site-ului pentru intoarcerea de la plata.");
    }
}
