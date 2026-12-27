# -*- coding: utf-8 -*-
"""Build the inspection-only fixture snapshot from the real runtime catalog inventory."""
import csv, json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INV = ROOT / "Tools/r1212/out/inventory_after/R1212_catalog_inventory.csv"
BASE = ROOT / "Assets/Resources/Day10R7/snapshots/debug_Town100.json"
MAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
OUT = ROOT / "Assets/Resources/Day10R7/testsnaps/test_r1212_inspect.json"


def variant_b(uid):
    m = 0xFFFFFFFF
    x = (uid * 2654435761 + 97) & m
    k = 2
    h = (x ^ ((k * 0x9E3779B1) & m)) & m
    h = (h ^ (h >> 16)) & m
    h = (h * 0x7FEB352D) & m
    h = (h ^ (h >> 15)) & m
    h = (h * 0x846CA68B) & m
    h = (h ^ (h >> 16)) & m
    return h & 1


def main():
    rows = list(csv.DictReader(open(INV, encoding="utf-8-sig")))
    base = json.load(open(BASE, encoding="utf-8-sig"))
    man = json.load(open(MAN, encoding="utf-8"))["buildings"]
    buildings = []
    uid = 1
    cols = 11
    rows = [r for r in rows if r["category"] != "skin_true"]
    for name in ("r56_bookstore", "r56_fruit_shop"):
        for rot in range(6):
            for is_true in ("0", "1"):
                rows.append({
                    "base_id": name, "style_id": name, "is_true": is_true, "rot": str(rot),
                    "resolved_rid": "%s_v%d" % (name, rot // 2), "type": "Commercial",
                    "data_width": "4", "data_height": "4", "category": "base_missing",
                })
    for i, r in enumerate(rows):
        style = r["style_id"] or r["base_id"]
        rid = r["resolved_rid"]
        bman = man.get(rid, {})
        w = int(float(r.get("data_width") or 0))
        h = int(float(r.get("data_height") or 0))
        if (w <= 0 or h <= 0) and bman.get("size"):
            w, h = int(bman["size"][0]), int(bman["size"][1])
        w = max(1, w or 4)
        h = max(1, h or 4)
        cx = 2 + 8 * (i % cols)
        cy = 2 + 8 * (i // cols)
        kind = "residence" if r["category"].startswith("base") and r["type"] == "Residential" else None
        # type in CSV is building type (Residential/Commerce) from database
        t = (r.get("type") or "").lower()
        kind = "residence" if ("resident" in t or "house" in t or "住宅" in t) else "shop"
        if r["base_id"] == "garden_cabin" or r["base_id"] == "stall":
            kind = "residence" if r["base_id"] == "garden_cabin" else "shop"
        buildings.append({
            "id": "insp_%03d_%s_%s_%s" % (i, style, r["is_true"], r["rot"]),
            "uid": uid,
            "kind": kind,
            "defId": style,
            "baseId": r["base_id"],
            "styleId": style,
            "name": bman.get("cn") or style,
            "x": cx, "y": cy, "w": w, "h": h,
            "rot": int(r["rot"]),
            "isTrue": r["is_true"] == "1",
            "pop": 2 if kind == "residence" else 0,
            "capacity": 4 if kind == "residence" else 0,
            "family": "",
        })
        uid += 1
    # explicit sequence-key coverage: clock SW, tailor SW, courtyard SW_B
    swb_uid = 9103
    while variant_b(swb_uid) != 1:
        swb_uid += 1
    extra = [
        ("r60_clock_shop", "pottery_shop", 9101, 1, 6, 4, "钟表店", "shop"),
        ("r60_tailor", "grocery", 9102, 1, 4, 4, "裁缝店", "shop"),
        ("courtyard_house", "courtyard_house", swb_uid, 1, 8, 8, "庭院住宅", "residence"),
    ]
    for j, (style, base_id, eu, rot, w, h, cn, kind) in enumerate(extra):
        n0 = len(buildings)
        buildings.append({
            "id": "insp_seq_%d_%s" % (j, style), "uid": eu, "kind": kind,
            "defId": style, "baseId": base_id, "styleId": style, "name": cn,
            "x": 2 + 10 * j, "y": 118, "w": w, "h": h, "rot": rot, "isTrue": False,
            "pop": 2 if kind == "residence" else 0, "capacity": 4 if kind == "residence" else 0, "family": "",
        })
    # heart entry in the last free slot
    heart = man.get("heart_of_sea", {})
    hs = heart.get("size") or [8, 8]
    buildings.append({
        "id": "insp_heart_of_sea", "uid": uid, "kind": "heart",
        "defId": "heart_of_sea", "baseId": "heart_of_sea", "styleId": "heart_of_sea",
        "name": heart.get("cn") or "海洋之心",
        "x": 36, "y": 118,
        "w": int(hs[0]), "h": int(hs[1]), "rot": 0, "isTrue": False, "family": "",
    })
    cols = 12
    for i, b in enumerate(buildings):
        b["x"] = 2 + 8 * (i % cols)
        b["y"] = 10 + 7 * (i // cols)
    snap = {
        "schema": "day10-snapshot-1",
        "id": "test_r1212_inspect",
        "title": "R12.1.2 建筑破坏检查",
        "note": "检查入口专用夹具：按运行时正式目录生成，仅用于 -r1212inspect。",
        "source": "inspect_catalog",
        "seed": 20261227,
        "width": 100, "height": 130,
        "grid": base["grid"],
        "terrain": base["terrain"],
        "fountain": {"id": "fountain", "x": 92, "y": 122, "w": 4, "h": 4},
        "plazaKeepOut": {"cells": []},
        "hasHeartOfSea": False,
        "populationTotal": 640,
        "playthrough": 1,
        "buildings": buildings,
    }
    OUT.write_text(json.dumps(snap, ensure_ascii=False, indent=1), encoding="utf-8")
    print("wrote", OUT.relative_to(ROOT), "buildings", len(buildings), "rows", len(rows))


if __name__ == "__main__":
    main()
