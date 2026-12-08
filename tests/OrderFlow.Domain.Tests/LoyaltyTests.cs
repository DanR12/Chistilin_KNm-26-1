using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class LoyaltyTests
{
    private static Quote QuoteWithNet(decimal net) => new(net, 0m, net, 1, 0m, 0m, net);

    [Fact]
    public void T1_Empty_quote_earns_zero_points()
    {
        int points = Loyalty.PointsFor(default, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);
        points.Should().Be(0);
    }
}