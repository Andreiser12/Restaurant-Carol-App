using Microsoft.Data.SqlClient;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.API.Services;

/// <summary>Adding, editing and deleting dishes (chef / manager).</summary>
public class DishService
{
    private readonly IMenuRepository _menuRepository;

    public DishService(IMenuRepository menuRepository)
    {
        _menuRepository = menuRepository;
    }

    public async Task<DishDto> AddAsync(DishUpsertRequest request)
    {
        var dish = ToEntity(request);
        await EnsureNameIsFreeAsync(dish.Name, excludeDishId: 0);

        try
        {
            dish.Id = await _menuRepository.AddDishAsync(dish);
        }
        catch (SqlException ex)
        {
            var translated = Translate(ex);
            if (translated is null)
                throw; // "throw;" without a variable keeps the original stack trace of the error
            throw translated;
        }

        return await GetAsync(dish.Id);
    }

    public async Task<DishDto> UpdateAsync(int id, DishUpsertRequest request)
    {
        var dish = ToEntity(request);
        dish.Id = id;
        await EnsureNameIsFreeAsync(dish.Name, excludeDishId: id);

        try
        {
            await _menuRepository.UpdateDishAsync(dish);
        }
        catch (SqlException ex)
        {
            var translated = Translate(ex);
            if (translated is null)
                throw; // "throw;" without a variable keeps the original stack trace of the error
            throw translated;
        }

        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        try
        {
            await _menuRepository.DeleteDishAsync(id);
        }
        catch (SqlException ex)
        {
            var translated = Translate(ex);
            if (translated is null)
                throw; // "throw;" without a variable keeps the original stack trace of the error
            throw translated;
        }
    }

    private async Task<DishDto> GetAsync(int id)
    {
        var dish = await _menuRepository.GetDishByIdAsync(id)
            ?? throw new ItemNotFoundException("The dish does not exist.");
        return DtoMapper.ToDto(dish);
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
        ImagePath = string.IsNullOrWhiteSpace(request.ImageFileName) ? null
            // uploaded images live on the server (wwwroot/uploads), the others in the site's images folder
            : request.ImageFileName.StartsWith(ImageUploadService.FilePrefix, StringComparison.OrdinalIgnoreCase)
                ? $"{ImageUploadService.FolderName}/{request.ImageFileName}"
                : "images/" + request.ImageFileName,
        AllergenIds = request.AllergenIds.Distinct().ToList()
    };

    /// <summary>Turns an SQL error into an exception with a user-friendly message.</summary>
    private static Exception? Translate(SqlException ex) => ex.Number switch
    {
        SqlErrorCodes.DishNotFound => new ItemNotFoundException("The dish does not exist."),
        SqlErrorCodes.DishUsedInOrders => new ValidationBadRequestException(
            "The dish appears in existing orders and cannot be deleted. You can set its stock to 0."),
        SqlErrorCodes.DishUsedInMenus => new ValidationBadRequestException(
            "The dish is part of a menu and cannot be deleted."),
        SqlErrorCodes.ForeignKeyViolation => new ValidationBadRequestException(
            "The category or one of the selected allergens does not exist."),
        SqlErrorCodes.UniqueConstraintViolation or SqlErrorCodes.UniqueIndexViolation =>
            new ValidationBadRequestException("A dish with this name already exists."),
        _ => null
    };
}
