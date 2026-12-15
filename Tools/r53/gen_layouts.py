# -*- coding: utf-8 -*-
"""Generate FreeBuild layouts + shot plan for an R53 sprite variant prefix (e.g. raw04, warp04)."""
import json, sys
from pathlib import Path
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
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

SIZES = {"Road_01": 2, "Decoration_01": 2, "Decoration_02": 8, "Decoration_03": 8, "Decoration_04": 4,
         "Resident_01": 4, "Resident_02": 4, "Resident_03": 4, "Resident_04": 4, "Resident_05": 4, "Resident_06": 4,
         "Commercial_01": 4, "Commercial_02": 4, "Commercial_03": 4, "FarmLand_01": 4}


def size_of(nm):
    if nm.startswith("r53_"):
        return int(nm.split("_")[-1].split("x")[0])
    return SIZES[nm]


def check_rect(sx, sy, w, h):
    if sx < 0 or sy < 0 or sx + w > GW or sy + h > GH: return False
    return bool(VALID[sy:sy + h, sx:sx + w].all())


def item(name, x, y, state=3, stock=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": state, "timer": 10.0,
            "stockCounter": stock, "cropType": 1, "constructionStage": -1, "rotation": 0}


def main():
    prefix = sys.argv[1]
    out_dir = ROOT / "_simshots/r53" / prefix.split("_")[-1]
    layouts = out_dir / "layouts"
    layouts.mkdir(parents=True, exist_ok=True)
    paths = {}
    errors = []

    def write_layout(name, items):
        seen = {}
        for it in items:
            nm = it["buildingName"]; x, y = it["gridX"], it["gridY"]
            sz = size_of(nm)
            if not check_rect(x, y, sz, sz):
                errors.append(f"{name}: {nm} at {x},{y} invalid/unbuildable"); continue
            for yy in range(y, y + sz):
                for xx in range(x, x + sz):
                    if (xx, yy) in seen:
                        errors.append(f"{name}: overlap {nm} {x},{y} with {seen[(xx, yy)]} at {xx},{yy}")
                    seen[(xx, yy)] = nm
        (layouts / (name + ".json")).write_text(json.dumps({"version": 1, "buildings": items}, ensure_ascii=False, indent=1), encoding="utf-8")
        return (layouts / (name + ".json")).as_posix()

    def single_origin(n):
        return 38 - n // 2, 50 - n // 2

    for n in (4, 5, 6, 7, 8):
        sx, sy = single_origin(n)
        paths[f"s{n}"] = write_layout(f"{prefix}_{n}x{n}_single", [item(f"{prefix}_{n}x{n}", sx, sy)])

    for n in (8, 6):
        items = []
        if n == 8:
            road_x, house_x, ys, road_ys = 40, 42, [20, 28, 36, 44, 52], list(range(18, 62, 2))
        else:
            road_x, house_x, ys, road_ys = 40, 42, [20 + 6 * k for k in range(5)], list(range(18, 50, 2))
        for ry in road_ys:
            items.append(item("Road_01", road_x, ry))
        for yy in ys:
            items.append(item(f"{prefix}_{n}x{n}", house_x, yy))
        paths[f"row{n}"] = write_layout(f"{prefix}_{n}x{n}_row5", items)

    for n in (8, 6):
        items = [item(f"{prefix}_{n}x{n}", 34 + gx * n, 34 + gy * n) for gy in range(3) for gx in range(3)]
        paths[f"dense{n}"] = write_layout(f"{prefix}_{n}x{n}_dense3x3", items)

    # entrance to road: 8x8 house at (42,38), road column at x=40..41 y=34..47
    items = [item("Road_01", 40, ry) for ry in range(34, 48, 2)]
    items.append(item(f"{prefix}_8x8", 42, 38))
    paths["entr8"] = write_layout(f"{prefix}_8x8_entrance", items)

    # mixed block: road + 2 R53 houses + existing town houses, fountain, trees
    if errors:
        print("layout errors:", errors)
    mix = [item("Road_01", 32, ry) for ry in range(24, 50, 2)]
    mix += [
        item(f"{prefix}_8x8", 34, 26), item(f"{prefix}_6x6", 34, 36),
        item("Decoration_02", 44, 26),
        item("Resident_03", 44, 36), item("Commercial_02", 48, 36),
        item("Decoration_01", 42, 42), item("Decoration_01", 52, 42),
        item("Decoration_01", 34, 44), item("Decoration_01", 38, 48),
        item("Road_01", 30, 50), item("Road_01", 32, 50), item("Road_01", 34, 50), item("Road_01", 36, 50),
    ]
    paths["mix"] = write_layout(f"{prefix}_mixed", mix)
    if errors:
        print("layout errors after mix:", errors)

    shots = []

    def add(name, layout, ortho, cx, cy, grid=False, delay=0.5):
        shots.append({"name": name, "layout": paths[layout] if layout else "", "ortho": ortho,
                      "camX": round(cx, 3), "camY": round(cy, 3), "grid": grid, "delay": delay, "progress": 0.25})

    for n in (4, 5, 6, 7, 8):
        sx, sy = single_origin(n)
        wx, wy = corner_world(sx + n / 2.0, sy + n / 2.0)
        cy = wy + (0.95 if n >= 6 else 0.7) * (n / 8.0)
        add(f"single_{n}x{n}", f"s{n}", 2.2, wx, cy, grid=True)
    sx, sy = single_origin(8); wx, wy = corner_world(sx + 4, sy + 4)
    add("single_8x8_normal", "s8", 4.4, wx, wy + 0.55)
    add("single_8x8_far", "s8", 10.5, 2.92, 0.69)
    for n, ortho in ((8, 3.9), (6, 3.2)):
        wy_mid = 20 + 2.5 * n
        wx, wy = corner_world(42 + n / 2.0, wy_mid)
        add(f"row5_{n}x{n}", f"row{n}", ortho, wx, wy + 0.45, grid=True)
    for n, ortho in ((8, 4.2), (6, 3.3)):
        wx, wy = corner_world(34 + 1.5 * n, 34 + 1.5 * n)
        add(f"dense3x3_{n}x{n}", f"dense{n}", ortho, wx, wy + 0.45, grid=True)
    gx, gy = corner_world(42.0, 43.0)
    add("entrance_8x8", "entr8", 1.7, gx + 0.15, gy - 0.25)
    mx, my = corner_world(42.0, 36.0)
    add("mixed", "mix", 4.3, mx, my + 0.45, grid=True)

    plan = {"outDir": out_dir.as_posix(), "shots": shots, "stopPlayWhenDone": True}
    (out_dir / "shotplan.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("prefix", prefix, "layouts", len(paths), "shots", len(shots), "errors", len(errors))


if __name__ == "__main__":
    main()
