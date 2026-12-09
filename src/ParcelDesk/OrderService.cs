namespace ParcelDesk;

public sealed class OrderService(Inventory inventory, Pricing pricing)
{
    private readonly Dictionary<string, Order> orders = [];
    private int sequence;

    public Order Place(
        Customer customer,
        IEnumerable<(string Sku, int Quantity)> requests,
        string? coupon = null,
        bool express = false)
    {
        if (string.IsNullOrWhiteSpace(customer.Name))
            throw new ArgumentException("Customer name is required.");
        if (string.IsNullOrWhiteSpace(customer.Region))
            throw new ArgumentException("Customer region is required.");

        var lines = requests.Select(request =>
        {
            var product = inventory.GetProduct(request.Sku);
            return new OrderLine(product.Sku, product.Name, request.Quantity,
                product.UnitPrice, product.TaxRate);
        }).ToList();
        if (lines.Count == 0)
            throw new ArgumentException("At least one order line is required.");
        var couponCheck = pricing.ValidateCoupon(coupon);
        if (!couponCheck.IsValid)
            throw new ArgumentException(couponCheck.Describe());
        var availability = inventory.CheckAvailability(lines);
        if (!availability.IsValid)
            throw new InvalidOperationException(availability.Describe());

        var price = pricing.Calculate(lines, customer, coupon, express);
        inventory.Reserve(lines);
        var order = new Order
        {
            Id = $"ORD-{++sequence:0000}",
            Customer = customer,
            Lines = lines,
            Status = OrderStatus.Pending,
            Price = price,
            CreatedAt = DateTimeOffset.UtcNow
        };
        order.Events.Add("Order placed; stock reserved.");
        orders.Add(order.Id, order);
        return order;
    }

    public Order Pay(string orderId)
    {
        var order = Find(orderId);
        if (order.Status != OrderStatus.Pending)
            throw new InvalidOperationException("Only a pending order can be paid.");
        order.Status = OrderStatus.Paid;
        order.PaidAt = DateTimeOffset.UtcNow;
        order.Events.Add("Payment recorded.");
        return order;
    }

    public Order Ship(string orderId, string trackingCode)
    {
        var order = Find(orderId);
        if (order.Status != OrderStatus.Paid)
            throw new InvalidOperationException("Only a paid order can be shipped.");
        if (string.IsNullOrWhiteSpace(trackingCode))
            throw new ArgumentException("Tracking code is required.");
        inventory.Ship(order.Lines);
        order.Status = OrderStatus.Shipped;
        order.ShippedAt = DateTimeOffset.UtcNow;
        order.TrackingCode = trackingCode.Trim();
        order.Events.Add("Parcel handed to the carrier.");
        return order;
    }

    public Order Cancel(string orderId, string reason)
    {
        var order = Find(orderId);
        if (order.Status is OrderStatus.Shipped or OrderStatus.Cancelled)
            throw new InvalidOperationException("This order cannot be cancelled.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.");
        var wasPaid = order.Status == OrderStatus.Paid;
        inventory.Release(order.Lines);
        order.Status = OrderStatus.Cancelled;
        order.CancellationReason = reason.Trim();
        order.Events.Add(wasPaid
            ? "Order cancelled; refund requires manual confirmation."
            : "Order cancelled before payment.");
        return order;
    }

    public IReadOnlyList<Order> List(OrderStatus? status = null)
    {
        return orders.Values
            .Where(order => status == null || order.Status == status)
            .OrderBy(order => order.CreatedAt)
            .ThenBy(order => order.Id)
            .ToList();
    }

    public decimal PaidRevenue()
    {
        return orders.Values
            .Where(order => order.Status is OrderStatus.Paid or OrderStatus.Shipped)
            .Sum(order => order.Price.Total);
    }

    public List<string> ValidateState()
    {
        var problems = new List<string>();
        foreach (var order in orders.Values)
        {
            if (order.Status is OrderStatus.Paid or OrderStatus.Shipped)
            {
                if (order.PaidAt == null)
                    problems.Add($"{order.Id}: missing payment timestamp.");
            }
            if (order.Status == OrderStatus.Shipped)
            {
                if (order.ShippedAt == null || string.IsNullOrWhiteSpace(order.TrackingCode))
                    problems.Add($"{order.Id}: missing shipment data.");
            }
            if (order.Price.Total != Money.Round(order.Price.Subtotal
                - order.Price.Discount + order.Price.Shipping + order.Price.Tax))
                problems.Add($"{order.Id}: inconsistent price.");
        }
        foreach (var stock in inventory.Snapshot())
        {
            if (stock.OnHand < 0 || stock.Reserved < 0 || stock.Available < 0)
                problems.Add($"{stock.Sku}: invalid stock balance.");
        }
        return problems;
    }

    private Order Find(string orderId)
    {
        return orders.TryGetValue(orderId, out var order)
            ? order
            : throw new KeyNotFoundException($"Unknown order: {orderId}");
    }
}
