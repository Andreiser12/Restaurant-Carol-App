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
    // ---------------------------------------------------------------- loyalty points (Redeem)
    // Defaults: 1 point = 0.50 RON, usable from 50 points.

    private const int All = OrderPricingCalculator.AllPoints;

    [Fact]
    public void UnderFiftyPoints_NothingIsRedeemed()
    {
        var quote = _calculator.Calculate(80m, isLoyalCustomer: false, availablePoints: 49, pointsRequested: All);

        Assert.False(quote.CanRedeem);
        Assert.Equal(0, quote.PointsRedeemed);
        Assert.Equal(95m, quote.Total);   // 80 + 15 delivery
    }

    [Fact]
    public void WithoutRedeem_PointsAreNotUsed_ButTheCustomerCanRedeem()
    {
        var quote = _calculator.Calculate(80m, isLoyalCustomer: false, availablePoints: 120);

        Assert.True(quote.CanRedeem);
        Assert.Equal(0, quote.PointsRedeemed);
        Assert.Equal(95m, quote.Total);
    }

    [Fact]
    public void Redeem_UsesAllThePoints_AndLowersThePrice()
    {
        var quote = _calculator.Calculate(80m, isLoyalCustomer: false, availablePoints: 60, pointsRequested: All);

        Assert.Equal(60, quote.PointsRedeemed);
        Assert.Equal(30m, quote.PointsDiscount);   // 60 x 0.50
        Assert.Equal(65m, quote.Total);            // 80 - 30 + 15 delivery
        Assert.Equal(6, quote.PointsToEarn);       // points are earned on what is paid
    }

    [Fact]
    public void Redeem_IsCappedAtTheFoodCost_AndTheRestOfThePointsStay()
    {
        var quote = _calculator.Calculate(40m, isLoyalCustomer: false, availablePoints: 500, pointsRequested: All);

        Assert.Equal(80, quote.PointsRedeemed);    // 40 RON / 0.50
        Assert.Equal(40m, quote.PointsDiscount);
        Assert.Equal(15m, quote.Total);            // only the delivery is paid
    }

    [Fact]
    public void Redeem_NeverAddsADeliveryCost()
    {
        // 120 RON has free delivery; the points take it under 100, but the delivery stays free
        var quote = _calculator.Calculate(120m, isLoyalCustomer: false, availablePoints: 100, pointsRequested: All);

        Assert.Equal(0m, quote.DeliveryCost);
        Assert.Equal(70m, quote.Total);            // 120 - 50
    }

    [Fact]
    public void Redeem_ComesAfterThePercentageDiscount()
    {
        // 200 RON: 5% = 10 RON, then the points can take at most the remaining 190 RON
        var quote = _calculator.Calculate(200m, isLoyalCustomer: false, availablePoints: 1000, pointsRequested: All);

        Assert.Equal(10m, quote.Discount);
        Assert.Equal(380, quote.PointsRedeemed);
        Assert.Equal(0m, quote.Total);
    }

    [Fact]
    public void Redeem_WithAnExactNumber_UsesOnlyThatMany()
    {
        // the online payment confirms the exact number of points chosen before paying
        var quote = _calculator.Calculate(80m, isLoyalCustomer: false, availablePoints: 200, pointsRequested: 60);

        Assert.Equal(60, quote.PointsRedeemed);
        Assert.Equal(65m, quote.Total);
    }
}
