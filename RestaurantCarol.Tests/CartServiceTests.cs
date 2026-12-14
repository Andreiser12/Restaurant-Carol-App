using RestaurantCarol.Client.Services;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Tests;

public class CartServiceTests
{
    // plenty in stock (100 portions of 300 g), so only the limit of 50 matters in the first tests
    private static DishDto Dish(int id, decimal price, int portionsInStock = 100) =>
        new() { Id = id, Name = $"Dish {id}", Price = price, PortionSize = 300, TotalStock = portionsInStock * 300 };

    [Fact]
    public void AddToCart_SameDishTwice_IncreasesQuantityInsteadOfAddingNewLine()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 20m));
        cart.AddToCart(Dish(1, 20m), 2);

        var item = Assert.Single(cart.Items);
        Assert.Equal(3, item.Quantity);
        Assert.Equal(60m, cart.TotalPrice);
    }

    [Fact]
    public void TotalCount_AndTotalPrice_SumAllItems()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 10m), 2);
        cart.AddToCart(Dish(2, 25.5m));

        Assert.Equal(3, cart.TotalCount);
        Assert.Equal(45.5m, cart.TotalPrice);
    }

    [Fact]
    public void Quantity_IsCappedAtMaxQuantityPerDish()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 10m), 40);
        cart.AddToCart(Dish(1, 10m), 40);

        Assert.Equal(CartService.MaxQuantityPerDish, cart.Items[0].Quantity);
    }

    [Fact]
    public void UpdateQuantity_ToZero_RemovesItem()
    {
        var cart = new CartService();
        cart.AddToCart(Dish(1, 10m));

        cart.UpdateQuantity(1, 0);

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void AddToCart_WithNonPositiveQuantity_IsIgnored()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 10m), 0);
        cart.AddToCart(Dish(1, 10m), -3);

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void Changes_RaiseOnChangeEvent()
    {
        var cart = new CartService();
        int notifications = 0;
        cart.OnChange += () => notifications++;

        cart.AddToCart(Dish(1, 10m));
        cart.RemoveFromCart(1);
        cart.Clear();

        Assert.Equal(3, notifications);
    }

    // ---------------------------------------------------------------- stock

    [Fact]
    public void AvailablePortions_IsTheStockDividedByThePortionSize()
    {
        Assert.Equal(3, new DishDto { PortionSize = 300, TotalStock = 1000 }.AvailablePortions); // 1000 g / 300 g = 3 portions
        Assert.Equal(0, new DishDto { PortionSize = 300, TotalStock = 299 }.AvailablePortions);
        Assert.Equal(0, new DishDto { PortionSize = 0, TotalStock = 1000 }.AvailablePortions);
    }

    [Fact]
    public void Quantity_IsCappedAtThePortionsInStock()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 10m, portionsInStock: 4), 3);
        cart.AddToCart(Dish(1, 10m, portionsInStock: 4), 3);

        Assert.Equal(4, cart.Items[0].Quantity);
    }

    [Fact]
    public void RemainingFor_IsTheStockMinusWhatIsAlreadyInTheCart()
    {
        var cart = new CartService();
        var dish = Dish(1, 10m, portionsInStock: 5);

        Assert.Equal(5, cart.RemainingFor(dish));
        cart.AddToCart(dish, 2);
        Assert.Equal(3, cart.RemainingFor(dish));
        cart.AddToCart(dish, 3);
        Assert.Equal(0, cart.RemainingFor(dish));
    }

    [Fact]
    public void RemainingFor_NeverGoesAbove50()
    {
        Assert.Equal(CartService.MaxQuantityPerDish, new CartService().RemainingFor(Dish(1, 10m, portionsInStock: 1000)));
    }

    [Fact]
    public void OutOfStockDish_IsNotAdded()
    {
        var cart = new CartService();

        cart.AddToCart(Dish(1, 10m, portionsInStock: 0), 1);

        Assert.Empty(cart.Items);
    }

    [Fact]
    public void UpdateQuantity_InTheCart_IsCappedAtTheStock()
    {
        var cart = new CartService();
        cart.AddToCart(Dish(1, 10m, portionsInStock: 6));

        cart.UpdateQuantity(1, 20);

        Assert.Equal(6, cart.Items[0].Quantity);
    }

    [Fact]
    public void RestoredCart_WithoutStockInfo_KeepsTheLimitOf50()
    {
        var cart = new CartService();

        cart.ReplaceWith(new[] { new CartItemDto { DishId = 1, Name = "Old", Price = 5m, Quantity = 80, AvailablePortions = null } });

        Assert.Equal(CartService.MaxQuantityPerDish, cart.Items[0].Quantity);
    }
}
