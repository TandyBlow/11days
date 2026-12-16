# -*- coding: utf-8 -*-
"""旧布局修订副本：合法条目原位保留；非法条目就近搬到合法空位并逐条记录；原件不改。"""
import json
import math

from config import INPUT, REVISED, EVAL, GRID_W, GRID_H, cell_corner_world
from sizes import SIZES, size_of, effective_name
from zoning import get_zoning
from audit_layouts import audit_layout, load_layout


def world_of(x, y):
    return cell_corner_world(x, y)


def valid_starts(z, w, h, cache={}):
    key = (w, h)
    if key not in cache:
        starts = []
        for x in range(0, GRID_W - w + 1):
            for y in range(0, GRID_H - h + 1):
                if all(z.cell_ok(x + dx, y + dy) for dx in range(w) for dy in range(h)):
                    starts.append((x, y))
        cache[key] = starts
    return cache[key]


def overlaps(occ, x, y, w, h):
    for dx in range(w):
        for dy in range(h):
            if occ.get((x + dx, y + dy)):
                return True
    return False


def mark(occ, x, y, w, h, val):
    for dx in range(w):
        for dy in range(h):
            occ[(x + dx, y + dy)] = val


def road_adjacent(road_cells, x, y, w, h):
    for dx in range(w):
        for dy in range(h):
            for nx, ny in ((x + dx + 1, y + dy), (x + dx - 1, y + dy), (x + dx, y + dy + 1), (x + dx, y + dy - 1)):
                if (nx, ny) in road_cells:
                    return True
    return False


def revise_layout(z, name, data, audit):
    items = [dict(it) for it in data["buildings"]]
    occ = {}
    vio_by_index = {v["index"]: v for v in audit["violations"]}
    # 按原顺序处理；先把所有合法条目标记占位（避免移动的条目抢到别人的位置）
    kept_indices = [i for i in range(len(items)) if i not in vio_by_index]
    for i in kept_indices:
        it = items[i]
        w, h = size_of(it["buildingName"])
        mark(occ, it["gridX"], it["gridY"], w, h, True)
    road_cells = set()
    for i in kept_indices:
        it = items[i]
        if it["buildingName"] == "Road_01":
            w, h = size_of(it["buildingName"])
            for dx in range(w):
                for dy in range(h):
                    road_cells.add((it["gridX"] + dx, it["gridY"] + dy))
    adjustments = []
    unplaced = []
    for i in range(len(items)):
        if i not in vio_by_index:
            continue
        it = items[i]
        v = vio_by_index[i]
        nm = it["buildingName"]
        try:
            w, h = size_of(nm)
        except KeyError:
            unplaced.append({"index": i, "name": nm, "from": [it["gridX"], it["gridY"]], "reason": "未知条目"})
            continue
        x0, y0 = it["gridX"], it["gridY"]
        wx0, wy0 = world_of(x0, y0)
        cands = []
        for (x, y) in valid_starts(z, w, h):
            if overlaps(occ, x, y, w, h):
                continue
            wx, wy = world_of(x, y)
            d = math.hypot(wx - wx0, wy - wy0)
            adj = 0 if (nm == "Road_01" or road_adjacent(road_cells, x, y, w, h)) else 1
            cands.append((round(d, 4), adj, abs(x - x0) + abs(y - y0), x, y, d))
        if not cands:
            unplaced.append({"index": i, "name": nm, "from": [x0, y0], "reason": "无合法替代位置"})
            items[i]["_drop"] = True
            continue
        cands.sort()
        _, _, _, nx, ny, d = cands[0]
        mark(occ, nx, ny, w, h, True)
        if nm == "Road_01":
            for dx in range(w):
                for dy in range(h):
                    road_cells.add((nx + dx, ny + dy))
        it["gridX"], it["gridY"] = nx, ny
        adjustments.append({
            "index": i, "name": nm, "effectiveName": effective_name(nm),
            "from": [x0, y0], "to": [nx, ny], "moveGrid": [nx - x0, ny - y0],
            "worldShift": round(d, 3), "size": [w, h],
            "reason": v["reason"], "badCells": len(v["badCells"]),
            "badCellDetail": v["reasonCells"],
        })
    out_items = [it for it in items if not it.pop("_drop", False)]
    revised = {"version": data.get("version", 1), "buildings": out_items}
    return revised, adjustments, unplaced


def main():
    z = get_zoning()
    files = ["r56_town60_mixed.json"] + [f"random_{s}.json" for s in range(5601, 5621)]
    log = {}
    for f in files:
        p = INPUT / f
        name = p.stem.replace("r56_", "")
        data = load_layout(p)
        audit = audit_layout(z, name, data)
        revised, adjustments, unplaced = revise_layout(z, name, data, audit)
        recheck = audit_layout(z, name + "_rev", revised)
        out_name = name + "_rev"
        (REVISED / (out_name + ".json")).write_text(json.dumps(revised, ensure_ascii=False, indent=1), encoding="utf-8")
        log[out_name] = {
            "source": f, "originalEntries": len(data["buildings"]), "revisedEntries": len(revised["buildings"]),
            "oldViolations": audit["violationCount"], "adjustments": adjustments, "unplaced": unplaced,
            "recheckViolations": recheck["violationCount"], "recheckBadCells": recheck["badCellCount"],
        }
        print(f"{out_name:17s} oldVio={audit['violationCount']:2d} moved={len(adjustments):2d} unplaced={len(unplaced)} recheckVio={recheck['violationCount']} badCells={recheck['badCellCount']}")
    (EVAL / "revised_adjustments.json").write_text(json.dumps(log, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
