using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

public class BasketTests
{
    private static Product SampleProduct(int id = 1, string name = "Desk lamp", decimal price = 45.00m) =>
        new() { Id = id, Sku = $"SKU-{id}", Name = name, Price = price, Stock = 50 };

    [Fact]
    public void Add_throws_ArgumentNullException_when_product_is_null()
    {
        var basket = new Basket();

        Action act = () => basket.Add(null!, 1);

        act.Should().Throw<ArgumentNullException>().WithParameterName("product");
    }

    [Fact]
    public void Add_throws_ArgumentOutOfRangeException_when_product_price_is_negative()
    {
        var basket = new Basket();
        var invalidProduct = SampleProduct(price: -1.00m);

        Action act = () => basket.Add(invalidProduct, 1);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("product.Price");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Add_throws_ArgumentOutOfRangeException_when_quantity_is_less_than_one(int quantity)
    {
        var basket = new Basket();
        var product = SampleProduct();

        Action act = () => basket.Add(product, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
    }

    [Fact]
    public void Add_merges_same_product_into_one_line_and_updates_aggregates()
    {
        var basket = new Basket();
        var lamp = SampleProduct(id: 8, name: "Desk lamp", price: 45.00m);
        var stapler = SampleProduct(id: 6, name: "Stapler", price: 12.90m);

        basket.Add(lamp, 2);
        basket.Add(stapler, 1);
        basket.Add(lamp, 3);

        basket.Lines.Should().HaveCount(2);
        basket.Lines[0].ProductId.Should().Be(8);
        basket.Lines[0].Quantity.Should().Be(5);
        basket.ItemCount.Should().Be(6);
        basket.Subtotal.Should().Be(237.90m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void ChangeQuantity_throws_ArgumentOutOfRangeException_when_quantity_is_less_than_one(int quantity)
    {
        var basket = new Basket();
        basket.Add(SampleProduct(id: 6), 2);

        Action act = () => basket.ChangeQuantity(6, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
    }

    [Fact]
    public void ChangeQuantity_throws_InvalidOperationException_when_product_is_not_in_basket()
    {
        var basket = new Basket();

        Action act = () => basket.ChangeQuantity(999, 2);

        act.Should().Throw<InvalidOperationException>().WithMessage("*999*");
    }

    [Fact]
    public void ChangeQuantity_updates_line_quantity_and_recalculates_totals()
    {
        var basket = new Basket();
        basket.Add(SampleProduct(id: 6, price: 10.00m), 2);

        basket.ChangeQuantity(6, 5);

        basket.Lines.Single().Quantity.Should().Be(5);
        basket.ItemCount.Should().Be(5);
        basket.Subtotal.Should().Be(50.00m);
    }

    [Fact]
    public void Remove_throws_ArgumentOutOfRangeException_when_productId_is_not_positive()
    {
        var basket = new Basket();

        Action act = () => basket.Remove(0);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("productId");
    }

    [Fact]
    public void Remove_deletes_existing_line_and_returns_false_when_product_is_absent()
    {
        var basket = new Basket();
        basket.Add(SampleProduct(id: 6, price: 12.90m), 2);

        bool removedExisting = basket.Remove(6);
        bool removedMissing = basket.Remove(6);

        removedExisting.Should().BeTrue();
        removedMissing.Should().BeFalse();
        basket.Lines.Should().BeEmpty();
        basket.ItemCount.Should().Be(0);
        basket.Subtotal.Should().Be(0m);
    }
}
