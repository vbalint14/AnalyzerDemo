"""Command-line entry point for reports and CSV exports."""

import argparse
import csv
from decimal import Decimal
import json
from pathlib import Path
import sys

from .models import read_bundle
from .reporting import (
    build_console_report,
    daily_summary,
    financial_summary,
    regional_summary,
    stock_alerts,
    top_products,
)


def spreadsheet_value(value):
    text = str(value)
    if isinstance(value, str) and text.startswith(("=", "+", "-", "@")):
        return "'" + text
    return text


def write_csv(path, rows, columns):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=columns)
        writer.writeheader()
        for row in rows:
            writer.writerow({
                key: spreadsheet_value(row[key])
                for key in columns
            })


def json_value(value):
    if isinstance(value, Decimal):
        return str(value)
    raise TypeError(f"Cannot serialize {type(value).__name__}.")


def create_parser():
    parser = argparse.ArgumentParser(
        description="Summarize a ParcelDesk order export."
    )
    parser.add_argument("input", help="Path to orders.json")
    parser.add_argument("--region", help="Filter orders by delivery region")
    parser.add_argument("--json", action="store_true", help="Print JSON summary")
    parser.add_argument("--csv-dir", type=Path, help="Write CSV reports here")
    parser.add_argument("--no-stock", action="store_true",
                        help="Hide the warehouse section of the text report")
    return parser


def main(argv=None):
    args = create_parser().parse_args(argv)
    try:
        bundle = read_bundle(args.input)
        orders = list(bundle.orders)
        if args.region:
            orders = [order for order in orders
                      if order.region == args.region.lower()]
        if args.json:
            result = {
                "financial": financial_summary(orders),
                "daily": daily_summary(orders),
                "regions": regional_summary(orders),
                "products": top_products(orders),
                "stock_alerts": stock_alerts(bundle.stock),
            }
            print(json.dumps(result, indent=2, default=json_value))
        else:
            print(build_console_report(
                bundle, args.region, include_stock=not args.no_stock
            ))
        if args.csv_dir:
            write_csv(args.csv_dir / "daily.csv", daily_summary(orders),
                      ["day", "order_count", "paid_order_count", "revenue"])
            write_csv(args.csv_dir / "products.csv", top_products(orders),
                      ["sku", "name", "quantity", "gross_sales"])
            write_csv(args.csv_dir / "regions.csv", regional_summary(orders),
                      ["region", "order_count", "paid_order_count",
                       "revenue", "cancelled"])
        return 0
    except (OSError, ValueError, KeyError, TypeError) as error:
        print(f"Cannot build report: {error}", file=sys.stderr)
        return 1
