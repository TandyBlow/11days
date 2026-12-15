# -*- coding: utf-8 -*-
"""Generate R53 baseline FreeBuild layouts and shot plan for the unmodified reference sprite."""
import json, math
from pathlib import Path
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "Tools/r53/layouts"
SHOTDIR = ROOT / "_simshots/r53/baseline"
POLY = np.array(json.load(open(ROOT / "_simshots/r52/audit/concept01_grass_polygon.json", encoding="utf-8"))["polygon_simplified_world"], dtype=float)
GW, GH, CS = 100, 130, 0.2
OX, OY = -4.10, -12.422
C45 = 0.70710678

def corner_world(gx, gy):
    lx = OX + gx * CS
    ly = OY + gy * CS
    return lx * C45 - ly * C45, (lx * C45 + ly * C45) * 0.5

def inside(px, py):
    ins = False; n = len(POLY)
    for k in range(n):
        x1, y1 = POLY[k]; x2, y2 = POLY[(k + 1) % n]
        if (y1 > py) != (y2 > py):
            xint = (x2 - x1) * (py - y1) / (y2 - y1) + x1
            if px < xint: ins = not ins
    return ins

VALID = np.zeros((GH, GW), bool)
for y in range(GH):
    for x in range(GW):
        px, py = corner_world(x + 0.5, y + 0.5)
        VALID[y, x] = inside(px, py)

def check_rect(sx, sy, w, h):
    if sx < 0 or sy < 0 or sx + w > GW or sy + h > GH: return False
    return bool(VALID[sy:sy+h, sx:sx+w].all())

def item(name, x, y, state=3, stock=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": state, "timer": 10.0,
            "stockCounter": stock, "cropType": 1, "constructionStage": -1, "rotation": 0}

def write_layout(name, items):
    seen = {}
    for it in items:
        nm = it["buildingName"]; x, y = it["gridX"], it["gridY"]
        size = 2 if nm == "Road_01" else (2 if nm == "Decoration_01" else (8 if nm in ("Decoration_02", "Decoration_03") else 4))
        if nm.startswith("r53_"): size = int(nm.split("_")[-1].split("x")[0])
        if not check_rect(x, y, size, size):
            raise SystemExit(f"layout {name}: {nm} at {x},{y} invalid/unbuildable")
        for yy in range(y, y + size):
            for xx in range(x, x + size):
                if (xx, yy) in seen:
                    raise SystemExit(f"layout {name}: overlap {nm} {x},{y} with {seen[(xx,yy)]} at {xx},{yy}")
                seen[(xx, yy)] = nm
    data = {"version": 1, "buildings": items}
    (OUT / (name + ".json")).write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    return (OUT / (name + ".json")).as_posix()

def single_origin(n):
    return 38 - n // 2, 50 - n // 2

def main():
    OUT.mkdir(parents=True, exist_ok=True); SHOTDIR.mkdir(parents=True, exist_ok=True)
    paths = {}
    # singles 4..8
    for n in (4, 5, 6, 7, 8):
        sx, sy = single_origin(n)
        name = f"r53_raw04_{n}x{n}_single"
        paths[name] = write_layout(name, [item(f"r53_raw04_{n}x{n}", sx, sy)])
    # row5 along road: road column x=40..41, houses to its +X side at x=42..49; 5 houses along +Y
    for n in (8, 6):
        items = []
        if n == 8:
            road_x = 40; house_x = 42; ys = [20, 28, 36, 44, 52]; road_ys = list(range(18, 62, 2))
        else:
            road_x = 40; house_x = 42; ys = [20 + 6 * k for k in range(5)]; road_ys = list(range(18, 50, 2))
        for ry in road_ys:
            items.append(item("Road_01", road_x, ry))
        for yy in ys:
            items.append(item(f"r53_raw04_{n}x{n}", house_x, yy))
        name = f"r53_raw04_{n}x{n}_row5"
        paths[name] = write_layout(name, items)
    # 3x3 dense
    for n in (8, 6):
        items = []
        start_x, start_y = 34, 34
        for gy in range(3):
            for gx in range(3):
                items.append(item(f"r53_raw04_{n}x{n}", start_x + gx * n, start_y + gy * n))
        name = f"r53_raw04_{n}x{n}_dense3x3"
        paths[name] = write_layout(name, items)

    shots = []
    def add(name, layout, ortho, cx, cy, grid=False, delay=0.5):
        shots.append({"name": name, "layout": paths[layout] if layout else "", "ortho": ortho, "camX": round(cx, 3), "camY": round(cy, 3), "grid": grid, "delay": delay, "progress": 0.25})
    for n in (4, 5, 6, 7, 8):
        sx, sy = single_origin(n)
        wx, wy = corner_world(sx + n / 2.0, sy + n / 2.0)
        cy = wy + (0.95 if n >= 6 else 0.7) * (n / 8.0)
        add(f"single_{n}x{n}", f"r53_raw04_{n}x{n}_single", 2.2, wx, cy, grid=True)
    # 8x8 single at normal/far distances for context
    sx, sy = single_origin(8); wx, wy = corner_world(sx + 4, sy + 4)
    add("single_8x8_normal", "r53_raw04_8x8_single", 4.4, wx, wy + 0.55)
    add("single_8x8_far", "r53_raw04_8x8_single", 10.5, 2.92, 0.69)
    # row5: camera center of house block
    for n in (8, 6):
        if n == 8:
            wx, wy = corner_world(42 + 4, 20 + 2.5 * 8)  # x center of house row, y middle of 5 houses
            ortho = 3.9
        else:
            wx, wy = corner_world(42 + 3, 20 + 2.5 * 6)
            ortho = 3.2
        add(f"row5_{n}x{n}", f"r53_raw04_{n}x{n}_row5", ortho, wx, wy + 0.45, grid=True)
    for n in (8, 6):
        span = 3 * n
        wx, wy = corner_world(34 + span / 2.0, 34 + span / 2.0)
        ortho = 4.2 if n == 8 else 3.3
        add(f"dense3x3_{n}x{n}", f"r53_raw04_{n}x{n}_dense3x3", ortho, wx, wy + 0.45, grid=True)
    plan = {"outDir": SHOTDIR.as_posix(), "shots": shots, "stopPlayWhenDone": True}
    (ROOT / "_simshots/r53/baseline/shotplan.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("layouts", len(paths), "shots", len(shots), "->", SHOTDIR)

if __name__ == "__main__":
    main()
