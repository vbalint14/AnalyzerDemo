namespace ParcelDesk;

public sealed class Pricing
{
    public PriceBreakdown Calculate(
        IReadOnlyList<OrderLine> lines,
        Customer customer,
        string? coupon,
        bool express)
    {
        if (lines.Count == 0)
            throw new ArgumentException("An empty order cannot be priced.");
        if (lines.Any(line => line.Quantity <= 0 || line.UnitPrice < 0))
            throw new ArgumentException("Invalid line quantity or price.");

        var subtotal = lines.Sum(line => line.LineTotal);
        var rate = DiscountRate(customer, subtotal, coupon);
        var discount = Money.Round(subtotal * rate);
        var taxable = subtotal - discount;
        var tax = Money.Round(lines.Sum(line =>
            line.LineTotal * (1 - rate) * line.TaxRate));
        var shipping = Shipping(customer.Region, taxable, express);
        return new PriceBreakdown(
            Money.Round(subtotal),
            discount,
            shipping,
            tax,
            Money.Round(taxable + tax + shipping));
    }

    public ValidationResult ValidateCoupon(string? coupon)
    {
        if (string.IsNullOrWhiteSpace(coupon))
            return ValidationResult.Success();
        return coupon.Trim().ToUpperInvariant() is "WELCOME" or "BULK" or "MEMBER"
            ? ValidationResult.Success()
            : ValidationResult.Failure("Unknown coupon.");
    }

    private static decimal DiscountRate(Customer customer, decimal subtotal, string? coupon)
    {
        decimal rate = customer.IsMember ? 0.05m : 0;
        switch (coupon?.Trim().ToUpperInvariant())
        {
            case "WELCOME":
                rate = Math.Max(rate, 0.10m);
                break;
            case "BULK" when subtotal >= 150:
                rate = Math.Max(rate, 0.15m);
                break;
            case "MEMBER" when customer.IsMember:
                rate = Math.Max(rate, 0.12m);
                break;
        }
        return rate;
    }

    private static decimal Shipping(string region, decimal subtotal, bool express)
    {
        var normalizedRegion = region.ToLowerInvariant();
        // TODO: move regional shipping bands into configuration.
        var amount = normalizedRegion switch
        {
            "central" => ShippingTier(subtotal, (80m, 0m), (30m, 3.50m), 5.50m),
            "north" => ShippingTier(subtotal, (120m, 2m), (50m, 5m), 8m),
            "south" => ShippingTier(subtotal, (100m, 1m), (40m, 4m), 7m),
            _ => ShippingTier(subtotal, (200m, 6m), (100m, 10m), 15m)
        };
        if (express)
            amount += normalizedRegion == "central" ? 4m : 9m;
        return Money.Round(amount);
    }

    private static decimal ShippingTier(
        decimal subtotal,
        (decimal Threshold, decimal Charge) high,
        (decimal Threshold, decimal Charge) middle,
        decimal standard)
    {
        if (subtotal >= high.Threshold)
            return high.Charge;
        if (subtotal >= middle.Threshold)
            return middle.Charge;
        return standard;
    }
}
