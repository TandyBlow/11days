# -*- coding: utf-8 -*-
"""Single-building showcase layouts (building + road strip) and gallery shotlist."""
import json
import math
from pathlib import Path
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "_simshots/r52/showcase"
OUT.mkdir(parents=True, exist_ok=True)
SHOTS = ROOT / "_simshots/r52/shots"

GW, GH, CS = 100, 130, 0.2
ORIGIN = (-4.10, -12.422)
C45 = 0.70710678
POLY = np.array(json.load(open(ROOT / "_simshots/r52/audit/concept01_grass_polygon.json", encoding="utf-8"))["polygon_simplified_world"], dtype=np.float64)


def corner_world(x, y):
    lx = ORIGIN[0] + x * CS
    ly = ORIGIN[1] + y * CS
    return lx * C45 - ly * C45, (lx * C45 + ly * C45) * 0.5


def center_world(x, y):
    a = corner_world(x, y); b = corner_world(x + 1, y); c = corner_world(x, y + 1)
    return a[0] + 0.5 * ((b[0] - a[0]) + (c[0] - a[0])), a[1] + 0.5 * ((b[1] - a[1]) + (c[1] - a[1]))


def inside(px, py, poly):
    hits = 0
    n = len(poly)
    for k in range(n):
        x1, y1 = poly[k]; x2, y2 = poly[(k + 1) % n]
        if (y1 > py) != (y2 > py):
            xi = (x2 - x1) * (py - y1) / (y2 - y1 + 1e-12) + x1
            if px < xi: hits += 1
    return (hits & 1) == 1


IN = np.zeros((GH, GW), dtype=bool)
for y in range(GH):
    for x in range(GW):
        wx, wy = center_world(x, y)
        IN[y, x] = inside(wx, wy, POLY)
VM = np.zeros((GH // 2, GW // 2), dtype=bool)
for j in range(GH // 2):
    for i in range(GW // 2):
        VM[j, i] = IN[2 * j:2 * j + 2, 2 * i:2 * i + 2].all()

SIZES = {
    "Resident_01": 4, "Resident_02": 4, "Resident_03": 4, "Resident_04": 4, "Resident_05": 4, "Resident_06": 4,
    "Commercial_01": 4, "Commercial_02": 4, "Commercial_03": 4, "Commercial_04": 4, "Commercial_05": 4, "Commercial_06": 4,
    "FarmLand_01": 4, "Decoration_01": 2, "Decoration_02": 8, "Decoration_03": 8, "Decoration_04": 4,
}
KEYS = [("res01", "Resident_01"), ("res02", "Resident_02"), ("res03", "Resident_03"), ("res04", "Resident_04"),
        ("res05", "Resident_05"), ("res06", "Resident_06"), ("com01", "Commercial_01"), ("com02", "Commercial_02"),
        ("com03", "Commercial_03"), ("com04", "Commercial_04"), ("com05", "Commercial_05"), ("com06", "Commercial_06"),
        ("deco01", "Decoration_01"), ("deco02", "Decoration_02"), ("deco03", "Decoration_03"), ("deco04", "Decoration_04"),
        ("farm01", "FarmLand_01")]


def place(name):
    s = SIZES[name]; m = s // 2
    MW, MH = GW // 2, GH // 2
    best = None
    for j in range(4, MH - 4):
        for i in range(5, MW - 4):
            if not VM[j:j + m, i:i + m].all():
                continue
            strip = [(i - 1 - k, j) for k in range(4)]
            if not all(0 <= a < MW and 0 <= b < MH and VM[b, a] for a, b in strip):
                continue
            d = (i - 18) ** 2 + (j - 24) ** 2
            if best is None or d < best[0]:
                best = (d, i, j, strip)
    if best is None:
        raise RuntimeError("no spot for " + name)
    _, i, j, strip = best
    roads = [{"buildingName": "Road_01", "gridX": 2 * a, "gridY": 2 * b, "currentState": 3, "timer": 10.0, "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": 0} for a, b in strip]
    # road order: from far to near so neighbor masks connect; keep any
    b = {"buildingName": name, "gridX": 2 * i, "gridY": 2 * j, "currentState": 3, "timer": 10.0, "stockCounter": 0,
         "cropType": 1, "constructionStage": -1, "rotation": 0}
    if name == "FarmLand_01":
        b["currentState"] = 2; b["cropType"] = 2
    return b, roads, i, j, m


def main():
    index = []
    lines = []
    for key, name in KEYS:
        b, roads, i, j, m = place(name)
        s = SIZES[name]
        lay = OUT / f"show_{key}.json"
        lay.write_text(json.dumps({"version": 1, "buildings": [b] + roads}, ensure_ascii=False, indent=1), encoding="utf-8")
        cx = sum(p[0] for p in [corner_world(2 * i, 2 * j), corner_world(2 * i + s, 2 * j), corner_world(2 * i + s, 2 * j + s), corner_world(2 * i, 2 * j + s)]) / 4
        cy = sum(p[1] for p in [corner_world(2 * i, 2 * j), corner_world(2 * i + s, 2 * j), corner_world(2 * i + s, 2 * j + s), corner_world(2 * i, 2 * j + s)]) / 4
        ortho = 3.3 if s == 8 else (2.0 if s == 2 else 2.7)
        camx, camy = cx, cy + ortho * 0.10
        index.append({"key": key, "name": name, "cx": round(cx, 3), "cy": round(cy, 3), "ortho": ortho, "layout": str(lay).replace("\\", "/")})
        lines.append(f"{lay.as_posix()}|{(SHOTS / ('showcase_' + key)).as_posix()}|{ortho}|{camx:.3f}|{camy:.3f}")
        if key == "farm01":
            # stage variants
            for stkey, st, crop in [("farm_grow", 3, 2), ("farm_plant", 0, 1)]:
                lb = dict(b); lb["currentState"] = st; lb["cropType"] = crop
                lay2 = OUT / f"show_{stkey}.json"
                lay2.write_text(json.dumps({"version": 1, "buildings": [lb] + roads}, ensure_ascii=False, indent=1), encoding="utf-8")
                lines.append(f"{lay2.as_posix()}|{(SHOTS / ('showcase_' + stkey)).as_posix()}|{ortho}|{camx:.3f}|{camy:.3f}")
    (OUT / "showcase_index.json").write_text(json.dumps(index, ensure_ascii=False, indent=1), encoding="utf-8")
    (ROOT / "_simshots/r52/shotlists/showcase.txt").write_text("\n".join(lines) + "\n", encoding="ascii")
    print("showcase layouts:", len(index), "shot lines:", len(lines))


if __name__ == "__main__":
    main()
