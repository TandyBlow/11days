# -*- coding: utf-8 -*-
"""R8 baseline audit: buildable area, footprints, current Day-9 town coverage."""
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
        defs[e["id"]] = {"id": e["id"], "name": e["name"], "cat": "scenery", "day": e.get("unlock_day", 1),
                         "w": e["w"], "h": e["h"], "cost": e["price"], "swap_footprint": bool(e.get("swap_footprint")),
                         "r61": True}
    return c, defs


def fp(defs, bid, rot=0):
    d = defs[bid]
    if d.get("swap_footprint") and (rot & 1):
        return d["h"], d["w"]
    return d["w"], d["h"]


def main():
    w, h, grid = load_map()
    cfg, defs = load_cfg()
    land = sum(1 for y in range(h) for x in range(w) if grid[y][x] == 0)
    counts = Counter(grid[y][x] for y in range(h) for x in range(w))
    print("=== MAP ===")
    print(f"grid {w}x{h}={w*h}  codes {dict(counts)}  LAND={land}")
    print(f"fountain origin ({FX},{FY}) 8x8  interior={len(INTERIOR)}  boundary={64-len(INTERIOR)}")
    print(f"effective buildable = LAND - interior = {land-len(INTERIOR)}")
    # land distribution
    for lo, hi in ((0, 39), (40, 59), (60, 75), (76, 97), (98, 129)):
        n = sum(1 for y in range(lo, hi + 1) for x in range(w) if grid[y][x] == 0)
        print(f"  land y {lo}-{hi}: {n}")
    xs = [x for y in range(h) for x in range(w) if grid[y][x] == 0]
    ys = [y for y in range(h) for x in range(w) if grid[y][x] == 0]
    print(f"  land bbox x {min(xs)}..{max(xs)} y {min(ys)}..{max(ys)}")
    # 2x2 road grid alignment: cells with x even,y even where all 4 are LAND
    align = sum(1 for y in range(0, h - 1, 2) for x in range(0, w - 1, 2)
                if all(grid[y + dy][x + dx] == 0 for dx in range(2) for dy in range(2)))
    print(f"  2x2 all-LAND blocks (even-aligned): {align} -> {align*4} cells")

    print("\n=== BUILDING FOOTPRINTS / COSTS ===")
    print(f"{'id':20s} {'cat':10s} {'day':>3s} {'w':>2s} {'h':>2s} {'area':>4s} {'cost':>6s} {'cost/area':>9s}  traits")
    total_area = 0
    for bid, d in defs.items():
        if bid.startswith("r61_"):
            continue
        area = d["w"] * d["h"]
        traits = []
        for k in ("pop", "income", "price", "sales", "dist", "out", "cycle", "first_cycle", "gift", "ng_only",
                  "shallow_ok", "limit", "scenery_value", "radius", "fast_build", "no_life"):
            v = d.get(k)
            if v not in (None, 0, 0.0, False, ""):
                traits.append(f"{k}={v}")
        print(f"{bid:20s} {d['cat']:10s} {d['day']:>3d} {d['w']:>2d} {d['h']:>2d} {area:>4d} {d['cost']:>6.0f} {d['cost']/max(1,area):>9.2f}  {' '.join(traits)}")
    print("\n=== R61 DECOR ===")
    n = 0
    for bid, d in defs.items():
        if bid.startswith("r61_"):
            n += 1
            print(f"{bid:24s} day{d['day']} {d['w']}x{d['h']} area {d['w']*d['h']:2d} price {d['cost']:4.0f} swap={d.get('swap_footprint')}")
    print("r61 count", n)

    print("\n=== RULES ===")
    for k, v in cfg["rules"].items():
        print(f"  {k} = {v}")
    print("crops:", cfg["crops"])

    # current R7 town coverage from reports (optional arg)
    if len(sys.argv) > 1:
        print("\n=== R7 TOWN COVERAGE ===")
        for path in sys.argv[1:]:
            r = json.load(open(path, encoding="utf-8-sig"))
            occ = set()
            cats = Counter()
            for b in r.get("buildings", []):
                bid = b["bid"]; x = b["x"]; y = b["y"]; bw = b["w"]; bh = b["h"]
                if bid == "fountain":
                    occ |= INTERIOR
                    cats["fountain"] += len(INTERIOR)
                    continue
                cat = b.get("cat", defs.get(bid, {}).get("cat", "?"))
                cells = [(x + dx, y + dy) for dx in range(bw) for dy in range(bh)]
                new = [c for c in cells if c not in occ]
                occ.update(cells)
                cats[cat] += len(cells)
            used = sum(v for k, v in cats.items() if k != "fountain")
            print(f"{os.path.basename(os.path.dirname(path))}/{os.path.basename(path)}: used={used} "
                  f"({used/(land-len(INTERIOR))*100:.1f}% of {land-len(INTERIOR)}) cats={dict(cats)} pop={r.get('engine',{}).get('pop')}")
    # save ascii map of LAND to txt for reference
    out = os.path.join(HERE, "map_land.txt")
    with open(out, "w", encoding="utf-8") as f:
        for y in range(h - 1, -1, -1):
            f.write(f"{y:3d} " + "".join("." if grid[y][x] == 0 else ("~" if grid[y][x] == 1 else (" " if grid[y][x] == 2 else "#")) for x in range(w)) + "\n")
    print("map written", out)


if __name__ == "__main__":
    main()
