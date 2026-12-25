# -*- coding: utf-8 -*-
"""R11.6.2-B: calibrated + new strategy layouts and demand-driven online planner."""
import copy, json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
import layout  # noqa: E402
import pack  # noqa: E402
import econ_r8 as E  # noqa: E402
from sim_core import load_data, make_sim, EPS  # noqa: E402

R0, C0 = [15, 22, 35, 40, 45], [4, 9, 22, 32]
R1, C1 = [15, 22, 28, 35, 40, 45], [4, 9, 15, 22, 32, 38]
RECIPES_CAL = {
    "core": ["public_big", "public_small", "res_early", "shop_core", "res_big", "shop_mid", "well"],
    "mid": ["public_small", "res_early", "shop_core", "shop_mid", "res_big", "production", "well"],
    "outer": ["production", "well", "res_early", "shop_core", "res_big", "shop_mid", "public_small"],
}
SAVE_ORDER = ["market", "clinic", "clock_tower", "lookout", "villa", "apartment", "coastal_restaurant",
              "pottery_shop", "row_house", "courtyard_house", "cafe"]
DECOR_RATIO = {"balanced_c": 0.06, "residence_c": 0.04, "commercial_c": 0.06, "agriculture_c": 0.04,
               "compact_c": 0.0, "beautify_c": 0.34, "defense": 0.04, "organic": 0.12,
               "expansion": 0.06, "mixed_city": 0.12}
RECIPES_CORE_PUB = {
    "core": ["public_big", "public_small", "res_big", "res_early", "shop_core", "shop_mid", "well"],
    "mid": ["public_big", "public_small", "shop_core", "res_big", "shop_mid", "res_early", "production", "well"],
    "outer": ["production", "well", "res_early", "shop_core", "res_big", "shop_mid", "public_small"],
}

PUBLIC_DEFAULT = ["clinic", "market", "well", "clock_tower", "lookout"]
PUBLIC_DEF = ["clinic", "market", "clock_tower", "lookout", "heart_of_sea"]
MUST_MIXED = ["harbor_hut", "garden_cabin", "stone_house", "stilt_house", "courtyard_house", "row_house", "villa",
              "apartment", "stall", "bakery", "grocery", "fish_shop", "flower_shop", "cafe", "pottery_shop",
              "coastal_restaurant", "farm", "orchard", "fishery", "ranch", "well", "clinic", "market",
              "clock_tower", "lookout", "heart_of_sea"]

DECOR_SMALL = [("big_tree", 8), ("flowerbed", 6), ("bench", 6), ("lamp", 8), ("r61_street_lamp", 4),
               ("r61_hydrangea_bush", 10), ("r61_pot_plants", 8), ("r61_notice_board", 1),
               ("r61_bike_rack", 2), ("r61_cafe_table", 4), ("r61_red_mailbox", 2), ("r61_wood_signpost", 2),
               ("r61_fence_white", 10), ("r61_rose_arch", 2), ("r61_octagon_gazebo", 1),
               ("r61_waterlily_pond", 1)]
DECOR_BEAUTY = [("big_tree", 14), ("flowerbed", 16), ("bench", 12), ("lamp", 12), ("r61_hydrangea_bush", 14),
                ("r61_lavender_field", 4), ("r61_rose_arch", 6), ("r61_wisteria_trellis", 2),
                ("r61_garden_rocker", 2), ("r61_wooden_swing", 2), ("r61_picnic_mat", 6),
                ("r61_waterlily_pond", 1), ("r61_octagon_gazebo", 1), ("r61_stone_well", 1),
                ("r61_pot_plants", 12), ("r61_fence_white", 12), ("r61_sunflower_bed", 4),
                ("r61_lemon_pot", 4), ("r61_birdbath", 2), ("r61_koi_pool", 1), ("r61_windmill", 1),
                ("r61_street_lamp", 8), ("r61_cafe_table", 6), ("r61_notice_board", 1),
                ("r61_bike_rack", 2), ("r61_red_mailbox", 2), ("r61_wood_signpost", 2)]
DECOR_MIXED = [("big_tree", 10), ("flowerbed", 8), ("bench", 6), ("lamp", 6), ("r61_street_lamp", 6),
               ("r61_hydrangea_bush", 8), ("r61_pot_plants", 8), ("r61_notice_board", 1), ("r61_bike_rack", 2),
               ("r61_cafe_table", 4), ("r61_red_mailbox", 2), ("r61_wood_signpost", 2), ("r61_fence_white", 6),
               ("r61_rose_arch", 2), ("r61_octagon_gazebo", 1), ("r61_waterlily_pond", 1),
               ("r61_lavender_field", 2), ("r61_sunflower_bed", 2), ("r61_stone_well", 1), ("r61_windmill", 1),
               ("r61_birdbath", 2), ("r61_koi_pool", 1), ("r61_garden_rocker", 1), ("r61_wooden_swing", 1),
               ("r61_picnic_mat", 2), ("r61_clothesline", 1), ("r61_lemon_pot", 2), ("r61_news_kiosk", 1),
               ("r61_stone_wall", 2), ("r61_wisteria_trellis", 1), ("r61_angel_statue", 1), ("r61_sundial", 1)]
DECOR_COMPACT = []

STRATS = {
    "balanced_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                   "spec": {"fishery": 3, "decor": DECOR_SMALL, "queues": {
                       "production": [("orchard", 3), ("ranch", 2), ("farm", 12)],
                       "shop_core": [("bakery", 2), ("grocery", 6), ("fish_shop", 3), ("stall", 3)],
                       "shop_mid": [("cafe", 3), ("coastal_restaurant", 1), ("flower_shop", 3), ("pottery_shop", 1)],
                       "res_early": [("garden_cabin", 8), ("stone_house", 6), ("harbor_hut", 3)],
                       "res_big": [("courtyard_house", 15), ("villa", 2), ("row_house", 6), ("apartment", 1)],
                       "public_big": [("market", 1), ("clinic", 1)],
                       "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 4)]}},
                   "cfg": {"shop_mult": 1.05, "prod_mult": 1.03, "public_order": PUBLIC_DEFAULT}},
    "commercial_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                     "spec": {"fishery": 4, "decor": DECOR_SMALL[:8], "queues": {
                         "production": [("orchard", 4), ("ranch", 2), ("farm", 8)],
                         "shop_core": [("bakery", 4), ("grocery", 8), ("fish_shop", 4), ("stall", 4)],
                         "shop_mid": [("cafe", 4), ("coastal_restaurant", 1), ("flower_shop", 4), ("pottery_shop", 2)],
                         "res_early": [("garden_cabin", 10), ("stone_house", 6), ("harbor_hut", 2)],
                         "res_big": [("courtyard_house", 8), ("row_house", 10), ("apartment", 2)],
                         "public_big": [("market", 1), ("clinic", 1)],
                         "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 4)]}},
                     "cfg": {"shop_mult": 1.18, "prod_mult": 1.02, "public_order": PUBLIC_DEFAULT, "key": "commercial"}},
    "agriculture_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                      "spec": {"fishery": 4, "decor": DECOR_SMALL[:10], "queues": {
                          "production": [("orchard", 5), ("ranch", 3), ("farm", 16)],
                          "shop_core": [("bakery", 3), ("grocery", 6), ("fish_shop", 4), ("stall", 4)],
                          "shop_mid": [("cafe", 2), ("coastal_restaurant", 1), ("flower_shop", 2)],
                          "res_early": [("garden_cabin", 7), ("harbor_hut", 4), ("stone_house", 4)],
                          "res_big": [("row_house", 5), ("courtyard_house", 8)],
                          "public_big": [("market", 1), ("clinic", 1)],
                          "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 4)]}},
                      "cfg": {"shop_mult": 1.02, "prod_mult": 1.03, "public_order": PUBLIC_DEFAULT, "key": "agriculture"}},
    "compact_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                  "spec": {"fishery": 3, "decor": DECOR_COMPACT, "queues": {
                      "production": [("orchard", 2), ("ranch", 1), ("farm", 8)],
                      "shop_core": [("bakery", 3), ("grocery", 8), ("fish_shop", 4), ("stall", 4)],
                      "shop_mid": [("cafe", 3), ("coastal_restaurant", 1), ("flower_shop", 3), ("pottery_shop", 1)],
                      "res_early": [("harbor_hut", 6), ("garden_cabin", 8), ("stone_house", 10)],
                      "res_big": [("row_house", 14), ("courtyard_house", 16), ("apartment", 2), ("villa", 1)],
                      "public_big": [("market", 1), ("clinic", 1)],
                      "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                  "cfg": {"shop_mult": 1.03, "prod_mult": 1.02, "public_order": PUBLIC_DEFAULT, "key": "compact", "decor_ratio": 0.0}},
    "beautify_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                   "spec": {"fishery": 1, "decor": DECOR_BEAUTY, "queues": {
                       "production": [("orchard", 3), ("ranch", 1), ("farm", 4)],
                       "shop_core": [("bakery", 1), ("grocery", 3), ("fish_shop", 1), ("stall", 2)],
                       "shop_mid": [("cafe", 2), ("flower_shop", 3), ("pottery_shop", 1)],
                       "res_early": [("garden_cabin", 8), ("stone_house", 3), ("harbor_hut", 2)],
                       "res_big": [("villa", 4), ("courtyard_house", 8), ("row_house", 3)],
                       "public_big": [("market", 1), ("clinic", 1)],
                       "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                   "cfg": {"shop_mult": 1.05, "prod_mult": 1.03, "public_order": PUBLIC_DEFAULT, "decor_ratio": 0.34}},
    "residence_c": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                    "spec": {"fishery": 2, "decor": DECOR_SMALL[:10], "queues": {
                        "production": [("orchard", 3), ("ranch", 1), ("farm", 8)],
                        "shop_core": [("bakery", 2), ("grocery", 4), ("fish_shop", 2), ("stall", 2)],
                        "shop_mid": [("cafe", 1), ("flower_shop", 1), ("pottery_shop", 1)],
                        "res_early": [("garden_cabin", 18), ("stone_house", 10), ("harbor_hut", 6), ("stilt_house", 2)],
                        "res_big": [("courtyard_house", 22), ("villa", 4), ("row_house", 10), ("apartment", 2)],
                        "public_big": [("market", 1), ("clinic", 1)],
                        "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                    "cfg": {"shop_mult": 1.0, "prod_mult": 1.02, "public_order": PUBLIC_DEFAULT, "key": "residence"}},
    "defense": {"rows": R0, "cols": C0, "recipes": RECIPES_CORE_PUB,
                "spec": {"fishery": 2, "decor": [("big_tree", 4), ("lamp", 4), ("r61_street_lamp", 4), ("r61_fence_white", 6)],
                         "queues": {
                             "production": [("orchard", 2), ("ranch", 1), ("farm", 8)],
                             "shop_core": [("bakery", 2), ("grocery", 4), ("fish_shop", 2), ("stall", 2)],
                             "shop_mid": [("cafe", 2), ("flower_shop", 2), ("coastal_restaurant", 1), ("pottery_shop", 1)],
                             "res_early": [("stone_house", 10), ("garden_cabin", 6), ("harbor_hut", 2)],
                             "res_big": [("courtyard_house", 12), ("row_house", 8), ("apartment", 2), ("villa", 1)],
                             "public_big": [("market", 1), ("clinic", 1), ("heart_of_sea", 1)],
                             "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                "cfg": {"shop_mult": 1.03, "prod_mult": 1.03, "public_order": PUBLIC_DEF, "key": "defense", "must": ["heart_of_sea"]}},
    "organic": {"rows": R0, "cols": C0, "recipes": RECIPES_CAL,
                "spec": {"fishery": 2, "decor": DECOR_SMALL[:10], "queues": {
                    "production": [("orchard", 3), ("ranch", 1), ("farm", 8)],
                    "shop_core": [("bakery", 2), ("grocery", 5), ("fish_shop", 2), ("stall", 2)],
                    "shop_mid": [("cafe", 2), ("flower_shop", 2), ("pottery_shop", 1), ("coastal_restaurant", 1)],
                    "res_early": [("harbor_hut", 4), ("garden_cabin", 6), ("stone_house", 6), ("stilt_house", 1)],
                    "res_big": [("courtyard_house", 10), ("row_house", 6), ("villa", 1), ("apartment", 1)],
                    "public_big": [("market", 1), ("clinic", 1)],
                    "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                "cfg": {"shop_mult": 1.03, "prod_mult": 1.02, "public_order": PUBLIC_DEFAULT, "key": "organic"}},
    "expansion": {"rows": R1, "cols": C1, "recipes": RECIPES_CAL,
                  "spec": {"fishery": 4, "decor": DECOR_SMALL[:12], "queues": {
                      "production": [("orchard", 4), ("ranch", 2), ("farm", 12)],
                      "shop_core": [("bakery", 3), ("grocery", 6), ("fish_shop", 3), ("stall", 3)],
                      "shop_mid": [("cafe", 3), ("flower_shop", 3), ("pottery_shop", 1), ("coastal_restaurant", 1)],
                      "res_early": [("harbor_hut", 4), ("garden_cabin", 8), ("stone_house", 8), ("stilt_house", 2)],
                      "res_big": [("courtyard_house", 16), ("row_house", 8), ("villa", 2), ("apartment", 2)],
                      "public_big": [("market", 1), ("clinic", 1)],
                      "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 4)]}},
                  "cfg": {"shop_mult": 1.05, "prod_mult": 1.03, "public_order": PUBLIC_DEFAULT, "key": "expansion"}},
    "mixed_city": {"rows": R1, "cols": C1, "recipes": RECIPES_CORE_PUB,
                   "spec": {"fishery": 2, "decor": DECOR_MIXED, "queues": {
                       "production": [("orchard", 3), ("ranch", 2), ("farm", 10)],
                       "shop_core": [("bakery", 2), ("grocery", 3), ("fish_shop", 2), ("stall", 3)],
                       "shop_mid": [("cafe", 2), ("coastal_restaurant", 1), ("flower_shop", 2), ("pottery_shop", 1)],
                       "res_early": [("harbor_hut", 3), ("garden_cabin", 4), ("stone_house", 4), ("stilt_house", 2)],
                       "res_big": [("courtyard_house", 8), ("row_house", 4), ("villa", 1), ("apartment", 2)],
                       "public_big": [("heart_of_sea", 1), ("market", 1), ("clinic", 1)],
                       "public_small": [("clock_tower", 1), ("lookout", 1)], "well": [("well", 2)]}},
                   "cfg": {"shop_mult": 1.05, "prod_mult": 1.03, "public_order": PUBLIC_DEF, "must": MUST_MIXED,
                           "decor_ratio": 0.16}},
}


SAVE_ORDERS = {
    "balanced_c": ["clinic", "market", "courtyard_house", "row_house", "villa", "clock_tower", "lookout"],
    "residence_c": ["courtyard_house", "row_house", "villa", "apartment", "clinic", "market", "clock_tower", "lookout"],
    "commercial_c": ["flower_shop", "cafe", "pottery_shop", "coastal_restaurant", "market", "clock_tower", "clinic"],
    "agriculture_c": ["clinic", "market", "ranch", "courtyard_house", "clock_tower", "row_house", "lookout"],
    "compact_c": ["row_house", "apartment", "courtyard_house", "clinic", "market", "lookout", "clock_tower"],
    "beautify_c": ["villa", "courtyard_house", "clinic", "market", "clock_tower", "lookout", "coastal_restaurant"],
    "defense": ["clinic", "market", "clock_tower", "lookout", "courtyard_house", "row_house"],
    "organic": ["clinic", "market", "courtyard_house", "row_house", "cafe", "clock_tower", "villa", "apartment"],
    "expansion": ["courtyard_house", "row_house", "apartment", "market", "clinic", "lookout", "clock_tower"],
    "mixed_city": ["market", "clinic", "apartment", "coastal_restaurant", "pottery_shop", "lookout", "clock_tower"],
}
for _sn, _st in STRATS.items():
    _st["cfg"].setdefault("decor_ratio", DECOR_RATIO.get(_sn, 0.06))
    _st["cfg"]["save_order"] = SAVE_ORDERS.get(_sn, SAVE_ORDER)
    _st["cfg"]["prod_mult"] = min(_st["cfg"].get("prod_mult", 1.0), 0.98)


def _place_manual(t, bid):
    d = t.defs[bid]
    w, h = d["w"], d["h"]
    best = None
    for y in range(0, t.h - h + 1, 2):
        for x in range(0, t.w - w + 1, 2):
            cells = [(x + dx, y + dy) for dx in range(w) for dy in range(h)]
            if any(c in t.blocked_cells for c in cells):
                continue
            if any(t.grid[cy][cx] != 0 for cx, cy in cells):
                continue
            if any((cx // 2, cy // 2) in t.roads or (cx // 2, cy // 2) in t.occ for cx, cy in cells):
                continue
            if not pack.touches_road_cells(t, cells):
                continue
            ring = math.hypot(x / 2.0 + w / 4.0 - pack.PLAZA_CX, y / 2.0 + h / 4.0 - pack.PLAZA_CY)
            if best is None or ring < best[0]:
                best = (ring, x, y, cells)
    if best is None:
        return False
    _, x, y, cells = best
    t.mark_cells(set(cells))
    t.buildings.append((bid, x, y, 0))
    return True


def build_layout(name):
    st = STRATS[name]
    pack.ROAD_ROWS, pack.ROAD_COLS, pack.RECIPES = st["rows"], st["cols"], st["recipes"]
    pack.STRATEGIES[name] = st["spec"]
    t = pack.pack(name, use_decor=False)
    have = set(b[0] for b in t.buildings)
    qs = st["spec"].get("queues", {})
    wanted = [q[0] for q in qs.get("public_big", []) + qs.get("public_small", [])]
    for bid in ("market", "clinic", "clock_tower", "lookout"):
        if bid in wanted and bid not in have:
            if _place_manual(t, bid):
                print("  ++ manual", name, bid, t.buildings[-1][1:3])
    if st["spec"].get("decor"):
        n = pack.add_cell_decor(t, st["spec"]["decor"])
        t.decor_placed = n
    return t


def stats_of(sim):
    pop = sim.total_pop()
    shopcap = 0.0
    prodrate = 0.0
    for b in sim.buildings:
        if b.is_road or b.state not in (0, 1):
            continue
        d = b.d
        cat = d["cat"]
        if cat == "residence":
            if b.state == 0:
                pop += d.get("pop", 0)
            if d.get("coast_goods"):
                prodrate += d["coast_goods"] / 60.0
        elif cat == "commerce":
            shopcap += b.b.get("sales_ps", 0.0) if b.state == 1 else d["sales"] / 60.0
        elif cat == "production":
            if b.bid == "farm":
                c = sim.crops[b.crop]
                prodrate += c["yield"] / c["cycle"]
            elif b.b.get("cycle"):
                prodrate += b.b["yield"] / b.b["cycle"]
            elif d.get("cycle"):
                prodrate += d.get("out", 0.0) / d["cycle"]
    return pop, shopcap, prodrate


DEF_RES = {"stone_house": 0, "courtyard_house": 1, "row_house": 2, "apartment": 3, "villa": 4,
           "stilt_house": 5, "garden_cabin": 6, "harbor_hut": 7}
PUB_KEY = {"lookout": 0, "clock_tower": 1, "market": 2, "clinic": 3, "heart_of_sea": 4, "well": 5}


class DemandPicker:
    def __init__(self, items, cfg):
        self.items = items
        self.cfg = cfg
        self.prim = [it for it in items if it["kind"] == "place" and it["cat"] in ("residence", "commerce", "production")]
        self.pub = [it for it in items if it["kind"] == "place" and it["cat"] == "public"]
        self.decor = [it for it in items if it["kind"] == "place" and it["cat"] == "scenery"]
        self.must = set(cfg.get("must", []))
        self.built_bids = set()
        self.spent = 0.0
        self.decor_spent = 0.0
        pt = sum(it["cost"] for it in self.prim + self.pub)
        dt = sum(it["cost"] for it in self.decor)
        self.decor_ratio = cfg.get("decor_ratio", (dt / pt if pt else 0.0))
        self.reserve = cfg.get("min_cash", 4.0)
        self.save_wait = {}
        self.save_skip = set()
        self.save_last = []

    def note(self, it):
        self.built_bids.add(it["bid"])
        if it.get("cat") == "scenery":
            self.decor_spent += it["cost"]
        else:
            self.spent += it["cost"]

    @staticmethod
    def _missing(it, out=None):
        if out is None:
            out = {}
        for p in it["prereq"]:
            if p["done"] or p["id"] in out:
                continue
            out[p["id"]] = p
            DemandPicker._missing(p, out)
        return out

    def _total(self, it):
        return it["cost"] + sum(o["cost"] for o in self._missing(it).values())

    def _aff(self, it, sim, keep=0.0):
        return self._total(it) + self.reserve + keep <= sim.funds + EPS

    def _key(self, it, cat):
        mode = self.cfg.get("key", "default")
        if mode == "organic":
            return (round(it["ring"], 1), it["cost"], it["y"], it["x"])
        if mode == "compact":
            d = it.get("bid") and None
            area = max(it.get("area", 1), 1)
            if cat == "residence":
                pop = {"harbor_hut": 6, "garden_cabin": 10, "stone_house": 16, "stilt_house": 12,
                       "courtyard_house": 24, "row_house": 36, "villa": 12, "apartment": 60}.get(it["bid"], 0)
                return (-pop / area, it["cost"], round(it["ring"], 2), it["y"], it["x"])
            if cat == "commerce":
                val = {"stall": 66, "bakery": 185, "grocery": 257, "fish_shop": 238, "flower_shop": 176,
                       "cafe": 317, "pottery_shop": 352, "coastal_restaurant": 774}.get(it["bid"], 0)
                return (-val / area, it["cost"], round(it["ring"], 2), it["y"], it["x"])
            return (it["cost"], round(it["ring"], 2), it["y"], it["x"])
        if mode == "commercial" and cat == "commerce":
            price = {"stall": 11, "bakery": 15.4, "grocery": 14.3, "fish_shop": 19.8, "flower_shop": 22,
                     "cafe": 26.4, "pottery_shop": 44, "coastal_restaurant": 35.2}.get(it["bid"], 0)
            return (-price, it["cost"], round(it["ring"], 2), it["y"], it["x"])
        if mode == "agriculture" and cat == "production":
            return (it["cost"], round(it["ring"], 2), it["y"], it["x"])
        if mode == "defense":
            if cat == "residence":
                return (DEF_RES.get(it["bid"], 9), round(it["ring"], 2), it["cost"], it["y"], it["x"])
            return (it["cost"], round(it["ring"], 2), it["y"], it["x"])
        if mode == "expansion":
            return (-it.get("area", 0), round(it["ring"], 2), it["cost"], it["y"], it["x"])
        return (it["cost"], round(it["ring"], 2), it["y"], it["x"])

    def _best(self, cands, sim, cat, keep=0.0):
        aff = [it for it in cands if self._aff(it, sim, keep)]
        if not aff:
            return None
        aff.sort(key=lambda it: self._key(it, cat))
        return aff[0]

    def _cheapest(self, cands):
        if not cands:
            return None
        return min(cands, key=lambda it: (round(self._total(it), 2), round(it["ring"], 2), it["y"], it["x"]))

    def _pick_public(self, pub, sim, keep=0.0):
        if not pub:
            return None
        order = list(self.cfg.get("public_order", PUBLIC_DEFAULT))
        seen = set()
        for bid in order:
            seen.add(bid)
            cs = [it for it in pub if it["bid"] == bid and self._aff(it, sim, keep)]
            if cs:
                cs.sort(key=lambda it: (round(it["ring"], 2), it["cost"]))
                return cs[0]
        rest = [it for it in pub if it["bid"] not in seen and self._aff(it, sim, keep)]
        if rest:
            rest.sort(key=lambda it: (it["cost"], round(it["ring"], 2)))
            return rest[0]
        return None

    def _save_target(self, sim):
        for bid in self.cfg.get("save_order", []):
            if bid in self.save_skip:
                continue
            cands = [it for it in self.items if it["kind"] == "place" and it["bid"] == bid
                     and not it["done"] and it["unlock"] <= sim.day]
            if not cands:
                continue
            it = cands[0]
            total = self._total(it)
            if total > 2000.0:
                self.save_skip.add(bid)
                continue
            if sim.funds + EPS >= total + self.reserve:
                self.save_wait.pop(bid, None)
                return it, total
            return None
        return None

    def _pick_decor(self, deco, sim, keep=0.0):
        if not deco:
            return None
        aff = [it for it in deco if self._aff(it, sim, keep)]
        if not aff:
            return None
        aff.sort(key=lambda it: (it["bid"] in self.built_bids, it["cost"], round(it["ring"], 2), it["y"], it["x"]))
        return aff[0]

    def pick(self, sim):
        day = sim.day
        av = {"residence": [], "commerce": [], "production": []}
        for it in self.prim:
            if not it["done"] and it["unlock"] <= day:
                av[it["cat"]].append(it)
        pub = [it for it in self.pub if not it["done"] and it["unlock"] <= day]
        deco = [it for it in self.decor if not it["done"] and it["unlock"] <= day]
        pop, shopcap, prodrate = stats_of(sim)
        if self.must and pop >= 20:
            cand = [it for it in av["residence"] + av["commerce"] + av["production"] + pub + deco
                    if it["bid"] in self.must and it["bid"] not in self.built_bids]
            cand.sort(key=lambda it: (round(self._total(it), 2), round(it["ring"], 2), it["y"], it["x"]))
            for it in cand:
                if self._aff(it, sim):
                    return it, self._total(it)
        pick_save = self._save_target(sim)
        if pick_save is not None:
            return pick_save
        rules = sim.rules
        dem = pop * rules["shop_per_min"] / 60.0
        life = pop * rules["life_per_min"] / 60.0
        cons = dem + life
        demand_sec = cons
        stock, cap = sim.stock, sim.cap
        sm = self.cfg.get("shop_mult", 1.05)
        pm = self.cfg.get("prod_mult", 1.03)
        mode = self.cfg.get("key", "default")
        need = None
        if pop == 0 and av["residence"]:
            need = "residence"
        elif mode == "residence" and av["residence"] and shopcap >= dem * 0.75 and (prodrate >= demand_sec * 0.8 or stock >= cap * 0.2):
            need = "residence"
        elif av["commerce"] and shopcap < dem * sm:
            need = "commerce"
        elif av["production"] and ((prodrate < demand_sec * pm and stock < cap * 0.95) or stock < cap * 0.12):
            need = "production"
        elif av["residence"]:
            need = "residence"
        elif av["commerce"]:
            need = "commerce"
        elif av["production"] and prodrate < cons * pm:
            need = "production"
        p = self._pick_public(pub, sim, self.cfg.get("pub_keep", 80.0))
        if p is not None:
            return p, self._total(p)
        pub_hold = 0.0
        if self.cfg.get("save_public") and pop >= 100:
            for bid in self.cfg.get("save_public_order", self.cfg.get("public_order", PUBLIC_DEFAULT)):
                cs = [it for it in pub if it["bid"] == bid]
                if cs:
                    cs.sort(key=lambda it: (round(self._total(it), 2), round(it["ring"], 2)))
                    pub_hold = self._total(cs[0])
                    break
        order = ([need] if need else []) + [c for c in ("residence", "commerce", "production") if c != need]
        eligible = []
        for c in order:
            if not av[c]:
                continue
            if c == "production" and c != need and not (prodrate < demand_sec * pm * 1.05 or stock < cap * 0.2):
                continue
            if c == "commerce" and c != need and not (shopcap < dem * sm * 1.15):
                continue
            eligible += av[c]
            cand = self._best(av[c], sim, c, pub_hold)
            if cand is not None:
                return cand, self._total(cand)
        if self.decor_spent + EPS < self.decor_ratio * max(self.spent + self.decor_spent, 1.0):
            d = self._pick_decor(deco, sim, 100.0 + pub_hold)
            if d is not None:
                return d, self._total(d)
        if pub_hold > 0:
            return None, 0.0
        pool = av[need] if need else eligible
        ch = self._cheapest([it for it in pool if not it.get("done")])
        if ch is not None and self._aff(ch, sim):
            return ch, self._total(ch)
        if need:
            return None, 0.0
        ch = self._cheapest(pub)
        if ch is not None and self._aff(ch, sim):
            return ch, self._total(ch)
        d = self._pick_decor(deco, sim)
        if d is not None:
            return d, self._total(d)
        return None, 0.0


def run(name, data=None, max_per_tick=4, tail_margin=8.0, start_t=8, lag=0.8, day_sec=120, days=9, verbose=True):
    st = STRATS[name]
    t = build_layout(name)
    if data is None:
        data = load_data()
    items, unconn = E.build_items(t)
    rules = data["rules"]
    by_id = data["by_id"]
    road_unit = float(by_id["road"]["cost"])
    for it in items:
        if it["kind"] == "place":
            d = by_id[it["bid"]]
            it["cost"] = float(d["cost"])
            it["unlock"] = int(d["day"])
        else:
            it["cost"] = road_unit * len(it["blocks"])
    picker = DemandPicker(items, st["cfg"])
    sim = make_sim(data)
    E.tutorial_setup(sim, t)
    schedule = []
    waits = []
    wait_start = None
    limit = days * day_sec
    while sim.t < limit:
        local = sim.t - (sim.day - 1) * day_sec
        can_act = sim.t >= start_t and local <= day_sec - tail_margin and sim.day <= days
        if can_act:
            for _ in range(max_per_tick):
                project, total = picker.pick(sim)
                if project is None:
                    break
                if sim.funds + EPS < total + picker.reserve:
                    if wait_start is None:
                        wait_start = sim.t
                    break
                if wait_start is not None:
                    waits.append((sim.day, wait_start, sim.t - wait_start))
                    wait_start = None
                pre = E._next_missing_prereq(project)
                head = pre if pre is not None else project
                if sim.funds + EPS < head["cost"] + picker.reserve:
                    if wait_start is None:
                        wait_start = sim.t
                    break
                if head["kind"] == "road":
                    n = sim.build_road_path([tuple(c) for c in head["cells"]])
                    if n != len(head["cells"]):
                        raise RuntimeError("road op failed %s placed %d/%d funds %.1f" % (name, n, len(head["cells"]), sim.funds))
                else:
                    b = sim.place(head["bid"], head["x"], head["y"])
                    if b is None:
                        raise RuntimeError("place failed %s %s@%d,%d day%d funds%.1f" % (name, head["bid"], head["x"], head["y"], sim.day, sim.funds))
                    picker.note(head)
                head["done"] = True
                head["t_done"] = sim.t
                head["day_done"] = sim.day
                schedule.append((sim.day, day_sec - local - lag, head))
        sim._tick(None)
    sim.finish_game()
    res = {"sim": sim, "schedule": schedule, "items": items, "unconnected": unconn,
           "left_primary": [it for it in items if not it["done"] and it["cat"] != "scenery"],
           "left_decor": [it for it in items if not it["done"] and it["cat"] == "scenery"],
           "layout": t, "day_sec": day_sec, "days": days, "waits": waits}
    if verbose:
        sm = E.summarize(res, name)
        print("[%s] funds %.1f pop %d place %d road %d decor %d left %d/%d actions %d waits %d waste %.1f stock %.1f" % (
            name, sm["final_funds"], sm["final_pop"], sm["n_place"], sm["n_road"], sm["n_decor"],
            sm["left_primary"], sm["left_decor"], sm["actions_items"], len(waits), sm["summary"]["total_waste"], sm["final_stock"]))
    return res


if __name__ == "__main__":
    names = sys.argv[1:] or list(STRATS.keys())
    data = load_data()
    for n in names:
        try:
            r = run(n, data=data)
            sim = r["sim"]
            cnt = {}
            for b in sim.buildings:
                if b.bid in ("fountain", "road"):
                    continue
                if b.state in (0, 1):
                    cnt[b.bid] = cnt.get(b.bid, 0) + 1
            print("   built", dict(sorted(cnt.items())))
        except Exception as ex:
            import traceback
            traceback.print_exc()
            print("!!", n, repr(ex)[:300])
