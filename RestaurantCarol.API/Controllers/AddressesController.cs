using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.Application.Contexts;
using RestaurantCarol.Shared.DTOs.Orders;
using RestaurantCarol.Infrastructure.ResponseHandling;

namespace RestaurantCarol.API.Controllers;

/// <summary>
/// The delivery addresses of the logged-in customer. The user id is always taken from
/// the token (User.GetUserId()), never from the request.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = Roles.Customer)]
public class AddressesController : ControllerBase
{
    private readonly AddressContext _addressContext;

    public AddressesController(AddressContext addressContext)
    {
        _addressContext = addressContext;
    }

    [HttpGet]
    public async Task<ActionResult<Envelope<List<AddressDto>>>> GetMine() =>
        this.OkEnvelope(await _addressContext.GetForUserAsync(User.GetUserId()));

    [HttpPost]
    public async Task<ActionResult<Envelope<AddressDto>>> Add([FromBody] AddressRequest request) =>
        this.OkEnvelope(await _addressContext.AddAsync(User.GetUserId(), request));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<Envelope<AddressDto>>> Update(int id, [FromBody] AddressRequest request) =>
        this.OkEnvelope(await _addressContext.UpdateAsync(User.GetUserId(), id, request));

    [HttpPut("{id:int}/default")]
    public async Task<ActionResult<Envelope>> SetDefault(int id)
    {
        await _addressContext.SetDefaultAsync(User.GetUserId(), id);
        return this.OkEnvelope();
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<Envelope>> Delete(int id)
    {
        await _addressContext.DeleteAsync(User.GetUserId(), id);
        return this.OkEnvelope();
    }
}
