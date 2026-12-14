using System.Data;
using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Mapping;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

public class MenuRepository : BaseRepository, IMenuRepository
{
    public MenuRepository(RestaurantCarolDbContext context) : base(context)
    {
    }

    public async Task<List<Category>> GetCategoriesAsync(CategoryType? type = null)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, type.HasValue ? "GetCategoriesByType" : "GetAllCategories");
        if (type.HasValue)
            command.Parameters.Add(new SqlParameter("@type", DbEnumMapper.ToDb(type.Value)));

        var list = new List<Category>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Category
            {
                Id = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                Type = DbEnumMapper.ToCategoryType(reader.GetString(reader.GetOrdinal("Type"))),
                ImagePath = "images/carol_logo.png"
            });
        }
        return list;
    }

    public async Task<List<Dish>> GetDishesAsync(int? categoryId = null, string? search = null, List<int>? excludedAllergenIds = null)
    {
        List<Dish> dishes = categoryId.HasValue
            ? await QueryDishesAsync("GetDishesByCategory", new SqlParameter("@categoryId", categoryId.Value))
            : await QueryDishesAsync("GetAllDishes");

        // Filtering is done in memory: a restaurant menu has tens of dishes,
        // so the cost (O(n)) is negligible compared with an extra round trip to the database.
        // text search in the dish name: names that start with the text first, then the ones that contain it
        dishes = DishSearch.Apply(dishes, search);

        if (excludedAllergenIds is { Count: > 0 })
        {
            // HashSet: the "contains?" check is O(1), compared with O(k) on a list.
            var excluded = excludedAllergenIds.ToHashSet();
            dishes = dishes.Where(d => !d.AllergenIds.Any(excluded.Contains)).ToList();
        }

        return dishes;
    }

    public async Task<List<Dish>> GetPopularDishesAsync(int top = 3)
    {
        var dishes = await QueryDishesAsync("GetTopPopularDishes", new SqlParameter("@top", top));
        if (dishes.Count == 0)
        {
            // No orders yet: show the first dishes of the menu.
            dishes = (await QueryDishesAsync("GetAllDishes")).Take(top).ToList();
        }
        return dishes;
    }

    public async Task<Dish?> GetDishByIdAsync(int id)
    {
        var dishes = await QueryDishesAsync("GetDishById", new SqlParameter("@dishId", id));
        return dishes.FirstOrDefault();
    }

    public async Task<List<Allergen>> GetAllergensAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetAllAllergens");

        var list = new List<Allergen>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Allergen
            {
                Id = reader.GetInt32(reader.GetOrdinal("AllergenId")),
                Name = reader.GetString(reader.GetOrdinal("Name"))
            });
        }
        return list;
    }

    public async Task<bool> IsDishNameTakenAsync(string name, int excludeDishId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "CheckDishNameDuplicate");
        command.Parameters.Add(new SqlParameter("@name", name));
        command.Parameters.Add(new SqlParameter("@excludeId", excludeDishId));
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<int> AddDishAsync(Dish dish)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddDish");
        AddDishParameters(command, dish);
        command.Parameters.Add(new SqlParameter("@stockQuantity", (decimal)dish.TotalStock));
        command.Parameters.Add(new SqlParameter("@photoPath", DbValue(ToDbImagePath(dish.ImagePath))));
        var idParam = OutputInt("@dishId");
        command.Parameters.Add(idParam);

        await TranslateErrorsAsync(() => command.ExecuteNonQueryAsync(), TranslateDishError);
        return (int)idParam.Value;
    }

    public async Task UpdateDishAsync(Dish dish)
    {
        var dbImagePath = ToDbImagePath(dish.ImagePath);

        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "UpdateDish");
        command.Parameters.Add(new SqlParameter("@dishId", dish.Id));
        AddDishParameters(command, dish);
        command.Parameters.Add(new SqlParameter("@photoPath", DbValue(dbImagePath)));
        command.Parameters.Add(new SqlParameter("@photoAction", dbImagePath == null ? "remove" : "replace"));
        command.Parameters.Add(new SqlParameter("@stockQuantity", (decimal)dish.TotalStock));

        await TranslateErrorsAsync(() => command.ExecuteNonQueryAsync(), TranslateDishError);
    }

    public async Task<string?> DeleteDishAsync(int id)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "DeleteDish");
        command.Parameters.Add(new SqlParameter("@dishId", id));
        var photoParam = new SqlParameter("@deletedPhotoPathOutput", SqlDbType.NVarChar, 500)
        {
            Direction = ParameterDirection.Output
        };
        command.Parameters.Add(photoParam);

        await TranslateErrorsAsync(() => command.ExecuteNonQueryAsync(), TranslateDishError);
        return photoParam.Value as string;
    }

    /// <summary>Turns an SQL error of the dish procedures into an exception with a user-friendly message.</summary>
    public async Task<int> AddCategoryAsync(Category category)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddCategory");
        command.Parameters.Add(new SqlParameter("@name", category.Name));
        command.Parameters.Add(new SqlParameter("@type", DbEnumMapper.ToDb(category.Type)));
        var idParam = OutputInt("@categoryId");
        command.Parameters.Add(idParam);

        await TranslateErrorsAsync(() => command.ExecuteNonQueryAsync(), ex => ex.Number switch
        {
            // UQ_Category_Name: two categories cannot have the same name
            SqlErrorCodes.UniqueConstraintViolation or SqlErrorCodes.UniqueIndexViolation =>
                new ValidationBadRequestException($"A category named '{category.Name}' already exists."),
            _ => null
        });
        return (int)idParam.Value;
    }

    private static Exception? TranslateDishError(SqlException ex) => ex.Number switch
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

    public Task<List<Dish>> GetLowStockDishesAsync(int threshold) =>
        // the procedure returns all the columns of the DishDetails view
        // (category, photo, allergens), so the same mapper as the rest of the menu is used
        QueryDishesAsync("GetLowStockDishes", new SqlParameter("@threshold", threshold));

    // ---------------------------------------------------------------------

    private static void AddDishParameters(SqlCommand command, Dish dish)
    {
        command.Parameters.Add(new SqlParameter("@name", dish.Name));
        command.Parameters.Add(new SqlParameter("@price", dish.Price));
        command.Parameters.Add(new SqlParameter("@portionSize", (decimal)dish.PortionSize));
        command.Parameters.Add(new SqlParameter("@description", DbValue(dish.Description)));
        command.Parameters.Add(new SqlParameter("@calories", DbValue(dish.Calories)));
        command.Parameters.Add(new SqlParameter("@fat", DbValue(dish.Fats)));
        command.Parameters.Add(new SqlParameter("@carbohydrates", DbValue(dish.Carbohydrates)));
        command.Parameters.Add(new SqlParameter("@protein", DbValue(dish.Proteins)));
        command.Parameters.Add(new SqlParameter("@salt", DbValue(dish.Salt)));
        command.Parameters.Add(new SqlParameter("@categoryId", dish.CategoryId));

        var allergens = new DataTable();
        allergens.Columns.Add("AllergenId", typeof(int));
        foreach (var id in dish.AllergenIds.Distinct())
            allergens.Rows.Add(id);
        command.Parameters.Add(TableParameter("@allergens", "dbo.AllergenIdType", allergens));
    }

    private async Task<List<Dish>> QueryDishesAsync(string procedureName, params SqlParameter[] parameters)
    {
        var dishes = new List<Dish>();
        await using (var connection = await OpenConnectionAsync())
        await using (var command = Procedure(connection, procedureName))
        {
            command.Parameters.AddRange(parameters);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                dishes.Add(MapDish(reader));
        }

        if (dishes.Count > 0)
        {
            var allergenNames = (await GetAllergensAsync()).ToDictionary(a => a.Id, a => a.Name);
            foreach (var dish in dishes)
            {
                foreach (var allergenId in dish.AllergenIds)
                {
                    if (allergenNames.TryGetValue(allergenId, out var name))
                        dish.Allergens.Add(new Allergen { Id = allergenId, Name = name });
                }
            }
        }

        return dishes;
    }

    private static Dish MapDish(SqlDataReader reader)
    {
        var allergenIds = new List<int>();
        var idsText = reader.GetNullableString("AllergenIds");
        if (!string.IsNullOrEmpty(idsText))
        {
            foreach (var part in idsText.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part.Trim(), out var id))
                    allergenIds.Add(id);
            }
        }

        return new Dish
        {
            Id = reader.GetInt32(reader.GetOrdinal("DishId")),
            Name = reader.GetString(reader.GetOrdinal("Name")),
            Price = reader.GetDecimal(reader.GetOrdinal("Price")),
            PortionSize = (int)reader.GetDecimal(reader.GetOrdinal("PortionSize")),
            TotalStock = (int)reader.GetDecimal(reader.GetOrdinal("StockQuantity")),
            Description = reader.GetNullableString("Description"),
            Calories = reader.GetNullableInt("Calories"),
            Fats = reader.GetNullableDecimal("Fat"),
            Carbohydrates = reader.GetNullableDecimal("Carbohydrates"),
            Proteins = reader.GetNullableDecimal("Protein"),
            Salt = reader.GetNullableDecimal("Salt"),
            CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
            CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
            ImagePath = ToWebImagePath(reader.GetNullableString("FirstPhotoPath")),
            AllergenIds = allergenIds
        };
    }

    /// <summary>
    /// In the database the paths have the format "/Images/pizza.png".
    /// The site serves them from wwwroot/images, so they are turned into "images/pizza.png".
    /// </summary>
    private static string? ToWebImagePath(string? dbPath)
    {
        if (string.IsNullOrWhiteSpace(dbPath))
            return null;

        var path = dbPath.Replace('\\', '/').TrimStart('/');
        return path.StartsWith("Images/", StringComparison.OrdinalIgnoreCase)
            ? "images/" + path["Images/".Length..]
            : path;
    }

    private static string? ToDbImagePath(string? webPath)
    {
        if (string.IsNullOrWhiteSpace(webPath))
            return null;

        var path = webPath.Replace('\\', '/').TrimStart('/');
        return path.StartsWith("images/", StringComparison.OrdinalIgnoreCase)
            ? "/Images/" + path["images/".Length..]
            : "/" + path;
    }
}
