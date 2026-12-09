"""Order, product and inventory summaries; all financial values use Decimal."""

from collections import Counter, defaultdict
from datetime import timezone
from decimal import Decimal

from .models import money


def financial_summary(orders):
    counts = Counter(order.status for order in orders)
    paid = [order for order in orders if order.is_paid]
    pending = [order for order in orders if order.status == "pending"]
    return {
        "order_count": len(orders),
        "status_counts": dict(sorted(counts.items())),
        "paid_order_count": len(paid),
        "paid_revenue": money(sum(order.total for order in paid)),
        "pending_value": money(sum(order.total for order in pending)),
        "discounts": money(sum(order.discount for order in paid)),
        "shipping": money(sum(order.shipping for order in paid)),
        "tax": money(sum(order.tax for order in paid)),
        "average_paid_order": money(
            sum(order.total for order in paid) / len(paid)
        ) if paid else Decimal("0.00"),
    }


def daily_summary(orders):
    groups = defaultdict(list)
    for order in orders:
        day = order.created_at.astimezone(timezone.utc).date().isoformat()
        groups[day].append(order)
    rows = []
    for day, entries in sorted(groups.items()):
        paid = [order for order in entries if order.is_paid]
        rows.append({
            "day": day,
            "order_count": len(entries),
            "paid_order_count": len(paid),
            "revenue": money(sum(order.total for order in paid)),
        })
    return rows


def top_products(orders, limit=10):
    if limit <= 0:
        raise ValueError("Product limit must be positive.")
    groups = {}
    for order in orders:
        if not order.is_paid:
            continue
        for line in order.lines:
            entry = groups.setdefault(line.sku, {
                "sku": line.sku, "name": line.name,
                "quantity": 0, "gross_sales": Decimal("0.00"),
            })
            entry["quantity"] += line.quantity
            entry["gross_sales"] += line.gross_sales
    return sorted(groups.values(),
                  key=lambda row: (-row["gross_sales"], row["sku"]))[:limit]


def regional_summary(orders):
    groups = defaultdict(list)
    for order in orders:
        groups[order.region].append(order)
    rows = []
    for region, entries in sorted(groups.items()):
        paid = [order for order in entries if order.is_paid]
        rows.append({
            "region": region,
            "order_count": len(entries),
            "paid_order_count": len(paid),
            "revenue": money(sum(order.total for order in paid)),
            "cancelled": sum(order.status == "cancelled" for order in entries),
        })
    return rows


def stock_alerts(stock):
    alerts = []
    for item in stock:
        if item.available > item.reorder_point:
            continue
        severity = "critical" if item.available == 0 else "warning"
        recommended = max(item.reorder_point * 2 - item.available, 1)
        alerts.append({
            "sku": item.sku,
            "name": item.name,
            "available": item.available,
            "reserved": item.reserved,
            "severity": severity,
            "recommended_quantity": recommended,
        })
    return sorted(alerts, key=lambda row: (row["available"], row["sku"]))


def build_console_report(bundle, region=None, include_stock=True):
    # TODO: support a separate language for report headings.
    orders = list(bundle.orders)
    if region:
        orders = [order for order in orders if order.region == region.lower()]
    summary = financial_summary(orders)
    lines = []
    lines.append("PARCELDESK REPORT")
    lines.append("=" * 54)
    lines.append(f"Exported: {bundle.exported_at.isoformat()}")
    if region:
        lines.append(f"Region filter: {region.lower()}")
    else:
        lines.append("Region filter: all")
    lines.append("")
    lines.append(f"Orders: {summary['order_count']}")
    lines.append(f"Paid orders: {summary['paid_order_count']}")
    lines.append(f"Revenue: {summary['paid_revenue']:.2f}")
    lines.append(f"Pending value: {summary['pending_value']:.2f}")
    lines.append(f"Average paid order: {summary['average_paid_order']:.2f}")
    lines.append(f"Discounts: {summary['discounts']:.2f}")
    lines.append(f"Tax: {summary['tax']:.2f}")
    lines.append(f"Shipping: {summary['shipping']:.2f}")
    lines.append("")
    lines.append("STATUS")
    for status, count in summary["status_counts"].items():
        lines.append(f"  {status:<12} {count:>4}")
    if not orders:
        lines.append("  No orders match the selection.")
    lines.append("")
    lines.append("DAILY REVENUE (UTC)")
    for row in daily_summary(orders):
        lines.append(f"  {row['day']}  {row['revenue']:>10.2f}")
    lines.append("")
    lines.append("TOP PRODUCTS (gross line sales before discounts and tax)")
    products = top_products(orders, 5)
    if products:
        for item in products:
            lines.append(
                f"  {item['sku']:<10} {item['quantity']:>4} units"
                f"  {item['gross_sales']:>10.2f}"
            )
    else:
        lines.append("  No paid product sales.")
    if include_stock:
        lines.append("")
        lines.append("STOCK ALERTS (whole warehouse)")
        alerts = stock_alerts(bundle.stock)
        if alerts:
            for alert in alerts:
                lines.append(
                    f"  {alert['sku']}: {alert['severity']}, "
                    f"available={alert['available']}, "
                    f"restock={alert['recommended_quantity']}"
                )
        else:
            lines.append("  All products are above their reorder point.")
    lines.append("")
    lines.append("Cancelled orders are excluded from financial totals.")
    return "\n".join(lines)
