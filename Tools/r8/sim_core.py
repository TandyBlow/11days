# -*- coding: utf-8 -*-
"""R8 simulation core: econlab reference engine + r2_rec JSON config + real map, C# fountain parity."""
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "EconomyR3"))

from econlab.engine import Sim, EPS  # noqa: E402
from econlab.maps import GameMap, LAND, SHALLOW, SEA, ROCK  # noqa: E402

MAP_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
CFG_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R61_PATH = os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")
FX, FY, FW, FH = 27, 52, 8, 8


def _in_disc(x, y):
    dx = x - 31 if x > 31 else (31 - (x + 1) if 31 > x + 1 else 0)
    dy = y - 56 if y > 56 else (56 - (y + 1) if 56 > y + 1 else 0)
    return dx * dx + dy * dy < 100


# R11.3 FountainZone parity: 344-cell plaza disc.
PLAZA_CELLS = set((x, y) for x in range(19, 43) for y in range(43, 68) if _in_disc(x, y))
INTERIOR = PLAZA_CELLS


def load_map():
    m = json.load(open(MAP_PATH, encoding="utf-8-sig"))
    w, h = m["w"], m["h"]
    cells = [0] * (w * h)
    p = 0
    for code, n in m["rle"]:
        for _ in range(int(n)):
            cells[p] = int(code)
            p += 1
    return GameMap("unity_sample_scene", 0, w, h, cells, (FX, FY))


def load_data(cfg_path=CFG_PATH, r61=True, overrides=None):
    cfg = json.load(open(cfg_path, encoding="utf-8-sig"))
    rules = dict(cfg["rules"])
    if overrides:
        rules.update(overrides.get("rules", {}))
    crops = {c["id"]: {"name": c["name"], "cycle": float(c["cycle"]), "yield": float(c["yield"])} for c in cfg["crops"]}
    if overrides:
        for cid, ov in overrides.get("crops", {}).items():
            crops[cid].update(ov)
    buildings = []
    by_id = {}
    for b in cfg["buildings"]:
        d = dict(b)
        d.pop("tower_dur", None); d.pop("tower_dmg", None); d.pop("tower_interval", None)
        d.pop("tower_range", None); d.pop("tower_text", None)
        d["tower"] = {}
        if overrides and b["id"] in overrides.get("buildings", {}):
            d.update(overrides["buildings"][b["id"]])
            if "cost" in overrides["buildings"][b["id"]] and d.get("true_eligible"):
                d["cost_ng"] = int(d["cost"] * rules["ng_mult"] + 0.5)
        buildings.append(d)
        by_id[d["id"]] = d
    if r61:
        r = json.load(open(R61_PATH, encoding="utf-8-sig"))
        r61_mult = float(overrides.get("r61_price_mult", 1.0)) if overrides else 1.0
        for e in r["entries"]:
            price = round(float(e["price"]) * r61_mult)
            d = {
                "id": e["id"], "name": e["name"], "cat": "scenery", "day": int(e.get("unlock_day", 1)),
                "w": int(e["w"]), "h": int(e["h"]), "cost": price, "cost_ng": price,
                "true_eligible": False, "defense_range": 0, "ng_only": False, "gift": False,
                "no_tower": True, "tower": {}, "swap_footprint": bool(e.get("swap_footprint")),
                "no_life": False, "shallow_ok": False, "fast_build": False,
                "limit": 0, "pop": 0,
            }
            buildings.append(d)
            by_id[d["id"]] = d
    return {"rules": rules, "crops": crops, "buildings": buildings, "by_id": by_id}


# ---- C# fountain parity: only the 21 interior cells are occupied / blocked ----
_orig_can_place = Sim.can_place
_orig_set_cells = Sim._set_cells
_orig_clear_cells = Sim._clear_cells


def _set_cells(self, b, uid):
    if b.bid == "fountain":
        for (x, y) in PLAZA_CELLS:
            i = y * self.w + x
            if self.occ[i] < 0:
                self.occ[i] = uid
        return
    _orig_set_cells(self, b, uid)


def _clear_cells(self, b):
    if b.bid == "fountain":
        for (x, y) in PLAZA_CELLS:
            i = y * self.w + x
            if self.occ[i] == b.uid:
                self.occ[i] = -1
        return
    _orig_clear_cells(self, b)


def _can_place(self, bid, x, y, ignore_uid=None):
    d = self.by_id[bid]
    w, h = d["w"], d["h"]
    if bid != "fountain":
        for dx in range(w):
            for dy in range(h):
                if (x + dx, y + dy) in INTERIOR:
                    return False
    return _orig_can_place(self, bid, x, y, ignore_uid)


Sim.can_place = _can_place
Sim._set_cells = _set_cells
Sim._clear_cells = _clear_cells


def _root_seed_indices(self, f):
    ra = self.road_at
    W, H = self.w, self.h
    seeds = set()
    for (x, y) in PLAZA_CELLS:
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < W and 0 <= ny < H:
                i = ny * W + nx
                if ra[i] >= 0:
                    seeds.add(i)
    return sorted(seeds)


Sim._root_seed_indices = _root_seed_indices


def make_sim(data=None, playthrough=1, init_fountain=True):
    if data is None:
        data = load_data()
    m = load_map()
    return Sim(m, data, playthrough=playthrough, init_fountain=init_fountain)


def coverage(sim):
    """Union of occupied cells by category, excluding fountain interior."""
    cats = {}
    seen = set()
    for b in sim.buildings:
        if b.bid == "fountain":
            continue
        cat = b.d["cat"]
        n = 0
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                if (xx, yy) not in seen:
                    seen.add((xx, yy))
                    n += 1
        cats[cat] = cats.get(cat, 0) + n
    return {"used": len(seen), "cats": cats}


def main():
    sim = make_sim()
    print("fountain occ cells:", sum(1 for u in sim.occ if u >= 0), "land:", sum(1 for c in sim.cells if c == LAND))
    print("coverage initial:", coverage(sim))


if __name__ == "__main__":
    main()
