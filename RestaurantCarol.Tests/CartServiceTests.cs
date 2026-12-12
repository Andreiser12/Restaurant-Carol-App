using RestaurantCarol.Client.Services;
using RestaurantCarol.Shared.DTOs.Menu;

namespace RestaurantCarol.Tests;

public class CartServiceTests
{
    private static DishDto Dish(int id, decimal price) => new() { Id = id, Name = $"Preparat {id}", Price = price };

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
}
