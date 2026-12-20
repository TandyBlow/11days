# -*- coding: utf-8 -*-
"""R8: Day-9 coverage audit from town_report_management.json (or R7 baseline reports)."""
import json
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
MAP_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
CFG_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R61_PATH = os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")
FX, FY, FW, FH = 27, 52, 8, 8
INTERIOR_OFFSETS = [(4, 0), (2, 1), (3, 1), (4, 1), (5, 1), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2),
                    (0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (0, 4), (1, 4), (2, 4), (3, 4), (1, 5), (2, 5)]
INTERIOR = set((FX + dx, FY + dy) for dx, dy in INTERIOR_OFFSETS)
PLAZA = set((x, y) for x in range(FX, FX + FW) for y in range(FY, FY + FH))
FISH = {"fishery"}


def load_map():
    m = json.load(open(MAP_PATH, encoding="utf-8-sig"))
    w, h = m["w"], m["h"]
    cells = [0] * (w * h)
    p = 0
    for code, n in m["rle"]:
        for _ in range(int(n)):
            cells[p] = int(code)
            p += 1
    return w, h, [[cells[y * w + x] for x in range(w)] for y in range(h)]


def load_cfg():
    c = json.load(open(CFG_PATH, encoding="utf-8-sig"))
    defs = {b["id"]: dict(b) for b in c["buildings"]}
    r61 = json.load(open(R61_PATH, encoding="utf-8-sig"))
    for e in r61["entries"]:
        defs[e["id"]] = {"id": e["id"], "cat": "scenery", "w": e["w"], "h": e["h"], "price": e["price"],
                         "swap_footprint": bool(e.get("swap_footprint")), "r61": True}
    return c, defs


def audit(report_path, w, h, grid, defs):
    rep = json.load(open(report_path, encoding="utf-8-sig"))
    land = sum(1 for y in range(h) for x in range(w) if grid[y][x] == 0)
    buildable = land - len(INTERIOR)
    seen = {}
    cats = Counter()
    counts = Counter()
    per_bid_cells = Counter()
    fishery_land = 0
    for b in rep.get("buildings", []):
        bid = b["bid"]
        if bid == "fountain":
            continue
        x, y = int(b["x"]), int(b["y"])
        ww, hh = int(b.get("w", 0)), int(b.get("h", 0))
        if ww <= 0 or hh <= 0:
            ww, hh = int(b.get("footprint_w", 2)), int(b.get("footprint_h", 2))
        counts[bid] += 1
        d = defs.get(bid, {})
        cat = b.get("cat") or d.get("cat", "?")
        if cat == "road" or bid == "road":
            cat = "road"
        elif bid in FISH:
            cat = "production_water"
        elif cat == "production":
            cat = "farmland"
        for yy in range(y, y + hh):
            for xx in range(x, x + ww):
                if not (0 <= xx < w and 0 <= yy < h):
                    continue
                if grid[yy][xx] != 0:
                    if cat == "production_water":
                        fishery_land += 0
                    continue
                if (xx, yy) in INTERIOR:
                    continue
                if (xx, yy) in seen:
                    continue
                seen[(xx, yy)] = cat
                cats[cat] += 1
                per_bid_cells[bid] += 1
    covered = len(seen)
    plaza_empty = sum(1 for c in PLAZA if c not in INTERIOR and c not in seen)
    out = {
        "report": report_path,
        "town": rep.get("town"), "day": rep.get("day"), "day_timer": rep.get("day_timer"),
        "elapsed_s": rep.get("elapsed_s"),
        "land": land, "fountain_interior": len(INTERIOR), "effective_buildable": buildable,
        "covered_land": covered, "coverage_pct": round(100.0 * covered / buildable, 1),
        "by_cat": dict(cats),
        "remaining_empty": buildable - covered,
        "plaza_8x8_empty_cells": plaza_empty,
        "other_whitespace": buildable - covered - plaza_empty,
        "building_count": sum(counts.values()),
        "road_tiles": counts.get("road", 0),
        "counts_bid": dict(sorted(counts.items())),
        "cells_bid": dict(sorted(per_bid_cells.items())),
        "engine": rep.get("engine"),
        "actions": len(rep.get("action_log", [])),
        "actions_ok": sum(1 for a in rep.get("action_log", []) if a.get("ok")),
        "counts_category": rep.get("counts_category"),
    }
    return out


def main():
    w, h, grid = load_map()
    cfg, defs = load_cfg()
    args = sys.argv[1:]
    if not args:
        print("usage: audit_final.py name=path [name=path ...]")
        return
    res = {}
    for a in args:
        name, path = a.split("=", 1)
        res[name] = audit(path, w, h, grid, defs)
        r = res[name]
        print("== %-10s cov %5d/%d = %4.1f%%  cats %s  remain %d (plaza %d, other %d)  bld %d road %d actions %d/%d" % (
            name, r["covered_land"], r["effective_buildable"], r["coverage_pct"], r["by_cat"],
            r["remaining_empty"], r["plaza_8x8_empty_cells"], r["other_whitespace"],
            r["building_count"], r["road_tiles"], r["actions_ok"], r["actions"]))
    outp = os.path.join(ROOT, "docs", "r8", "audit_final.json")
    with open(outp, "w", encoding="utf-8") as f:
        json.dump(res, f, ensure_ascii=False, indent=1)
    print("written", outp)


if __name__ == "__main__":
    main()
