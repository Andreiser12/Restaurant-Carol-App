using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using RestaurantCarol.API.Controllers;
using RestaurantCarol.Client.Pages;
using Xunit;

namespace RestaurantCarol.Tests;

/// <summary>
/// Each staff member has access only to their own part of the site:
/// manager = manager panel + menu management, chef = kitchen, delivery driver = deliveries.
/// The rules are checked on the pages (client) and, above all, on the API (server).
/// </summary>
public class RoleAccessTests
{
    private static string[] RolesOf(MemberInfo member) =>
        (member.GetCustomAttribute<AuthorizeAttribute>()?.Roles ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .OrderBy(r => r)
            .ToArray();

    private static string[] RolesOfAction(Type controller, string action) =>
        RolesOf(controller.GetMethod(action) ?? throw new InvalidOperationException($"{controller.Name}.{action} not found"));

    [Theory]
    [InlineData(typeof(Chef), new[] { "Chef" })]
    [InlineData(typeof(Delivery), new[] { "DeliveryDriver" })]
    [InlineData(typeof(Dishes), new[] { "Manager" })]
    [InlineData(typeof(Manager), new[] { "Manager" })]
    [InlineData(typeof(Logs), new[] { "Manager" })]
    public void EachStaffPageIsOpenOnlyToItsRole(Type page, string[] roles)
    {
        Assert.True(typeof(ComponentBase).IsAssignableFrom(page));
        Assert.Equal(roles, RolesOf(page));
    }

    [Theory]
    [InlineData(nameof(MenuController.AddDish))]
    [InlineData(nameof(MenuController.UpdateDish))]
    [InlineData(nameof(MenuController.DeleteDish))]
    [InlineData(nameof(MenuController.UploadDishImage))]
    [InlineData(nameof(MenuController.AddCategory))]
    public void OnlyTheManagerChangesTheMenu(string action) =>
        Assert.Equal(new[] { "Manager" }, RolesOfAction(typeof(MenuController), action));

    [Theory]
    [InlineData(nameof(OrdersController.GetForDelivery))]
    [InlineData(nameof(OrdersController.ConfirmDelivery))]
    public void OnlyTheDriversHandleTheDeliveries(string action) =>
        Assert.Equal(new[] { "DeliveryDriver" }, RolesOfAction(typeof(OrdersController), action));

    [Fact]
    public void TheChefAndTheManagerDashboardSeeAllTheOrders() =>
        Assert.Equal(new[] { "Chef", "Manager" }, RolesOfAction(typeof(OrdersController), nameof(OrdersController.GetAll)));

    [Fact]
    public void OnlyTheCustomerSeesTheirLoyaltyPoints() =>
        Assert.Equal(new[] { "Customer" }, RolesOfAction(typeof(OrdersController), nameof(OrdersController.GetPoints)));

    [Fact]
    public void OnlyTheChefMovesTheOrdersForward() =>
        Assert.Equal(new[] { "Chef" }, RolesOfAction(typeof(OrdersController), nameof(OrdersController.ChangeStatus)));
}
