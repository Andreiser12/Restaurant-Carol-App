using System.Data;
using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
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
        await using var command = Procedure(connection, type.HasValue ? "GetCategoriiByTip" : "GetAllCategorii");
        if (type.HasValue)
            command.Parameters.Add(new SqlParameter("@tip", DbEnumMapper.ToDb(type.Value)));

        var list = new List<Category>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Category
            {
                Id = reader.GetInt32(reader.GetOrdinal("IdCategorie")),
                Name = reader.GetString(reader.GetOrdinal("Denumire")),
                Type = DbEnumMapper.ToCategoryType(reader.GetString(reader.GetOrdinal("Tip"))),
                ImagePath = "images/carol_logo.png"
            });
        }
        return list;
    }

    public async Task<List<Dish>> GetDishesAsync(int? categoryId = null, string? search = null, List<int>? excludedAllergenIds = null)
    {
        List<Dish> dishes = categoryId.HasValue
            ? await QueryDishesAsync("GetPreparateByCategorie", new SqlParameter("@idCategorie", categoryId.Value))
            : await QueryDishesAsync("GetAllPreparate");

        // Filtrarea se face in memorie: meniul unui restaurant are zeci de preparate,
        // deci costul (O(n)) e neglijabil fata de un drum in plus pana la baza de date.
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            dishes = dishes.Where(d =>
                d.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (d.Description != null && d.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
            ).ToList();
        }

        if (excludedAllergenIds is { Count: > 0 })
        {
            // HashSet: verificarea "contine?" este O(1), fata de O(k) pe o lista.
            var excluded = excludedAllergenIds.ToHashSet();
            dishes = dishes.Where(d => !d.AllergenIds.Any(excluded.Contains)).ToList();
        }

        return dishes;
    }

    public async Task<List<Dish>> GetPopularDishesAsync(int top = 3)
    {
        var dishes = await QueryDishesAsync("GetTopPreparatePopulare", new SqlParameter("@top", top));
        if (dishes.Count == 0)
        {
            // Inca nu exista comenzi: afisam primele preparate din meniu.
            dishes = (await QueryDishesAsync("GetAllPreparate")).Take(top).ToList();
        }
        return dishes;
    }

    public async Task<Dish?> GetDishByIdAsync(int id)
    {
        var dishes = await QueryDishesAsync("GetPreparatById", new SqlParameter("@idPreparat", id));
        return dishes.FirstOrDefault();
    }

    public async Task<List<Allergen>> GetAllergensAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetAllAlergeni");

        var list = new List<Allergen>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Allergen
            {
                Id = reader.GetInt32(reader.GetOrdinal("IdAlergen")),
                Name = reader.GetString(reader.GetOrdinal("Denumire"))
            });
        }
        return list;
    }

    public async Task<bool> IsDishNameTakenAsync(string name, int excludeDishId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "CheckDenumirePreparatDuplicate");
        command.Parameters.Add(new SqlParameter("@denumire", name));
        command.Parameters.Add(new SqlParameter("@idExclude", excludeDishId));
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<int> AddDishAsync(Dish dish)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "AddPreparat");
        AddDishParameters(command, dish);
        command.Parameters.Add(new SqlParameter("@cantitateTotala", (decimal)dish.TotalStock));
        command.Parameters.Add(new SqlParameter("@caleFotografie", DbValue(ToDbImagePath(dish.ImagePath))));
        var idParam = OutputInt("@idPreparat");
        command.Parameters.Add(idParam);

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    public async Task UpdateDishAsync(Dish dish)
    {
        var dbImagePath = ToDbImagePath(dish.ImagePath);

        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "UpdatePreparat");
        command.Parameters.Add(new SqlParameter("@idPreparat", dish.Id));
        AddDishParameters(command, dish);
        command.Parameters.Add(new SqlParameter("@caleFotografie", DbValue(dbImagePath)));
        command.Parameters.Add(new SqlParameter("@actiunePoza", dbImagePath == null ? "sterge" : "inlocuieste"));
        command.Parameters.Add(new SqlParameter("@cantitateTotala", (decimal)dish.TotalStock));

        await command.ExecuteNonQueryAsync();
    }

    public async Task<string?> DeleteDishAsync(int id)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "DeletePreparat");
        command.Parameters.Add(new SqlParameter("@idPreparat", id));
        var photoParam = new SqlParameter("@calePozaDeStersOutput", SqlDbType.NVarChar, 500)
        {
            Direction = ParameterDirection.Output
        };
        command.Parameters.Add(photoParam);

        await command.ExecuteNonQueryAsync();
        return photoParam.Value as string;
    }

    public Task<List<Dish>> GetLowStockDishesAsync(int threshold) =>
        // procedura intoarce acum toate coloanele din view-ul PreparatDetalii
        // (categorie, poza, alergeni), deci folosim acelasi mapper ca restul meniului
        QueryDishesAsync("GetPreparateStocRedus", new SqlParameter("@prag", threshold));

    // ---------------------------------------------------------------------

    private static void AddDishParameters(SqlCommand command, Dish dish)
    {
        command.Parameters.Add(new SqlParameter("@denumire", dish.Name));
        command.Parameters.Add(new SqlParameter("@pret", dish.Price));
        command.Parameters.Add(new SqlParameter("@cantitatePortie", (decimal)dish.PortionSize));
        command.Parameters.Add(new SqlParameter("@descriere", DbValue(dish.Description)));
        command.Parameters.Add(new SqlParameter("@calorii", DbValue(dish.Calories)));
        command.Parameters.Add(new SqlParameter("@grasimi", DbValue(dish.Fats)));
        command.Parameters.Add(new SqlParameter("@carbohidrati", DbValue(dish.Carbohydrates)));
        command.Parameters.Add(new SqlParameter("@proteine", DbValue(dish.Proteins)));
        command.Parameters.Add(new SqlParameter("@sare", DbValue(dish.Salt)));
        command.Parameters.Add(new SqlParameter("@idCategorie", dish.CategoryId));

        var allergens = new DataTable();
        allergens.Columns.Add("IdAlergen", typeof(int));
        foreach (var id in dish.AllergenIds.Distinct())
            allergens.Rows.Add(id);
        command.Parameters.Add(TableParameter("@alergeni", "dbo.IdAlergenType", allergens));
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
        var idsText = reader.GetNullableString("IdsAlergeni");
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
            Id = reader.GetInt32(reader.GetOrdinal("IdPreparat")),
            Name = reader.GetString(reader.GetOrdinal("Denumire")),
            Price = reader.GetDecimal(reader.GetOrdinal("Pret")),
            PortionSize = (int)reader.GetDecimal(reader.GetOrdinal("CantitatePortie")),
            TotalStock = (int)reader.GetDecimal(reader.GetOrdinal("CantitateTotala")),
            Description = reader.GetNullableString("Descriere"),
            Calories = reader.GetNullableInt("Calorii"),
            Fats = reader.GetNullableDecimal("Grasimi"),
            Carbohydrates = reader.GetNullableDecimal("Carbohidrati"),
            Proteins = reader.GetNullableDecimal("Proteine"),
            Salt = reader.GetNullableDecimal("Sare"),
            CategoryId = reader.GetInt32(reader.GetOrdinal("IdCategorie")),
            CategoryName = reader.GetString(reader.GetOrdinal("DenumireCategorie")),
            ImagePath = ToWebImagePath(reader.GetNullableString("PrimaCalePoza")),
            AllergenIds = allergenIds
        };
    }

    /// <summary>
    /// In baza de date caile sunt in formatul aplicatiei WPF ("/Images/pizza.png").
    /// Site-ul le serveste din wwwroot/images, deci le transformam in "images/pizza.png".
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
