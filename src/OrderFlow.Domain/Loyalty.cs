namespace OrderFlow.Domain;

/// <summary>Parameters of the loyalty points policy on quotes (release 1.4).</summary>
public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

/// <summary>Computes loyalty points earned on a quote under <see cref="LoyaltyRules"/>.</summary>
public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentOutOfRangeException.ThrowIfNegative(quote.Net);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rules.PointsStep);
        ArgumentOutOfRangeException.ThrowIfNegative(rules.MaxPoints);

        if (promoApplied)
            return 0;

        int points = (int)(quote.Net / rules.PointsStep);
        if (tier == CustomerTier.VIP)
            points *= rules.VipMultiplier;

        return Math.Min(points, rules.MaxPoints);
    }
}