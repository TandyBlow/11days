# -*- coding: utf-8 -*-
"""M1 street-combo definitions and deterministic detection on the economy engine state."""
import math
from collections import deque

from .baseline import fz

EPS = 1e-9
INF = 10 ** 9


def _gap(x1, y1, w1, h1, x2, y2, w2, h2):
    gx = max(0, max(x1, x2) - min(x1 + w1, x2 + w2))
    gy = max(0, max(y1, y2) - min(y1 + h1, y2 + h2))
    return gx, gy


# Each combo: 3 distinct existing building ids; rewards are additive percentages / flags.
COMBO_DEFS = [
    {"id": "afternoon_garden", "name": "午后花园", "members": ["cafe", "flower_shop", "bench"],
     "rewards": {"price_shop": 0.12, "sales_shop": 0.08}},
    {"id": "seafood_street", "name": "海鲜街", "members": ["fish_shop", "coastal_restaurant", "fishery"],
     "rewards": {"price_shop": 0.10, "sales_shop": 0.15, "prod_prod": 0.10}},
    {"id": "sweet_corner", "name": "甜蜜街角", "members": ["orchard", "bakery", "stall"],
     "rewards": {"sales_shop": 0.15, "price_shop": 0.08, "prod_prod": 0.08, "cap": 30.0}},
    {"id": "cozy_community", "name": "温馨社区", "members": ["row_house", "flowerbed", "lamp"],
     "rewards": {"income_res": 0.08, "pop_res": 0.05}},
    {"id": "music_plaza", "name": "音乐广场", "members": ["clock_tower", "pottery_shop", "cafe"],
     "rewards": {"price_shop": 0.08, "range_public": 3.0}},
    {"id": "country_market", "name": "乡村集市", "members": ["farm", "ranch", "market"],
     "rewards": {"prod_prod": 0.12, "sales_shop": 0.10, "build_rebate": 0.10}},
    {"id": "care_community", "name": "疗养社区", "members": ["clinic", "well", "big_tree"],
     "rewards": {"range_public": 3.0, "pop_res": 0.04, "income_res": 0.05}},
    {"id": "fishing_market", "name": "渔港市集", "members": ["fishery", "fish_shop", "stall"],
     "rewards": {"price_shop": 0.12, "prod_prod": 0.08}},
    {"id": "farm_workshop", "name": "田园工坊", "members": ["farm", "orchard", "pottery_shop"],
     "rewards": {"price_shop": 0.10, "prod_prod": 0.10, "well_all_prod": 1.0}},
    {"id": "floral_street", "name": "花语商街", "members": ["flower_shop", "flowerbed", "cafe"],
     "rewards": {"price_shop": 0.10, "flowerbed_all_shop": 1.0}},
    {"id": "night_alley", "name": "夜色小径", "members": ["lamp", "stall", "coastal_restaurant"],
     "rewards": {"night_shop": 0.15, "price_shop": 0.05}},
    {"id": "garden_class", "name": "学园角", "members": ["big_tree", "bench", "garden_cabin"],
     "rewards": {"income_res": 0.10, "demand_res": 0.05}},
    {"id": "sea_breeze_villa", "name": "海风别墅区", "members": ["villa", "stilt_house", "r61_rose_arch"],
     "rewards": {"income_res": 0.10}},
    {"id": "artisan_lane", "name": "工匠里", "members": ["pottery_shop", "bakery", "stone_house"],
     "rewards": {"price_shop": 0.08, "sales_shop": 0.08, "cap": 20.0}},
    {"id": "view_terrace", "name": "观景高台", "members": ["lookout", "clock_tower", "big_tree"],
     "rewards": {"range_public": 2.0, "price_shop": 0.05, "shop_dist": 2.0}},
    {"id": "waterside_farm", "name": "水岸农场", "members": ["farm", "well", "orchard"],
     "rewards": {"prod_prod": 0.15, "cap": 25.0}},
]
COMBO_BY_ID = {c["id"]: c for c in COMBO_DEFS}
COMBO_ORDER = {c["id"]: i for i, c in enumerate(COMBO_DEFS)}

REWARD_NUMERIC = ("income_res", "demand_res", "price_shop", "sales_shop", "prod_prod", "pop_res",
                  "range_public", "cap", "night_shop", "shop_dist", "build_rebate")


def combo_score(c):
    s = 0.0
    for k, v in c["rewards"].items():
        s += float(v) if k in REWARD_NUMERIC else 0.5
    return s


def _active_members(sim):
    out = []
    for b in sim.buildings:
        if b.state != 1 or b.bid in ("fountain", "heart_of_sea") or b.is_road:
            continue
        if b.d["cat"] in ("residence", "commerce") and not b.accessible:
            continue
        out.append(b)
    out.sort(key=lambda b: b.uid)
    return out


def _adj_road_cells(sim, b):
    return sim.adj_road.get(b.uid) or []


def _bfs_from_building(sim, b, limit, allow_plaza=True, forbid_plaza_adj=False):
    """steps from b's adjacent road cells to every reachable road cell (capped at limit)."""
    W, H = sim.w, sim.h
    ra = sim.road_at
    root = sim.root_set
    src = [i for i in _adj_road_cells(sim, b) if i in root]
    dist = {}
    buckets = [[] for _ in range(limit + 2)]
    for i in src:
        if i not in dist:
            dist[i] = 0
            buckets[0].append(i)
    for di in range(limit + 1):
        bl = buckets[di]
        while bl:
            i = bl.pop()
            if dist.get(i) != di:
                continue
            nd = di + 1
            if nd > limit:
                continue
            x, y = i % W, i // W
            for jx, jy in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if jx < 0 or jy < 0 or jx >= W or jy >= H:
                    continue
                j = jy * W + jx
                if not allow_plaza:
                    if fz.is_plaza_cell(jx, jy):
                        continue
                    if forbid_plaza_adj and fz.is_adjacent_to_plaza(jx, jy):
                        continue
                ok = (j in root) or (allow_plaza and fz.is_plaza_cell(jx, jy))
                if ok and nd < dist.get(j, INF):
                    dist[j] = nd
                    buckets[nd].append(j)
    return dist


def _road_dist_to(sim, cand, dist_map):
    best = INF
    for i in _adj_road_cells(sim, cand):
        v = dist_map.get(i)
        if v is not None and v < best:
            best = v
    return best + 1 if best < INF else INF


def _pair_metric(sim, anchor, cand, trigger, p):
    gx, gy = _gap(anchor.x, anchor.y, anchor.w, anchor.h, cand.x, cand.y, cand.w, cand.h)
    if trigger == "A":
        return float(max(gx, gy)) if max(gx, gy) <= float(p["adj_gap"]) + EPS else None
    if trigger == "B":
        d = math.hypot(gx, gy)
        return d if d <= float(p["b_radius"]) + EPS else None
    return None


def detect_combos(sim, params):
    """Return accepted combo instances and aggregate bonuses. Deterministic (ordered by uid/combo order)."""
    trigger = params.get("trigger", "C")
    stack = params.get("stack_mode", "independent_cap")
    active = _active_members(sim)
    by_id = {}
    for b in active:
        by_id.setdefault(b.bid, []).append(b)
    if not active:
        return {"instances": [], "per_uid": {}, "range_bonus": {}, "cap_bonus": 0.0,
                "rebate": {}, "flags": set()}

    c_params = params
    candidates = []  # each: dict combo, members uids, weight(1), score
    for combo in COMBO_DEFS:
        members = combo["members"]
        # anchor over rarest member id to bound cost (but repeat mode anchors over all members below)
        counts = [(len(by_id.get(m, [])), m) for m in members]
        rare = min(counts)[1]
        anchors = list(by_id.get(rare, []))
        if stack in ("repeat", "diminish"):
            # allow every member building as anchor so repeated instances are discoverable
            seen_anchor = set()
            anchors = []
            for m in members:
                for b in by_id.get(m, []):
                    if b.uid not in seen_anchor:
                        seen_anchor.add(b.uid)
                        anchors.append(b)
            anchors.sort(key=lambda b: b.uid)
        seen_sets = set()
        for a in anchors:
            if a.bid not in members:
                continue
            dist_map = None
            if trigger == "C":
                dist_map = _bfs_from_building(sim, a, int(c_params["c_dist"]) + 1, allow_plaza=True)
            elif trigger == "D":
                dist_map = _bfs_from_building(sim, a, int(c_params["d_dist"]) + 1, allow_plaza=False,
                                              forbid_plaza_adj=True)
            chosen = [a]
            uids = {a.uid}
            ok = True
            metrics = []
            for m in members:
                if m == a.bid:
                    continue
                best = None
                for c in by_id.get(m, []):
                    if c.uid in uids:
                        continue
                    if trigger in ("A", "B"):
                        d = _pair_metric(sim, a, c, trigger, c_params)
                    elif trigger == "C":
                        d = _road_dist_to(sim, c, dist_map)
                        if d > int(c_params["c_dist"]):
                            d = None
                    else:
                        d = _road_dist_to(sim, c, dist_map)
                        if d > int(c_params["d_dist"]):
                            d = None
                    if d is None:
                        continue
                    key = (d, c.uid)
                    if best is None or key < best[0]:
                        best = (key, c)
                if best is None:
                    ok = False
                    break
                chosen.append(best[1])
                uids.add(best[1].uid)
                metrics.append(best[0][0])
            if not ok:
                continue
            fs = frozenset(uids)
            if fs in seen_sets:
                continue
            seen_sets.add(fs)
            candidates.append({"combo": combo["id"], "uids": sorted(uids),
                               "members": [b.uid for b in chosen], "metric": round(max(metrics), 2) if metrics else 0.0,
                               "score": combo_score(combo), "order": COMBO_ORDER[combo["id"]]})

    # stacking rules
    accepted = []
    if stack == "independent_cap":
        best = {}
        for c in candidates:
            k = c["combo"]
            if k not in best or (c["score"], -c["order"], [-u for u in c["uids"]]) > (
                    best[k]["score"], -best[k]["order"], [-u for u in best[k]["uids"]]):
                best[k] = c
        accepted = [dict(best[k], weight=1.0) for k in sorted(best, key=lambda k: COMBO_ORDER[k])]
    elif stack == "repeat":
        by_combo = {}
        for c in candidates:
            by_combo.setdefault(c["combo"], []).append(c)
        for k in sorted(by_combo, key=lambda k: COMBO_ORDER[k]):
            lst = sorted(by_combo[k], key=lambda c: c["uids"])
            cap = int(c_params.get("repeat_cap", 3) or 99)
            for c in lst[:cap]:
                accepted.append(dict(c, weight=1.0))
    elif stack == "building_once":
        by_combo = {}
        for c in candidates:
            by_combo.setdefault(c["combo"], []).append(c)
        for k in sorted(by_combo, key=lambda k: COMBO_ORDER[k]):
            used = set()
            lst = sorted(by_combo[k], key=lambda c: (-c["score"], c["uids"]))
            for c in lst:
                if any(u in used for u in c["uids"]):
                    continue
                used.update(c["uids"])
                accepted.append(dict(c, weight=1.0))
    elif stack == "diminish":
        by_combo = {}
        for c in candidates:
            by_combo.setdefault(c["combo"], []).append(c)
        curve = list(c_params.get("diminish_curve", [1.0, 0.6, 0.35, 0.15]))
        cap = int(c_params.get("diminish_cap", len(curve)))
        for k in sorted(by_combo, key=lambda k: COMBO_ORDER[k]):
            lst = sorted(by_combo[k], key=lambda c: c["uids"])
            for i, c in enumerate(lst[:min(cap, len(curve))]):
                accepted.append(dict(c, weight=float(curve[i])))
    elif stack == "share_capacity":
        share_cap = int(c_params.get("share_cap", 2))
        remaining = {b.uid: share_cap for b in active}
        lst = sorted(candidates, key=lambda c: (-c["score"], c["order"], c["uids"]))
        for c in lst:
            if all(remaining.get(u, 0) > 0 for u in c["uids"]):
                for u in c["uids"]:
                    remaining[u] -= 1
                accepted.append(dict(c, weight=1.0))
        accepted.sort(key=lambda c: (c["order"], c["uids"]))
    else:
        raise ValueError("unknown stack_mode: " + stack)

    # aggregate rewards
    per_uid = {}      # uid -> {reward: sum_pct}
    range_bonus = {}
    cap_bonus = 0.0
    rebate = {}       # uid -> rebate pct (for member buildings)
    flags = set()
    out_instances = []
    for inst in accepted:
        combo = COMBO_BY_ID[inst["combo"]]
        w = float(inst["weight"])
        rew = combo["rewards"]
        for u in inst["uids"]:
            pu = per_uid.setdefault(u, {})
            for k, v in rew.items():
                if k in REWARD_NUMERIC:
                    if k == "cap":
                        continue
                    if k in ("range_public", "build_rebate"):
                        continue
                    pu[k] = pu.get(k, 0.0) + float(v) * w
            if float(rew.get("range_public", 0.0)) > 0.0:
                range_bonus[u] = min(6.0, range_bonus.get(u, 0.0) + float(rew["range_public"]) * w)
            if float(rew.get("build_rebate", 0.0)) > 0.0:
                rebate[u] = rebate.get(u, 0.0) + float(rew["build_rebate"]) * w
        cap_bonus += float(rew.get("cap", 0.0)) * w
        for k in ("well_all_prod", "flowerbed_all_shop"):
            if rew.get(k):
                flags.add(k)
        out_instances.append({"combo": inst["combo"], "name": combo["name"], "uids": inst["uids"],
                              "weight": round(w, 3), "metric": inst["metric"], "trigger": trigger})
    return {"instances": out_instances, "per_uid": per_uid, "range_bonus": range_bonus,
            "cap_bonus": cap_bonus, "rebate": rebate, "flags": flags}


def combo_summary(instances):
    from collections import Counter
    c = Counter(i["combo"] for i in instances)
    return dict(c)
