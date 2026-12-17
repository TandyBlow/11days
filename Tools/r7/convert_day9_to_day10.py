# -*- coding: utf-8 -*-
"""Convert R7 day-9 town exports (r7-day9-town-1) into day10-snapshot-1 fixtures.

Formal snapshots keep the real building/road/population data; debug Town60/Town100 come from
the shared legacy sample (layout.json + report_buildings.json). The live game does NOT use these
fixtures: it builds the same snapshot from the live ER3 engine at day-10 entry.
"""
import argparse
import hashlib
import json
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAP_PATH = ROOT / "Assets/Resources/EconomyR3/real_map_r55.json"
FALLBACK_DEF_DIR = ROOT / "_r6verify/r7_day9/exported_final"

FORMAL_FILES = [
    "formal_natural_full9.json", "formal_natural_management.json", "formal_residential_dense.json",
    "formal_peripheral_residential.json", "formal_commerce_first.json", "formal_decoration_beautify.json",
]
DEBUG_FILES = {"debug_Town60.json": "Town60", "debug_Town100.json": "Town100"}

SKIN_BASE = {
    "r59_fisher_cottage": "harbor_hut", "r59_shell_cottage": "harbor_hut",
    "r59_flower_vine_cabin": "garden_cabin", "r59_hydrangea_house": "garden_cabin", "r59_color_terrace": "garden_cabin",
    "r59_white_stone_cottage": "stone_house", "r59_duplex_house": "courtyard_house",
    "r59_lemon_courtyard": "courtyard_house", "r59_grape_courtyard": "courtyard_house",
    "r59_sunflower_farmhouse": "courtyard_house", "r59_wisteria_villa": "villa", "r59_knight_manor": "villa",
    "r59_rose_manor": "villa", "r59_seaview_mansion": "villa", "r59_corner_apartment": "apartment",
    "r59_sea_breeze_apartment": "apartment", "r60_fish_stall": "stall", "r60_flower_cart": "stall",
    "r60_lemonade_cart": "stall", "r60_vegetable_stall": "stall", "r60_ice_cream": "bakery",
    "r60_dessert_house": "bakery", "r60_barber": "grocery", "r60_shell_souvenir": "grocery",
    "r60_tailor": "grocery", "r60_clock_shop": "pottery_shop", "r60_instrument_shop": "pottery_shop",
    "r60_herbalist": "cafe", "r60_pottery": "cafe", "r60_wine_bar": "cafe", "r60_carpenter": "cafe",
    "r60_seafood_restaurant": "coastal_restaurant",
}

R61_FAMILY = {
    "r61_hydrangea_bush": "flowerbed", "r61_sunflower_bed": "flowerbed", "r61_lavender_field": "flowerbed",
    "r61_pot_plants": "flowerbed", "r61_lemon_pot": "flowerbed", "r61_waterlily_pond": "flowerbed",
    "r61_birdbath": "flowerbed", "r61_koi_pool": "flowerbed", "r61_street_lamp": "lamp",
    "r61_angel_statue": "angel",
}

R61_IDS = [
    "r61_rose_arch", "r61_wisteria_trellis", "r61_hydrangea_bush", "r61_sunflower_bed", "r61_lavender_field",
    "r61_pot_plants", "r61_fence_white", "r61_lemon_pot", "r61_red_mailbox", "r61_wood_signpost",
    "r61_notice_board", "r61_drinking_fountain", "r61_bike_rack", "r61_street_lamp", "r61_news_kiosk",
    "r61_stone_wall", "r61_cafe_table", "r61_clothesline", "r61_picnic_mat", "r61_wooden_swing",
    "r61_kids_slide", "r61_seesaw", "r61_outdoor_easel", "r61_garden_rocker", "r61_octagon_gazebo",
    "r61_waterlily_pond", "r61_stone_well", "r61_angel_statue", "r61_sundial", "r61_windmill",
    "r61_birdbath", "r61_koi_pool",
]
# Model.cs DefCatalog.R61Families indexes 1..32: 03/04/05/06/08/26/31/32 flowerbed, 14 lamp, 28 angel.
R61_INDEX_FAMILY = {3: "flowerbed", 4: "flowerbed", 5: "flowerbed", 6: "flowerbed", 8: "flowerbed",
                    14: "lamp", 26: "flowerbed", 28: "angel", 31: "flowerbed", 32: "flowerbed"}
R61_BY_INDEX = {i + 1: R61_IDS[i] for i in range(32)}
assert all(R61_BY_INDEX[k] in R61_FAMILY and R61_FAMILY[R61_BY_INDEX[k]] == v for k, v in R61_INDEX_FAMILY.items())
assert len(R61_FAMILY) == len(R61_INDEX_FAMILY)

FOUNTAIN_INTERIOR = [
    (4, 0), (2, 1), (3, 1), (4, 1), (5, 1), (1, 2), (2, 2), (3, 2), (4, 2), (5, 2),
    (0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (0, 4), (1, 4), (2, 4), (3, 4), (1, 5), (2, 5),
]


def load(p):
    with open(p, encoding="utf-8-sig") as f:
        return json.load(f)


def sha256_bytes(b):
    return hashlib.sha256(b).hexdigest()


def decoration_family(did):
    if did in R61_FAMILY:
        return R61_FAMILY[did]
    d = (did or "").lower()
    if "lamp" in d or "街灯" in d:
        return "lamp"
    if any(k in d for k in ("flowerbed", "花坛", "花圃", "花田", "花丛", "睡莲", "锦鲤", "盆栽")):
        return "flowerbed"
    if "tree" in d or "树" in d:
        return "tree"
    if "statue" in d or "angel" in d or "天使" in d:
        return "angel"
    return "passive"


def grid_block():
    return {"cellSize": 0.2, "originX": -4.1, "originY": -12.422, "rotationDeg": 45.0, "scaleY": 0.5,
            "plate": {"x0": -10.77, "x1": 16.61, "y0": -11.16, "y1": 12.54}}


def base_snapshot(sid, title, note, source, map_data):
    return {
        "schema": "day10-snapshot-1", "id": sid, "title": title, "note": note, "source": source,
        "seed": 20261217, "width": 100, "height": 130,
        "grid": grid_block(),
        "terrain": {"rle": map_data["rle"]},
        "fountain": {"id": "fountain", "x": 27, "y": 52, "w": 8, "h": 8},
        "plaza": {"source": "fallback_r55_ellipse"},
        "plazaKeepOut": {"cells": [[27 + dx, 52 + dy] for dx, dy in FOUNTAIN_INTERIOR]},
        "hasHeartOfSea": False,
        "populationTotal": 0,
        "buildings": [],
    }


def formal_snapshot(src, map_data):
    name = src["source"].get("strategy") or src["source"].get("raw_file", "formal")
    sid = Path(src.get("_file", name)).stem
    kind = src["source"].get("kind", "")
    title_map = {
        "natural_management_full9": "正式第九日 · 自然经营（真实 UI 全流程）",
        "natural_management": "正式第九日 · 自然经营（引擎对照）",
        "residential_dense": "正式第九日 · 住宅密集",
        "peripheral_residential": "正式第九日 · 外围住宅",
        "commerce_first": "正式第九日 · 商业优先",
        "decoration_beautify": "正式第九日 · 装饰美化（32 款 R61）",
    }
    title = title_map.get(name, "正式第九日 · " + name)
    note = (src["source"].get("summary") or "") + "；真实引擎状态导出，未改写建筑/人口/资金。"
    snap = base_snapshot(sid, title, note, "r7_day9_export:" + sid + " (" + kind + ")", map_data)
    econ = src.get("economy") or {}
    snap["populationTotal"] = int(econ.get("population") or 0)
    snap["playthrough"] = int(econ.get("playthrough") or 1)
    blds = []
    road_cells_from_rows = set()
    for r in src.get("buildings") or []:
        rid = r.get("id")
        cat = r.get("category")
        if rid == "fountain":
            continue
        x, y, w, h = int(r["x"]), int(r["y"]), int(r["w"]), int(r["h"])
        b = {"id": rid if cat != "road" else "road_" + str(r["uid"]), "uid": int(r["uid"])}
        if cat == "road" or r.get("is_road"):
            b.update({"kind": "road", "defId": "road", "baseId": "road", "styleId": "road", "name": "道路"})
            for yy in range(y, y + h):
                for xx in range(x, x + w):
                    road_cells_from_rows.add((xx, yy))
        elif cat == "residence":
            base = SKIN_BASE.get(rid, rid)
            cap = int((r.get("def") or {}).get("pop_base") or 0) or cap_default(base)
            b.update({"kind": "residence", "defId": rid, "baseId": base, "styleId": rid, "name": r.get("name", rid),
                      "capacity": cap, "isTrue": bool(r.get("is_true"))})
        elif cat in ("commerce", "shop"):
            base = SKIN_BASE.get(rid, rid)
            b.update({"kind": "shop", "defId": rid, "baseId": base, "styleId": rid, "name": r.get("name", rid),
                      "isTrue": bool(r.get("is_true"))})
        elif cat == "scenery":
            if rid == "heart_of_sea":
                snap["hasHeartOfSea"] = True
                b.update({"kind": "other", "defId": rid, "baseId": rid, "styleId": rid, "name": r.get("name", rid)})
            else:
                b.update({"kind": "decoration", "defId": rid, "baseId": rid, "styleId": rid,
                          "name": r.get("name", rid), "family": decoration_family(rid)})
        else:
            b.update({"kind": "other", "defId": rid, "baseId": rid, "styleId": rid, "name": r.get("name", rid)})
        b.update({"x": x, "y": y, "w": w, "h": h, "rot": int(r.get("rot") or 0)})
        blds.append(b)
    blds.sort(key=lambda z: z["uid"])
    snap["buildings"] = blds
    exported_cells = set((int(c[0]), int(c[1])) for c in ((src.get("roads") or {}).get("cells") or []))
    return snap, {"road_cells_rows": len(road_cells_from_rows), "road_cells_export": len(exported_cells),
                  "road_cells_match": road_cells_from_rows == exported_cells}


def debug_snapshot(sid, label, src, town_dir, map_data):
    snap = base_snapshot(sid, "调试布局 · " + label + "（非正式经营）",
                         "共享城镇调试布局，非正式第九日经济存档；人口取住宅容量合计。",
                         "debug_layout:" + label, map_data)
    layout = load(Path(town_dir) / "layout.json")
    report = load(Path(town_dir) / "report_buildings.json")
    uid = 1
    road_cells = set()
    for row in layout.get("buildings") or []:
        if row.get("buildingName") != "Road_01":
            continue
        x, y = int(row["gridX"]), int(row["gridY"])
        snap["buildings"].append({"id": "road_" + str(uid), "uid": uid, "kind": "road", "defId": "road",
                                  "baseId": "road", "styleId": "road", "name": "道路",
                                  "x": x, "y": y, "w": 2, "h": 2, "rot": 0})
        for yy in range(y, y + 2):
            for xx in range(x, x + 2):
                road_cells.add((xx, yy))
        uid += 1
    capacity_total = 0
    for row in report:
        rid = row["id"]
        w, h = (int(v) for v in str(row["size"]).lower().split("x"))
        cat = row.get("category")
        base = SKIN_BASE.get(rid, rid)
        b = {"id": rid, "uid": uid, "defId": rid, "baseId": base, "styleId": rid, "name": row.get("style_cn", rid),
             "x": int(row["gridX"]), "y": int(row["gridY"]), "w": w, "h": h, "rot": int(row.get("rotation") or 0)}
        if cat == "residence":
            cap = None
            b["kind"] = "residence"
            b["capacity"] = cap_default(base)
            capacity_total += b["capacity"]
        elif cat in ("commerce", "shop"):
            b["kind"] = "shop"
        else:
            b["kind"] = "other"
        dc = row.get("door_road_cell")
        if dc and "," in str(dc):
            ex, ey = (int(v) for v in str(dc).split(","))
            b["entranceCell"] = [ex, ey]
            b["entranceSource"] = "debug_door_road_cell"
        snap["buildings"].append(b)
        uid += 1
    snap["populationTotal"] = capacity_total
    snap["playthrough"] = 1
    return snap, {"road_cells": len(road_cells), "report_buildings": len(report),
                  "road_tiles": sum(1 for r in layout.get("buildings") or [] if r.get("buildingName") == "Road_01"),
                  "capacity_total": capacity_total}


POP_BY_BASE = {"harbor_hut": 6, "garden_cabin": 10, "stone_house": 16, "stilt_house": 12,
               "courtyard_house": 24, "row_house": 36, "villa": 12, "apartment": 60,
               "r59_fisher_cottage": 6, "r59_shell_cottage": 6, "r59_flower_vine_cabin": 10,
               "r59_hydrangea_house": 10, "r59_color_terrace": 10, "r59_white_stone_cottage": 16,
               "r59_duplex_house": 24, "r59_lemon_courtyard": 24, "r59_grape_courtyard": 24,
               "r59_sunflower_farmhouse": 24, "r59_wisteria_villa": 12, "r59_knight_manor": 12,
               "r59_rose_manor": 12, "r59_seaview_mansion": 12, "r59_corner_apartment": 60,
               "r59_sea_breeze_apartment": 60}


def cap_default(base):
    return POP_BY_BASE.get(base, 0)


def verify_formal(src, snap, check):
    econ = src.get("economy") or {}
    blds = snap["buildings"]
    cats = Counter(b["kind"] for b in blds)
    r61 = sum(1 for b in blds if b["defId"].startswith("r61_"))
    return {
        "buildings_in_snapshot": len(blds), "by_kind": dict(cats),
        "populationTotal": snap["populationTotal"],
        "residence_capacity": sum(b.get("capacity", 0) for b in blds if b["kind"] == "residence"),
        "r61_decorations": r61, "hasHeartOfSea": snap["hasHeartOfSea"],
        "road_cells_rows": check["road_cells_rows"], "road_cells_export": check["road_cells_export"],
        "road_cells_match": check["road_cells_match"],
        "counts_export": {k: econ.get(k) for k in ("building_count_total", "building_count_non_road", "residence_count",
                                                   "commerce_count", "production_count", "public_count",
                                                   "scenery_count", "road_building_count", "decoration_count",
                                                   "population", "funds", "road_cells", "road_components")},
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--export-dir", default=str(FALLBACK_DEF_DIR))
    ap.add_argument("--town-root", default=str(ROOT / "_simshots/r6_fix/town"))
    ap.add_argument("--out", default=str(ROOT / "Assets/Resources/Day10R7/snapshots"))
    ap.add_argument("--report", default=str(ROOT / "docs/r7/snapshot_conversion_report.json"))
    a = ap.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    map_data = load(MAP_PATH)
    assert sum(n for _, n in map_data["rle"]) == 13000, "map rle must cover 100x130"
    report = {"schema": "r7-snapshot-conversion-1", "map_terrain_hash": map_data.get("terrain_hash"),
              "files": {}, "formal": {}, "debug": {}}
    for fname in FORMAL_FILES:
        p = Path(a.export_dir) / fname
        src = load(p)
        src["_file"] = fname
        snap, check = formal_snapshot(src, map_data)
        outp = out / fname
        text = json.dumps(snap, ensure_ascii=False, separators=(",", ":"))
        outp.write_text(text, encoding="utf-8")
        report["files"][fname] = {"bytes": outp.stat().st_size, "sha256": sha256_bytes(text.encode("utf-8")),
                                  "source_sha256": sha256_bytes(p.read_bytes())}
        report["formal"][fname] = verify_formal(src, snap, check)
    for fname, label in DEBUG_FILES.items():
        town_dir = Path(a.town_root) / label
        snap, check = debug_snapshot(Path(fname).stem, label, None, town_dir, map_data)
        outp = out / fname
        text = json.dumps(snap, ensure_ascii=False, separators=(",", ":"))
        outp.write_text(text, encoding="utf-8")
        report["files"][fname] = {"bytes": outp.stat().st_size, "sha256": sha256_bytes(text.encode("utf-8")),
                                  "source_layout_sha256": sha256_bytes((town_dir / "layout.json").read_bytes()),
                                  "source_report_sha256": sha256_bytes((town_dir / "report_buildings.json").read_bytes())}
        report["debug"][fname] = dict(check, populationTotal=snap["populationTotal"],
                                      by_kind=dict(Counter(b["kind"] for b in snap["buildings"])))
    rp = Path(a.report)
    rp.parent.mkdir(parents=True, exist_ok=True)
    rp.write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({"out": str(out), "files": list(report["files"].keys()),
                      "formal": {k: {"n": v["buildings_in_snapshot"], "pop": v["populationTotal"],
                                     "cap": v["residence_capacity"], "r61": v["r61_decorations"],
                                     "road_match": v["road_cells_match"]} for k, v in report["formal"].items()},
                      "debug": report["debug"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()
