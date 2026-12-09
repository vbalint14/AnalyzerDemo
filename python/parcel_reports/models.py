"""Validated, dependency-free models shared by the report commands."""

from dataclasses import dataclass
from datetime import datetime
from decimal import Decimal, InvalidOperation, ROUND_HALF_UP
import json
from pathlib import Path


def money(value):
    try:
        amount = Decimal(str(value))
        if not amount.is_finite():
            raise ValueError("Money must be finite.")
        return amount.quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)
    except (InvalidOperation, TypeError) as error:
        raise ValueError("Invalid money value.") from error


def positive_quantity(value):
    if isinstance(value, bool) or not isinstance(value, int) or value <= 0:
        raise ValueError("Quantity must be a positive integer.")
    return value


@dataclass(frozen=True)
class Line:
    sku: str
    name: str
    quantity: int
    unit_price: Decimal

    @property
    def gross_sales(self):
        return money(self.unit_price * self.quantity)

    @classmethod
    def from_mapping(cls, data):
        sku = str(data.get("sku", "")).strip()
        if not sku:
            raise ValueError("Missing line SKU.")
        price = money(data["unitPrice"])
        if price < 0:
            raise ValueError("Unit price cannot be negative.")
        return cls(sku, str(data.get("name", sku)),
                   positive_quantity(data["quantity"]), price)


@dataclass(frozen=True)
class Order:
    order_id: str
    customer: str
    region: str
    status: str
    created_at: datetime
    lines: tuple
    subtotal: Decimal
    discount: Decimal
    shipping: Decimal
    tax: Decimal
    total: Decimal

    @property
    def is_paid(self):
        return self.status in {"paid", "shipped"}

    @classmethod
    def from_mapping(cls, data):
        order_id = str(data.get("id", "")).strip()
        status = str(data.get("status", "")).lower()
        if not order_id:
            raise ValueError("Missing order ID.")
        if status not in {"pending", "paid", "shipped", "cancelled"}:
            raise ValueError(f"Unknown order status: {status}")
        created = datetime.fromisoformat(data["createdAt"].replace("Z", "+00:00"))
        if created.tzinfo is None:
            raise ValueError("Order timestamps must include a time zone.")
        lines = tuple(Line.from_mapping(line) for line in data.get("lines", []))
        if not lines:
            raise ValueError("An order must contain at least one line.")
        price = data["price"]
        subtotal, discount, shipping, tax, total = (
            money(price[key])
            for key in ("subtotal", "discount", "shipping", "tax", "total")
        )
        if min(subtotal, discount, shipping, tax, total) < 0 or discount > subtotal:
            raise ValueError("Invalid price breakdown.")
        if subtotal != money(sum(line.gross_sales for line in lines)):
            raise ValueError("Line totals do not match the subtotal.")
        if total != money(subtotal - discount + shipping + tax):
            raise ValueError("Order total does not match the price breakdown.")
        customer = data.get("customer", {})
        return cls(order_id, str(customer.get("name", "Unknown")),
                   str(customer.get("region", "unknown")).lower(), status,
                   created, lines, subtotal, discount, shipping, tax, total)


@dataclass(frozen=True)
class Stock:
    sku: str
    name: str
    on_hand: int
    reserved: int
    available: int
    reorder_point: int

    @classmethod
    def from_mapping(cls, data):
        keys = ("onHand", "reserved", "available", "reorderPoint")
        values = [data[key] for key in keys]
        if any(isinstance(value, bool) or not isinstance(value, int)
               or value < 0 for value in values):
            raise ValueError("Stock values must be non-negative integers.")
        on_hand, reserved, available, reorder = values
        if available != on_hand - reserved:
            raise ValueError("Inconsistent stock balance.")
        sku = str(data.get("sku", "")).strip()
        if not sku:
            raise ValueError("Missing stock SKU.")
        return cls(sku, str(data.get("name", sku)),
                   on_hand, reserved, available, reorder)


@dataclass(frozen=True)
class Bundle:
    exported_at: datetime
    orders: tuple
    stock: tuple


def read_bundle(path):
    data = json.loads(Path(path).read_text(encoding="utf-8-sig"),
                      parse_float=Decimal)
    if data.get("schemaVersion") != 1:
        raise ValueError("Unsupported export schema.")
    exported = datetime.fromisoformat(data["exportedAt"].replace("Z", "+00:00"))
    if exported.tzinfo is None:
        raise ValueError("Export timestamp must include a time zone.")
    orders = tuple(Order.from_mapping(item) for item in data.get("orders", []))
    stock = tuple(Stock.from_mapping(item) for item in data.get("stock", []))
    if len({order.order_id for order in orders}) != len(orders):
        raise ValueError("Duplicate order identifiers.")
    if len({item.sku for item in stock}) != len(stock):
        raise ValueError("Duplicate stock identifiers.")
    return Bundle(exported, orders, stock)
