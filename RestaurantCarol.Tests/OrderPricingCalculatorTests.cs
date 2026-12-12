using RestaurantCarol.Application.Pricing;
using RestaurantCarol.Application.Settings;

namespace RestaurantCarol.Tests;

/// <summary>
/// The pricing rules of an order (the default values of OrderSettings):
/// 5% discount for a loyal customer or an order over 200 RON,
/// 15 RON delivery, free from 100 RON (after the discount), 1 point for every 10 RON.
/// </summary>
public class OrderPricingCalculatorTests
{
    private readonly OrderPricingCalculator _calculator = new(new OrderSettings());

    [Fact]
    public void SmallOrder_PaysDelivery_AndGetsNoDiscount()
    {
        var quote = _calculator.Calculate(50m, isLoyalCustomer: false);

        Assert.Equal(0m, quote.Discount);
        Assert.Null(quote.DiscountReason);
        Assert.Equal(15m, quote.DeliveryCost);
        Assert.Equal(65m, quote.Total);
    }

    [Fact]
    public void OrderAboveFreeDeliveryThreshold_HasFreeDelivery()
    {
        var quote = _calculator.Calculate(150m, isLoyalCustomer: false);

        Assert.Equal(0m, quote.DeliveryCost);
        Assert.Equal(150m, quote.Total);
    }

    [Fact]
    public void LargeOrder_GetsFivePercentDiscount()
    {
        var quote = _calculator.Calculate(200m, isLoyalCustomer: false);

        Assert.Equal(10m, quote.Discount);
        Assert.Equal(190m, quote.Total);
        Assert.Contains("200", quote.DiscountReason);
    }

    [Fact]
    public void LoyalCustomer_GetsDiscount_EvenOnSmallOrder()
    {
        var quote = _calculator.Calculate(80m, isLoyalCustomer: true);

        Assert.Equal(4m, quote.Discount);
        Assert.StartsWith("Loyal customer", quote.DiscountReason);
        Assert.Equal(15m, quote.DeliveryCost); // 76 RON after the discount: under the 100 threshold
        Assert.Equal(91m, quote.Total);
    }

    [Fact]
    public void LoyalCustomer_WithLargeOrder_DiscountIsNotAppliedTwice()
    {
        var quote = _calculator.Calculate(300m, isLoyalCustomer: true);

        Assert.Equal(15m, quote.Discount); // 5% only once, not 10%
        Assert.Equal(285m, quote.Total);
    }

    [Fact]
    public void Discount_IsRoundedToTwoDecimals()
    {
        var quote = _calculator.Calculate(33.33m, isLoyalCustomer: true);

        Assert.Equal(1.67m, quote.Discount); // 1.6665 -> 1.67
    }

    [Theory]
    [InlineData(5, 2)]       // 5 + 15 delivery = 20 RON
    [InlineData(100, 10)]    // 100 RON, free delivery
    [InlineData(149.99, 14)] // 149.99 RON: points are rounded down
    public void PointsToEarn_IsOnePointPerTenLeiOfTotal(decimal foodCost, int expectedPoints)
    {
        var quote = _calculator.Calculate(foodCost, isLoyalCustomer: false);

        Assert.Equal(expectedPoints, quote.PointsToEarn);
    }

    [Fact]
    public void NegativeFoodCost_ThrowsArgumentOutOfRangeException()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => _calculator.Calculate(-1m, isLoyalCustomer: false));

        Assert.Equal("foodCost", ex.ParamName);
    }
}
