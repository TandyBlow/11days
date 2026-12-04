# -*- coding: utf-8 -*-
"""Summarize day-length experiment CSVs.

Modes:
  python -I Tools/analyze_daylen.py                 # final-row table for all daylen CSVs
  python -I Tools/analyze_daylen.py --days <csv>... # per-day income curve + deltas
"""
import csv
import os
import sys

BASE = "Acceptance_20261202/logs"


def rows_of(path):
    return list(csv.DictReader(open(path, encoding="utf-8", errors="ignore")))


def summary(path):
    rows = rows_of(path)
    if not rows:
        return None
    last = rows[-1]
    ending = ""
    for row in reversed(rows):
        if row.get("note", "").startswith("ENDING:"):
            ending = row["note"].split(":", 1)[1]
            break
    interactions = max((int(r.get("interactions") or 0) for r in rows), default=0)
    idle = max((float(r.get("idle_build_seconds") or 0) for r in rows), default=0)
    if "好结局" in ending:
        ending = "GOOD"
    elif "坏结局" in ending:
        ending = "BAD"
    elif "真结局" in ending:
        ending = "TRUE"
    return {
        "file": os.path.basename(path),
        "day_len": last.get("day_duration"),
        "seed": last.get("seed"),
        "ending": ending or "?",
        "money": last.get("money"),
        "goods": last.get("goods"),
        "pop": last.get("pop"),
        "houses": last.get("houses"),
        "shops": last.get("shops"),
        "farms": last.get("farms"),
        "trees": last.get("trees"),
        "placed": last.get("placed"),
        "interactions": interactions,
        "idle_s": f"{idle:.0f}",
        "rent": last.get("income_rent"),
        "shop_income": last.get("income_shop"),
        "trade": last.get("income_trade"),
        "spend": last.get("spend_build"),
        "food_short": last.get("food_short"),
        "coverage": last.get("coverage"),
    }


def print_table(paths):
    rows = [r for r in (summary(p) for p in paths) if r]
    if not rows:
        print("no rows")
        return
    cols = list(rows[0].keys())
    widths = {c: max(len(c), max(len(str(r[c])) for r in rows)) for c in cols}
    print("  ".join(c.ljust(widths[c]) for c in cols))
    for r in rows:
        print("  ".join(str(r[c]).ljust(widths[c]) for c in cols))


def print_days(path):
    rows = rows_of(path)
    prev = None
    print(f"== {os.path.basename(path)}")
    print("real_s day phase      money goods pop  rent   shop  trade  spend foodShort  d_rent d_shop d_trade")
    for r in rows:
        if r.get("action_type") not in ("day_start", "day_end", "summary", "ending"):
            continue
        cur = {k: int(float(r.get(k) or 0)) for k in ("income_rent", "income_shop", "income_trade", "spend_build")}
        d = {k: cur[k] - prev[k] for k in cur} if prev else {k: 0 for k in cur}
        print(f"{r['real_seconds']:>6} {r['day']:>3} {r['action_type']:<10} "
              f"{r['money']:>5} {r['goods']:>5} {r['pop']:>3} "
              f"{cur['income_rent']:>5} {cur['income_shop']:>6} {cur['income_trade']:>5} {cur['spend_build']:>6} "
              f"{r['food_short']:>9} {d['income_rent']:>6} {d['income_shop']:>6} {d['income_trade']:>6}")
        prev = cur


def main():
    args = sys.argv[1:]
    if args and args[0] == "--days":
        for p in args[1:]:
            print_days(p)
        return
    paths = args or sorted(
        os.path.join(BASE, f) for f in os.listdir(BASE)
        if f.startswith("strategy_") and "daylen" in f and f.endswith(".csv"))
    print_table(paths)


if __name__ == "__main__":
    main()
