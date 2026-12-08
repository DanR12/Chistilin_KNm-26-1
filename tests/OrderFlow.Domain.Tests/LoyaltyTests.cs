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

    [Fact]
    public void T2_One_full_step_of_net_amount_earns_one_point()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep);
        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);
        points.Should().Be(1);
    }

    [Fact]
    public void T3_Multiple_full_steps_with_remainder_earn_integer_steps_only()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep * 2 + 12.50m);
        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);
        points.Should().Be(2);
    }

    [Fact]
    public void T4_Net_amount_below_one_step_earns_zero_points()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep - 0.01m);
        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: false, Policy.Loyalty);
        points.Should().Be(0);
    }

    [Fact]
    public void T5_VIP_customer_earns_VipMultiplier_times_base_points()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep * 2 + 12.50m);
        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: false, Policy.Loyalty);
        points.Should().Be(2 * Policy.Loyalty.VipMultiplier);
    }

    [Fact]
    public void T6_Order_with_applied_promo_code_earns_zero_points()
    {
        var quote = QuoteWithNet(1000.00m);
        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: true, Policy.Loyalty);
        points.Should().Be(0);
    }

    [Fact]
    public void T7_Points_are_capped_at_MaxPoints()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep * (Policy.Loyalty.MaxPoints + 100));
        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);
        points.Should().Be(Policy.Loyalty.MaxPoints);
    }

    [Fact]
    public void T8_Cap_applies_after_VIP_multiplier()
    {
        var quote = QuoteWithNet(Policy.Loyalty.PointsStep * 200);
        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: false, Policy.Loyalty);
        points.Should().Be(Policy.Loyalty.MaxPoints);
    }

    [Fact]
    public void T9_Negative_net_amount_throws_ArgumentOutOfRangeException()
    {
        var invalidQuote = new Quote(0m, 0m, -0.01m, 0, 0m, 0m, 0m);
        Action act = () => Loyalty.PointsFor(invalidQuote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quote.Net");
    }
}