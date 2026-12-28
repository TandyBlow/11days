# -*- coding: utf-8 -*-
"""R12.2.1 strategies: frozen copies of R12.2.0 custom policies + probe variants (experiment only)."""
import copy
import json
import math
import os
import sys
from collections import Counter, deque

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline, metrics, policies  # noqa: E402
from r120lib.policies import (  # noqa: E402
    TownStrategy, _summary, get_data, _slots, _dist_fountain, get_skeleton,
)

FOUNTAIN = (27, 52, 8, 8)
CIVIC = ["well", "clinic", "market", "clock_tower", "lookout"]
DECOR = ["big_tree", "flowerbed", "bench", "lamp"]
PROBES_PATH = os.path.join(R1221, "config", "probes.json")


def _best_prod_any(st, sim, ids):
    b = st.best_prod(sim, ids)
    return b or st.cheapest_of(sim, ids)


def _unlocked_ids(st, sim, cat):
    return [b for b in st.unlocked_nonroad(sim) if get_data()["by_id"][b]["cat"] == cat
            and b not in ("fountain", "heart_of_sea")]


_ROCK_CACHE = {}


def _rock_dist_map(sim):
    key = (sim.w, sim.h)
    if key in _ROCK_CACHE:
        return _ROCK_CACHE[key]
    W, H, cells = sim.w, sim.h, sim.cells
    rock = bytearray([255]) * (W * H)
    dq = deque()
    for i, c in enumerate(cells):
        if c == 3:
            rock[i] = 0
            dq.append(i)
    while dq:
        i = dq.popleft()
        d = rock[i] + 1
        if d >= 255:
            continue
        x, y = i % W, i // W
        for j in ((i - 1) if x > 0 else -1, (i + 1) if x < W - 1 else -1,
                  (i - W) if y > 0 else -1, (i + W) if y < H - 1 else -1):
            if j >= 0 and rock[j] > d:
                rock[j] = d
                dq.append(j)
    _ROCK_CACHE[key] = rock
    return rock


def _slot_coast_ok(sim, s, rng=6.0):
    W = sim.w
    wd = sim.wdist
    d = 255
    for yy in range(s["y"], s["y"] + s["h"]):
        for xx in range(s["x"], s["x"] + s["w"]):
            v = wd[yy * W + xx]
            if v < d:
                d = v
    return d <= rng


def _slot_rock_ok(sim, s, rng=6.0):
    W = sim.w
    rd = _rock_dist_map(sim)
    d = 255
    for yy in range(s["y"], s["y"] + s["h"]):
        for xx in range(s["x"], s["x"] + s["w"]):
            v = rd[yy * W + xx]
            if v < d:
                d = v
    return d <= rng


class BaseCustom(TownStrategy):
    def __init__(self, name, seed=0):
        super().__init__(name, skill="optimizer", seed=seed)

    def _place_zone(self, sim, bid, zone_fn, crop=None, max_new=8):
        sl = _slots().get(bid) or []
        unbuilt = []
        for s in sl:
            if not self._slot_valid(sim, bid, s):
                continue
            if not zone_fn(sim, s):
                continue
            if any(b in self.built_blocks for b in s["adj"]):
                b = sim.place(bid, s["x"], s["y"], crop=crop)
                if b is not None:
                    return True
                continue
            unbuilt.append(s)
            if len(unbuilt) >= 4:
                break
        if unbuilt:
            for bi in unbuilt[0]["adj"]:
                if bi not in self.built_blocks:
                    return self.ensure_block(sim, bi, max_new=max_new)
        return False

    def _do_place(self, sim, bid, mode="compact", anchor=None, crop=None, max_new=8):
        ok = self.try_place(sim, bid, mode, anchor=anchor, crop=crop, max_new=max_new)
        if not ok and bid == "farm":
            ok = self.try_place(sim, bid, mode, anchor=anchor, crop="pumpkin", max_new=max_new)
        return ok

    def _do_block(self, sim, max_new=8):
        blocks, _p = get_skeleton()
        nb = 0
        while nb in self.built_blocks and nb < len(blocks):
            nb += 1
        if nb >= len(blocks) or sim.funds + 1e-9 < 5.0:
            return False
        return self.ensure_block(sim, nb, max_new=max_new)


class GridInfillStrategy(BaseCustom):
    """Frozen copy of R12.2.0 grid_infill."""

    def choose(self, sim):
        S = _summary(sim)
        need, supply = self._need_rates(S)
        res_ids = _unlocked_ids(self, sim, "residence")
        shop_ids = _unlocked_ids(self, sim, "commerce")
        prod_ids = _unlocked_ids(self, sim, "production")
        pub_ids = _unlocked_ids(self, sim, "public")
        day = sim.day
        if supply < need * 1.15 and prod_ids:
            bid = _best_prod_any(self, sim, prod_ids)
            if bid:
                return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
        if S["cap"] < S["demand"] * 1.10 and shop_ids:
            bid = self.best_shop(sim, shop_ids)
            if bid:
                return (bid, "compact", None, None, False)
        if day < 7 or sim.funds < 8000:
            if res_ids:
                bid = self.best_res(sim, res_ids)
                if bid:
                    return (bid, "compact", None, None, False)
            return None
        data = get_data()["by_id"]
        all_ids = res_ids + shop_ids + prod_ids
        afford = self.affordable(sim, all_ids)
        if afford:
            afford.sort(key=lambda z: (-(data[z[0]]["w"] * data[z[0]]["h"]), z[1], z[0]))
            bid = afford[0][0]
            return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)
        return None

    def _one_action(self, sim):
        plan = self.choose(sim)
        if plan is None:
            return False
        bid, mode, anchor, crop, is_true = plan
        if bid == "__road__":
            return self._do_block(sim, max_new=8)
        did = self._do_place(sim, bid, mode, anchor=None, crop=crop, max_new=8)
        if not did:
            all_ids = [b for b in _unlocked_ids(self, sim, "residence") + _unlocked_ids(self, sim, "commerce") + _unlocked_ids(self, sim, "production")]
            for b in sorted(self.affordable(sim, all_ids), key=lambda z: (z[1], z[0])):
                if self._do_place(sim, b[0], "compact", crop="pumpkin" if b[0] == "farm" else None):
                    return True
            return False
        return True


class ThemedDistrictStrategy(BaseCustom):
    """Frozen copy of R12.2.0 themed_districts."""

    def _anchor_of(self, sim, pred, default=FOUNTAIN):
        bs = [b for b in sim.buildings if b.state == 1 and pred(b)]
        if not bs:
            return default
        b = bs[-1]
        return (b.x, b.y, b.w, b.h)

    def _one_action(self, sim):
        S = _summary(sim)
        need, supply = self._need_rates(S)
        day = sim.day
        data = get_data()["by_id"]
        res_ids = _unlocked_ids(self, sim, "residence")
        shop_ids = _unlocked_ids(self, sim, "commerce")
        prod_ids = _unlocked_ids(self, sim, "production")
        pub_ids = _unlocked_ids(self, sim, "public")
        scen_ids = _unlocked_ids(self, sim, "scenery")
        counts = S["counts"]

        def place(bid, mode, anchor=None, crop=None):
            return self._do_place(sim, bid, mode, anchor=anchor, crop=crop, max_new=8)

        if day < 7:
            if supply < need * 1.15 and prod_ids:
                bid = _best_prod_any(self, sim, prod_ids)
                if bid and place(bid, "compact", crop="pumpkin" if bid == "farm" else None):
                    return True
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                bid = self.best_shop(sim, shop_ids)
                if bid and place(bid, "compact"):
                    return True
            if res_ids:
                bid = self.best_res(sim, res_ids)
                if bid and place(bid, "compact"):
                    return True
            return False
        for pb, cap, anchor_pred in (
            ("well", 2, lambda b: b.d["cat"] == "production"),
            ("clinic", 1, lambda b: b.d["cat"] == "residence"),
            ("market", 1, lambda b: b.d["cat"] == "commerce"),
            ("clock_tower", 1, lambda b: b.d["cat"] == "residence"),
            ("lookout", 1, lambda b: b.d["cat"] == "commerce"),
        ):
            if counts.get(pb, 0) < cap and pb in pub_ids and sim.funds >= data[pb]["cost"] * 1.2:
                anc = self._anchor_of(sim, anchor_pred, FOUNTAIN)
                if place(pb, "near", anc):
                    return True
        if supply < need * 1.15 and prod_ids:
            bid = _best_prod_any(self, sim, prod_ids)
            if bid:
                if self._place_zone(sim, bid, _slot_rock_ok, crop="pumpkin" if bid == "farm" else None):
                    return True
                if not place(bid, "expand", crop="pumpkin" if bid == "farm" else None):
                    anc = self._anchor_of(sim, lambda b: b.d["cat"] == "production")
                    place(bid, "near", anc, crop="pumpkin" if bid == "farm" else None)
                return True
        if S["cap"] < S["demand"] * 1.10 and shop_ids:
            bid = self.best_shop(sim, shop_ids)
            if bid and place(bid, "near", FOUNTAIN):
                return True
        coast_ids = [b for b in ("fishery", "stilt_house", "villa", "coastal_restaurant")
                     if b in res_ids + prod_ids + shop_ids and sim.funds >= data[b]["cost"]
                     and (b != "fishery" or counts.get("fishery", 0) < 6)]
        if coast_ids and day >= 2:
            bid = coast_ids[0]
            if self._place_zone(sim, bid, _slot_coast_ok):
                return True
            if place(bid, "expand"):
                return True
        if res_ids:
            bid = self.best_res(sim, res_ids)
            if bid and place(bid, "compact"):
                return True
        dec_cap = min(24, max(4, int((len(S["res"]) + len(S["shops"])) * 0.25)))
        decor_n = counts.get("lamp", 0) + counts.get("bench", 0) + counts.get("flowerbed", 0) + counts.get("big_tree", 0)
        if day >= 2 and scen_ids and decor_n < dec_cap and sim.funds >= 400:
            dec = [b for b in DECOR if b in scen_ids]
            aff = self.affordable(sim, dec)
            if aff and len(S["res"]) >= 3:
                anc = self._anchor_of(sim, lambda b: b.d["cat"] in ("residence", "commerce"), FOUNTAIN)
                if place(aff[0][0], "near", anc):
                    return True
        all_ids = res_ids + shop_ids + prod_ids + pub_ids + scen_ids
        aff = self.affordable(sim, all_ids)
        if aff:
            aff.sort(key=lambda z: (z[1], z[0]))
            bid = aff[0][0]
            anc = self._anchor_of(sim, lambda b: b.d["cat"] in ("residence", "commerce"), FOUNTAIN)
            if place(bid, "near", anc, crop="pumpkin" if bid == "farm" else None):
                return True
        return False


class CivicBeautifyStrategy(BaseCustom):
    """Frozen copy of R12.2.0 civic_beautify."""

    def _one_action(self, sim):
        S = _summary(sim)
        need, supply = self._need_rates(S)
        day = sim.day
        data = get_data()["by_id"]
        res_ids = _unlocked_ids(self, sim, "residence")
        shop_ids = _unlocked_ids(self, sim, "commerce")
        prod_ids = _unlocked_ids(self, sim, "production")
        pub_ids = _unlocked_ids(self, sim, "public")
        scen_ids = _unlocked_ids(self, sim, "scenery")
        counts = S["counts"]
        n_res = len(S["res"])
        n_shop = len(S["shops"])
        scen_n = len(S["scenery"])

        def anchor_res():
            bs = [b for b in S["res"]]
            if not bs:
                return FOUNTAIN
            b = bs[-1]
            return (b.x, b.y, b.w, b.h)

        def anchor_shop():
            if not S["shops"]:
                return anchor_res()
            b = S["shops"][-1]
            return (b.x, b.y, b.w, b.h)

        if day < 7:
            if supply < need * 1.15 and prod_ids:
                bid = _best_prod_any(self, sim, prod_ids)
                if bid and self._do_place(sim, bid, "compact", crop="pumpkin" if bid == "farm" else None):
                    return True
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                bid = self.best_shop(sim, shop_ids)
                if bid and self._do_place(sim, bid, "compact"):
                    return True
            if res_ids:
                bid = self.best_res(sim, res_ids)
                if bid and self._do_place(sim, bid, "compact"):
                    return True
            return False
        for pb, cap in (("well", 2), ("clinic", 1), ("market", 1), ("clock_tower", 1), ("lookout", 1)):
            if counts.get(pb, 0) < cap and pb in pub_ids and sim.funds >= data[pb]["cost"] * 1.2:
                anc = anchor_res() if pb in ("clinic", "well", "clock_tower") else anchor_shop()
                if self._do_place(sim, pb, "near", anchor=anc, max_new=8):
                    return True
        if supply < need * 1.15 and prod_ids:
            bid = _best_prod_any(self, sim, prod_ids)
            if bid and self._do_place(sim, bid, "compact", crop="pumpkin" if bid == "farm" else None):
                return True
        if S["cap"] < S["demand"] * 1.10 and shop_ids:
            bid = self.best_shop(sim, shop_ids)
            if bid and self._do_place(sim, bid, "near", anchor=FOUNTAIN):
                return True
        target_decor = min(30, int((n_res + n_shop) * 0.35) + 2)
        if day >= 2 and scen_n < target_decor and scen_ids and len(S["res"]) >= 2 and sim.funds >= 300:
            dec = [b for b in DECOR if b in scen_ids]
            aff = self.affordable(sim, dec)
            if aff:
                aff.sort(key=lambda z: (z[1], z[0]))
                anc = anchor_shop() if n_shop >= 2 else anchor_res()
                if self._do_place(sim, aff[0][0], "near", anchor=anc):
                    return True
        if res_ids:
            bid = self.best_res(sim, res_ids)
            if bid and self._do_place(sim, bid, "compact"):
                return True
        all_ids = res_ids + shop_ids + prod_ids + pub_ids + scen_ids
        aff = self.affordable(sim, all_ids)
        if aff:
            aff.sort(key=lambda z: (z[1], z[0]))
            bid = aff[0][0]
            if self._do_place(sim, bid, "compact", crop="pumpkin" if bid == "farm" else None):
                return True
        return False


class MaxCoverageStrategy(BaseCustom):
    """Frozen copy of R12.2.0 max_coverage."""

    def _one_action(self, sim):
        S = _summary(sim)
        need, supply = self._need_rates(S)
        day = sim.day
        data = get_data()["by_id"]
        res_ids = _unlocked_ids(self, sim, "residence")
        shop_ids = _unlocked_ids(self, sim, "commerce")
        prod_ids = _unlocked_ids(self, sim, "production")
        if day < 7:
            if supply < need * 1.15 and prod_ids:
                bid = _best_prod_any(self, sim, prod_ids)
                if bid and self._do_place(sim, bid, "compact", crop="pumpkin" if bid == "farm" else None):
                    return True
            if S["cap"] < S["demand"] * 1.10 and shop_ids:
                bid = self.best_shop(sim, shop_ids)
                if bid and self._do_place(sim, bid, "compact"):
                    return True
            if res_ids:
                bid = self.best_res(sim, res_ids)
                if bid and self._do_place(sim, bid, "compact"):
                    return True
            return False
        blocks, _p = get_skeleton()
        nb = 0
        while nb in self.built_blocks and nb < len(blocks):
            nb += 1
        if nb < len(blocks) and sim.funds >= 300 and (self.call_n % 2 == 0):
            if self._do_block(sim, max_new=8):
                return True
        all_ids = res_ids + shop_ids + prod_ids
        aff = self.affordable(sim, all_ids)
        if aff:
            aff.sort(key=lambda z: (-(data[z[0]]["w"] * data[z[0]]["h"]), z[1], z[0]))
            for bid, _c in aff:
                if self._do_place(sim, bid, "compact", crop="pumpkin" if bid == "farm" else None, max_new=8):
                    return True
        return False


CUSTOM = {
    "grid_infill": GridInfillStrategy,
    "themed_districts": ThemedDistrictStrategy,
    "civic_beautify": CivicBeautifyStrategy,
    "max_coverage": MaxCoverageStrategy,
}


def load_probe_config(path=PROBES_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class ProbeStrategy(BaseCustom):
    """Frozen probe policy for C/D experiments: balanced economic core + optional public/decor goals."""

    def __init__(self, name, seed=0, probe_cfg=None, probe_overrides=None):
        super().__init__(name, seed=seed)
        cfg = probe_cfg or load_probe_config()
        self.core = cfg["core"]
        flags = cfg["probes"].get(name, {})
        self.enable_public = bool(flags.get("public", False))
        self.enable_decor = bool(flags.get("decor", False))
        self.probe_overrides = probe_overrides or {}
        caps = copy.deepcopy(self.core["decor_type_caps"])
        for k, v in (self.probe_overrides.get("decor_type_caps") or {}).items():
            caps[k] = v
        self.decor_type_caps = caps

    def _anchor_of(self, sim, pred, default=FOUNTAIN):
        bs = [b for b in sim.buildings if b.state == 1 and pred(b)]
        if not bs:
            return default
        b = bs[-1]
        return (b.x, b.y, b.w, b.h)

    def _counts(self, sim):
        counts = {}
        for b in sim.buildings:
            counts[b.bid] = counts.get(b.bid, 0) + 1
        return counts

    def _decor_count(self, sim):
        return sum(1 for b in sim.buildings if b.state == 1 and b.d["cat"] == "scenery"
                   and b.bid not in ("fountain", "heart_of_sea"))

    def _one_action(self, sim):
        S = _summary(sim)
        need, supply = self._need_rates(S)
        day = sim.day
        data = get_data()["by_id"]
        res_ids = _unlocked_ids(self, sim, "residence")
        shop_ids = _unlocked_ids(self, sim, "commerce")
        prod_ids = _unlocked_ids(self, sim, "production")
        pub_ids = _unlocked_ids(self, sim, "public")
        scen_ids = _unlocked_ids(self, sim, "scenery")
        counts = S["counts"]

        def place(bid, mode="compact", anchor=None, crop=None):
            return self._do_place(sim, bid, mode, anchor=anchor, crop=crop, max_new=8)

        # 1) balanced economic core: production need and shop capacity
        if supply < need * float(self.core["supply_ratio"]) and prod_ids:
            bid = _best_prod_any(self, sim, prod_ids)
            if bid and place(bid, "compact", crop="pumpkin" if bid == "farm" else None):
                return True
        if S["cap"] < S["demand"] * float(self.core["shop_ratio"]) and shop_ids:
            bid = self.best_shop(sim, shop_ids)
            if bid and place(bid, "compact"):
                return True
        # 2) public facilities when enabled
        if self.enable_public:
            for pb in self.core["public_order"]:
                cap = int(self.core["public_caps"].get(pb, 0))
                if cap <= 0 or pb not in pub_ids or counts.get(pb, 0) >= cap:
                    continue
                if sim.funds + 1e-9 < data[pb]["cost"] * float(self.core["public_cost_buffer"]):
                    continue
                anchor_cat = self.core["public_anchor"].get(pb)
                anc = self._anchor_of(sim, lambda b, c=anchor_cat: b.d["cat"] == c, FOUNTAIN)
                if place(pb, "near", anc):
                    return True
        # 3) decoration target when enabled
        if self.enable_decor:
            n_res = len(S["res"])
            n_shop = len(S["shops"])
            target = min(int(self.core["decor_cap"]),
                         max(0, int((n_res + n_shop) * float(self.core["decor_ratio"])) + 2))
            n_dec = self._decor_count(sim)
            if (day >= int(self.core["decor_start_day"]) and n_res >= int(self.core["decor_min_res"])
                    and n_dec < target and sim.funds >= float(self.core["decor_funds_floor"])):
                cands = []
                for bid in self.core["decor_order"]:
                    cap = int(self.decor_type_caps.get(bid, 0))
                    if cap <= 0 or bid not in scen_ids:
                        continue
                    cur = counts.get(bid, 0)
                    if cur >= cap:
                        continue
                    cost = self.affordable(sim, [bid])
                    if not cost:
                        continue
                    cands.append((cur / float(cap), cost[0][1], bid))
                if cands:
                    cands.sort()
                    bid = cands[0][2]
                    anchor_cat = self.core["decor_anchor"].get(bid)
                    anc = self._anchor_of(sim, lambda b, c=anchor_cat: b.d["cat"] == c, FOUNTAIN)
                    if place(bid, "near", anc):
                        return True
        # 4) residence; if none succeeds, hold funds rather than spam the cheapest building
        if res_ids:
            bid = self.best_res(sim, res_ids)
            if bid and place(bid, "compact"):
                return True
        return False


class DailyCapStrategy(TownStrategy):
    def __init__(self, name, seed=0, daily_cap=None):
        super().__init__(name, skill="optimizer", seed=seed)
        self.daily_cap = daily_cap

    def reset(self):
        super().reset()
        self._cap_day = None
        self._cap_used = 0

    def act(self, sim):
        if self.daily_cap is None:
            return super().act(sim)
        if self._cap_day != sim.day:
            self._cap_day = sim.day
            self._cap_used = 0
        if self._cap_used >= int(self.daily_cap):
            return
        before = sim.actions
        super().act(sim)
        used = max(0, sim.actions - before)
        self._cap_used += used


class RoadBatchStrategy(TownStrategy):
    def __init__(self, name, seed=0, road_batch=None):
        super().__init__(name, skill="optimizer", seed=seed)
        self.road_batch = road_batch

    def try_place(self, sim, bid, mode="compact", anchor=None, crop=None, is_true=False, max_new=8):
        if self.road_batch is not None:
            max_new = int(self.road_batch)
        return super().try_place(sim, bid, mode, anchor=anchor, crop=crop,
                                 is_true=is_true, max_new=max_new)


class RotatedTownStrategy(TownStrategy):
    """B4: try the 90-degree twin building when the original footprint has no valid slot."""

    def __init__(self, name, seed=0):
        super().__init__(name, skill="optimizer", seed=seed)

    def unlocked_nonroad(self, sim):
        return [b for b in super().unlocked_nonroad(sim) if not b.endswith("__r90")]

    def try_place(self, sim, bid, mode="compact", anchor=None, crop=None, is_true=False, max_new=8):
        if super().try_place(sim, bid, mode, anchor=anchor, crop=crop, is_true=is_true, max_new=max_new):
            return True
        if bid.endswith("__r90"):
            return False
        twin = bid + "__r90"
        if twin not in sim.by_id:
            return False
        before = len(sim.buildings)
        ok = super().try_place(sim, twin, mode, anchor=anchor, crop=crop, is_true=is_true, max_new=max_new)
        if ok and len(sim.buildings) > before:
            nb = sim.buildings[-1]
            if nb.bid == twin:
                nb.bid = bid
                nb.d = dict(nb.d)
                nb.d["id"] = bid
        return ok


def make_strategy(name, seed, arm_overrides=None, probe_overrides=None):
    ov = arm_overrides or {}
    if name in ("civic_probe", "decor_probe", "civic_decor_probe"):
        return ProbeStrategy(name, seed=seed, probe_overrides=probe_overrides)
    if name == "balanced" and ov.get("daily_action_cap") is not None:
        return DailyCapStrategy(name, seed=seed, daily_cap=ov["daily_action_cap"])
    if name == "balanced" and ov.get("road_batch") is not None:
        return RoadBatchStrategy(name, seed=seed, road_batch=ov["road_batch"])
    if name == "balanced" and ov.get("rotated_slots"):
        return RotatedTownStrategy(name, seed=seed)
    if name in CUSTOM:
        return CUSTOM[name](name, seed=seed)
    return TownStrategy(name, skill="optimizer", seed=seed)
