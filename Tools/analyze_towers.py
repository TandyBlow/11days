# -*- coding: utf-8 -*-
"""Summarize tower-plan runs: pre-battle buildings vs final, roles, coverage, ending."""
import csv
import glob
import os

BASE = "Acceptance_20261202/logs"


def parse(path):
    rows = list(csv.DictReader(open(path, encoding="utf-8", errors="ignore")))
    if not rows:
        return None
    pre = None
    for r in rows:
        if r.get("day") == "9" and r.get("action_type") == "day_end":
            pre = r
    if pre is None:
        for r in rows:
            if r.get("action_type") in ("day_end", "tick") and r.get("day") == "9":
                pre = r
    last = rows[-1]
    ending = ""
    for r in reversed(rows):
        if r.get("note", "").startswith("ENDING:"):
            ending = r["note"].split(":", 1)[1]
            break
    def n(r, k):
        return int(float(r.get(k) or 0)) if r else 0
    return {
        "file": os.path.basename(path),
        "ending": "GOOD" if "好结局" in ending else "BAD" if "坏结局" in ending else "TRUE" if "真结局" in ending else "?",
        "money": n(last, "money"),
        "pop": n(last, "pop"),
        "pre_houses": n(pre, "houses"), "pre_shops": n(pre, "shops"), "pre_trees": n(pre, "trees"),
        "end_houses": n(last, "houses"), "end_shops": n(last, "shops"), "end_trees": n(last, "trees"),
        "single": n(last, "tower_single"), "aoe": n(last, "tower_aoe"), "slow": n(last, "tower_slow"),
        "protect": n(last, "tower_protect"), "support": n(last, "tower_support"),
        "coverage": last.get("coverage"),
        "shop": n(last, "income_shop"), "rent": n(last, "income_rent"), "trade": n(last, "income_trade"),
    }


def main():
    paths = sorted(glob.glob(os.path.join(BASE, "strategy_defense_r25tower_*.csv")))
    rows = [r for r in (parse(p) for p in paths) if r]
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
