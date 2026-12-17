# -*- coding: utf-8 -*-
"""R6 共用城镇样本：建筑元数据、道路/接路/分区校验与报告输出。"""
import glob
import json
import math
import os
import re
import sys
from collections import Counter, deque

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.environ.get("R6_PROJECT_ROOT") or os.path.abspath(os.path.join(HERE, "..", ".."))
if not os.path.isdir(os.path.join(ROOT, "Assets")):
    ROOT = r"D:\others\TapTapGameJam	days_2"
sys.path.insert(0, os.path.join(ROOT, "Tools", "r58"))
import gridgeo as G
from zoning import get_zoning

ZONE_PATH = os.environ.get("R6_FOUNTAIN_ZONE") or os.path.join(HERE, "fountain_zone.json")
FOUNTAIN_NAME = "Decoration_02"
ROAD_NAME = "Road_01"


def load_zone():
    with open(ZONE_PATH, encoding="utf-8") as f:
        return json.load(f)


def load_real_map():
    p = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
    raw = json.load(open(p, encoding="utf-8"))
    cells = [0] * (raw["w"] * raw["h"])
    i = 0
    for v, c in raw["rle"]:
        for k in range(c):
            cells[i + k] = v
        i += c
    land = {(x, y) for y in range(raw["h"]) for x in range(raw["w"]) if cells[y * raw["w"] + x] == 0}
    return land, raw


def _parse_size(path):
    s = open(path, encoding="utf-8", errors="ignore").read()
    w = re.search(r"\n  width: ([\d.]+)", s)
    h = re.search(r"\n  height: ([\d.]+)", s)
    return int(float(w.group(1))), int(float(h.group(1)))


def _parse_prefab(path):
    s = open(path, encoding="utf-8", errors="ignore").read()
    out = {"srcRight": 0, "swap": 0, "variants": 1}
    for key, name in (("srcRight", "sourceEntranceRight"), ("swap", "r59SwapFootprint"), ("variants", "variantCount")):
        m = re.search(name + r": (\d+)", s)
        if m:
            out[key] = int(m.group(1))
    return out


def _parse_r59_doors():
    p = os.path.join(ROOT, "Tools", "r59", "config.py")
    s = open(p, encoding="utf-8", errors="ignore").read()
    out = {}
    # 解析 ASSETS 每个条目的 tag / entrance / doors
    for m in re.finditer(r'"tag": "(r59_[a-z_]+)".*?"entrance": "(right|left)", "doors": \[(.*?)\]', s, re.S):
        tag, ent, doors = m.group(1), m.group(2), m.group(3)
        ds = [(float(a), float(b)) for a, b in re.findall(r'"x": ([\d.]+), "y": ([\d.]+)', doors)]
        out[tag] = {"entrance": ent, "doors": ds}
    return out


def load_buildings():
    meta = {}
    r59_doors = _parse_r59_doors()
    for folder, kind in (("R56", "shop"), ("R59", "residence"), ("R60", "commerce")):
        for p in sorted(glob.glob(os.path.join(ROOT, "Assets", "Resources", folder, "Buildings", "*.asset"))):
            name = os.path.basename(p)[:-6]
            w, h = _parse_size(p)
            pref = os.path.join(ROOT, "Assets", "Resources", folder, "Prefabs", name + ".prefab")
            pf = _parse_prefab(pref) if os.path.exists(pref) else {"srcRight": 0, "swap": 0, "variants": 1}
            m = {"name": name, "folder": folder, "kind": kind, "w": w, "h": h,
                 "srcRight": bool(pf["srcRight"]), "swap": bool(pf["swap"]), "variants": pf["variants"],
                 "doors": [], "door_coord": "unnamed"}
            if name in r59_doors:
                m["doors"] = r59_doors[name]["doors"]
                m["door_coord"] = "normalized"
                # 校验 config 与 prefab 的入口方向一致
                if (r59_doors[name]["entrance"] == "right") != m["srcRight"]:
                    m["entrance_mismatch"] = True
            meta[name] = m
    return meta


def size_for(m, state):
    if m["swap"] and (state & 1) == 1:
        return m["h"], m["w"]
    return m["w"], m["h"]


def side_of_state(m, state):
    want_right = ((state & 1) == 0) == m["srcRight"]
    return "S" if want_right else "W"


def state_for(m, side, variant=0):
    o = 0 if (m["srcRight"] == (side == "S")) else 1
    v = max(0, min(m["variants"] - 1, variant))
    return o + 2 * v


def make_item(name, x, y, state, stock=0):
    return {"buildingName": name, "gridX": int(x), "gridY": int(y), "currentState": 3,
            "timer": 10.0, "stockCounter": int(stock), "cropType": 1,
            "constructionStage": -1, "rotation": int(state)}


def road_cells_from_strips(strips):
    """strips: [(name, x0, x1, y0, y1)]，要求 x0/y0 偶数、x1/y1 奇数。返回 (cells, tiles)。"""
    cells = set()
    for nm, x0, x1, y0, y1 in strips:
        assert x0 % 2 == 0 and y0 % 2 == 0 and x1 % 2 == 1 and y1 % 2 == 1, nm
        for x in range(x0, x1 + 1):
            for y in range(y0, y1 + 1):
                cells.add((x, y))
    tiles = [(x, y) for x in range(0, G.GRID_W, 2) for y in range(0, G.GRID_H, 2)
             if all((x + dx, y + dy) in cells for dx in (0, 1) for dy in (0, 1))]
    covered = set()
    for x, y in tiles:
        for dx in (0, 1):
            for dy in (0, 1):
                covered.add((x + dx, y + dy))
    assert covered == cells, "road cells not even-tileable"
    return cells, tiles


def footprint_cells(name, x, y, state, meta):
    if name == FOUNTAIN_NAME:
        w, h = 8, 8
    elif name == ROAD_NAME:
        w, h = 2, 2
    else:
        w, h = size_for(meta[name], state)
    return [(x + dx, y + dy) for dx in range(w) for dy in range(h)], (w, h)


def door_info(name, x, y, state, meta, road_cells):
    """门向边、整边贴路情况、门格与门格正对的接路格。"""
    m = meta[name]
    w, h = size_for(m, state)
    side = side_of_state(m, state)
    if side == "S":
        edge = [(x + dx, y) for dx in range(w)]
        road = [(x + dx, y - 1) for dx in range(w)]
        door_local = None
        if m["doors"]:
            fx = m["doors"][0][0]
            door_local = (x + max(0, min(w - 1, int(fx * w))), y)
            door_road = (door_local[0], y - 1)
        else:
            door_local = (x + w // 2, y)
            door_road = (door_local[0], y - 1)
    else:
        edge = [(x, y + dy) for dy in range(h)]
        road = [(x - 1, y + dy) for dy in range(h)]
        door_local = None
        if m["doors"]:
            fx = m["doors"][0][0]
            door_local = (x, y + max(0, min(h - 1, int(fx * h))))
            door_road = (x - 1, door_local[1])
        else:
            door_local = (x, y + h // 2)
            door_road = (x - 1, door_local[1])
    in_road = [c for c in road if c in road_cells]
    return {"side": side, "edge_cells": edge, "frontage_road_cells": road,
            "door_cell": door_local, "door_road_cell": door_road,
            "door_road_ok": door_road in road_cells,
            "full_frontage": len(in_road) == len(road),
            "frontage_road_count": len(in_road), "frontage_len": len(road)}


def validate(items, zone, meta, zoning=None, verbose=True):
    zoning = zoning or get_zoning()
    road_cells, _tiles = road_cells_from_strips_auto(items)
    old = zone["old_footprint"]
    old_cells = {(old["x"] + dx, old["y"] + dy) for dx in range(old["w"]) for dy in range(old["h"])}
    interior = {tuple(c) for c in zone["interior_cells"]}
    boundary = {tuple(c) for c in zone["boundary_cells"]}
    occ = {}
    errors = []
    buildings = []
    fountain_items = []
    road_items = []
    for idx, it in enumerate(items):
        nm = it["buildingName"]
        x, y, st = it["gridX"], it["gridY"], it.get("rotation", 0)
        if nm == FOUNTAIN_NAME:
            cells, (w, h) = footprint_cells(nm, x, y, st, meta)
            fountain_items.append({"index": idx, "x": x, "y": y, "w": w, "h": h, "cells": cells})
        elif nm == ROAD_NAME:
            cells, (w, h) = footprint_cells(nm, x, y, st, meta)
            road_items.append({"index": idx, "x": x, "y": y})
            if (x % 2, y % 2) != (0, 0):
                errors.append(f"road tile odd origin ({x},{y})")
        else:
            if nm not in meta:
                errors.append(f"unknown building {nm} at #{idx}")
                continue
            cells, (w, h) = footprint_cells(nm, x, y, st, meta)
            buildings.append({"index": idx, "name": nm, "x": x, "y": y, "state": st, "w": w, "h": h,
                              "cells": cells, "meta": meta[nm]})
        for c in cells:
            if not (0 <= c[0] < G.GRID_W and 0 <= c[1] < G.GRID_H):
                errors.append(f"out of bounds {nm} {c}")
            elif not zoning.cell_ok(*c):
                errors.append(f"zoning reject {nm}@{x},{y} cell {c}")
            if c in occ:
                errors.append(f"overlap {nm}@{x},{y} cell {c} with {occ[c]}")
            else:
                occ[c] = f"{nm}@{x},{y}"
            if nm != FOUNTAIN_NAME and c in old_cells:
                errors.append(f"old fountain block overlap {nm}@{x},{y} cell {c}")
            if nm != FOUNTAIN_NAME and c in interior:
                errors.append(f"fountain interior intrusion {nm}@{x},{y} cell {c}")
    # 喷泉条目
    fountain_ok = False
    if len(fountain_items) == 1:
        f = fountain_items[0]
        fountain_ok = (f["x"], f["y"]) == (old["x"], old["y"])
        if not fountain_ok:
            errors.append(f"fountain at ({f['x']},{f['y']}) expected ({old['x']},{old['y']})")
    else:
        errors.append(f"fountain count {len(fountain_items)}")
    # 道路：全覆盖、连通、贴喷泉根起点
    road_from_items = set()
    for r in road_items:
        for dx in (0, 1):
            for dy in (0, 1):
                road_from_items.add((r["x"] + dx, r["y"] + dy))
    root = {c for c in road_from_items
            if any((c[0] + dx, c[1] + dy) in old_cells for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))}
    comp = set()
    if root:
        start = next(iter(root))
        comp = {start}
        q = deque([start])
        while q:
            cx, cy = q.popleft()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c = (cx + dx, cy + dy)
                if c in road_from_items and c not in comp:
                    comp.add(c)
                    q.append(c)
    all_roads_reachable = len(comp) == len(road_from_items) and len(road_from_items) > 0
    if not all_roads_reachable:
        errors.append(f"road not all connected to fountain root: reached {len(comp)}/{len(road_from_items)} root={len(root)}")
    # 指定主路起点格：贴喷泉、位于主街的根格
    start_cell = None
    if root:
        cand = sorted(c for c in root if (c[0], c[1]) == (min(r[0] for r in root), min(r[1] for r in root)))
        start_cell = cand[0]
    comp_main = set()
    if start_cell:
        comp_main = {start_cell}
        q = deque([start_cell])
        while q:
            cx, cy = q.popleft()
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                c = (cx + dx, cy + dy)
                if c in road_from_items and c not in comp_main:
                    comp_main.add(c)
                    q.append(c)
    # 逐栋接路
    for b in buildings:
        di = door_info(b["name"], b["x"], b["y"], b["state"], meta, road_from_items)
        fp = set(b["cells"])
        # 正式经营规则：占地边缘任一格与道路共边
        formal_adj = [c for c in road_from_items
                      if any((c[0] + dx, c[1] + dy) in fp for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
        b["side"] = di["side"]
        b["door_cell"] = di["door_cell"]
        b["door_road_cell"] = di["door_road_cell"]
        b["door_road_ok"] = di["door_road_ok"]
        b["full_frontage"] = di["full_frontage"]
        b["frontage_road_cells"] = di["frontage_road_cells"]
        b["formal_edge_road_cells"] = formal_adj
        b["formal_accessible"] = any(c in comp_main for c in formal_adj)
        b["door_reachable"] = di["door_road_cell"] in comp_main and di["door_road_ok"]
        if not di["full_frontage"]:
            errors.append(f"frontage not full road {b['name']}@{b['x']},{b['y']} side={di['side']} {di['frontage_road_count']}/{di['frontage_len']}")
        if not di["door_road_ok"]:
            errors.append(f"door cell not facing road {b['name']}@{b['x']},{b['y']}")
        if not b["formal_accessible"]:
            errors.append(f"formal access not reachable {b['name']}@{b['x']},{b['y']}")
    kinds = Counter()
    styles = Counter()
    for b in buildings:
        kinds[meta[b["name"]]["kind"]] += 1
        styles[b["name"]] += 1
    res = {
        "errors": errors,
        "ok": len(errors) == 0,
        "counts": {
            "total_buildings": len(buildings),
            "residence": kinds.get("residence", 0),
            "commerce": kinds.get("commerce", 0),
            "shop": kinds.get("shop", 0),
            "residence_plus_commerce": kinds.get("residence", 0) + kinds.get("commerce", 0) + kinds.get("shop", 0),
            "road_tiles": len(road_items),
            "road_cells": len(road_from_items),
            "fountain_items": len(fountain_items),
            "entries": len(items),
        },
        "styles": dict(sorted(styles.items())),
        "kinds": dict(kinds),
        "road": {"cells": len(road_from_items), "tiles": len(road_items),
                 "root_cells": sorted(root), "main_start_cell": start_cell,
                 "reachable_cells_from_start": len(comp_main),
                 "all_connected": all_roads_reachable},
        "fountain": {"old_footprint": old, "boundary_cells": sorted(boundary, key=lambda c: (c[1], c[0])),
                     "interior_cells": sorted(interior, key=lambda c: (c[1], c[0])),
                     "interior_intrusion": 0 if not any(e.startswith("fountain interior intrusion") for e in errors) else -1},
        "buildings": buildings,
        "road_cell_set": road_from_items,
    }
    if verbose:
        print("validate ok=", res["ok"], "errors=", len(errors), res["counts"])
        for e in errors[:20]:
            print("  ERR", e)
    return res


def road_cells_from_strips_auto(items):
    cells = set()
    for it in items:
        if it["buildingName"] == ROAD_NAME:
            for dx in (0, 1):
                for dy in (0, 1):
                    cells.add((it["gridX"] + dx, it["gridY"] + dy))
    return cells, []


def item_report_rows(res):
    rows = []
    for i, b in enumerate(sorted(res["buildings"], key=lambda b: (b["y"], b["x"]))):
        fr = [f"{c[0]},{c[1]}" for c in b["frontage_road_cells"]]
        rows.append({
            "no": i + 1,
            "id": b["name"],
            "category": b["meta"]["kind"],
            "gridX": b["x"], "gridY": b["y"],
            "size": f"{b['w']}x{b['h']}",
            "state": b["state"],
            "door_side": b["side"],
            "door_cell": f"{b['door_cell'][0]},{b['door_cell'][1]}",
            "door_road_cell": f"{b['door_road_cell'][0]},{b['door_road_cell'][1]}",
            "door_faces_road": b["door_road_ok"],
            "full_frontage_road": b["full_frontage"],
            "frontage_road_cells": " ".join(fr),
            "formal_edge_road_ok": len(b["formal_edge_road_cells"]) > 0,
            "reachable_from_main_start": b["formal_accessible"] and b["door_reachable"],
            "footprint_cells": f"{b['x']},{b['y']}..{b['x'] + b['w'] - 1},{b['y'] + b['h'] - 1}",
        })
    return rows
