# -*- coding: utf-8 -*-
"""R12.0 strategy policies: 16 named strategies, 5 skill levels, shared road skeleton + slot cache."""
import json
import math
import os
import random
import zlib

from . import baseline
from . import config as C
from .features import make_r120_sim, R120Sim

SKEL_PATH = os.path.join(C.R120, "config", "road_skeleton.json")
FOUNTAIN_CENTER = (31.0, 56.0)  # fountain (27,52,8,8) center
STRATEGIES = ["balanced", "residence", "commercial", "agriculture", "compact", "beautify", "defense",
              "organic", "expansion", "mixed_city", "premium", "district", "combo", "redevelopment",
              "cheap_spam", "road_exploit"]

SKILL_PROFILES = {
    "first_time": {"cadence": 3, "per_call": 1, "mistakes": True},
    "novice": {"cadence": 2, "per_call": 1, "mistakes": False},
    "optimizer": {"cadence": 1, "per_call": 1, "mistakes": False},
    "ng_defender": {"cadence": 1, "per_call": 1, "mistakes": False},
    "extreme": {"cadence": 1, "per_call": 2, "mistakes": False},
}

_CACHE = {}


def get_skeleton():
    if "skel" not in _CACHE:
        with open(SKEL_PATH, encoding="utf-8") as f:
            data = json.load(f)
        blocks = [(int(b["x"]), int(b["y"])) for b in data["blocks"]]
        parents = [int(b["parent"]) for b in data["blocks"]]
        _CACHE["skel"] = (blocks, parents)
    return _CACHE["skel"]


def _dist_fountain(x, y, w, h):
    gx = max(0, max(x, 27) - min(x + w, 35))
    gy = max(0, max(y, 52) - min(y + h, 60))
    return math.hypot(gx, gy)


def _slots():
    if "slots" in _CACHE:
        return _CACHE["slots"]
    data = baseline.formal_data()
    m = baseline.load_map()
    W, H, cells = m.w, m.h, m.cells
    blocks, _parents = get_skeleton()
    from .baseline import fz
    reserved = set()
    for rx, ry in blocks:
        for dx in (0, 1):
            for dy in (0, 1):
                reserved.add((rx + dx, ry + dy))
    slots = {}
    for bid, d in data["by_id"].items():
        if d["cat"] == "road" or d.get("gift"):
            continue
        w, h = d["w"], d["h"]
        cand = {}
        if bid == "fishery":
            for y in range(0, H - h + 1, 1):
                for x in range(0, W - w + 1, 1):
                    if fz.hits_plaza(x, y, w, h):
                        continue
                    if any((xx, yy) in reserved for yy in range(y, y + h) for xx in range(x, x + w)):
                        continue
                    wn = ln = sn = 0
                    ok = True
                    for yy in range(y, y + h):
                        base = yy * W
                        for xx in range(x, x + w):
                            c = cells[base + xx]
                            if c == 3:
                                ok = False
                                break
                            if c == 2:
                                wn += 1
                            elif c == 1:
                                sn += 1
                                wn += 1
                            else:
                                ln += 1
                        if not ok:
                            break
                    if ok and wn > 0 and (ln > 0 or sn > 0):
                        # attach nearby skeleton blocks (within 4 cells) for optional road service
                        adj = []
                        for bi, (rx, ry) in enumerate(blocks):
                            gx = max(0, max(x, rx) - min(x + w, rx + 2))
                            gy = max(0, max(y, ry) - min(y + h, ry + 2))
                            if gx <= 4 and gy <= 4:
                                adj.append(bi)
                                if len(adj) >= 4:
                                    break
                        cand[(x, y)] = tuple(adj)
        else:
            for bi, (rx, ry) in enumerate(blocks):
                for yy in range(ry - h + 1, ry + 2):
                    for xx in (rx - w, rx + 2):
                        s = cand.get((xx, yy))
                        if s is None:
                            cand[(xx, yy)] = {bi}
                        else:
                            s.add(bi)
                for xx in range(rx - w + 1, rx + 2):
                    for yy in (ry - h, ry + 2):
                        s = cand.get((xx, yy))
                        if s is None:
                            cand[(xx, yy)] = {bi}
                        else:
                            s.add(bi)
            good = {}
            for (x, y), s in cand.items():
                if x < 0 or y < 0 or x + w > W or y + h > H:
                    continue
                if fz.hits_plaza(x, y, w, h):
                    continue
                if any((xx, yy) in reserved for yy in range(y, y + h) for xx in range(x, x + w)):
                    continue
                ok = True
                for yy in range(y, y + h):
                    base = yy * W
                    for xx in range(x, x + w):
                        if cells[base + xx] != 0:
                            ok = False
                            break
                    if not ok:
                        break
                if ok:
                    good[(x, y)] = tuple(sorted(s))
            cand = good
        lst = [{"x": x, "y": y, "adj": adj, "d": round(_dist_fountain(x, y, w, h), 2), "w": w, "h": h}
               for (x, y), adj in cand.items()]
        lst.sort(key=lambda s: (s["d"], s["x"], s["y"]))
        slots[bid] = lst
    _CACHE["slots"] = slots
    _CACHE["data"] = data
    return slots


def get_data():
    if "data" not in _CACHE:
        _slots()
    return _CACHE["data"]


def _summary(sim):
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
    shops = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"]
    prods = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "production"]
    pop = sum(b.b.get("pop", 0) for b in res)
    demand = sum(b.b.get("demand_ps", 0.0) for b in res)
    cap = sum(b.b.get("sales_ps", 0.0) for b in shops if b.accessible)
    life = sum(b.b.get("life_ps", 0.0) for b in res)
    prod_rate = sum((b.b.get("yield", 0.0) / b.b["cycle"]) for b in prods if b.b.get("cycle"))
    harbor = sum(b.b.get("goods_ps", 0.0) for b in res)
    counts = {}
    for b in sim.buildings:
        counts[b.bid] = counts.get(b.bid, 0) + 1
    return {"res": res, "shops": shops, "prods": prods, "pop": pop, "demand": demand, "cap": cap,
            "life": life, "prod_rate": prod_rate, "harbor": harbor, "counts": counts,
            "scenery": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "scenery"]}


class TownStrategy:
    def __init__(self, name, skill="optimizer", seed=0, playthrough=1, params=None):
        self.name = name
        self.skill = skill
        self.seed = int(seed)
        self.playthrough = int(playthrough)
        prof = SKILL_PROFILES[skill]
        self.cadence = int(params.get("cadence", prof["cadence"])) if params else prof["cadence"]
        self.per_call = int(params.get("per_call", prof["per_call"])) if params else prof["per_call"]
        self.mistakes = prof["mistakes"]
        self.reset()

    def reset(self):
        self.call_n = 0
        self.built_blocks = set()
        self.rng = random.Random(zlib.crc32(("%s|%s|%s" % (self.name, self.skill, self.seed)).encode()) + 17)
        self.stats = {"roads_built": 0, "moves": 0, "demolishes": 0, "replaces": 0,
                      "holds": 0, "fails": 0, "redevelop_ops": 0, "first_need_day": 0}
        self._redev_cd = 0
        self._target_combo = None

    def bind(self, sim):
        self.reset()

    # ---------- roads ----------
    def ensure_block(self, sim, bi, max_new=8):
        blocks, parents = get_skeleton()
        chain = []
        cur = bi
        while cur >= 0 and cur not in self.built_blocks:
            chain.append(cur)
            cur = parents[cur]
        if not chain:
            return True
        chain.reverse()
        take = chain[:max_new]
        pts = [blocks[c] for c in take]
        if sim.funds + 1e-9 < 5.0:
            return False
        before = sim.actions
        n = sim.build_road_path(pts, quiet=False)
        for c in take[:n]:
            self.built_blocks.add(c)
        self.stats["roads_built"] += n
        if n == 0:
            self.stats["fails"] += 1
            return False
        if sim.actions == before:
            self.stats["fails"] += 1
        return n > 0

    def _slot_valid(self, sim, bid, s):
        if sim.occ[s["y"] * sim.w + s["x"]] >= 0:
            return False
        return sim.can_place(bid, s["x"], s["y"])

    def pick_slot(self, sim, bid, mode="compact", anchor=None):
        """Return (slot, built_ok). Prefers a valid slot adjacent to an already built skeleton road."""
        sl = _slots().get(bid) or []
        if not sl:
            return None, False
        data = get_data()
        d = data["by_id"][bid]
        is_prod = d["cat"] == "production"
        if bid == "fishery":
            for s in sl:
                if self._slot_valid(sim, bid, s):
                    return s, True
            return None, False
        if mode == "expand":
            for s in reversed(sl):
                if self._slot_valid(sim, bid, s) and any(b in self.built_blocks for b in s["adj"]):
                    return s, True
            nb = 0
            while nb in self.built_blocks:
                nb += 1
            for s in sl:
                if nb in s["adj"] and self._slot_valid(sim, bid, s):
                    return s, False
            return None, False
        elif mode in ("district", "near"):
            # nearest to anchor building rect
            if anchor is None:
                mode = "compact"
                order = range(len(sl))
                anchor = None
            else:
                ax, ay, aw, ah = anchor
                pool = []
                for s in sl:
                    gx = max(0, max(s["x"], ax) - min(s["x"] + s["w"], ax + aw))
                    gy = max(0, max(s["y"], ay) - min(s["y"] + s["h"], ay + ah))
                    pool.append((math.hypot(gx, gy), s))
                    if len(pool) >= 400:
                        break
                pool.sort(key=lambda z: (z[0], z[1]["x"], z[1]["y"]))
                unbuilt = []
                for _dd, s in pool:
                    if not self._slot_valid(sim, bid, s):
                        continue
                    if any(b in self.built_blocks for b in s["adj"]):
                        return s, True
                    unbuilt.append(s)
                if unbuilt:
                    return unbuilt[0], False
                return None, False
        elif mode == "spread":
            pool = []
            anchors = anchor or []
            for s in sl:
                score = 1e9 if not anchors else min(
                    math.hypot(max(0, max(s["x"], ax) - min(s["x"] + s["w"], ax + aw)),
                               max(0, max(s["y"], ay) - min(s["y"] + s["h"], ay + ah)))
                    for ax, ay, aw, ah in anchors)
                pool.append((-score, s))
                if len(pool) >= 400:
                    break
            pool.sort(key=lambda z: (z[0], z[1]["x"], z[1]["y"]))
            unbuilt = []
            for _sc, s in pool:
                if not self._slot_valid(sim, bid, s):
                    continue
                if any(b in self.built_blocks for b in s["adj"]):
                    return s, True
                unbuilt.append(s)
            if unbuilt:
                return unbuilt[0], False
            return None, False
        else:
            order = range(len(sl))
        unbuilt = []
        built = []
        for i in order:
            s = sl[i]
            if not self._slot_valid(sim, bid, s):
                continue
            if any(b in self.built_blocks for b in s["adj"]):
                built.append(s)
                if len(built) >= 2:
                    break
                continue
            if len(unbuilt) < 6:
                unbuilt.append(s)
            if len(unbuilt) >= 6 and mode != "compact":
                break
        if built:
            if len(built) > 1 and self.rng.random() < 0.25:
                return built[1], True
            return built[0], True
        if unbuilt:
            return unbuilt[0], False
        return None, False

    def try_place(self, sim, bid, mode="compact", anchor=None, crop=None, is_true=False, max_new=8):
        d = get_data()["by_id"][bid]
        if not sim.unlocked(bid):
            return False
        cost = sim.unit_cost(bid, is_true=is_true)
        if cost is None or sim.funds + 1e-9 < cost:
            return False
        s, ok = self.pick_slot(sim, bid, mode, anchor)
        if s is None and mode != "compact":
            s, ok = self.pick_slot(sim, bid, "compact", None)
        if s is None:
            return False
        if not ok:
            # build roads to this slot's first unbuilt adjacent block
            for b in s["adj"]:
                if b not in self.built_blocks:
                    return self.ensure_block(sim, b, max_new=max_new)
            return False
        if not sim.can_place(bid, s["x"], s["y"]):
            return False
        b = sim.place(bid, s["x"], s["y"], crop=crop, is_true=is_true)
        if b is None:
            self.stats["fails"] += 1
            return False
        return True

    # ---------- helpers ----------
    def unlocked_nonroad(self, sim):
        out = []
        for bid, d in sim.by_id.items():
            if d["cat"] == "road" or d.get("gift"):
                continue
            if not sim.unlocked(bid):
                continue
            out.append(bid)
        return out

    def affordable(self, sim, bids, is_true=False):
        res = []
        for bid in bids:
            c = sim.unit_cost(bid, is_true=is_true)
            if c is not None and sim.funds + 1e-9 >= c:
                res.append((bid, c))
        return res

    def cheapest_of(self, sim, bids, is_true=False):
        a = self.affordable(sim, bids, is_true=is_true)
        if not a:
            return None
        a.sort(key=lambda z: (z[1], z[0]))
        return a[0][0]

    def best_ratio(self, sim, bids, key="income"):
        data = get_data()["by_id"]
        a = self.affordable(sim, bids)
        if not a:
            return None
        return max(a, key=lambda z: ((data[z[0]].get(key, 0.0) * max(1.0, data[z[0]].get("pop", 1))) / z[1]
                                     if key == "income" else data[z[0]].get(key, 0.0) / z[1], z[0]))[0]

    def bids_of(self, sim, cat):
        key = (sim.day, sim.actions, len(sim.buildings))
        cache = getattr(self, "_bids_cache", None)
        if cache is None or cache[0] != key:
            cache = (key, {})
            self._bids_cache = cache
        if cat not in cache[1]:
            cache[1][cat] = [bid for bid in self.unlocked_nonroad(sim) if get_data()["by_id"][bid]["cat"] == cat]
        return cache[1][cat]

    def best_res(self, sim, ids):
        data = get_data()["by_id"]
        a = self.affordable(sim, ids)
        if not a:
            return None
        a.sort(key=lambda z: (data[z[0]].get("income", 0), -z[1], z[0]), reverse=True)
        if len(a) > 1 and self.rng.random() < 0.25:
            return a[1][0]
        return a[0][0]

    def best_shop(self, sim, ids, prefer=None):
        data = get_data()["by_id"]
        if prefer:
            for p in prefer:
                if p in ids and sim.funds >= data[p]["cost"]:
                    return p
        a = self.affordable(sim, ids)
        if not a:
            return None
        a.sort(key=lambda z: (data[z[0]].get("price", 0) * data[z[0]].get("sales", 0), -z[1], z[0]), reverse=True)
        if len(a) > 1 and self.rng.random() < 0.25:
            return a[1][0]
        return a[0][0]

    def best_prod(self, sim, ids):
        data = get_data()["by_id"]
        a = self.affordable(sim, ids)
        if not a:
            return None

        def rate(b):
            if b == "farm":
                y, c = data[b].get("crop"), None
                return 24.0 / 90.0  # pumpkin
            return data[b].get("out", 0) / max(1.0, data[b].get("cycle", 1))
        a.sort(key=lambda z: (rate(z[0]), -z[1], z[0]), reverse=True)
        if len(a) > 1 and self.rng.random() < 0.25:
            return a[1][0]
        return a[0][0]

    def _need_rates(self, S):
        need_goods = S["life"] + min(S["demand"], S["cap"])
        return need_goods, S["prod_rate"] + S["harbor"]

    # ---------- strategy choosers ----------
    def choose(self, sim):
        """Return (bid, mode, anchor_bid, crop, is_true) or None to hold."""
        name = self.name
        day = sim.day
        S = _summary(sim)
        res_ids = self.bids_of(sim, "residence")
        shop_ids = self.bids_of(sim, "commerce")
        prod_ids = self.bids_of(sim, "production")
        scen_ids = self.bids_of(sim, "scenery")
        need, supply = self._need_rates(S)
        ng = sim.ng
        true_ok = ng

        if self.mistakes and name not in ("organic",):
            # first-time player: ignores goods until day 3, builds cheap houses/shops
            if day < 3 or supply >= need * 0.5:
                if S["counts"].get("stall", 0) < 3 and day >= 2 and sim.funds >= 70:
                    return ("stall", "compact", None, None, False)
                bid = self.cheapest_of(sim, res_ids)
                if bid and day >= 2:
                    return (bid, "compact", None, None, False)
                return None
            bid = self.cheapest_of(sim, prod_ids)
            if bid:
                return (bid, "compact", None, None, False)

        if self.skill == "novice":
            seq = ["residence", "commerce", "residence", "production"]
            k = len([b for b in sim.buildings if not b.is_road and b.bid != "fountain"]) % 4
            cat = seq[k]
            if cat == "residence" and res_ids:
                return (self.cheapest_of(sim, res_ids), "compact", None, None, False)
            if cat == "commerce" and shop_ids:
                return (self.cheapest_of(sim, shop_ids), "compact", None, None, False)
            if cat == "production" and prod_ids:
                return (self.cheapest_of(sim, prod_ids), "compact", None, None, False)
            bid = self.cheapest_of(sim, res_ids + shop_ids)
            if bid:
                return (bid, "compact", None, None, False)
            return None

        if name == "cheap_spam":
            bids = [b for b in self.unlocked_nonroad(sim) if b not in ("fountain", "heart_of_sea")
                    and get_data()["by_id"][b]["cat"] != "scenery"]
            bid = self.cheapest_of(sim, bids)
            return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False) if bid else None

        if name == "organic":
            rng = self.rng
            bids = [b for b in self.unlocked_nonroad(sim)
                    if b not in ("fountain", "heart_of_sea") and not b.startswith("r61_")]
            # weighted toward early cheap types, occasional scenery
            weights = []
            for b in bids:
                d = get_data()["by_id"][b]
                w = 1.0
                if d["cat"] == "residence":
                    w = 3.0
                elif d["cat"] == "commerce":
                    w = 2.5
                elif d["cat"] == "production":
                    w = 2.0
                elif d["cat"] == "scenery":
                    w = 1.2
                elif d["cat"] == "public":
                    w = 0.8
                if d["cost"] > max(200.0, sim.funds * 0.8):
                    w *= 0.25
                weights.append(w)
            aff = [(b, w) for b, w in zip(bids, weights) if sim.funds >= get_data()["by_id"][b]["cost"]]
            if not aff or rng.random() < 0.12:
                return None
            tot = sum(w for _, w in aff)
            r = rng.random() * tot
            for b, w in aff:
                r -= w
                if r <= 0:
                    mode = rng.choice(["compact", "compact", "spread"])
                    return (b, mode, None, None, False)
            return (aff[-1][0], "compact", None, None, False)

        if name == "mixed_city":
            built = set(b.bid for b in sim.buildings)
            missing = [b for b in self.unlocked_nonroad(sim)
                       if b not in built and b not in ("fountain", "heart_of_sea")]
            afford = self.affordable(sim, missing)
            if afford:
                afford.sort(key=lambda z: (z[1], z[0]))
                return (afford[0][0], "compact", None, None, False)
            # keep balanced fallback
            name = "balanced"

        if name == "road_exploit":
            nb = 0
            while nb in self.built_blocks:
                nb += 1
            if nb < 40:
                return ("__road__", "compact", None, None, False)
            if supply < need * 1.0 and prod_ids:
                return (self.cheapest_of(sim, prod_ids), "expand", None, None, False)
            if S["cap"] < S["demand"] * 1.05 and shop_ids:
                return (self.cheapest_of(sim, shop_ids), "expand", None, None, False)
            if res_ids:
                return (self.cheapest_of(sim, res_ids), "expand", None, None, False)
            return None

        if name == "balanced":
            if supply < need * 1.15 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        if name == "residence":
            if supply < need * 1.05 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 0.80 and shop_ids:
                return (self.cheapest_of(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        if name == "commercial":
            if len(S["shops"]) < 2 or S["cap"] < S["demand"] * 1.5:
                bid = self.best_shop(sim, shop_ids)
                if bid:
                    return (bid, "compact", None, None, False)
            if S["demand"] < S["cap"] * 0.5 and res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            if supply < need * 1.10 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if res_ids and S["cap"] < S["demand"] * 2.0:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            if shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            return None

        if name == "agriculture":
            if supply < need * 2.0 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.25 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids and S["counts"].get("farm", 0) + S["counts"].get("orchard", 0) < 14:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            if prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            return None

        if name == "compact":
            data = get_data()["by_id"]

            def per_area(ids, val):
                a = self.affordable(sim, ids)
                if not a:
                    return None
                return max(a, key=lambda z: (val(data[z[0]]) / (data[z[0]]["w"] * data[z[0]]["h"]), z[0]))[0]
            if supply < need * 1.15 and prod_ids:
                bid = per_area(prod_ids, lambda d: (d.get("out", 24) / max(1.0, d.get("cycle", 90))))
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                bid = per_area(shop_ids, lambda d: d.get("price", 0) * d.get("sales", 0))
                return (bid, "compact", None, None, False)
            if res_ids:
                bid = per_area(res_ids, lambda d: d.get("income", 0))
                return (bid, "compact", None, None, False)
            return None

        if name == "beautify":
            decor = [b for b in scen_ids if b in ("bench", "big_tree", "flowerbed", "lamp")]
            if len(S["scenery"]) < int((len(S["res"]) + len(S["shops"])) * 0.7) + 2:
                aff = self.affordable(sim, decor)
                if aff:
                    aff.sort(key=lambda z: (z[1], z[0]))
                    return (aff[0][0], "near", "shopres", None, False)
                if "cafe" in shop_ids and sim.funds >= get_data()["by_id"]["cafe"]["cost"] and S["cap"] < S["demand"] * 1.5:
                    return ("cafe", "near", "shopres", None, False)
            if supply < need * 1.1 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.05 and shop_ids:
                pref = [b for b in ("flower_shop", "cafe") if b in shop_ids and sim.funds >= get_data()["by_id"][b]["cost"]]
                return ((pref[0] if pref else self.best_shop(sim, shop_ids)), "near", "shopres", None, False)
            if res_ids:
                bid = self.best_res(sim, res_ids)
                return (bid, "compact", None, None, False)
            return None

        if name == "defense":
            data = get_data()["by_id"]
            def_bids = [b for b in self.unlocked_nonroad(sim)
                        if data[b].get("defense_range", 0) > 0 and b not in ("fountain", "heart_of_sea")]
            if ng and true_ok:
                tb = [b for b in def_bids if sim.true_allowed(b)]
                if supply < need * 1.0 and prod_ids:
                    bid = self.best_prod(sim, prod_ids)
                    return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
                if S["cap"] < S["demand"] * 0.9 and shop_ids:
                    return (self.best_shop(sim, shop_ids), "compact", None, None, True)
                ta = self.affordable(sim, tb, is_true=True)
                if ta:
                    ta.sort(key=lambda z: (-(data[z[0]]["defense_range"] / z[1]), z[0]))
                    return (ta[0][0], "spread", "defense", None, True)
            # proxy coverage over all defense_range buildings (formal defense_summary only counts NG+ towers)
            area = sum(3.14159 * (data[b.bid].get("defense_range", 0) ** 2)
                       for b in sim.buildings if b.state == 1 and not b.is_gift and not b.is_road
                       and data[b.bid].get("defense_range", 0) > 0)
            cov = min(1.0, area / 5073.0)
            if cov < 0.75:
                # high range per cost, spread out
                cand = [b for b in def_bids if data[b]["defense_range"] >= 10]
                a = self.affordable(sim, cand)
                if a:
                    a.sort(key=lambda z: (-(data[z[0]]["defense_range"] / z[1]), z[0]))
                    return (a[0][0], "spread", "defense", None, False)
            if supply < need * 1.1 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.05 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        if name == "expansion":
            nb = 0
            while nb in self.built_blocks:
                nb += 1
            if nb < min(300, 12 + day * 8) and sim.funds >= 250 and not (supply < need * 0.8):
                return ("__road__", "compact", None, None, False)
            big = ["apartment", "courtyard_house", "row_house", "coastal_restaurant", "ranch", "market",
                   "villa", "pottery_shop", "cafe", "orchard", "clinic", "clock_tower", "lookout"]
            for b in big:
                if b in self.unlocked_nonroad(sim) and sim.funds >= get_data()["by_id"][b]["cost"]:
                    if supply < need * 0.8 and prod_ids:
                        bid = self.best_prod(sim, prod_ids)
                        return (bid, "expand", None, "pumpkin" if bid == "farm" else None, False)
                    if S["cap"] < S["demand"] * 0.8 and shop_ids:
                        return (self.best_shop(sim, shop_ids), "expand", None, None, False)
                    return (b, "expand", None, None, False)
            if supply < need * 1.15 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "expand", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                return (self.best_shop(sim, shop_ids), "expand", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "expand", None, None, False)
            return None

        if name == "premium":
            targets = [b for b in ("apartment", "villa", "coastal_restaurant", "pottery_shop",
                                   "courtyard_house", "cafe", "market", "clock_tower", "lookout")
                       if b in self.unlocked_nonroad(sim)]
            # minimal support first
            if supply < need * 1.0 and prod_ids and sim.funds >= 200:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 0.9 and shop_ids and len(S["res"]) >= 3 and sim.funds >= 150:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if targets:
                data = get_data()["by_id"]
                targets.sort(key=lambda b: (-data[b]["cost"], b))
                for b in targets:
                    if sim.funds >= data[b]["cost"]:
                        return (b, "compact", None, None, False)
                # save for the cheapest target
                return None
            if supply < need * 1.15 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        if name == "district":
            if supply < need * 1.1 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "district", "production", "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.05 and shop_ids:
                return (self.best_shop(sim, shop_ids), "district", "commerce", None, False)
            if res_ids:
                bid = self.best_res(sim, res_ids)
                if bid == "row_house" and sim.funds < get_data()["by_id"]["row_house"]["cost"]:
                    bid = self.cheapest_of(sim, res_ids)
                return (bid, "district", "residence", None, False)
            return None

        if name == "combo":
            from .combos import COMBO_DEFS
            data = get_data()["by_id"]
            built_ids = set(b.bid for b in sim.buildings if b.state == 1)
            # keep a target combo until complete; then pick the combo with most members already placed
            target = None
            if getattr(self, "_target_combo", None):
                c = next((x for x in COMBO_DEFS if x["id"] == self._target_combo), None)
                if c and any(m not in built_ids for m in c["members"]):
                    target = c
                else:
                    self._target_combo = None
            if target is None:
                cands = []
                for c in COMBO_DEFS:
                    present = [m for m in c["members"] if m in built_ids]
                    if not present:
                        continue
                    missing = [m for m in c["members"] if m not in built_ids]
                    unlocked_missing = [m for m in missing if m in self.unlocked_nonroad(sim)]
                    if not unlocked_missing:
                        continue
                    cands.append(((-len(missing), len(present), c["id"]), c))
                if cands:
                    cands.sort(key=lambda z: z[0])
                    target = cands[0][1]
                    self._target_combo = target["id"]
            if target is not None:
                missing = [m for m in target["members"] if m not in built_ids]
                aff = [m for m in missing if m in self.unlocked_nonroad(sim)
                       and sim.funds >= data[m]["cost"]]
                if aff:
                    aff.sort(key=lambda m: (data[m]["cost"], m))
                    m = aff[0]
                    anchor_bid = next((x for x in target["members"] if x in built_ids), None)
                    mode = "near" if anchor_bid else "compact"
                    return (m, mode, ("bid:" + anchor_bid) if anchor_bid else None,
                            "pumpkin" if m == "farm" else None, False)
                # need to save for the next missing member (hold only if affordable soon)
                if target and sim.funds < 300:
                    return None
            if supply < need * 1.15 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        if name == "redevelopment":
            if day <= 4:
                if supply < need * 1.15 and prod_ids:
                    bid = self.best_prod(sim, prod_ids)
                    return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
                if S["cap"] < S["demand"] * 1.10 and shop_ids:
                    return (self.best_shop(sim, shop_ids), "compact", None, None, False)
                if res_ids:
                    return (self.best_res(sim, res_ids), "compact", None, None, False)
                return None
            # later days: alternate redevelopment ops and building
            if self._redev_cd <= 0 and sim.funds >= 250:
                did = self._redevelop_once(sim, S)
                if did:
                    self._redev_cd = 8
                    return None
            self._redev_cd -= 1
            if supply < need * 1.15 and prod_ids:
                bid = self.best_prod(sim, prod_ids)
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                return (self.best_shop(sim, shop_ids), "compact", None, None, False)
            if res_ids:
                return (self.best_res(sim, res_ids), "compact", None, None, False)
            return None

        return None

    def _redevelop_once(self, sim, S):
        """Move a far building closer to fountain / swap a low-tier building for a higher-tier one."""
        try:
            cands = [b for b in sim.buildings if b.state == 1 and b.d["cat"] in ("residence", "commerce", "production")
                     and not b.is_gift and b.bid != "fishery"]
            if not cands:
                return False
            cands.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
            for b in cands:
                if _dist_fountain(b.x, b.y, b.w, b.h) <= 8:
                    break
                slots = _slots().get(b.bid) or []
                for s in slots:
                    if s["x"] == b.x and s["y"] == b.y:
                        continue
                    if any(bi in self.built_blocks for bi in s["adj"]) and sim.can_place(b.bid, s["x"], s["y"], ignore_uid=b.uid):
                        if sim.move(b.uid, s["x"], s["y"]):
                            self.stats["moves"] += 1
                            self.stats["redevelop_ops"] += 1
                            return True
                        break
            # replace low tier: demolish cheapest low building, let chooser refill with higher tier
            un = [x for x in sim.buildings if x.state == 1 and not x.is_gift
                  and x.bid in ("stall", "harbor_hut", "garden_cabin", "farm", "well", "big_tree")]
            if un and sim.funds >= 400:
                low = min(un, key=lambda x: x.d["cost"])
                sim.demolish(low.uid)
                self.stats["demolishes"] += 1
                self.stats["replaces"] += 1
                self.stats["redevelop_ops"] += 1
                return True
            return False
        except Exception:
            return False

    def _anchor_rect(self, sim, anchor_spec):
        if anchor_spec == "shopres":
            bs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] in ("residence", "commerce")]
            if bs:
                bs.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
                b = bs[0]
                return (b.x, b.y, b.w, b.h)
            return (27, 52, 8, 8)
        if anchor_spec == "defense":
            towers = [b for b in sim.buildings if b.state == 1 and not b.is_gift and b.bid != "fountain"
                      and b.d.get("defense_range", 0) > 0]
            return [(b.x, b.y, b.w, b.h) for b in towers]
        if anchor_spec and anchor_spec.startswith("bid:"):
            bid = anchor_spec.split(":", 1)[1]
            bs = [b for b in sim.buildings if b.state == 1 and b.bid == bid]
            if bs:
                b = bs[-1]
                return (b.x, b.y, b.w, b.h)
        return None

    def _one_action(self, sim):
        plan = self.choose(sim)
        if plan is None:
            self.stats["holds"] += 1
            return False
        bid, mode, anchor_spec, crop, is_true = plan
        if bid is None:
            self.stats["holds"] += 1
            return False
        if bid == "__road__":
            blocks, _p = get_skeleton()
            cur = 0
            while cur in self.built_blocks:
                cur += 1
            if cur >= len(blocks):
                return False
            max_new = 8 if self.name in ("expansion", "road_exploit") else 4
            did = self.ensure_block(sim, cur, max_new=max_new)
            return did
        anchor = self._anchor_rect(sim, anchor_spec) if anchor_spec else None
        if mode == "district" and anchor_spec in ("residence", "commerce", "production"):
            bs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == anchor_spec]
            if bs:
                b = bs[-1]
                anchor = (b.x, b.y, b.w, b.h)
        did = self.try_place(sim, bid, mode, anchor=anchor, crop=crop, is_true=is_true)
        if not did:
            did = self._fallback_place(sim, bid, mode, anchor=anchor, crop=crop, is_true=is_true)
        if not did:
            self.stats["fails"] += 1
        return did

    def _fallback_place(self, sim, orig_bid, mode, anchor=None, crop=None, is_true=False):
        data = get_data()["by_id"]
        ids = [b for b in self.unlocked_nonroad(sim) if b != orig_bid and b not in ("fountain", "heart_of_sea")]
        if not ids:
            return False
        pref = {
            "residence": ["residence", "commerce", "production", "public", "scenery"],
            "commercial": ["commerce", "residence", "production", "public", "scenery"],
            "agriculture": ["production", "residence", "commerce", "public", "scenery"],
            "beautify": ["scenery", "commerce", "residence", "public", "production"],
            "defense": ["public", "production", "residence", "commerce", "scenery"],
        }.get(self.name, ["residence", "commerce", "production", "public", "scenery"])

        def score(b):
            d = data[b]
            c = d["cost"]
            if self.name in ("cheap_spam", "mixed_city"):
                return (-c, b)
            if self.name == "premium":
                return (-c, -d.get("income", 0), b)
            if d["cat"] == "residence":
                v = float(d.get("income", 0))
            elif d["cat"] == "commerce":
                v = float(d.get("price", 0)) * float(d.get("sales", 0))
            elif d["cat"] == "production":
                v = 24.0 / 90.0 if b == "farm" else float(d.get("out", 0)) / max(1.0, float(d.get("cycle", 1)))
            elif d["cat"] == "public":
                v = float(d.get("radius", 0)) * 2.0 + float(d.get("defense_range", 0))
            else:
                v = float(d.get("scenery_value", 0))
            return (-v, c, b)

        def cat_rank(b):
            c = data[b]["cat"]
            return pref.index(c) if c in pref else len(pref)

        ids.sort(key=lambda b: (cat_rank(b), score(b)))
        for b in ids:
            cost = sim.unit_cost(b, is_true=is_true)
            if cost is None or sim.funds + 1e-9 < cost:
                continue
            cr = "pumpkin" if b == "farm" else None
            if self.try_place(sim, b, "compact", anchor=None, crop=cr, is_true=is_true, max_new=4):
                return True
        return False

    def act(self, sim):
        self.call_n += 1
        if (self.call_n - 1) % self.cadence != 0:
            return
        for _ in range(self.per_call):
            before = sim.actions
            ok = self._one_action(sim)
            if not ok or sim.actions == before:
                break


def run_strategy(sim, name, skill="optimizer", seed=0, playthrough=1, params=None, stop_day=None):
    strat = TownStrategy(name, skill=skill, seed=seed, playthrough=playthrough, params=params)
    strat.bind(sim)
    limit = int(sim.rules["days"]) if stop_day is None else int(stop_day)
    total = limit * int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(strat)
    if sim.t >= int(sim.rules["days"]) * int(sim.rules["day_seconds"]):
        sim._finalize_game()
    return sim, strat


def infer_built_blocks(sim):
    blocks, _p = get_skeleton()
    W = sim.w
    ra = sim.road_at
    out = set()
    for i, (x, y) in enumerate(blocks):
        ok = True
        for dx in (0, 1):
            for dy in (0, 1):
                if ra[(y + dy) * W + x + dx] < 0:
                    ok = False
                    break
            if not ok:
                break
        if ok:
            out.add(i)
    return out


def bind_synced(strat, sim):
    strat.bind(sim)
    strat.built_blocks = infer_built_blocks(sim)
    return strat


def continue_sim(sim, strategy="balanced", seed=0, until_t=1080, skill="optimizer"):
    """Continue an existing sim with a fresh rule strategy from current state to until_t (or end of 9d)."""
    st = TownStrategy(strategy, skill=skill, seed=seed)
    bind_synced(st, sim)
    while sim.t < until_t:
        sim._tick(st)
    if sim.t >= int(sim.rules["days"]) * int(sim.rules["day_seconds"]):
        sim._finalize_game()
    return sim, st


def make_strategy_sim(data=None, flags=None, params=None, playthrough=1, tutorial=True):
    sim = make_r120_sim(data=data, playthrough=playthrough, flags=flags, params=params)
    if tutorial:
        baseline.place_tutorial(sim)
    return sim
