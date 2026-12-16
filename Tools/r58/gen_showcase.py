# -*- coding: utf-8 -*-
"""Build R58 tree showcase layout (8 species + cafe scale reference) and its shot plan."""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import SIM, GEN, EVAL
from zoning import get_zoning, cell_center, footprint_cells
from sizes import size_of

z = get_zoning()
ROWS = [
    ("A", 1.7, [("r56_cafe", -1.3), ("r58_tree_maple_1x1", 0.45), ("r58_tree_cypress_1x1", 1.15),
                ("r58_tree_lemon_2x2", 2.15), ("r58_tree_pink_2x2", 3.7)]),
    ("B", -1.5, [("r58_tree_round_2x2", 0.2), ("r58_tree_palm_2x2", 1.7),
                 ("r58_tree_jacaranda_2x2", 3.3), ("r58_tree_oak_3x3", 5.2)]),
]


def place_near(name, tx, ty, occ):
    w, h = size_of(name)
    best = None
    for x in range(0, 100 - w + 1):
        for y in range(0, 130 - h + 1):
            cells = footprint_cells(x, y, w, h)
            if any(occ.get(c) for c in cells):
                continue
            if not all(z.cell_ok(*c) for c in cells):
                continue
            cx, cy = cell_center(x + w // 2, y + h // 2)
            # center of footprint
            pts = [cell_center(*c) for c in cells]
            mx = sum(p[0] for p in pts) / len(pts)
            my = sum(p[1] for p in pts) / len(pts)
            d = (mx - tx) ** 2 + ((my - ty) * 1.6) ** 2
            if best is None or d < best[0]:
                best = (d, x, y, mx, my)
    if best is None:
        return None
    _, x, y, mx, my = best
    for c in footprint_cells(x, y, w, h):
        occ[c] = name
    return {"buildingName": name, "gridX": x, "gridY": y, "currentState": 3, "timer": 0, "stockCounter": 0,
            "cropType": 0, "constructionStage": -1, "rotation": 0}, (mx, my)


def main():
    occ = {}
    entries = []
    placed = []
    for row, ty, items in ROWS:
        cursor_x = None
        for name, tx in items:
            res = place_near(name, tx, ty, occ)
            if res is None:
                print("FAILED", name, tx, ty)
                continue
            e, c = res
            entries.append(e)
            placed.append((row, name, e["gridX"], e["gridY"], round(c[0], 2), round(c[1], 2)))
    out = GEN / "r58_tree_showcase.json"
    json.dump({"version": 1, "buildings": entries}, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for p in placed:
        print(p)
    rows = {}
    for row, name, gx, gy, wx, wy in placed:
        rows.setdefault(row, []).append((wx, wy))
    plan = {"outDir": str(SIM / "shots" / "showcase").replace("\\", "/"), "shots": [], "stopPlayWhenDone": True}
    specs = [
        ("showcase_row_a", "A", 1.3, 2.05, 2.25),
        ("showcase_row_b", "B", 2.7, -0.45, 2.25),
    ]
    for shot_name, row, defx, defy, ortho in specs:
        pts = rows.get(row, [])
        if not pts:
            continue
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        plan["shots"].append({
            "name": shot_name, "layout": str(out).replace("\\", "/"),
            "camX": round(cx, 3), "camY": round(cy + 0.95, 3), "ortho": ortho,
            "progress": 0.25, "delay": 0.7, "grid": False, "dump": True,
        })
        plan["shots"][-1]["name"] = shot_name + "_grid"
        plan["shots"].append({
            "name": shot_name, "layout": str(out).replace("\\", "/"),
            "camX": round(cx, 3), "camY": round(cy + 0.95, 3), "ortho": ortho,
            "progress": 0.25, "delay": 0.7, "grid": True, "dump": False,
        })
    # reorder: clean then grid via same name not allowed (files overwrite), fix below
    shots = []
    for shot_name, row, defx, defy, ortho in specs:
        pts = rows.get(row, [])
        if not pts:
            continue
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        shots.append({"name": shot_name, "layout": str(out).replace("\\", "/"),
                      "camX": round(cx, 3), "camY": round(cy + 0.95, 3), "ortho": ortho,
                      "progress": 0.25, "delay": 0.7, "grid": True, "dump": True})
    plan["shots"] = shots
    json.dump(plan, open(SIM / "shots" / "plan_showcase.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("written", out, "shots", len(shots))


if __name__ == "__main__":
    main()
