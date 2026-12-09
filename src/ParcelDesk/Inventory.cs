namespace ParcelDesk;

public sealed class Inventory
{
    private sealed class Entry(Product product, int quantity)
    {
        public Product Product { get; } = product;
        public int OnHand { get; set; } = quantity;
        public int Reserved { get; set; }
        public int Available => OnHand - Reserved;
    }

    private readonly Dictionary<string, Entry> entries =
        new(StringComparer.OrdinalIgnoreCase);

    public void AddProduct(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (string.IsNullOrWhiteSpace(product.Sku))
            throw new ArgumentException("A product needs a SKU.");
        if (product.UnitPrice < 0 || product.TaxRate is < 0 or > 1)
            throw new ArgumentException("Invalid product price or tax rate.");
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        if (!entries.TryAdd(product.Sku, new Entry(product, quantity)))
            throw new InvalidOperationException("The product already exists.");
    }

    public Product GetProduct(string sku)
    {
        return Find(sku).Product;
    }

    public void Restock(string sku, int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));
        var entry = Find(sku);
        entry.OnHand = checked(entry.OnHand + quantity);
    }

    public ValidationResult CheckAvailability(IEnumerable<OrderLine> lines)
    {
        var errors = new List<string>();
        foreach (var request in Group(lines))
        {
            if (!entries.TryGetValue(request.Key, out var entry))
                errors.Add($"Unknown SKU: {request.Key}");
            else if (request.Value <= 0)
                errors.Add($"Quantity must be positive: {request.Key}");
            else if (entry.Available < request.Value)
                errors.Add($"Not enough stock: {request.Key}");
        }
        return new ValidationResult(errors.Count == 0, errors);
    }

    public void Reserve(IEnumerable<OrderLine> lines)
    {
        var requests = Group(lines);
        var validation = CheckAvailability(lines);
        if (!validation.IsValid)
            throw new InvalidOperationException(validation.Describe());
        foreach (var request in requests)
            Find(request.Key).Reserved += request.Value;
    }

    public void Release(IEnumerable<OrderLine> lines)
    {
        var requests = Group(lines);
        CheckReservations(requests);
        foreach (var request in requests)
            Find(request.Key).Reserved -= request.Value;
    }

    public void Ship(IEnumerable<OrderLine> lines)
    {
        var requests = Group(lines);
        CheckReservations(requests);
        foreach (var request in requests)
        {
            var entry = Find(request.Key);
            entry.Reserved -= request.Value;
            entry.OnHand -= request.Value;
        }
    }

    public List<StockLevel> Snapshot()
    {
        return entries.Values
            .OrderBy(entry => entry.Product.Sku)
            .Select(entry => new StockLevel(
                entry.Product.Sku,
                entry.Product.Name,
                entry.OnHand,
                entry.Reserved,
                entry.Available,
                entry.Product.ReorderPoint))
            .ToList();
    }

    private void CheckReservations(Dictionary<string, int> requests)
    {
        foreach (var request in requests)
        {
            if (request.Value <= 0 || Find(request.Key).Reserved < request.Value)
                throw new InvalidOperationException("The stock reservation is missing.");
        }
    }

    private Entry Find(string sku)
    {
        return entries.TryGetValue(sku, out var entry)
            ? entry
            : throw new KeyNotFoundException($"Unknown SKU: {sku}");
    }

    private static Dictionary<string, int> Group(IEnumerable<OrderLine> lines)
    {
        return lines.GroupBy(line => line.Sku, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => checked(group.Sum(line => line.Quantity)),
                StringComparer.OrdinalIgnoreCase);
    }
}
