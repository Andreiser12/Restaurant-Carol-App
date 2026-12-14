using RestaurantCarol.Client.Services;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Tests;

/// <summary>The cart is saved in the browser and is still there when the site is opened again.</summary>
public class CartPersistenceTests
{
    /// <summary>Stands in for the browser's localStorage.</summary>
    private sealed class MemoryStorage : ICartStorage
    {
        public string? Saved;
        public string? Load() => Saved;
        public void Save(string json) => Saved = json;
    }

    private static DishDto Dish(int id, decimal price = 20m, int stock = 10) =>
        new() { Id = id, Name = $"Dish {id}", Price = price, PortionSize = 1, TotalStock = stock };

    [Fact]
    public void TheCart_IsThereAgain_AfterTheSiteIsReopened()
    {
        var storage = new MemoryStorage();
        var firstVisit = new CartService(storage);
        firstVisit.AddToCart(Dish(1), 2);
        firstVisit.AddToCart(Dish(2), 1);

        var nextVisit = new CartService(storage);

        Assert.Equal(3, nextVisit.TotalCount);
        Assert.Equal(60m, nextVisit.TotalPrice);
    }

    [Fact]
    public void AnEmptiedCart_StaysEmpty()
    {
        var storage = new MemoryStorage();
        var cart = new CartService(storage);
        cart.AddToCart(Dish(1));
        cart.Clear();

        Assert.Empty(new CartService(storage).Items);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"x\":1}")]
    [InlineData("[{\"DishId\":0,\"Quantity\":3},{\"DishId\":5,\"Quantity\":-2}]")]
    public void ABrokenSavedCart_GivesAnEmptyCart(string saved)
    {
        var cart = new CartService(new MemoryStorage { Saved = saved });

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void RefreshFrom_TakesTheCurrentPricesAndStock_AndDropsWhatIsGone()
    {
        var storage = new MemoryStorage();
        var old = new CartService(storage);
        old.AddToCart(Dish(1, price: 20m), 5);
        old.AddToCart(Dish(2), 1);   // no longer on the menu
        old.AddToCart(Dish(3), 1);   // out of stock now

        var cart = new CartService(storage);
        cart.RefreshFrom(new[] { Dish(1, price: 25m, stock: 3), Dish(3, stock: 0) });

        var item = Assert.Single(cart.Items);
        Assert.Equal(1, item.DishId);
        Assert.Equal(25m, item.Price);
        Assert.Equal(3, item.Quantity);
    }

    [Fact]
    public void RefreshFrom_AnEmptyMenu_KeepsTheCart()
    {
        // the menu could not be loaded (API down): the cart must not be thrown away
        var storage = new MemoryStorage();
        new CartService(storage).AddToCart(Dish(1), 2);

        var cart = new CartService(storage);
        cart.RefreshFrom(Array.Empty<DishDto>());

        Assert.Equal(2, cart.TotalCount);
    }
}
