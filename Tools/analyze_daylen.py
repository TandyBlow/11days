# -*- coding: utf-8 -*-
"""Summarize day-length experiment CSVs into one table.

Run: python -I Tools/analyze_daylen.py <csv> [<csv> ...]
"""
import csv
import os
import sys


def read(path):
    rows = list(csv.DictReader(open(path, encoding="utf-8", errors="ignore")))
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
    return {
        "file": os.path.basename(path),
        "day": last.get("day"),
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
        "day_len": last.get("day_duration"),
        "seed": last.get("seed"),
    }


def main():
    paths = sys.argv[1:]
    if not paths:
        base = "Acceptance_20261202/logs"
        paths = sorted(os.path.join(base, f) for f in os.listdir(base) if f.startswith("strategy_") and "daylen" in f)
    rows = [r for r in (read(p) for p in paths) if r]
    if not rows:
        print("no rows")
        return
    cols = list(rows[0].keys())
    widths = {c: max(len(c), max(len(str(r[c])) for r in rows)) for c in cols}
    print("  ".join(c.ljust(widths[c]) for c in cols))
    for r in rows:
        print("  ".join(str(r[c]).ljust(widths[c]) for c in cols))


if __name__ == "__main__":
    main()
