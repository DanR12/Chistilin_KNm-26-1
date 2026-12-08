using System.Diagnostics;

namespace OrderFlow.Domain;

/// <summary>
/// The lines of an intended order, as the quote operation collects them before the quote is computed (release 1.4).
/// A product appears on one line; adding it again adds to that line's quantity.
/// </summary>
/// <remarks>
/// Class invariants:
/// 1. Every line has a unique <see cref="OrderLine.ProductId"/>.
/// 2. Every line has <see cref="OrderLine.Quantity"/> &gt;= 1 and <see cref="OrderLine.UnitPrice"/> &gt;= 0.
/// 3. <see cref="ItemCount"/> equals the sum of line quantities and <see cref="Subtotal"/> equals the sum of unit price × quantity.
/// </remarks>
public sealed class Basket
{
    private readonly List<OrderLine> _lines = new();

    /// <summary>The lines, one per product, in the order the products were first added.</summary>
    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>The number of items over all lines.</summary>
    public int ItemCount => _lines.Sum(l => l.Quantity);

    /// <summary>The sum of unit price × quantity over the lines.</summary>
    public decimal Subtotal => _lines.Sum(l => l.UnitPrice * l.Quantity);

    /// <summary>Adds a quantity of a product. A product already in the basket gets the quantity added to its line.</summary>
    /// <param name="product">The product to add. Must not be <c>null</c> and must have a non-negative price.</param>
    /// <param name="quantity">The quantity to add. Must be at least 1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="product"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is less than 1 or <paramref name="product"/> has a negative price.</exception>
    public void Add(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentOutOfRangeException.ThrowIfNegative(product.Price);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);

        int expectedItemCount = ItemCount + quantity;
        decimal expectedSubtotal = Subtotal + product.Price * quantity;

        var line = _lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (line is null)
        {
            _lines.Add(new OrderLine
            {
                ProductId = product.Id,
                Product = product,
                ProductName = product.Name,
                UnitPrice = product.Price,
                Quantity = quantity,
            });
        }
        else
        {
            line.Quantity += quantity;
        }

        Debug.Assert(_lines.Count(l => l.ProductId == product.Id) == 1, "Product must appear on exactly one line.");
        Debug.Assert(ItemCount == expectedItemCount, "ItemCount must increase by the added quantity.");
        Debug.Assert(Subtotal == expectedSubtotal, "Subtotal must increase by product price times added quantity.");
        CheckInvariants();
    }

    /// <summary>Sets the quantity on an existing product's line.</summary>
    /// <param name="productId">The identifier of a product currently in the basket.</param>
    /// <param name="quantity">The new quantity. Must be at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="productId"/> or <paramref name="quantity"/> is less than 1.</exception>
    /// <exception cref="InvalidOperationException">The product is not present in the basket.</exception>
    public void ChangeQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(productId, 0);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);

        var line = _lines.FirstOrDefault(l => l.ProductId == productId)
            ?? throw new InvalidOperationException($"Product {productId} is not in the basket.");

        line.Quantity = quantity;

        Debug.Assert(line.Quantity == quantity, "Line quantity must equal the requested quantity.");
        CheckInvariants();
    }

    /// <summary>Takes a product's line out of the basket if present.</summary>
    /// <param name="productId">The identifier of the product to remove. Must be positive.</param>
    /// <returns><c>true</c> if a line was removed; <c>false</c> if the product was not in the basket.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="productId"/> is less than or equal to 0.</exception>
    public bool Remove(int productId)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(productId, 0);

        int removed = _lines.RemoveAll(l => l.ProductId == productId);

        Debug.Assert(_lines.All(l => l.ProductId != productId), "Removed product must not remain in the basket.");
        CheckInvariants();
        return removed > 0;
    }

    /// <summary>The quote of the basket under the given policy, for a customer of the given tier.</summary>
    public Quote QuoteFor(CustomerTier tier, string? promoCode, bool isFirstOrder, QuoteRules rules) =>
        Quoting.Calculate(_lines, tier, promoCode, isFirstOrder, rules);

    private void CheckInvariants()
    {
        Debug.Assert(_lines.Select(l => l.ProductId).Distinct().Count() == _lines.Count,
            "Invariant violated: duplicate product lines in basket.");
        Debug.Assert(_lines.All(l => l.Quantity >= 1 && l.UnitPrice >= 0m),
            "Invariant violated: every line must have quantity >= 1 and unit price >= 0.");
        Debug.Assert(ItemCount == _lines.Sum(l => l.Quantity) && Subtotal == _lines.Sum(l => l.UnitPrice * l.Quantity),
            "Invariant violated: aggregate properties must match the sum of lines.");
    }
}
