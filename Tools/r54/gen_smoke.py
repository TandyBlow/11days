# -*- coding: utf-8 -*-
"""R54 layout helpers + smoke street plan."""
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
    ins = False
    n = len(POLY)
    for k in range(n):
        x1, y1 = POLY[k]
        x2, y2 = POLY[(k + 1) % n]
        if (y1 > py) != (y2 > py):
            xint = (x2 - x1) * (py - y1) / (y2 - y1) + x1
            if px < xint:
                ins = not ins
    return ins


VALID = np.zeros((GH, GW), bool)
for y in range(GH):
    for x in range(GW):
        px, py = corner_world(x + 0.5, y + 0.5)
        VALID[y, x] = inside(px, py)

SIZES = {
    "Road_01": (2, 2),
    "r54_blue_house_6x6": (6, 6), "r54_green_house_6x6": (6, 6),
    "r54_garden_house_8x8": (8, 8), "r54_bakery_6x6": (6, 6),
    "r54_tree_small_1x1": (1, 1), "r54_tree_medium_2x2": (2, 2), "r54_tree_large_3x3": (3, 3),
    "r54_raw_blue_house_6x6": (6, 6), "r54_raw_green_house_6x6": (6, 6),
    "r54_raw_garden_house_8x8": (8, 8), "r54_raw_bakery_6x6": (6, 6),
    "r53_warp04_6x6": (6, 6), "r53_warp04_8x8": (8, 8),
}

# existing R52 building footprints used in mixed streets
SIZES.update({
    "Resident_01": (4, 4), "Resident_02": (4, 4), "Resident_03": (4, 4), "Resident_04": (4, 4),
    "Resident_05": (4, 4), "Resident_06": (4, 4),
    "Commercial_01": (4, 4), "Commercial_02": (4, 4), "Commercial_03": (4, 4), "Commercial_04": (4, 4),
    "Commercial_05": (4, 4), "Commercial_06": (4, 4),
    "Decoration_01": (2, 2), "Decoration_02": (8, 8), "Decoration_03": (8, 8), "Decoration_04": (4, 4),
    "FarmLand_01": (4, 4),
})


def item(name, x, y, state=3, stock=0):
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": state, "timer": 10.0,
            "stockCounter": stock, "cropType": 1, "constructionStage": -1, "rotation": 0}


def validate(name, items):
    errors = []
    seen = {}
    for it in items:
        nm = it["buildingName"]; x, y = it["gridX"], it["gridY"]
        w, h = SIZES[nm]
        if x < 0 or y < 0 or x + w > GW or y + h > GH or not VALID[y:y + h, x:x + w].all():
            errors.append(f"{name}: {nm} at {x},{y} invalid/unbuildable")
            continue
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                if (xx, yy) in seen:
                    errors.append(f"{name}: overlap {nm} {x},{y} with {seen[(xx, yy)]}")
                seen[(xx, yy)] = f"{nm}@{x},{y}"
    return errors


def write_layout(layouts_dir, name, items):
    layouts_dir.mkdir(parents=True, exist_ok=True)
    errs = validate(name, items)
    if errs:
        print("LAYOUT ERRORS:", errs)
    p = layouts_dir / (name + ".json")
    p.write_text(json.dumps({"version": 1, "buildings": items}, ensure_ascii=False, indent=1), encoding="utf-8")
    return p.as_posix()


def add_shot(shots, name, layout, ortho, cx, cy, grid=False, oldRoad=False, delay=0.55, progress=0.25):
    shots.append({"name": name, "layout": layout, "ortho": ortho, "camX": round(cx, 3), "camY": round(cy, 3),
                  "grid": grid, "oldRoad": oldRoad, "delay": delay, "progress": progress})


def main():
    out = ROOT / "_simshots/r54/smoke"
    layouts = out / "layouts"
    out.mkdir(parents=True, exist_ok=True)
    road = [item("Road_01", 40, y) for y in range(16, 64, 2)]
    branch = [item("Road_01", x, 42) for x in range(30, 40, 2)]
    items = road + branch + [
        item("r54_blue_house_6x6", 42, 34),
        item("r54_green_house_6x6", 42, 46),
        item("r54_garden_house_8x8", 50, 34),
        item("r54_bakery_6x6", 42, 24),
        item("r53_warp04_6x6", 42, 18),
        item("r53_warp04_8x8", 42, 54),
        item("r54_tree_medium_2x2", 42, 44),
        item("r54_tree_large_3x3", 50, 44),
        item("r54_tree_small_1x1", 48, 44),
        item("r54_tree_small_1x1", 49, 45),
        item("r54_tree_medium_2x2", 34, 44),
        item("r54_tree_large_3x3", 30, 36),
    ]
    lay = write_layout(layouts, "smoke_street", items)
    shots = []
    wx, wy = corner_world(45.5, 38.5)
    add_shot(shots, "smoke_close", lay, 2.2, wx, wy + 0.55, grid=True)
    wx, wy = corner_world(44.0, 40.0)
    add_shot(shots, "smoke_normal", lay, 4.6, wx, wy + 0.5)
    add_shot(shots, "smoke_far", lay, 10.5, 2.92, 0.69)
    add_shot(shots, "smoke_oldroad_normal", lay, 4.6, wx, wy + 0.5, oldRoad=True, delay=0.8)
    plan = {"outDir": out.as_posix(), "shots": shots, "stopPlayWhenDone": True}
    (out / "shotplan.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("smoke ok", lay, len(shots))


if __name__ == "__main__":
    main()
