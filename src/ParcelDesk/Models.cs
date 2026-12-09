namespace ParcelDesk;

public enum OrderStatus
{
    Pending,
    Paid,
    Shipped,
    Cancelled
}

public sealed record Customer(
    string Name,
    string Region,
    bool IsMember);

public sealed record Product(
    string Sku,
    string Name,
    decimal UnitPrice,
    decimal TaxRate,
    int ReorderPoint);

public sealed record OrderLine(
    string Sku,
    string Name,
    int Quantity,
    decimal UnitPrice,
    decimal TaxRate)
{
    public decimal LineTotal => UnitPrice * Quantity;
}

public sealed record PriceBreakdown(
    decimal Subtotal,
    decimal Discount,
    decimal Shipping,
    decimal Tax,
    decimal Total);

public sealed class Order
{
    public string Id { get; set; } = "";
    public Customer Customer { get; set; } = new("", "central", false);
    public List<OrderLine> Lines { get; set; } = [];
    public OrderStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PaidAt { get; set; }
    public DateTimeOffset? ShippedAt { get; set; }
    public string? TrackingCode { get; set; }
    public string? CancellationReason { get; set; }
    public PriceBreakdown Price { get; set; } = new(0, 0, 0, 0, 0);
    public List<string> Events { get; set; } = [];
}

public sealed record StockLevel(
    string Sku,
    string Name,
    int OnHand,
    int Reserved,
    int Available,
    int ReorderPoint);

public sealed record ExportBundle(
    int SchemaVersion,
    DateTimeOffset ExportedAt,
    List<Order> Orders,
    List<StockLevel> Stock);

public sealed record ValidationResult(bool IsValid, List<string> Errors)
{
    public static ValidationResult Success() => new(true, []);

    public static ValidationResult Failure(params string[] errors)
    {
        return new(false, errors.ToList());
    }

    public string Describe()
    {
        return IsValid ? "Valid" : string.Join("; ", Errors);
    }
}

public static class Money
{
    public static decimal Round(decimal amount)
    {
        return decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    public static string Display(decimal amount)
    {
        return amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
