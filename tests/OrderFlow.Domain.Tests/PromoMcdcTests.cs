using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class PromoMcdcTests
{
    public static TheoryData<string, decimal, bool, CustomerTier, bool> McdcRows => new()
    {
        { "WELCOME", Policy.Rules.PromoMinimum, true, CustomerTier.Regular, true },   // Рядок 2 (1, 1, 1, 0 -> True)
        { "WELCOME", Policy.Rules.PromoMinimum, false, CustomerTier.VIP, true },      // Рядок 3 (1, 1, 0, 1 -> True)
        { "WELCOME", Policy.Rules.PromoMinimum, false, CustomerTier.Regular, false }, // Рядок 4 (1, 1, 0, 0 -> False)
        { "WELCOME", 199.99m, true, CustomerTier.Regular, false },                    // Рядок 6 (1, 0, 1, 0 -> False)
        { "OTHER", Policy.Rules.PromoMinimum, true, CustomerTier.Regular, false }     // Рядок 10 (0, 1, 1, 0 -> False)
    };

    [Theory]
    [MemberData(nameof(McdcRows))]
    public void PromoApplies_satisfies_MCDC_independence_pairs(
        string? promoCode, decimal subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        bool actual = Quoting.PromoApplies(promoCode, subtotal, isFirstOrder, tier, Policy.Rules);

        actual.Should().Be(expected);
    }
}
