using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantCarol.API.Authorization;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.API.Services;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Shared.DTOs.Menu;
using SharedEnums = RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MenuController : ControllerBase
{
    private readonly IMenuRepository _menuRepository;
    private readonly DishService _dishService;
    private readonly OrderSettings _orderSettings;

    public MenuController(IMenuRepository menuRepository, DishService dishService, OrderSettings orderSettings)
    {
        _menuRepository = menuRepository;
        _dishService = dishService;
        _orderSettings = orderSettings;
    }

    // ---------------------------------------------------------------- public (oricine, si oaspeti)

    [HttpGet("categories")]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories([FromQuery] SharedEnums.CategoryType? type = null)
    {
        var domainType = type.HasValue ? DtoMapper.ToDomain(type.Value) : (Domain.Enums.CategoryType?)null;
        var categories = await _menuRepository.GetCategoriesAsync(domainType);
        return Ok(categories.Select(DtoMapper.ToDto).ToList());
    }

    [HttpGet("dishes")]
    public async Task<ActionResult<List<DishDto>>> GetDishes(
        [FromQuery] int? categoryId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? excludedAllergens = null)
    {
        List<int>? excludedIds = null;
        if (!string.IsNullOrWhiteSpace(excludedAllergens))
        {
            excludedIds = excludedAllergens
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var id) ? id : 0)
                .Where(id => id > 0)
                .ToList();
        }

        var dishes = await _menuRepository.GetDishesAsync(categoryId, search, excludedIds);
        return Ok(dishes.Select(DtoMapper.ToDto).ToList());
    }

    [HttpGet("dishes/popular")]
    public async Task<ActionResult<List<DishDto>>> GetPopularDishes([FromQuery] int top = 3)
    {
        top = Math.Clamp(top, 1, 20);
        var dishes = await _menuRepository.GetPopularDishesAsync(top);
        return Ok(dishes.Select(DtoMapper.ToDto).ToList());
    }

    [HttpGet("dishes/{id:int}")]
    public async Task<ActionResult<DishDto>> GetDishById(int id)
    {
        var dish = await _menuRepository.GetDishByIdAsync(id);
        if (dish == null)
            return NotFound(new { message = "Preparatul nu exista." });
        return Ok(DtoMapper.ToDto(dish));
    }

    [HttpGet("allergens")]
    public async Task<ActionResult<List<AllergenDto>>> GetAllergens()
    {
        var allergens = await _menuRepository.GetAllergensAsync();
        return Ok(allergens.Select(DtoMapper.ToDto).ToList());
    }

    // ---------------------------------------------------------------- administrare (bucatar, manager)

    [HttpPost("dishes")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<DishDto>> AddDish([FromBody] DishUpsertRequest request)
    {
        // [ApiController] verifica automat atributele de validare din DishUpsertRequest
        // si raspunde cu 400 daca datele nu sunt valide, inainte sa se ajunga aici.
        var dish = await _dishService.AddAsync(request);
        return CreatedAtAction(nameof(GetDishById), new { id = dish.Id }, dish);
    }

    [HttpPut("dishes/{id:int}")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<DishDto>> UpdateDish(int id, [FromBody] DishUpsertRequest request)
    {
        return Ok(await _dishService.UpdateAsync(id, request));
    }

    [HttpDelete("dishes/{id:int}")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<IActionResult> DeleteDish(int id)
    {
        await _dishService.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("dishes/low-stock")]
    [Authorize(Roles = Roles.Kitchen)]
    public async Task<ActionResult<List<DishDto>>> GetLowStock([FromQuery] int? threshold = null)
    {
        var dishes = await _menuRepository.GetLowStockDishesAsync(threshold ?? _orderSettings.LowStockThreshold);
        return Ok(dishes.Select(DtoMapper.ToDto).ToList());
    }
}
