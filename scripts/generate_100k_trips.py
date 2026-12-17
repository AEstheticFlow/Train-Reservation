#!/usr/bin/env python3
"""
Fast, zero-dependency Python generator for 100,000 random RailOpt train trips.
Outputs a clean CSV file ready for high-speed C# SqlBulkCopy ingestion.
"""

import argparse
import csv
import os
import random
import time
from datetime import datetime, timedelta


TRAINS = ("RO-101", "RO-205", "RO-309", "RO-412")
ROUTES = ("CAI-ALX", "ALX-CAI", "CAI-ASY", "ASY-CAI")

# Weighted statuses: 96% Scheduled, 3% Delayed, 1% Cancelled
STATUS_POPULATION = ("Scheduled",) * 96 + ("Delayed",) * 3 + ("Cancelled",)


def parse_args() -> argparse.Namespace:
    default_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    default_out = os.path.join(default_root, "data", "railopt_100k_trips.csv")
    tomorrow = (datetime.now() + timedelta(days=1)).strftime("%Y-%m-%d")

    parser = argparse.ArgumentParser(description="Generate random RailOpt trips CSV.")
    parser.add_argument("--count", type=int, default=100_000, help="Number of trip rows to generate (default: 100000)")
    parser.add_argument("--output", type=str, default=default_out, help="Output CSV path")
    parser.add_argument("--days", type=int, default=365, help="Spread departures across N days (default: 365)")
    parser.add_argument("--seed", type=int, default=42, help="PRNG seed for reproducibility (default: 42)")
    parser.add_argument("--start-date", type=str, default=tomorrow, help="Start date YYYY-MM-DD (default: tomorrow)")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    if args.count <= 0:
        raise ValueError("--count must be positive")
    if args.days <= 0:
        raise ValueError("--days must be positive")

    start_dt = datetime.strptime(args.start_date, "%Y-%m-%d")
    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)

    rng = random.Random(args.seed)
    t0 = time.perf_counter()

    # Precompute departure minute offsets (05:00 to 23:30 in 5-minute increments)
    minute_slots = tuple(range(5 * 60, 23 * 60 + 35, 5))

    with open(args.output, mode="w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f)
        writer.writerow(["TrainNumber", "RouteCode", "DepartureDateTime", "BaseSpeedKmh", "Status"])

        rows = []
        batch_size = 10_000
        for i in range(args.count):
            train = TRAINS[rng.randrange(4)]
            route = ROUTES[rng.randrange(4)]
            day_offset = rng.randrange(args.days)
            minute_of_day = minute_slots[rng.randrange(len(minute_slots))]
            dep_dt = start_dt + timedelta(days=day_offset, minutes=minute_of_day)
            speed = f"{rng.uniform(85.0, 140.0):.2f}"
            status = STATUS_POPULATION[rng.randrange(100)]

            rows.append((train, route, dep_dt.strftime("%Y-%m-%d %H:%M:%S"), speed, status))
            if len(rows) >= batch_size:
                writer.writerows(rows)
                rows.clear()

        if rows:
            writer.writerows(rows)

    elapsed = time.perf_counter() - t0
    size_mb = os.path.getsize(args.output) / (1024 * 1024)
    print(f"Generated {args.count:,} trips -> {args.output} ({size_mb:.2f} MB) in {elapsed:.2f}s")


if __name__ == "__main__":
    main()
