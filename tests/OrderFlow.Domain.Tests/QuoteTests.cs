using FluentAssertions;
using FluentAssertions.Execution;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public static class Policy
{
    public static QuoteRules Rules => new()
    {
        PromoMinimum = 200m,
        ParcelSize = 12,
        FreeShippingThreshold = 2000m
    };
}

public class QuoteExampleAndLoopTests
{
    private static List<OrderLine> Lines(params (string name, decimal price, int qty)[] items) =>
        items.Select(x => new OrderLine { ProductName = x.name, UnitPrice = x.price, Quantity = x.qty }).ToList();

    [Fact]
    public void T1_Example1_regular_first_order_with_promo_across_four_lines()
    {
        var lines = Lines(
            ("Standing desk", 499.00m, 2),
            ("Office chair", 189.00m, 1),
            ("Stapler", 12.90m, 1),
            ("Paper clip", 0.10m, 1));

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, "WELCOME", isFirstOrder: true, Policy.Rules);

        using (new AssertionScope())
        {
            quote.Subtotal.Should().Be(1200.00m);
            quote.Discount.Should().Be(180.00m, because: "10% volume discount + 5% promo code on 1,200.00");
            quote.Net.Should().Be(1020.00m);
            quote.Parcels.Should().Be(1, because: "5 items fit into one parcel of 12");
            quote.Shipping.Should().Be(50.00m, because: "net 1,020.00 is not over 2,000.00");
            quote.Vat.Should().Be(214.00m, because: "20% of 1,020.00 + 50.00");
            quote.Total.Should().Be(1284.00m);
        }
    }

    [Fact]
    public void T2_Example2_vip_repeat_order_with_58_items_uses_five_parcels_of_12()
    {
        var lines = Lines(("Desk lamp", 89.90m, 58));

        Quote quote = Quoting.Calculate(lines, CustomerTier.VIP, promoCode: null, isFirstOrder: false, Policy.Rules);

        using (new AssertionScope())
        {
            quote.Subtotal.Should().Be(5214.20m);
            quote.Discount.Should().Be(1042.84m, because: "15% large-order rate + 5% VIP bonus = 20%");
            quote.Net.Should().Be(4171.36m);
            quote.Parcels.Should().Be(5, because: "58 items at 12 per parcel require 4 full parcels and 1 started parcel");
            quote.Shipping.Should().Be(0.00m, because: "net 4,171.36 is over 2,000.00");
            quote.Vat.Should().Be(834.27m, because: "20% of 4,171.36 = 834.272 rounded to cent");
            quote.Total.Should().Be(5005.63m);
        }
    }

    [Fact]
    public void T3_Empty_order_returns_zero_quote_even_for_vip_with_promo()
    {
        var empty = new List<OrderLine>();

        Quote quote = Quoting.Calculate(empty, CustomerTier.VIP, "WELCOME", isFirstOrder: true, Policy.Rules);

        quote.Should().Be(new Quote(0m, 0m, 0m, 0, 0m, 0m, 0m), because: "an order without lines has an empty quote");
    }
}

public class QuoteLineValidationTests
{
    public static TheoryData<string, int> InvalidQuantities => new()
    {
        { "Keyboard", 0 },                                  // T4
        { "Mouse", -3 },                                    // T5
        { "Cable", Policy.Rules.MaxQuantity + 1 }           // T8
    };

    [Theory]
    [MemberData(nameof(InvalidQuantities))]
    public void Out_of_range_quantity_throws_DomainException_naming_product(string productName, int quantity)
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = productName, UnitPrice = 25.00m, Quantity = quantity }
        };

        Action act = () => Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        act.Should().Throw<DomainException>()
            .WithMessage($"*{productName}*", because: "rule 1 requires the domain error message to name the product");
    }

    public static TheoryData<int, int> BoundaryValidQuantities => new()
    {
        { 1, 1 },                                           // T6
        { Policy.Rules.MaxQuantity, 9 }                     // T7
    };

    [Theory]
    [MemberData(nameof(BoundaryValidQuantities))]
    public void Inclusive_quantity_boundaries_1_and_MaxQuantity_are_accepted(int quantity, int expectedParcels)
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Notebook", UnitPrice = 5.00m, Quantity = quantity }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Parcels.Should().Be(expectedParcels, because: $"quantity {quantity} is within 1..{Policy.Rules.MaxQuantity}");
    }
}

public class QuoteVolumeRateTests
{
    [Theory]
    [InlineData(500.00, CustomerTier.Regular, 0.00)]        // T9
    [InlineData(1000.00, CustomerTier.Regular, 0.00)]       // T10
    [InlineData(1000.01, CustomerTier.Regular, 0.10)]       // T11
    [InlineData(3000.00, CustomerTier.Regular, 0.10)]       // T12
    [InlineData(5000.00, CustomerTier.Regular, 0.10)]       // T13
    [InlineData(5000.01, CustomerTier.Regular, 0.15)]       // T14
    [InlineData(8000.00, CustomerTier.Regular, 0.15)]       // T15
    [InlineData(1000.00, CustomerTier.VIP, 0.00)]           // T16
    [InlineData(1000.01, CustomerTier.VIP, 0.15)]           // T17
    [InlineData(5000.00, CustomerTier.VIP, 0.15)]           // T18
    [InlineData(5000.01, CustomerTier.VIP, 0.20)]           // T19
    public void VolumeRate_applies_strictly_over_thresholds_with_VIP_bonus_when_band_applies(
        decimal subtotal, CustomerTier tier, decimal expectedRate)
    {
        decimal rate = Quoting.VolumeRate(subtotal, tier, Policy.Rules);

        rate.Should().Be(expectedRate, because: "thresholds 1,000 and 5,000 use strictly-greater semantics and VIP adds 5% only on active bands");
    }
}

public class QuotePromoCodeTests
{
    public static TheoryData<string?, decimal, bool, CustomerTier, bool> PromoCases => new()
    {
        { "WELCOME", Policy.Rules.PromoMinimum - 0.01m, true, CustomerTier.Regular, false },   // T20
        { "WELCOME", Policy.Rules.PromoMinimum, true, CustomerTier.Regular, true },            // T21
        { "WELCOME", Policy.Rules.PromoMinimum + 0.01m, true, CustomerTier.Regular, true },    // T22
        { "  welcome  ", 250.00m, true, CustomerTier.Regular, true },                          // T23
        { "SAVE10", 500.00m, true, CustomerTier.VIP, false },                                  // T24
        { null, 500.00m, true, CustomerTier.VIP, false },                                      // T25
        { "WELCOME", 500.00m, false, CustomerTier.Regular, false },                            // T26
        { "WELCOME", 500.00m, false, CustomerTier.VIP, true },                                 // T27
        { "WEL COME", 500.00m, true, CustomerTier.VIP, false }                                 // T42
    };

    [Theory]
    [MemberData(nameof(PromoCases))]
    public void PromoApplies_enforces_trimmed_code_inclusive_minimum_and_customer_eligibility(
        string? promoCode, decimal subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        bool applies = Quoting.PromoApplies(promoCode, subtotal, isFirstOrder, tier, Policy.Rules);

        applies.Should().Be(expected, because: "promo requires matching code, subtotal >= 200.00, and first order or VIP");
    }

    [Fact]
    public void T28_T43_Promo_at_exact_minimum_200_earns_5_percent_even_when_net_drops_below_200()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Headphones", UnitPrice = Policy.Rules.PromoMinimum, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, "WELCOME", isFirstOrder: true, Policy.Rules);

        quote.Discount.Should().Be(10.00m, because: "subtotal of exactly 200.00 qualifies for 5% promo rate");
        quote.Net.Should().Be(190.00m);
    }

    [Fact]
    public void T29_Promo_stacks_with_volume_rate_and_VIP_bonus()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Monitor", UnitPrice = 1200.00m, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.VIP, "WELCOME", isFirstOrder: false, Policy.Rules);

        quote.Discount.Should().Be(240.00m, because: "10% volume + 5% VIP + 5% promo = 20% of 1,200.00");
    }
}

public class QuoteParcelsAndShippingTests
{
    public static TheoryData<int, int> ParcelCases => new()
    {
        { 1, 1 },                                           // T30
        { Policy.Rules.ParcelSize - 1, 1 },                 // T31
        { Policy.Rules.ParcelSize, 1 },                     // T32
        { Policy.Rules.ParcelSize + 1, 2 },                 // T33
        { Policy.Rules.ParcelSize * 2, 2 }                  // T34
    };

    [Theory]
    [MemberData(nameof(ParcelCases))]
    public void Parcels_counts_every_started_parcel_of_size_12(int totalQuantity, int expectedParcels)
    {
        int parcels = Quoting.Parcels(totalQuantity, Policy.Rules);

        parcels.Should().Be(expectedParcels, because: "12 items fill one parcel and the 13th starts a second");
    }

    [Fact]
    public void T35_Calculate_sums_quantities_across_multiple_lines_for_parcels_and_shipping()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Book A", UnitPrice = 10.00m, Quantity = 5 },
            new() { ProductName = "Book B", UnitPrice = 10.00m, Quantity = 7 },
            new() { ProductName = "Book C", UnitPrice = 10.00m, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Parcels.Should().Be(2, because: "5 + 7 + 1 = 13 items require 2 parcels of 12");
        quote.Shipping.Should().Be(100.00m, because: "2 parcels at 50.00 each");
    }

    [Fact]
    public void T44_Two_lines_of_same_product_are_packed_together()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Mug", UnitPrice = 50.00m, Quantity = 2 },
            new() { ProductName = "Mug", UnitPrice = 50.00m, Quantity = 3 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Parcels.Should().Be(1, because: "total quantity 5 fits in one parcel of 12");
    }

    public static TheoryData<decimal, int, decimal> ShippingCases => new()
    {
        { Policy.Rules.FreeShippingThreshold - 0.01m, 2, 100.00m },   // T36
        { Policy.Rules.FreeShippingThreshold, 2, 100.00m },           // T37
        { Policy.Rules.FreeShippingThreshold + 0.01m, 2, 0.00m }      // T38
    };

    [Theory]
    [MemberData(nameof(ShippingCases))]
    public void ShippingFor_is_free_strictly_over_FreeShippingThreshold_2000(decimal net, int parcels, decimal expectedShipping)
    {
        decimal shipping = Quoting.ShippingFor(net, parcels, Policy.Rules);

        shipping.Should().Be(expectedShipping, because: "shipping is free only when net is strictly over 2,000.00");
    }

    [Fact]
    public void T39_Order_with_subtotal_over_2000_but_net_under_2000_still_pays_shipping()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Tablet", UnitPrice = 2200.00m, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Net.Should().Be(1980.00m);
        quote.Shipping.Should().Be(50.00m, because: "free shipping is decided on net amount, not subtotal");
    }
}

public class QuoteRoundingTests
{
    [Fact]
    public void T40_Half_cent_in_discount_rounds_away_from_zero()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Server rack", UnitPrice = 1000.05m, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Discount.Should().Be(100.01m, because: "10% of 1,000.05 is 100.005, and half a cent rounds away from zero");
    }

    [Fact]
    public void T41_Half_cent_in_VAT_rounds_away_from_zero()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Adapter", UnitPrice = 25.025m, Quantity = 1 }
        };

        Quote quote = Quoting.Calculate(lines, CustomerTier.Regular, promoCode: null, isFirstOrder: false, Policy.Rules);

        quote.Vat.Should().Be(15.01m, because: "20% of (25.025 + 50.00) = 15.005 rounds up to 15.01");
    }
}

public class QuoteDefensiveAndMutationTests
{
    [Fact]
    public void T45_Calculate_throws_ArgumentNullException_when_lines_collection_is_null()
    {
        Action act = () => Quoting.Calculate(null!, CustomerTier.Regular, null, false, Policy.Rules);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void T46_Parcels_returns_zero_when_total_quantity_is_zero()
    {
        Quoting.Parcels(0, Policy.Rules).Should().Be(0);
    }

    [Fact]
    public void T47_Calculate_throws_DomainException_when_unit_price_is_negative()
    {
        var lines = new List<OrderLine>
        {
            new() { ProductName = "Broken Item", UnitPrice = -1.00m, Quantity = 1 }
        };

        Action act = () => Quoting.Calculate(lines, CustomerTier.Regular, null, false, Policy.Rules);

        act.Should().Throw<DomainException>().WithMessage("*Broken Item*");
    }
}

