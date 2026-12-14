using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Client.Services;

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

    private void NotifyStateChanged() => OnChange?.Invoke();
}
