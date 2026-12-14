using RestaurantCarol.Domain.Entities;

namespace RestaurantCarol.Gateway.Repositories;

/// <summary>
/// The text search of the menu: only the NAME of the dish is searched (not the description).
/// Order of the results: first the dishes whose name STARTS with the text ("pi" -> Pike Roe, Pizza...),
/// then the ones that contain it inside the name ("soup" -> Tripe Soup). Inside each group the menu order is kept.
/// </summary>
public static class DishSearch
{
    public static List<Dish> Apply(IEnumerable<Dish> dishes, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return dishes.ToList();

        var term = search.Trim();
        return dishes
            .Where(d => d.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            // OrderBy is stable: the dishes with the same rank keep the menu order
            .OrderBy(d => d.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToList();
    }
}
