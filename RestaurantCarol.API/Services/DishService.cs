using Microsoft.Data.SqlClient;
using RestaurantCarol.API.Mapping;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Infrastructure.ExceptionHandling;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.API.Services;

/// <summary>Adaugarea, modificarea si stergerea preparatelor (bucatar / manager).</summary>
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
                throw; // "throw;" fara variabila pastreaza stack trace-ul original al erorii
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
                throw; // "throw;" fara variabila pastreaza stack trace-ul original al erorii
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
                throw; // "throw;" fara variabila pastreaza stack trace-ul original al erorii
            throw translated;
        }
    }

    private async Task<DishDto> GetAsync(int id)
    {
        var dish = await _menuRepository.GetDishByIdAsync(id)
            ?? throw new ItemNotFoundException("Preparatul nu exista.");
        return DtoMapper.ToDto(dish);
    }

    private async Task EnsureNameIsFreeAsync(string name, int excludeDishId)
    {
        if (await _menuRepository.IsDishNameTakenAsync(name, excludeDishId))
            throw new ValidationBadRequestException($"Exista deja un preparat cu denumirea '{name}'.");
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
            // imaginile incarcate stau pe server (wwwroot/uploads), celelalte in folderul images al site-ului
            : request.ImageFileName.StartsWith(ImageUploadService.FilePrefix, StringComparison.OrdinalIgnoreCase)
                ? $"{ImageUploadService.FolderName}/{request.ImageFileName}"
                : "images/" + request.ImageFileName,
        AllergenIds = request.AllergenIds.Distinct().ToList()
    };

    /// <summary>Transforma o eroare SQL intr-o exceptie cu mesaj pe intelesul utilizatorului.</summary>
    private static Exception? Translate(SqlException ex) => ex.Number switch
    {
        SqlErrorCodes.DishNotFound => new ItemNotFoundException("Preparatul nu exista."),
        SqlErrorCodes.DishUsedInOrders => new ValidationBadRequestException(
            "Preparatul apare in comenzi existente si nu poate fi sters. Poti seta stocul la 0."),
        SqlErrorCodes.DishUsedInMenus => new ValidationBadRequestException(
            "Preparatul face parte dintr-un meniu si nu poate fi sters."),
        SqlErrorCodes.ForeignKeyViolation => new ValidationBadRequestException(
            "Categoria sau unul dintre alergenii alesi nu exista."),
        SqlErrorCodes.UniqueConstraintViolation or SqlErrorCodes.UniqueIndexViolation =>
            new ValidationBadRequestException("Exista deja un preparat cu aceasta denumire."),
        _ => null
    };
}
