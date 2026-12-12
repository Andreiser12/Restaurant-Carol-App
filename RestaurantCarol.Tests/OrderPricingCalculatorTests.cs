using RestaurantCarol.API.Services;

namespace RestaurantCarol.Tests;

/// <summary>
/// Regulile de pret ale unei comenzi (valorile implicite din OrderSettings):
/// discount 5% pentru client fidel sau comanda de peste 200 lei,
/// transport 15 lei, gratuit de la 100 lei (dupa discount), 1 punct la fiecare 10 lei.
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
        Assert.StartsWith("Client fidel", quote.DiscountReason);
        Assert.Equal(15m, quote.DeliveryCost); // 76 lei dupa discount: sub pragul de 100
        Assert.Equal(91m, quote.Total);
    }

    [Fact]
    public void LoyalCustomer_WithLargeOrder_DiscountIsNotAppliedTwice()
    {
        var quote = _calculator.Calculate(300m, isLoyalCustomer: true);

        Assert.Equal(15m, quote.Discount); // 5% o singura data, nu 10%
        Assert.Equal(285m, quote.Total);
    }

    [Fact]
    public void Discount_IsRoundedToTwoDecimals()
    {
        var quote = _calculator.Calculate(33.33m, isLoyalCustomer: true);

        Assert.Equal(1.67m, quote.Discount); // 1.6665 -> 1.67
    }

    [Theory]
    [InlineData(5, 2)]       // 5 + 15 transport = 20 lei
    [InlineData(100, 10)]    // 100 lei, transport gratuit
    [InlineData(149.99, 14)] // 149.99 lei: punctele se rotunjesc in jos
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
