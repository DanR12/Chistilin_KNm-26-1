using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

internal sealed class InMemoryStore : IOrderFlowStore
{
    private readonly Dictionary<int, Product> _products = [];
    private readonly Dictionary<int, Customer> _customers = [];
    private readonly Dictionary<int, Order> _orders = [];

    public InMemoryStore(params Order[] orders)
    {
        foreach (var order in orders)
        {
            _orders[order.Id] = order;
            if (order.Customer is not null)
                _customers[order.Customer.Id] = order.Customer;
            foreach (var line in order.Lines)
                if (line.Product is not null)
                    _products[line.Product.Id] = line.Product;
        }
    }

    public int SaveChangesCount { get; private set; }

    public void Add(Product product) => _products[product.Id] = product;

    public void Add(Customer customer) => _customers[customer.Id] = customer;

    public Task<List<Product>> SearchProductsAsync(string? q, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var products = _products.Values.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(q))
            products = products.Where(p => p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || p.Sku.Contains(q, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(products.ToList());
    }

    public Task<Product?> GetProductAsync(int id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _products.TryGetValue(id, out var product);
        return Task.FromResult(product);
    }

    public Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_customers.Values.ToList());
    }

    public Task<Customer?> GetCustomerAsync(int id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _customers.TryGetValue(id, out var customer);
        return Task.FromResult(customer);
    }

    public Task<Order?> GetOrderAsync(int id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _orders.TryGetValue(id, out var order);
        return Task.FromResult(order);
    }

    public Task<(List<Order> Items, int Total)> SearchOrdersAsync(
        int? customerId, string? q, bool caseSensitive, int page, int pageSize, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var orders = _orders.Values.AsEnumerable();
        if (customerId is not null)
            orders = orders.Where(o => o.CustomerId == customerId);
        if (!string.IsNullOrWhiteSpace(q))
            orders = orders.Where(o => o.Number.Contains(q, comparison)
                || (o.Customer?.Name.Contains(q, comparison) ?? false));
        var result = orders.OrderBy(o => o.Id).ToList();
        return Task.FromResult((result.Skip((page - 1) * pageSize).Take(pageSize).ToList(), result.Count));
    }

    public Task<int> CountPlacedOrdersAsync(
        int customerId, int excludingOrderId, DateTime placedBeforeUtc, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var count = _orders.Values.Count(o => o.CustomerId == customerId && o.Id != excludingOrderId
            && o.Status >= OrderStatus.Placed && o.PlacedAtUtc < placedBeforeUtc);
        return Task.FromResult(count);
    }

    public void Add(Order order)
    {
        _orders[order.Id] = order;
        if (order.Customer is not null)
            _customers[order.Customer.Id] = order.Customer;
        foreach (var line in order.Lines)
            if (line.Product is not null)
                _products[line.Product.Id] = line.Product;
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        SaveChangesCount++;
        return Task.CompletedTask;
    }

    public Task ResetAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _products.Clear();
        _customers.Clear();
        _orders.Clear();
        SaveChangesCount = 0;
        return Task.CompletedTask;
    }
}

internal sealed class SpyEmailSender : IEmailSender
{
    public sealed record Message(string To, string Subject, string Body);

    public List<Message> Messages { get; } = [];

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Messages.Add(new Message(to, subject, body));
        return Task.CompletedTask;
    }
}

internal sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; } = utcNow;
}
