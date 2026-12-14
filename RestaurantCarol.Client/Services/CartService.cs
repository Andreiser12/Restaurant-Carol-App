using System.Text.Json;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Client.Services;

/// <summary>
/// The customer's cart. It is saved in the browser (<see cref="ICartStorage"/>) after every change,
/// so it is still there when the site is closed and opened again.
/// </summary>
public class CartService
{
    /// <summary>The same limit as the server validation (OrderItemRequest.Quantity: 1-50).</summary>
    public const int MaxQuantityPerDish = 50;

    /// <summary>The most portions of a dish that can be in the cart: 50, or fewer if there is less in stock.</summary>
    public static int LimitFor(DishDto dish) => Math.Min(MaxQuantityPerDish, dish.AvailablePortions);

    public static int LimitFor(CartItemDto item) =>
        Math.Min(MaxQuantityPerDish, item.AvailablePortions ?? MaxQuantityPerDish);

    /// <summary>How many more portions of the dish can still be added (the stock minus what is already in the cart).</summary>
    public int RemainingFor(DishDto dish) =>
        Math.Max(0, LimitFor(dish) - (_items.FirstOrDefault(i => i.DishId == dish.Id)?.Quantity ?? 0));

    private readonly List<CartItemDto> _items = new();
    private readonly ICartStorage? _storage;

    public CartService(ICartStorage? storage = null)
    {
        _storage = storage;
        LoadSaved();
    }

    public IReadOnlyList<CartItemDto> Items => _items.AsReadOnly();

    public int TotalCount => _items.Sum(i => i.Quantity);

    public decimal TotalPrice => _items.Sum(i => i.Subtotal);

    public event Action? OnChange;

    public void AddToCart(DishDto dish, int quantity = 1)
    {
        var limit = LimitFor(dish);
        if (quantity <= 0 || limit == 0) return; // nothing to add, or out of stock

        var existing = _items.FirstOrDefault(i => i.DishId == dish.Id);
        if (existing != null)
        {
            existing.AvailablePortions = dish.AvailablePortions; // the newest stock we know
            existing.Quantity = Math.Min(existing.Quantity + quantity, limit);
        }
        else
        {
            _items.Add(new CartItemDto
            {
                DishId = dish.Id,
                Name = dish.Name,
                Price = dish.Price,
                Quantity = Math.Min(quantity, limit),
                AvailablePortions = dish.AvailablePortions,
                ImagePath = dish.ImagePath
            });
        }

        NotifyStateChanged();
    }

    public void UpdateQuantity(int dishId, int newQuantity)
    {
        var existing = _items.FirstOrDefault(i => i.DishId == dishId);
        if (existing != null)
        {
            if (newQuantity <= 0)
            {
                _items.Remove(existing);
            }
            else
            {
                existing.Quantity = Math.Min(newQuantity, LimitFor(existing));
            }
            NotifyStateChanged();
        }
    }

    public void RemoveFromCart(int dishId)
    {
        var existing = _items.FirstOrDefault(i => i.DishId == dishId);
        if (existing != null)
        {
            _items.Remove(existing);
            NotifyStateChanged();
        }
    }

    /// <summary>Replaces the cart content (e.g. restoring the cart after a cancelled payment).</summary>
    public void ReplaceWith(IEnumerable<CartItemDto> items)
    {
        _items.Clear();
        foreach (var item in items.Where(i => i.Quantity > 0))
        {
            item.Quantity = Math.Min(item.Quantity, LimitFor(item));
            _items.Add(item);
        }
        NotifyStateChanged();
    }

    public void Clear()
    {
        _items.Clear();
        NotifyStateChanged();
    }

    /// <summary>
    /// The saved cart may be days old: the names, prices, pictures and stock are taken again from the menu.
    /// A dish that is no longer on the menu or is out of stock leaves the cart; a quantity over the stock is lowered.
    /// (The total is computed on the server anyway, from the prices in the database.)
    /// </summary>
    public void RefreshFrom(IEnumerable<DishDto> menu)
    {
        if (_items.Count == 0) return;
        var dishes = menu.ToDictionary(d => d.Id);
        if (dishes.Count == 0) return;   // the menu could not be loaded: keep the cart as it is

        foreach (var item in _items.ToList())
        {
            if (!dishes.TryGetValue(item.DishId, out var dish) || LimitFor(dish) == 0)
            {
                _items.Remove(item);
                continue;
            }
            item.Name = dish.Name;
            item.Price = dish.Price;
            item.ImagePath = dish.ImagePath;
            item.AvailablePortions = dish.AvailablePortions;
            item.Quantity = Math.Min(item.Quantity, LimitFor(dish));
        }
        NotifyStateChanged();
    }

    private void NotifyStateChanged()
    {
        _storage?.Save(JsonSerializer.Serialize(_items));
        OnChange?.Invoke();
    }

    private void LoadSaved()
    {
        var json = _storage?.Load();
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var saved = JsonSerializer.Deserialize<List<CartItemDto>>(json) ?? new();
            foreach (var item in saved.Where(i => i.DishId > 0 && i.Quantity > 0))
            {
                item.Quantity = Math.Min(item.Quantity, LimitFor(item));
                _items.Add(item);
            }
        }
        catch (JsonException)
        {
            // old or manually changed content: start with an empty cart
        }
    }
}
