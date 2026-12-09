"""Tests for validation, accounting boundaries and the public CLI."""
# Push test before Demo
# Push test before Demo 2
# Push test before Demo 2asdasd

from contextlib import redirect_stderr, redirect_stdout
from decimal import Decimal
import io
import json
from pathlib import Path
import tempfile
import unittest

from parcel_reports.cli import main, spreadsheet_value, write_csv
from parcel_reports.models import Line, Order, Stock, money, read_bundle
from parcel_reports.reporting import (
    daily_summary,
    financial_summary,
    regional_summary,
    stock_alerts,
    top_products,
)


def order_data(identifier="ORD-1", status="paid", region="central"):
    return {
        "id": identifier,
        "customer": {"name": "Example", "region": region},
        "status": status,
        "createdAt": "2026-12-01T10:00:00+00:00",
        "lines": [{"sku": "NOTE", "name": "Notebook",
                   "quantity": 1, "unitPrice": 10}],
        "price": {"subtotal": 10, "discount": 0,
                  "shipping": 2, "tax": 2, "total": 14},
    }


class ReportTests(unittest.TestCase):
    def test_rounding_uses_decimal_half_up(self):
        self.assertEqual(money("1.005"), Decimal("1.01"))
        with self.assertRaises(ValueError):
            money("NaN")

    def test_cancelled_and_pending_orders_are_not_revenue(self):
        orders = [Order.from_mapping(order_data(str(index), status))
                  for index, status in enumerate(
                      ["paid", "shipped", "pending", "cancelled"])]
        result = financial_summary(orders)
        self.assertEqual(result["paid_revenue"], Decimal("28.00"))
        self.assertEqual(result["pending_value"], Decimal("14.00"))
        self.assertEqual(result["paid_order_count"], 2)

    def test_empty_financial_report_has_no_division_by_zero(self):
        result = financial_summary([])
        self.assertEqual(result["average_paid_order"], Decimal("0.00"))
        self.assertEqual(result["order_count"], 0)

    def test_invalid_line_quantities_are_rejected(self):
        for quantity in [0, -1, 1.5, True]:
            with self.subTest(quantity=quantity), self.assertRaises(ValueError):
                Line.from_mapping({"sku": "NOTE", "unitPrice": 10,
                                   "quantity": quantity})

    def test_inconsistent_price_is_rejected(self):
        data = order_data()
        data["price"]["total"] = 15
        with self.assertRaises(ValueError):
            Order.from_mapping(data)

    def test_unknown_status_is_rejected(self):
        with self.assertRaises(ValueError):
            Order.from_mapping(order_data(status="lost"))

    def test_naive_timestamps_are_rejected(self):
        data = order_data()
        data["createdAt"] = "2026-12-01T10:00:00"
        with self.assertRaises(ValueError):
            Order.from_mapping(data)

    def test_daily_report_groups_by_utc_calendar_day(self):
        data = order_data()
        data["createdAt"] = "2026-12-01T00:30:00+02:00"
        rows = daily_summary([Order.from_mapping(data)])
        self.assertEqual(rows[0]["day"], "2026-11-30")

    def test_top_products_include_only_paid_sales(self):
        paid = Order.from_mapping(order_data())
        pending = Order.from_mapping(order_data("ORD-2", "pending"))
        rows = top_products([paid, pending])
        self.assertEqual(rows[0]["quantity"], 1)
        self.assertEqual(rows[0]["gross_sales"], Decimal("10.00"))

    def test_stock_alerts_distinguish_zero_stock(self):
        stock = [Stock("A", "A", 0, 0, 0, 5),
                 Stock("B", "B", 3, 0, 3, 5),
                 Stock("C", "C", 10, 0, 10, 5)]
        alerts = stock_alerts(stock)
        self.assertEqual([row["severity"] for row in alerts],
                         ["critical", "warning"])

    def test_stock_model_rejects_impossible_reservations(self):
        with self.assertRaises(ValueError):
            Stock.from_mapping({"sku": "A", "onHand": 2, "reserved": 3,
                                "available": 0, "reorderPoint": 1})

    def test_regional_totals_keep_cancelled_order_counts(self):
        orders = [Order.from_mapping(order_data("A", "paid", "north")),
                  Order.from_mapping(order_data("B", "cancelled", "north"))]
        row = regional_summary(orders)[0]
        self.assertEqual(row["cancelled"], 1)
        self.assertEqual(row["revenue"], Decimal("14.00"))

    def test_csv_text_cannot_start_a_spreadsheet_formula(self):
        self.assertEqual(spreadsheet_value("=SUM(A1:A2)"), "'=SUM(A1:A2)")
        self.assertEqual(spreadsheet_value(Decimal("2.50")), "2.50")

    def test_export_validation_and_cli_csv_output(self):
        with tempfile.TemporaryDirectory() as folder:
            source = Path(folder) / "orders.json"
            source.write_text(json.dumps({
                "schemaVersion": 1,
                "exportedAt": "2026-12-01T10:00:00Z",
                "orders": [order_data()],
                "stock": [],
            }), encoding="utf-8")
            self.assertEqual(len(read_bundle(source).orders), 1)
            output = io.StringIO()
            target = Path(folder) / "csv"
            with redirect_stdout(output):
                result = main([str(source), "--json", "--csv-dir", str(target)])
            self.assertEqual(result, 0)
            self.assertEqual(json.loads(output.getvalue())["financial"]["paid_revenue"],
                             "14.00")
            self.assertEqual(len(list(target.glob("*.csv"))), 3)
            payload = json.loads(source.read_text())
            payload["orders"].append(order_data())
            source.write_text(json.dumps(payload), encoding="utf-8")
            with self.assertRaises(ValueError):
                read_bundle(source)

    def test_missing_input_returns_a_readable_cli_error(self):
        with tempfile.TemporaryDirectory() as folder:
            error = io.StringIO()
            with redirect_stderr(error):
                result = main([str(Path(folder) / "missing.json")])
            self.assertEqual(result, 1)
            self.assertIn("Cannot build report", error.getvalue())

    def test_empty_csv_keeps_its_headers(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "empty.csv"
            write_csv(path, [], ["sku", "quantity"])
            self.assertEqual(path.read_text(encoding="utf-8-sig").strip(),
                             "sku,quantity")


if __name__ == "__main__":
    unittest.main()
