using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Extensions;
using RestaurantCarol.API.Services;
using RestaurantCarol.Shared.DTOs.Orders;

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
    private readonly AddressService _addressService;

    public AddressesController(AddressService addressService)
    {
        _addressService = addressService;
    }

    [HttpGet]
    public async Task<ActionResult<List<AddressDto>>> GetMine() =>
        Ok(await _addressService.GetForUserAsync(User.GetUserId()));

    [HttpPost]
    public async Task<ActionResult<AddressDto>> Add([FromBody] AddressRequest request) =>
        Ok(await _addressService.AddAsync(User.GetUserId(), request));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AddressDto>> Update(int id, [FromBody] AddressRequest request) =>
        Ok(await _addressService.UpdateAsync(User.GetUserId(), id, request));

    [HttpPut("{id:int}/default")]
    public async Task<IActionResult> SetDefault(int id)
    {
        await _addressService.SetDefaultAsync(User.GetUserId(), id);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _addressService.DeleteAsync(User.GetUserId(), id);
        return NoContent();
    }
}
