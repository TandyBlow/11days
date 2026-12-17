# -*- coding: utf-8 -*-
"""R61 布局校验：R58 分区、重叠、喷泉零侵入、道路连通/可达、逐栋接路、装饰 diff 与分组统计。"""
import hashlib
import json
import sys
from collections import Counter, deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r61"))
sys.path.insert(0, str(ROOT / "Tools/r60"))
import gen_layouts_r61 as G
from zoning import get_zoning

SIM = ROOT / "_simshots/r61"
LAY = SIM / "layouts"
SHARED = SIM / "shared"
Z = get_zoning()

R60_RIGHT = {
    "r60_seafood_restaurant": True, "r60_ice_cream": False, "r60_wine_bar": True, "r60_dessert_house": True,
    "r60_tailor": True, "r60_barber": True, "r60_herbalist": True, "r60_clock_shop": True, "r60_pottery": True,
    "r60_carpenter": True, "r60_instrument_shop": True, "r60_shell_souvenir": False,
    "r60_lemonade_cart": True, "r60_flower_cart": False, "r60_fish_stall": True, "r60_vegetable_stall": True,
}
R56_RIGHT = {"r56_flower_shop": True, "r56_cafe": False, "r56_fish_shop": False,
             "r56_fruit_shop": True, "r56_grocery": True, "r56_bookstore": True}
R59_RIGHT = {
    "r59_fisher_cottage": True, "r59_white_stone_cottage": False, "r59_flower_vine_cabin": True,
    "r59_shell_cottage": False, "r59_lemon_courtyard": True, "r59_sunflower_farmhouse": False,
    "r59_hydrangea_house": True, "r59_grape_courtyard": False, "r59_duplex_house": True,
    "r59_color_terrace": True, "r59_sea_breeze_apartment": True, "r59_corner_apartment": False,
    "r59_wisteria_villa": False, "r59_seaview_mansion": False, "r59_rose_manor": False, "r59_knight_manor": True,
}
SRC_RIGHT = dict(R60_RIGHT)
SRC_RIGHT.update(R56_RIGHT)
SRC_RIGHT.update(R59_RIGHT)
MAIN_START = (27, 51)
import os
os.environ.setdefault("R6_PROJECT_ROOT", str(ROOT))
os.environ.setdefault("R6_FOUNTAIN_ZONE", str(SHARED / "Town60/fountain_zone.json"))
sys.path.insert(0, str(SHARED / "Town60"))
import town_common as TC
META = TC.load_buildings()


def cat(name):
    if name == "Road_01" or name.startswith("r55_boardwalk"):
        return "road"
    if name.startswith("Decoration") or name == "r55_fountain_8x8":
        return "fountain"
    if name.startswith("r61_"):
        return "decor"
    if name.startswith("r60_lemonade_cart") or name.startswith("r60_flower_cart") or name.startswith("r60_fish_stall") or name.startswith("r60_vegetable_stall"):
        return "stall"
    if name.startswith("r60_") or name.startswith("r56_") or name.startswith("r57r2_"):
        return "shop"
    if name.startswith("r59_"):
        return "residence"
    if name.startswith("r54_") or name.startswith("r53_") or name.startswith("r55_") or name.startswith("r57_") or name.startswith("r58_") or name.startswith("r56_"):
        return "residence" if ("house" in name or "apartment" in name or "villa" in name or "manor" in name or "terrace" in name or "cottage" in name or "cabin" in name or "farmhouse" in name or "duplex" in name) else "other"
    return "other"


def validate(name, items, base_items=None, fountain_zone=None):
    errors = []
    occ = {}
    road_cells = set()
    fountain_cells = set()
    fountain_items = []
    buildings = []
    for idx, it in enumerate(items):
        nm = it["buildingName"]
        x, y = it["gridX"], it["gridY"]
        try:
            w, h = G.size_of(nm, it.get("rotation", 0))
        except KeyError:
            errors.append(["unknown", nm, x, y])
            continue
        cells = [(x + dx, y + dy) for dx in range(w) for dy in range(h)]
        for (cx, cy) in cells:
            if cx < 0 or cy < 0 or cx >= 100 or cy >= 130:
                errors.append(["oob", nm, cx, cy])
            elif not Z.cell_ok(cx, cy):
                errors.append(["zoning", nm, cx, cy])
            elif (cx, cy) in occ:
                errors.append(["overlap", nm, cx, cy, occ[(cx, cy)]])
            occ[(cx, cy)] = nm
        c = cat(nm)
        if c == "road":
            road_cells.update(cells)
        if c == "fountain":
            fountain_cells.update(cells)
            fountain_items.append((nm, x, y, w, h))
        buildings.append((it, nm, c, x, y, w, h, cells))
    # 喷泉内圈零侵入
    interior = set(tuple(c) for c in (fountain_zone or {}).get("interior_cells", []))
    fx_set = interior if interior else set()
    has_fountain = len(fountain_items) > 0
    intr = sorted([(x, y) for (x, y), nm in occ.items() if nm != "Decoration_02" and nm != "r55_fountain_8x8" and (x, y) in fx_set]) if has_fountain else []
    old_fp = set((27 + dx, 52 + dy) for dx in range(8) for dy in range(8))
    old_intr = sorted([(x, y) for (x, y), nm in occ.items() if nm not in ("Decoration_02", "r55_fountain_8x8") and (x, y) in old_fp]) if has_fountain else []
    # 道路连通与可达
    start = MAIN_START if MAIN_START in road_cells else (min(road_cells) if road_cells else None)
    reach = set()
    if start:
        dq = deque([start]); reach.add(start)
        while dq:
            cx, cy = dq.popleft()
            for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if (nx, ny) in road_cells and (nx, ny) not in reach:
                    reach.add((nx, ny)); dq.append((nx, ny))
    road_connected = bool(road_cells) and len(reach) == len(road_cells)
    # 逐栋接路
    rows = []
    access_bad = 0
    for (it, nm, c, x, y, w, h, cells) in buildings:
        if c not in ("residence", "shop", "stall"):
            continue
        edge = set()
        for cx, cy in cells:
            for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if (nx, ny) in road_cells:
                    edge.add((nx, ny))
        edge_ok = len(edge) > 0
        reach_ok = any(e in reach for e in edge)
        door_ok = None
        side = None
        door_road = None
        if nm in META:
            st = it.get("rotation", 0)
            di = TC.door_info(nm, x, y, st, META, road_cells)
            side = di["side"]
            door_ok = di["door_road_ok"]
            door_road = di["door_road_cell"]
            door_ok = bool(door_ok) and di["door_road_cell"] in reach
        ok = edge_ok and reach_ok and (door_ok is not False)
        if not ok:
            access_bad += 1
        rows.append({"id": nm, "cat": c, "x": x, "y": y, "w": w, "h": h, "rotation": it.get("rotation", 0),
                     "edge_road": edge_ok, "reachable": reach_ok, "door_side": side, "door_road_cell": door_road,
                     "door_faces_road": door_ok, "ok": ok})
    # 计数与 diff
    cc = Counter(c for (_, _, c, *_rest) in buildings)
    r61_items = [it for it in items if it["buildingName"].startswith("r61_")]
    r61_tags = Counter(it["buildingName"] for it in r61_items)
    diff_ok = None
    diff_added = 0
    if base_items is not None:
        diff_ok = items[:len(base_items)] == base_items and all(it["buildingName"].startswith("r61_") for it in items[len(base_items):])
        diff_added = len(items) - len(base_items)
    res = {
        "name": name, "total": len(items), "counts": dict(cc),
        "count_60_100": cc.get("residence", 0) + cc.get("shop", 0) + cc.get("stall", 0),
        "roads_cells": len(road_cells), "road_connected": road_connected, "start": start,
        "fountain_intrusion_inner": len(intr), "fountain_intrusion_old8x8": len(old_intr),
        "access_bad": access_bad, "r61_count": len(r61_items), "r61_styles": len(r61_tags),
        "r61_by_tag": dict(sorted(r61_tags.items())), "diff_ok": diff_ok, "diff_added": diff_added,
        "errors": errors[:40], "error_count": len(errors),
    }
    if name in ("town60_decor", "town100_decor", "town60_base", "town100_base"):
        res["buildings"] = rows
    return res


def main():
    fz60 = json.load(open(SHARED / "Town60/fountain_zone.json", encoding="utf-8"))
    b60 = json.load(open(LAY / "town60_base.json", encoding="utf-8"))["buildings"]
    b100 = json.load(open(LAY / "town100_base.json", encoding="utf-8"))["buildings"]
    out = {}
    for p in sorted(LAY.glob("*.json")):
        if p.name.startswith("plan"):
            continue
        name = p.stem
        items = json.load(open(p, encoding="utf-8"))["buildings"]
        base = None
        if name.startswith("town60_") and name != "town60_base":
            base = b60
        elif name.startswith("town100_") and name != "town100_base":
            base = b100
        elif name in ("group_garden", "group_street", "group_life", "group_courtyard",
                      "scene_courtyard_house", "scene_commercial_street", "scene_park", "scene_private_garden"):
            base = b60
        r = validate(name, items, base, fz60)
        out[name] = {k: v for k, v in r.items() if k != "buildings"}
        print(f"{name:26s} total={r['total']:4d} 60/100={r['count_60_100']:3d} roads={len([]) if False else r['roads_cells']:4d} conn={r['road_connected']} "
              f"inner={r['fountain_intrusion_inner']} old8={r['fountain_intrusion_old8x8']} accessBad={r['access_bad']} "
              f"r61={r['r61_count']} styles={r['r61_styles']} err={r['error_count']} diff={r['diff_ok']}/{r['diff_added']}")
        if "buildings" in r:
            (SIM / "reports").mkdir(exist_ok=True)
            (SIM / "reports" / f"{name}_buildings.json").write_text(json.dumps(r["buildings"], ensure_ascii=False, indent=1), encoding="utf-8")
    (SIM / "layouts_validation.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    # 清单
    lines = []
    for p in sorted(LAY.glob("*.json")):
        lines.append(f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}")
    (SIM / "layouts_manifest_sha256.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("manifest files", len(lines))


if __name__ == "__main__":
    main()
