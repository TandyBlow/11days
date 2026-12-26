# -*- coding: utf-8 -*-
"""R12.1: build player scenario plans (relocation/place/demolish/road) and shots from natural seed saves."""
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
STORE = ROOT / "Builds/Windows_Unity6/R12.1试玩存档"
SPECS = ROOT / "Tools/r121/specs"
CFG = {b["id"]: b for b in json.load(open(ROOT / "Assets/Resources/EconomyR3/r2_rec_config.json", encoding="utf-8-sig"))["buildings"]}
for d in json.load(open(ROOT / "Assets/Resources/R61/r61_decoration_economy.json", encoding="utf-8-sig"))["entries"]:
    CFG.setdefault(d["id"], {"w": d["w"], "h": d["h"], "swap_footprint": d.get("swap_footprint", False), "cost": d.get("price", 0)})
OV = {"stilt_house": {"cost": 330}, "villa": {"income": 300}, "pottery_shop": {"price": 46}, "coastal_restaurant": {"sales": 24}}
MAPM = json.load(open(ROOT / "Assets/Resources/EconomyR3/real_map_r55.json", encoding="utf-8-sig"))
W, H = MAPM["w"], MAPM["h"]
CELLS = []
for v, c in MAPM["rle"]:
    CELLS += [v] * c


def fp(bid, rot):
    d = CFG[bid]
    w, h = d["w"], d["h"]
    if d.get("swap_footprint") and (rot & 1):
        return h, w
    return w, h


def in_plaza(x, y):
    cx, cy = 31.5, 56.5
    return (x - cx) ** 2 + (y - cy) ** 2 < 11.0 ** 2


def load_engine(path):
    sv = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    return json.loads(sv["economyR3State"])["engine"]


def occ_set(eng, skip_uid=None):
    occ = set()
    for b in eng["buildings"]:
        if b["uid"] == skip_uid:
            continue
        w, h = fp(b["bid"], b.get("rot", 0))
        for dx in range(w):
            for dy in range(h):
                occ.add((b["x"] + dx, b["y"] + dy))
    return occ


def free_rect(occ, x, y, w, h):
    if x < 0 or y < 0 or x + w > W or y + h > H:
        return False
    for dx in range(w):
        for dy in range(h):
            if CELLS[(y + dy) * W + (x + dx)] != 0 or (x + dx, y + dy) in occ:
                return False
    return True


def find_cell(occ, w, h, near=None, exclude=set()):
    best = None
    for y in range(2, H - h - 2):
        for x in range(2, W - w - 2):
            if in_plaza(x + w / 2.0, y + h / 2.0):
                continue
            if any((x + dx, y + dy) in exclude for dx in range(w) for dy in range(h)):
                continue
            if not free_rect(occ, x, y, w, h):
                continue
            score = 0 if near is None else abs(x - near[0]) + abs(y - near[1])
            if best is None or score < best[0]:
                best = (score, x, y)
                if near is None:
                    return x, y
    return (best[1], best[2]) if best else None


def find_road_pair(occ):
    for y in range(2, H - 6, 2):
        for x in range(2, W - 10, 2):
            if in_plaza(x + 2, y + 1) or in_plaza(x + 4, y + 1):
                continue
            if free_rect(occ, x, y, 2, 2) and free_rect(occ, x + 2, y, 2, 2):
                return [[x, y], [x + 2, y]]
    return None


def main():
    SPECS.mkdir(parents=True, exist_ok=True)
    # 1) relocation / rebuild / road plan on a day-9 morning natural save
    src = STORE / "seed_relocation/savegame.json"
    eng = load_engine(src)
    occ0 = occ_set(eng)
    cands = [b for b in eng["buildings"] if not b.get("is_road") and not b.get("is_gift") and b.get("state", 1) == 1
             and b["bid"] in ("harbor_hut", "garden_cabin", "stilt_house", "stone_house", "row_house", "stall", "farm") and b["bid"] in CFG]
    cands.sort(key=lambda b: (0 if b["bid"] == "harbor_hut" else 1 if b["bid"] == "garden_cabin" else 2, b["uid"]))
    pick = cands[0]
    bw, bh = fp(pick["bid"], pick["rot"])
    own = {(pick["x"] + dx, pick["y"] + dy) for dx in range(bw) for dy in range(bh)}
    occ_wo = occ_set(eng, skip_uid=pick["uid"])
    t1 = find_cell(occ_wo, bw, bh, near=(pick["x"], pick["y"]), exclude=own)
    occ1 = set(occ0) - own
    for dx in range(bw):
        for dy in range(bh):
            occ1.add((t1[0] + dx, t1[1] + dy))
    t2 = find_cell(occ_wo, bw, bh, near=(t1[0], t1[1]), exclude={(t1[0] + dx, t1[1] + dy) for dx in range(bw) for dy in range(bh)})
    occ2 = set(occ_wo)
    for dx in range(bw):
        for dy in range(bh):
            occ2.add((t2[0] + dx, t2[1] + dy))
    place_cell = find_cell(occ2, 2, 2, near=(t2[0], t2[1]))
    if place_cell is None:
        place_cell = find_cell(occ2, 4, 4, near=(t2[0], t2[1]))
    place_bid = "stall" if fp("stall", 0) == (2, 2) else "garden_cabin"
    pw, ph = fp(place_bid, 0)
    occ3 = set(occ2)
    for dx in range(pw):
        for dy in range(ph):
            occ3.add((place_cell[0] + dx, place_cell[1] + dy))
    roads = find_road_pair(occ3)
    acts = [
        {"op": "move", "bid": pick["bid"], "from": [pick["x"], pick["y"]], "to": [t1[0], t1[1]], "at_remaining": 115.0},
        {"op": "move", "bid": pick["bid"], "from": [t1[0], t1[1]], "to": [t2[0], t2[1]], "at_remaining": 111.0},
        {"op": "place", "bid": place_bid, "x": place_cell[0], "y": place_cell[1], "rot": 0, "at_remaining": 107.0},
        {"op": "demolish", "bid": place_bid, "x": place_cell[0], "y": place_cell[1], "at_remaining": 103.0},
    ]
    if roads:
        acts.append({"op": "road", "cells": roads, "at_remaining": 99.0})
    cx, cy = t2[0] + bw / 2.0, t2[1] + bh / 2.0
    shots = [
        {"day": 9, "file": "r121_reloc_overview.png", "cx": 50, "cy": 65, "ortho": 14, "at_remaining": 116.0},
        {"day": 9, "file": "r121_reloc_move1.png", "cx": round(cx, 1), "cy": round(cy, 1), "ortho": 3.2, "at_remaining": 109.0},
        {"day": 9, "file": "r121_reloc_move2.png", "cx": round(cx, 1), "cy": round(cy, 1), "ortho": 3.2, "at_remaining": 101.0},
        {"day": 9, "file": "r121_reloc_road.png", "cx": round(cx, 1), "cy": round(cy, 1), "ortho": 3.2, "at_remaining": 93.0},
    ]
    plan = {"town": "r121_relocate", "mode": "continue", "days": [{"day": 9, "actions": acts}], "shots": shots,
            "stop": {"type": "day_end", "day": 9, "save_remaining": 1.0}}
    (SPECS / "plan_r121_relocate.json").write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    reloc_info = {"pick": pick, "t1": t1, "t2": t2, "place": place_bid, "place_cell": place_cell, "roads": roads,
                  "bw": bw, "bh": bh, "funds": eng["funds"], "moves_today": eng.get("moves_today", 0)}
    print("relocate", reloc_info)

    # 2) combo seed shots: find garden_class member cluster (big_tree, bench, garden_cabin)
    eng2 = load_engine(STORE / "seed_combos/savegame.json")
    byb = {}
    for b in eng2["buildings"]:
        if b["bid"] in ("big_tree", "bench", "garden_cabin") and not b.get("is_road"):
            w, h = fp(b["bid"], b.get("rot", 0))
            byb.setdefault(b["bid"], []).append((b["x"] + w / 2.0, b["y"] + h / 2.0))
    best = None
    for a in byb.get("garden_cabin", []):
        for bb in byb.get("bench", []):
            for c in byb.get("big_tree", []):
                span = max(math.hypot(a[0] - bb[0], a[1] - bb[1]), math.hypot(a[0] - c[0], a[1] - c[1]), math.hypot(bb[0] - c[0], bb[1] - c[1]))
                if best is None or span < best[0]:
                    best = (span, a, bb, c)
    combo_shots = [{"day": 9, "file": "r121_combo_overview.png", "cx": 50, "cy": 65, "ortho": 14, "at_remaining": 999}]
    combo_center = None
    if best:
        cx = round((best[1][0] + best[2][0] + best[3][0]) / 3.0, 1)
        cy = round((best[1][1] + best[2][1] + best[3][1]) / 3.0, 1)
        combo_center = (cx, cy, round(best[0], 1))
        combo_shots.append({"day": 9, "file": "r121_combo_garden_class.png", "cx": cx, "cy": cy, "ortho": 4.0, "at_remaining": 999})
    plan2 = {"town": "r121_combos", "mode": "continue", "days": [], "shots": combo_shots,
             "stop": {"type": "day_end", "day": 9, "save_remaining": 1.0}}
    (SPECS / "plan_r121_combos_shots.json").write_text(json.dumps(plan2, ensure_ascii=False, indent=1), encoding="utf-8")
    print("combos", combo_center, "counts", {k: len(v) for k, v in byb.items()})

    # 3) seed day3/5/7/9 simple overview shots for resolution + progression evidence
    for name, day in (("seed_day3", 3), ("seed_day5", 5), ("seed_day7", 7), ("seed_day9", 9)):
        e = load_engine(STORE / name / "savegame.json")
        plan3 = {"town": "r121_" + name, "mode": "continue", "days": [],
                 "shots": [{"day": day, "file": "r121_" + name + "_overview.png", "cx": 50, "cy": 65, "ortho": 14, "at_remaining": 999}],
                 "stop": {"type": "day_end", "day": day, "save_remaining": 110.0}}
        (SPECS / ("plan_r121_" + name + "_shots.json")).write_text(json.dumps(plan3, ensure_ascii=False, indent=1), encoding="utf-8")
        print(name, "day", e["day"], "buildings", len(e["buildings"]), "funds", round(e["funds"], 2), "moves_today", e.get("moves_today"), "rebated", e.get("combo_rebated_combos"))


if __name__ == "__main__":
    main()
