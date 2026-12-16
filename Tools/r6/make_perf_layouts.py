# -*- coding: utf-8 -*-
"""Build valid 10/26/51/75/120-building layouts (R59/R60) and identical R59/R6 perf plans."""
import json
import os
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PERF = ROOT / "_r6verify" / "perf"
LAY = PERF / "layouts"
FIX = ROOT / "_r6verify" / "fixtures" / "r59_layouts"
LAY.mkdir(parents=True, exist_ok=True)

GRID_ORIGIN = (-4.10, -12.422)
CELL = 0.2
SQRT2 = 2.0 ** 0.5


def load_sizes():
    sizes = {}
    for sub in ("R59", "R60"):
        d = ROOT / "Assets" / "Resources" / sub / "Buildings"
        for f in d.glob("*.asset"):
            txt = f.read_text(encoding="utf-8", errors="ignore")
            mw = re.search(r"^\s*width:\s*(\d+)", txt, re.M)
            mh = re.search(r"^\s*height:\s*(\d+)", txt, re.M)
            if mw and mh:
                sizes[f.stem] = (int(mw.group(1)), int(mh.group(1)))
    return sizes


SIZES = load_sizes()


def load_buildings(name):
    d = json.load(open(FIX / name, encoding="utf-8-sig"))
    return [b for b in d["buildings"] if b["buildingName"] in SIZES]


def corner(gx, gy):
    lx = GRID_ORIGIN[0] + CELL * gx
    ly = GRID_ORIGIN[1] + CELL * gy
    return (lx - ly) / SQRT2, (lx + ly) / SQRT2 * 0.5


def fit_cam(items, aspect=16 / 9, margin=1.08, up=1.2):
    xs, ys = [], []
    for it in items:
        w, h = SIZES[it["buildingName"]]
        x0, y0 = it["gridX"], it["gridY"]
        for gx, gy in ((x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)):
            wx, wy = corner(gx, gy)
            xs.append(wx); ys.append(wy)
    xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys)
    cx = (xmin + xmax) * 0.5
    ymax_e = ymax + up
    cy = (ymin + ymax_e) * 0.5
    ortho = max((xmax - xmin) * 0.5 / aspect, (ymax_e - ymin) * 0.5) * margin
    return round(cx, 4), round(cy, 4), round(max(ortho, 0.5), 4)


def square(it):
    w, h = SIZES[it["buildingName"]]
    if it.get("rotation", 0) == 1 and it["buildingName"] == "r59_color_terrace":
        w, h = h, w
    x, y = it["gridX"], it["gridY"]
    return x, y, x + w, y + h


def collides(a, b):
    ax0, ay0, ax1, ay1 = square(a)
    bx0, by0, bx1, by1 = square(b)
    return ax0 < bx1 and ax1 > bx0 and ay0 < by1 and ay1 > by0


def merge_valid(base, pools, need):
    chosen = list(base)
    for pool in pools:
        for it in pool:
            if len(chosen) >= need:
                break
            if any(collides(it, c) for c in chosen):
                continue
            chosen.append(dict(it))
        if len(chosen) >= need:
            break
    return chosen[:need]


def main():
    rd = load_buildings("residential_district.json")
    town = load_buildings("town_100.json")
    dense = load_buildings("dense_residential.json")
    mixed = load_buildings("mixed_commercial.json")
    garden = load_buildings("garden_district.json")
    town_core = [b for b in town if b["buildingName"].startswith(("r59_", "r60_"))]
    print("pools", len(rd), len(town_core), len(dense), len(mixed), len(garden))
    sets = {
        10: rd[:10],
        26: rd[:26],
        51: town_core[:51],
        75: town_core[:75],
    }
    random_pools = []
    for f in sorted(FIX.glob("random_*.json")):
        random_pools.append(load_buildings(f.name))
    extra = load_buildings("town_60_after.json") + load_buildings("street_side.json")
    sets[118] = merge_valid(town_core, [rd, dense, mixed, garden, extra] + random_pools, 120)
    plans = {}
    for build in ("r59", "r6"):
        plans[build] = {"outDir": str(PERF / (build + "_out")).replace("\\", "/"), "shots": [], "stopPlayWhenDone": True}
    for n in (10, 26, 51, 75, 118):
        items = {"version": 1, "buildings": sets[n]}
        lp = LAY / ("perf_%03d.json" % n)
        lp.write_text(json.dumps(items, ensure_ascii=False, indent=1), encoding="utf-8")
        cx, cy, ortho = fit_cam(items["buildings"])
        print(n, "count", len(items["buildings"]), "cam", cx, cy, ortho)
        for build in ("r59", "r6"):
            plans[build]["shots"].append({
                "name": "perf_%03d" % n, "layout": str(lp).replace("\\", "/"),
                "camX": cx, "camY": cy, "ortho": ortho, "scheme": "C", "endStyle": "round",
                "decorOff": False, "progress": 0.25, "delay": 0.7, "stallPad": "np", "perf": True,
            })
    for build in ("r59", "r6"):
        (PERF / ("plan_%s.json" % build)).write_text(json.dumps(plans[build], ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
