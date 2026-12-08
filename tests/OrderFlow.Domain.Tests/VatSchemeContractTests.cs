using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class VatSchemeContractTests
{
    public static TheoryData<VatScheme, decimal> SchemesAndAmounts => new()
    {
        { new StandardVat(), 0m },
        { new StandardVat(), 100m },
        { new StandardVat(), 15_000m },
        { new ReducedVat(), 0m },
        { new ReducedVat(), 100m },
        { new ReducedVat(), 15_000m },
        { new ReverseChargeVat(), 0m },
        { new ReverseChargeVat(), 100m },
        { new ReverseChargeVat(), 15_000m },
        { new ExportVat(), 0m },
        { new ExportVat(), 100m },
        { new ExportVat(), 15_000m },
        { new AllowanceVat(), 0m },
        { new AllowanceVat(), 100m },
        { new AllowanceVat(), 15_000m },
    };

    [Theory]
    [MemberData(nameof(SchemesAndAmounts))]
    public void Every_VAT_scheme_honours_the_base_postcondition(VatScheme scheme, decimal taxable)
    {
        decimal vat = scheme.VatFor(taxable);

        vat.Should().BeGreaterThanOrEqualTo(0m, "VAT handed back is never negative");
        vat.Should().BeLessThanOrEqualTo(taxable, "VAT handed back is never more than the taxable amount");
    }
}
