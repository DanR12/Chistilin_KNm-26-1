namespace OrderFlow.Domain;

public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules) =>
        (int)(quote.Net / rules.PointsStep);
}