using RestaurantCarol.Application.Images;
using RestaurantCarol.Application.Mapping;
using RestaurantCarol.Application.Settings;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Shared.DTOs.Menu;
using DomainEnums = RestaurantCarol.Domain.Enums;
using SharedEnums = RestaurantCarol.Shared.Enums;

namespace RestaurantCarol.Application.Contexts;

/// <summary>
/// Application layer: the menu. Reading it (anyone, guests too) and adding, editing and
/// deleting dishes (chef / manager). The SQL errors are already turned into business
/// exceptions by the repository (ItemNotFoundException -> 404, ValidationBadRequestException -> 400).
/// </summary>
public class MenuContext
{
    private readonly IMenuRepository _menuRepository;
    private readonly OrderSettings _orderSettings;

    public MenuContext(IMenuRepository menuRepository, OrderSettings orderSettings)
    {
        _menuRepository = menuRepository;
        _orderSettings = orderSettings;
    }

    // ---------------------------------------------------------------- reading the menu

    public async Task<List<CategoryDto>> GetCategoriesAsync(SharedEnums.CategoryType? type)
    {
        var domainType = type.HasValue ? DtoMapper.ToDomain(type.Value) : (DomainEnums.CategoryType?)null;
        return (await _menuRepository.GetCategoriesAsync(domainType)).Select(DtoMapper.ToDto).ToList();
    }

    public async Task<List<DishDto>> GetDishesAsync(int? categoryId, string? search, List<int>? excludedAllergenIds) =>
        (await _menuRepository.GetDishesAsync(categoryId, search, excludedAllergenIds)).Select(DtoMapper.ToDto).ToList();

    /// <summary>The most ordered dishes (between 1 and 20).</summary>
    public async Task<List<DishDto>> GetPopularDishesAsync(int top) =>
        (await _menuRepository.GetPopularDishesAsync(Math.Clamp(top, 1, 20))).Select(DtoMapper.ToDto).ToList();

    /// <returns>The dish, or null if it does not exist.</returns>
    public async Task<DishDto?> GetDishAsync(int id)
    {
        var dish = await _menuRepository.GetDishByIdAsync(id);
        return dish is null ? null : DtoMapper.ToDto(dish);
    }

    public async Task<List<AllergenDto>> GetAllergensAsync() =>
        (await _menuRepository.GetAllergensAsync()).Select(DtoMapper.ToDto).ToList();

    /// <summary>The dishes with few portions left; without a threshold, the one from the settings (OrderSettings).</summary>
    public async Task<List<DishDto>> GetLowStockDishesAsync(int? threshold) =>
        (await _menuRepository.GetLowStockDishesAsync(threshold ?? _orderSettings.LowStockThreshold)).Select(DtoMapper.ToDto).ToList();

    // ---------------------------------------------------------------- administration (chef, manager)

    public async Task<DishDto> AddAsync(DishUpsertRequest request)
    {
        var dish = ToEntity(request);
        await EnsureNameIsFreeAsync(dish.Name, excludeDishId: 0);
        dish.Id = await _menuRepository.AddDishAsync(dish);
        return await GetAsync(dish.Id);
    }

    public async Task<DishDto> UpdateAsync(int id, DishUpsertRequest request)
    {
        var dish = ToEntity(request);
        dish.Id = id;
        await EnsureNameIsFreeAsync(dish.Name, excludeDishId: id);
        await _menuRepository.UpdateDishAsync(dish);
        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        await _menuRepository.DeleteDishAsync(id);
    }

    private async Task<DishDto> GetAsync(int id)
    {
        var dish = await _menuRepository.GetDishByIdAsync(id)
            ?? throw new ItemNotFoundException("The dish does not exist.");
        return DtoMapper.ToDto(dish);
    }

    /// <summary>Adds a menu category (manager). The name must be new, whatever the letter case.</summary>
    public async Task<CategoryDto> AddCategoryAsync(CategoryCreateRequest request)
    {
        var category = new Category
        {
            Name = request.Name.Trim(),
            Type = DtoMapper.ToDomain(request.Type),
            ImagePath = "images/carol_logo.png"
        };
        if (category.Name.Length == 0)
            throw new ValidationBadRequestException("The name is required.");

        var existing = await _menuRepository.GetCategoriesAsync();
        if (existing.Any(c => string.Equals(c.Name, category.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ValidationBadRequestException($"A category named '{category.Name}' already exists.");

        category.Id = await _menuRepository.AddCategoryAsync(category);
        return DtoMapper.ToDto(category);
    }

    private async Task EnsureNameIsFreeAsync(string name, int excludeDishId)
    {
        if (await _menuRepository.IsDishNameTakenAsync(name, excludeDishId))
            throw new ValidationBadRequestException($"A dish named '{name}' already exists.");
    }

    private static Dish ToEntity(DishUpsertRequest request) => new()
    {
        Name = request.Name.Trim(),
        Price = request.Price,
        PortionSize = request.PortionSize,
        TotalStock = request.TotalStock,
        Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
        Calories = request.Calories,
        Fats = request.Fats,
        Carbohydrates = request.Carbohydrates,
        Proteins = request.Proteins,
        Salt = request.Salt,
        CategoryId = request.CategoryId,
        // uploaded images live on the server (wwwroot/uploads), the others in the site's images folder
        ImagePath = DishImages.ToImagePath(request.ImageFileName),
        AllergenIds = request.AllergenIds.Distinct().ToList()
    };
}
