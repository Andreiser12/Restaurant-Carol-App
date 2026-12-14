using Microsoft.AspNetCore.Http;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Gateway.Repositories;
using RestaurantCarol.Web;

namespace RestaurantCarol.Tests;

/// <summary>The menu search: what it finds and in what order.</summary>
public class DishSearchTests
{
    // in the menu order, like the database returns them
    private static readonly List<Dish> Menu = new()
    {
        new() { Id = 1, Name = "Greek Salad", Description = "Seasonal greens, feta cheese, served with pita." },
        new() { Id = 2, Name = "Pike Roe", Description = "Pike roe with red onion and lemon juice." },
        new() { Id = 3, Name = "Pork Neck Provencal", Description = "Baked in a slightly spicy sauce." },
        new() { Id = 4, Name = "Pizza Carol", Description = "Dough, mozzarella, bacon." },
        new() { Id = 5, Name = "Tripe Soup", Description = null },
        new() { Id = 6, Name = "Pizza Diavola", Description = "Spicy salami." },
        new() { Id = 7, Name = "Spinach Pie", Description = "Crispy pastry." },
    };

    private static int[] Search(string? text) => DishSearch.Apply(Menu, text).Select(d => d.Id).ToArray();

    [Fact]
    public void NamesStartingWithTheText_ComeFirst_ThenTheNamesThatContainIt()
    {
        // Pike Roe, Pizza Carol, Pizza Diavola start with "pi"; "Spinach Pie" contains it inside the name
        Assert.Equal(new[] { 2, 4, 6, 7 }, Search("pi"));
    }

    [Fact]
    public void TheDescription_IsNotSearched()
    {
        // "pita" (Greek Salad) and "spicy" (Pork Neck) are only in the descriptions
        Assert.DoesNotContain(1, Search("pi"));
        Assert.DoesNotContain(3, Search("pi"));
        Assert.Empty(Search("bacon"));
    }

    [Fact]
    public void InsideEachGroup_TheMenuOrderIsKept()
    {
        Assert.Equal(new[] { 4, 6 }, Search("pizza"));
    }

    [Fact]
    public void TextInTheMiddleOfTheName_IsFound()
    {
        Assert.Equal(new[] { 5 }, Search("soup"));
        Assert.Equal(new[] { 1 }, Search("salad"));
    }

    [Fact]
    public void IgnoresUpperCaseAndSpaces()
    {
        Assert.Equal(Search("pi"), Search("  PI "));
    }

    [Fact]
    public void EmptySearch_ReturnsTheWholeMenu_InTheSameOrder()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, Search("  "));
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, Search(null));
    }

    [Fact]
    public void NoMatch_ReturnsNothing()
    {
        Assert.Empty(Search("sushi"));
    }
}

/// <summary>The site's own files that change with every version are always re-checked by the browser.</summary>
public class SiteCachingTests
{
    [Theory]
    [InlineData("index.html")]
    [InlineData("app.css")]
    [InlineData("auth.js")]
    [InlineData("appsettings.json")]
    public void CodeFiles_AreRechecked_EveryTime(string fileName)
    {
        var context = new DefaultHttpContext();
        SiteCaching.Apply(context.Response, fileName);
        Assert.Equal("no-cache", context.Response.Headers.CacheControl.ToString());
    }

    [Theory]
    [InlineData("interior_background.jpg")]
    [InlineData("carol_logo.png")]
    public void Images_KeepTheNormalCaching(string fileName)
    {
        var context = new DefaultHttpContext();
        SiteCaching.Apply(context.Response, fileName);
        Assert.Empty(context.Response.Headers.CacheControl.ToString());
    }
}
