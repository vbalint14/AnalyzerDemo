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
        decimal amount;
        if (region.Equals("central", StringComparison.OrdinalIgnoreCase))
        {
            if (subtotal >= 80)
                amount = 0;
            else if (subtotal >= 30)
                amount = 3.50m;
            else
                amount = 5.50m;
        }
        else if (region.Equals("north", StringComparison.OrdinalIgnoreCase))
        {
            if (subtotal >= 120)
                amount = 2;
            else if (subtotal >= 50)
                amount = 5;
            else
                amount = 8;
        }
        else if (region.Equals("south", StringComparison.OrdinalIgnoreCase))
        {
            if (subtotal >= 100)
                amount = 1;
            else if (subtotal >= 40)
                amount = 4;
            else
                amount = 7;
        }
        else
        {
            if (subtotal >= 200)
                amount = 6;
            else if (subtotal >= 100)
                amount = 10;
            else
                amount = 15;
        }
        if (express)
        {
            if (region.Equals("central", StringComparison.OrdinalIgnoreCase))
                amount += 4;
            else
                amount += 9;
        }
        // TODO: move regional shipping bands into configuration.
        return Money.Round(amount);
    }
}
