namespace RestaurantCarol.Shared.DTOs.Orders;

/// <summary>The customer's loyalty points and the rules for earning and using them.</summary>
public class LoyaltyInfoDto
{
    /// <summary>One point is earned for every this many RON of a delivered order (the LoyaltyPoints view).</summary>
    public const int RonPerEarnedPoint = 10;

    public int Points { get; set; }

    /// <summary>The value in RON of one point at checkout.</summary>
    public decimal PointValue { get; set; }

    /// <summary>The points can be used only from this many up.</summary>
    public int MinPointsToRedeem { get; set; }

    /// <summary>One point for every this many RON.</summary>
    public int RonPerPoint { get; set; }

    public decimal PointsValue => Points * PointValue;
    public bool CanRedeem => Points >= MinPointsToRedeem;
}
