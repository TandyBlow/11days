# -*- coding: utf-8 -*-
"""Phase 2: street-combo audit, C0-C7 rules, distance/stack/reward scans, candidate expansion."""
import copy
import io
import json
import math
import os
import sys
import time
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib.sim_ext import sim_from_config  # noqa: E402
from r120lib import combos as cb  # noqa: E402
from r120lib.baseline import EPS, INF, rect_dist  # noqa: E402
from r120lib.policies import TownStrategy  # noqa: E402

PHASE2_DIR = os.path.join(C.WORK, "phase2")

# 8 new candidate combos using only existing formal building ids
NEW_COMBOS = [
    {"id": "coastal_retreat", "name": "海岸露台", "members": ["villa", "stilt_house", "lookout"],
     "rewards": {"income_res": 0.08, "price_shop": 0.05}},
    {"id": "old_town_gate", "name": "老城门口", "members": ["clock_tower", "row_house", "pottery_shop"],
     "rewards": {"price_shop": 0.08, "income_res": 0.05}},
    {"id": "picnic_garden", "name": "野餐花园", "members": ["garden_cabin", "r61_picnic_mat", "big_tree"],
     "rewards": {"income_res": 0.08, "demand_res": 0.04}},
    {"id": "village_green", "name": "田园风车", "members": ["farm", "r61_windmill", "bench"],
     "rewards": {"prod_prod": 0.10, "income_res": 0.03}},
    {"id": "craft_street", "name": "手作小街", "members": ["pottery_shop", "flower_shop", "r61_outdoor_easel"],
     "rewards": {"price_shop": 0.08, "sales_shop": 0.08}},
    {"id": "harbor_home", "name": "渔港人家", "members": ["harbor_hut", "fish_shop", "r61_stone_wall"],
     "rewards": {"income_res": 0.06, "sales_shop": 0.08}},
    {"id": "night_market", "name": "夜市灯火", "members": ["market", "stall", "lamp"],
     "rewards": {"sales_shop": 0.12, "night_shop": 0.10}},
    {"id": "stone_terrace", "name": "石屋小院", "members": ["stone_house", "courtyard_house", "r61_stone_well"],
     "rewards": {"income_res": 0.06, "demand_res": 0.05}},
]
# candidate combos that would need buildings missing from the formal catalog
MISSING_COMBOS = [
    {"id": "music_lane", "name": "乐器小街", "members": ["instrument_shop(缺失)", "cafe", "pottery_shop"]},
    {"id": "watch_square", "name": "钟表广场", "members": ["watch_shop(缺失)", "clock_tower", "pottery_shop"]},
    {"id": "reading_corner", "name": "读书角", "members": ["book_shop(缺失)", "cafe", "bench"]},
    {"id": "tea_garden", "name": "茶座花园", "members": ["tea_house(缺失)", "garden_cabin", "bench"]},
]
MISSING_BUILDINGS = ["instrument_shop", "watch_shop", "book_shop", "tea_house"]

PROFILE_SPECS = {
    "sales_capacity": {"sales_shop": 0.15},
    "profit": {"price_shop": 0.12},
    "production_speed": {"prod_prod": 0.15},
    "residence_income": {"income_res": 0.10},
    "distance_loss": {"shop_dist": 2.0},
    "service_capacity": {"sales_shop": 0.10, "shop_dist": 1.5},
    "inventory_turnover": {"cap": 30.0},
    "defense_synergy": {"defense": 0.10},
    "memory_once": {},
    "memory_ongoing": {"income_res": 0.03, "price_shop": 0.03, "sales_shop": 0.03, "prod_prod": 0.03},
    "none": {},
}
REWARD_TYPE_KEYS = list(PROFILE_SPECS.keys())
C6_DISTRICT_REWARDS = {"income_res": 0.04, "price_shop": 0.04, "sales_shop": 0.04, "prod_prod": 0.04}

VISUAL_PROPS = {
    "afternoon_garden": "咖啡杯旗 + 花架拱门 + 遮阳棚",
    "seafood_street": "鱼形招牌 + 蓝色遮阳布 + 渔网挂饰",
    "sweet_corner": "甜点灯箱 + 糖果条纹棚",
    "cozy_community": "花箱窗台 + 暖黄窗灯",
    "music_plaza": "音符地贴 + 陶罐摆件",
    "country_market": "木牌坊 + 谷仓门饰",
    "care_community": "白十字小旗 + 绿植围栏",
    "fishing_market": "浮标串 + 鱼篓",
    "farm_workshop": "陶罐架 + 麦穗装饰",
    "floral_street": "花环门 + 花箱",
    "night_alley": "灯笼串 + 暖色串灯",
    "garden_class": "木栅栏 + 黑板告示",
    "sea_breeze_villa": "白色矮墙 + 海贝挂饰",
    "artisan_lane": "手作木牌 + 面包篮",
    "view_terrace": "望远镜牌 + 观景栏杆",
    "waterside_farm": "水车模型 + 稻草堆",
    "coastal_retreat": "露台遮阳伞 + 蓝色栏杆",
    "old_town_gate": "石拱门牌 + 灯笼",
    "picnic_garden": "野餐篮地垫 + 小花圃",
    "village_green": "小风车 + 木围栏",
    "craft_street": "画架 + 陶罐陈列",
    "harbor_home": "矮石墙 + 鱼干架",
    "night_market": "市场棚 + 摊位灯串",
    "stone_terrace": "石井 + 石墙围合",
}


def all_combos(extra=False):
    return list(cb.COMBO_DEFS) + (list(NEW_COMBOS) if extra else [])


def _cats(bid):
    return None


def _cat_of(sim, bid):
    d = sim.by_id.get(bid)
    return d["cat"] if d else "missing"


# ---- detection --------------------------------------------------------------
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


def _dist_to(sim, b, dist_map):
    best = INF
    for i in (sim.adj_road.get(b.uid) or []):
        v = dist_map.get(i)
        if v is not None and v < best:
            best = v
    return best + 1 if best < INF else INF


def _usage_ok(sim, b, shops_sold):
    cat = b.d["cat"]
    if cat == "commerce":
        return float(b.income_total) > 0.0 or float(getattr(b, "day_income", 0.0)) > 0.0
    if cat == "residence":
        return float(b.income_total) > 0.0
    if cat == "production":
        cyc = float(b.b.get("first", 0.0) or b.b.get("cycle", 0.0) or 0.0)
        return sim.t >= b.finish_at + cyc and sim.flow.get("goods_sold", 0.0) > 0.0
    if cat == "scenery":
        for s in shops_sold:
            if rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= 2.0 + EPS:
                return True
        return False
    return True


def _reward_for(combo, profile, strength):
    if profile == "current16":
        base = combo.get("rewards") or {}
    elif profile in PROFILE_SPECS:
        base = PROFILE_SPECS[profile]
    else:
        base = combo.get("rewards") or {}
    out = {}
    for k, v in base.items():
        out[k] = float(v) * float(strength)
    return out


def _district_labels(sim):
    # D2 connectivity labels for residences; non-residences mapped to nearest residence label
    from r1201lib.districts import partition_residences
    labels = partition_residences(sim, "D2")
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.uid in labels]

    def lab_for(b):
        if b.uid in labels:
            return labels[b.uid]
        best = None
        for r in res:
            d = rect_dist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h)
            if best is None or d < best[0]:
                best = (d, labels[r.uid])
        return best[1] if best else "none"

    return lab_for


def detect_v2(sim, p):
    """Extended combo detection. Returns R12.0-compatible result dict + stats."""
    rule = p.get("rule", "C1")
    empty = {"instances": [], "per_uid": {}, "range_bonus": {}, "cap_bonus": 0.0,
             "rebate": {}, "flags": set(), "district_instances": []}
    if rule == "C0":
        return empty
    c_dist = int(p.get("c_dist", 12))
    stack = p.get("stack_mode", "independent_cap")
    profile = p.get("reward_profile", "current16")
    strength = float(p.get("strength", 1.0))
    extra = bool(p.get("extra_combos", False))
    partial_w = float(p.get("c2_partial", 0.4))
    persist_scale = float(p.get("c7_persist_scale", 0.3))
    active = _active_members(sim)
    by_id = defaultdict(list)
    by_cat = defaultdict(list)
    for b in active:
        by_id[b.bid].append(b)
        by_cat[b.d["cat"]].append(b)
    if not active:
        return empty
    shops_sold = [b for b in active if b.d["cat"] == "commerce" and (b.income_total > 0 or getattr(b, "day_income", 0) > 0)]
    defs = all_combos(extra)
    order = {c["id"]: i for i, c in enumerate(defs)}
    dist_cap = c_dist - 4 if rule == "C3" else c_dist
    dist_cap = max(4, dist_cap)
    cands = []
    for combo in defs:
        members = combo["members"]
        if any(m not in sim.by_id for m in members):
            continue
        if rule == "C4":
            cats = [_cat_of(sim, m) for m in members]
            exact_ok = all(by_id.get(m) for m in members)
            anchors = list(by_id.get(members[0], [])) if exact_ok else []
            if not exact_ok:
                rare_cat = min(set(cats), key=lambda c: (len(by_cat.get(c, [])), c))
                anchors = list(by_cat.get(rare_cat, []))
            seen_sets = set()
            for a in anchors:
                dm = cb._bfs_from_building(sim, a, dist_cap + 1, allow_plaza=True)
                chosen = [a]
                uids = {a.uid}
                slots = list(range(len(members)))
                # fill slots by required category; prefer exact member bid
                slots.sort(key=lambda i: (0 if by_id.get(members[i]) else 1, i))
                ok = True
                for i in slots:
                    cat = cats[i]
                    want = members[i]
                    pool = [b for b in by_cat.get(cat, []) if b.uid not in uids]
                    pool.sort(key=lambda b: (0 if b.bid == want else 1, _dist_to(sim, b, dm), b.uid))
                    picked = None
                    for b in pool:
                        if _dist_to(sim, b, dm) <= dist_cap:
                            picked = b
                            break
                    if picked is None:
                        ok = False
                        break
                    chosen.append(picked)
                    uids.add(picked.uid)
                if not ok:
                    continue
                fs = frozenset(uids)
                if fs in seen_sets:
                    continue
                seen_sets.add(fs)
                all_exact = all(b.bid == members[i] for i, b in enumerate(chosen))
                cands.append({"combo": combo["id"], "uids": sorted(uids),
                              "members": [b.uid for b in chosen], "metric": 0.0,
                              "score": cb.combo_score(combo) * (1.0 if all_exact else 0.75),
                              "order": order[combo["id"]], "weight": 1.0 if all_exact else 0.75,
                              "substituted": 0 if all_exact else 1})
            continue
        # exact-member matching (C1/C2/C3/C5/C6/C7)
        # anchors: exact rarest member; for C2 pairs, all members of the pair considered
        counts = sorted((len(by_id.get(m, [])), m) for m in members)
        rare = counts[0][1]
        anchors = list(by_id.get(rare, []))
        seen_sets = set()
        for a in anchors:
            dm = cb._bfs_from_building(sim, a, dist_cap + 1, allow_plaza=True)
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
                    d = _dist_to(sim, c, dm)
                    if d > dist_cap:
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
            if rule == "C3":
                # pairwise: second and third member also within dist_cap of each other
                others = [b for b in chosen if b is not a]
                if len(others) >= 2:
                    dm2 = cb._bfs_from_building(sim, others[0], dist_cap + 1, allow_plaza=True)
                    if _dist_to(sim, others[1], dm2) > dist_cap:
                        continue
            if rule == "C5" and not all(_usage_ok(sim, b, shops_sold) for b in chosen):
                continue
            if rule == "C6":
                lab_for = _district_labels(sim)
                labs = {lab_for(b) for b in chosen}
                if len(labs) != 1:
                    continue
            fs = frozenset(uids)
            if fs in seen_sets:
                continue
            seen_sets.add(fs)
            cands.append({"combo": combo["id"], "uids": sorted(uids),
                          "members": [b.uid for b in chosen],
                          "metric": round(max(metrics), 2) if metrics else 0.0,
                          "score": cb.combo_score(combo), "order": order[combo["id"]],
                          "weight": 1.0, "substituted": 0})
        if rule == "C2":
            # independent 2-of-3 pair instances (third member may be absent)
            pair_sets = set()
            for i in range(len(members)):
                for j in range(i + 1, len(members)):
                    m1, m2 = members[i], members[j]
                    if len(by_id.get(m1, [])) <= len(by_id.get(m2, [])):
                        a_bids, b_bids = m1, m2
                    else:
                        a_bids, b_bids = m2, m1
                    for a in by_id.get(a_bids, []):
                        dm = cb._bfs_from_building(sim, a, dist_cap + 1, allow_plaza=True)
                        best = None
                        for c in by_id.get(b_bids, []):
                            d = _dist_to(sim, c, dm)
                            if d <= dist_cap:
                                key = (d, c.uid)
                                if best is None or key < best[0]:
                                    best = (key, c)
                        if best is None:
                            continue
                        puids = sorted((a.uid, best[1].uid))
                        pfs = frozenset(puids)
                        if pfs in seen_sets or pfs in pair_sets:
                            continue
                        pair_sets.add(pfs)
                        cands.append({"combo": combo["id"], "uids": puids,
                                      "members": puids, "metric": round(best[0][0], 2),
                                      "score": cb.combo_score(combo) * partial_w,
                                      "order": order[combo["id"]], "weight": partial_w, "substituted": 0})

    # stacking
    accepted = []
    if stack == "independent_cap" or stack == "once_per_city":
        best = {}
        for c in cands:
            k = c["combo"]
            if k not in best or (c["score"], -len(c["uids"]), [-u for u in c["uids"]]) > (
                    best[k]["score"], -len(best[k]["uids"]), [-u for u in best[k]["uids"]]):
                best[k] = c
        accepted = [dict(best[k]) for k in sorted(best, key=lambda k: order[k])]
    elif stack == "once_per_district":
        lab_for = _district_labels(sim)
        by_uid = {b.uid: b for b in active}
        best = {}
        for c in cands:
            rep = by_uid.get(c["members"][0]) or by_uid.get(c["uids"][0])
            dist_lab = lab_for(rep) if rep is not None else "none"
            k = (c["combo"], dist_lab)
            if k not in best or (c["score"], -len(c["uids"]), [-u for u in c["uids"]]) > (
                    best[k]["score"], -len(best[k]["uids"]), [-u for u in best[k]["uids"]]):
                best[k] = c
        accepted = [best[k] for k in sorted(best, key=lambda k: (order[k[0]], k[1]))]
    elif stack == "repeat" or stack == "unlimited":
        by_combo = defaultdict(list)
        for c in cands:
            by_combo[c["combo"]].append(c)
        cap = 99 if stack == "unlimited" else int(p.get("repeat_cap", 3) or 99)
        for k in sorted(by_combo, key=lambda k: order[k]):
            for c in sorted(by_combo[k], key=lambda c: c["uids"])[:cap]:
                accepted.append(dict(c))
    elif stack == "diminish":
        by_combo = defaultdict(list)
        for c in cands:
            by_combo[c["combo"]].append(c)
        curve = list(p.get("diminish_curve", [1.0, 0.6, 0.35, 0.15]))
        for k in sorted(by_combo, key=lambda k: order[k]):
            for i, c in enumerate(sorted(by_combo[k], key=lambda c: c["uids"])[:len(curve)]):
                accepted.append(dict(c, weight=float(curve[i])))
    elif stack == "building_cap":
        pcap = int(p.get("participant_cap", 2))
        used = Counter()
        for c in sorted(cands, key=lambda c: (-c["score"], c["order"], c["uids"])):
            if all(used[u] < pcap for u in c["uids"]):
                for u in c["uids"]:
                    used[u] += 1
                accepted.append(dict(c))
        accepted.sort(key=lambda c: (c["order"], c["uids"]))
    elif stack == "cap_scaled":
        by_combo = defaultdict(list)
        for c in cands:
            by_combo[c["combo"]].append(c)
        for k in sorted(by_combo, key=lambda k: order[k]):
            combo = next(x for x in defs if x["id"] == k)
            rare_n = min(len(by_id.get(m, [])) for m in combo["members"])
            cap = max(1, rare_n // 2)
            for c in sorted(by_combo[k], key=lambda c: c["uids"])[:cap]:
                accepted.append(dict(c))
    else:
        accepted = list(cands)

    # C2: drop partial pairs already covered by an accepted full instance of same combo
    if rule == "C2":
        full = defaultdict(set)
        for c in accepted:
            if c["weight"] >= 0.999:
                full[c["combo"]].update(c["uids"])
        accepted = [c for c in accepted if c["weight"] >= 0.999 or not set(c["uids"]) <= full.get(c["combo"], set())]

    # reward aggregation
    per_uid = defaultdict(dict)
    range_bonus = {}
    rebate = {}
    cap_bonus = 0.0
    flags = set()
    out_instances = []
    day_sec = float(sim.rules["day_seconds"])
    known = getattr(sim, "_known_combos", None)
    if known is None:
        known = set()
        sim._known_combos = known
    by_uid = {b.uid: b for b in active}
    for inst in accepted:
        combo = next(x for x in defs if x["id"] == inst["combo"])
        w = float(inst["weight"])
        rew = _reward_for(combo, profile, strength)
        if profile == "memory_ongoing":
            since = sim._combo_since.get(inst["uids"][0], sim.t)
            days_held = max(0.0, (sim.t - since) / day_sec)
            w *= min(1.5, 0.5 + 0.25 * days_held)
        if "defense" in rew:
            flags.add("defense_synergy")
        for u in inst["uids"]:
            pu = per_uid[u]
            for k, v in rew.items():
                if k in ("cap", "range_public", "build_rebate", "defense"):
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
                              "weight": round(w, 3), "metric": inst["metric"], "trigger": rule,
                              "substituted": inst.get("substituted", 0)})
        if rule == "C7" and inst["combo"] not in known:
            known.add(inst["combo"])
            sim._memory_events.append({"type": "combo_once", "day": sim.day, "combo": inst["combo"],
                                       "t": sim.t, "pts": int(p.get("memory_points_per_combo", 1))})
        if rule == "C6":
            # district-wide service bonus
            lab_for = _district_labels(sim)
            labs = {lab_for(by_uid[u]) for u in inst["uids"] if u in by_uid}
            for b in active:
                if lab_for(b) in labs:
                    pu = per_uid[b.uid]
                    for k, v in C6_DISTRICT_REWARDS.items():
                        pu[k] = pu.get(k, 0.0) + float(v) * float(strength)

    if rule == "C7":
        for combo in defs:
            if combo["id"] not in known:
                continue
            if any(i["combo"] == combo["id"] and i["weight"] >= 0.999 for i in out_instances):
                continue
            rew = _reward_for(combo, profile, strength)
            for m in combo["members"]:
                for b in by_id.get(m, []):
                    pu = per_uid[b.uid]
                    for k, v in rew.items():
                        if k in ("cap", "range_public", "build_rebate", "defense"):
                            continue
                        pu[k] = pu.get(k, 0.0) + float(v) * persist_scale
                    if float(rew.get("cap", 0.0)) > 0.0:
                        cap_bonus += float(rew["cap"]) * persist_scale
                    if float(rew.get("range_public", 0.0)) > 0.0:
                        range_bonus[b.uid] = min(6.0, range_bonus.get(b.uid, 0.0) + float(rew["range_public"]) * persist_scale)
            out_instances.append({"combo": combo["id"], "name": combo["name"],
                                  "uids": sorted(b.uid for m in combo["members"] for b in by_id.get(m, [])),
                                  "weight": round(persist_scale, 3), "metric": 0.0, "trigger": "C7_persist",
                                  "substituted": 0})

    per_uid = {u: d for u, d in per_uid.items() if d}
    return {"instances": out_instances, "per_uid": per_uid, "range_bonus": range_bonus,
            "cap_bonus": cap_bonus, "rebate": rebate, "flags": flags, "district_instances": []}


def prepass(sim):
    combo = detect_v2(sim, sim.p["m1"])
    sim._combo_instances = combo["instances"]
    sim._combo_per_uid = combo["per_uid"]
    sim._combo_range = combo["range_bonus"]
    sim._combo_flags = combo["flags"]
    sim._combo_cap_bonus = combo["cap_bonus"]
    for inst in combo["instances"]:
        for u in inst["uids"]:
            sim._combo_since.setdefault(u, sim.t)
    rebate = combo.get("rebate", {})
    for b in sim.buildings:
        if b.uid in sim._combo_rebated or b.is_road or b.is_gift or b.paid <= 0:
            continue
        pct = rebate.get(b.uid, 0.0)
        if pct > 0.0 and b.state == 1:
            amt = b.paid * min(0.5, pct)
            sim.funds += amt
            sim.flow["refund"] += amt
            if sim.day_stats is not None:
                sim.day_stats["refund"] += amt
            sim.ledger_add("combo_rebate", cash=amt, note=b.bid)
            sim.r120_flow["combo_rebate"] += amt
            sim._combo_rebated.add(b.uid)
    return combo


# ---- configs ----------------------------------------------------------------
def combo_run_job(job):
    t0 = time.time()
    try:
        params = copy.deepcopy(job.get("params") or {})
        flags = job.get("flags")
        config = job.get("config", "B1")
        if config == "C0":
            flags = {"m1": False, "m2": "C", "m3": False, "m4": True, "m5": False}
        else:
            flags = flags or {"m1": True, "m2": "C", "m3": False, "m4": True, "m5": False}
        m1 = {"rule": job.get("rule", "C1"), "c_dist": job.get("c_dist", 12),
              "stack_mode": job.get("stack_mode", "independent_cap"),
              "reward_profile": job.get("reward_profile", "current16"),
              "strength": job.get("strength", 1.0),
              "extra_combos": job.get("extra_combos", False),
              "participant_cap": job.get("participant_cap", 2),
              "c2_partial": 0.4}
        m1.update(job.get("m1_extra") or {})
        p = {"m1": m1, "m2": {"range": 20, "halflife": 10.0, "decay": "exp"}}
        for k, v in params.items():
            if isinstance(v, dict) and isinstance(p.get(k), dict):
                p[k].update(v)
            else:
                p[k] = v
        sim = sim_from_config(config=config, flags=flags, params=p)
        strat = TownStrategy(job["strategy"], skill=job.get("skill", "optimizer"), seed=job["seed"],
                             params=None)
        strat.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        first_combo_day = None
        shared_peak = 0
        combo_history = []
        while sim.t < total:
            sim._tick(strat)
            if sim.t % 60 == 0:
                inst = sim._combo_instances
                cnt = Counter(i["combo"] for i in inst if i["trigger"] != "C7_persist")
                if cnt and first_combo_day is None:
                    first_combo_day = sim.day
                if cnt:
                    combo_history.append((sim.day, sim.t, dict(cnt)))
                    u2 = Counter()
                    for i in inst:
                        if i["trigger"] == "C7_persist":
                            continue
                        for u in i["uids"]:
                            u2[u] += 1
                    if u2:
                        shared_peak = max(shared_peak, max(u2.values()))
        sim._finalize_game()
        row = C.summarize(sim, strat, t0, full=False)
        inst_final = [i for i in sim._combo_instances if i["trigger"] != "C7_persist"]
        cnt_final = Counter(i["combo"] for i in inst_final)
        mem_events = [e for e in sim._memory_events if e.get("type") == "combo_once"]
        member_cats = Counter()
        for i in inst_final:
            for u in i["uids"]:
                b = sim.by_uid.get(u)
                if b is not None:
                    member_cats[b.d["cat"]] += 1
        out = {
            "kind": "combo", "phase": "phase2",
            "run_id": "combo|%s|%s|%s|%s|%s|%s|%s|s%d" % (
                config, job.get("rule"), job.get("c_dist"), job.get("stack_mode"),
                job.get("reward_profile", "current16"), job.get("strength", 1.0), job["strategy"], job["seed"]),
            "tag": job.get("tag", ""), "config": config, "rule": job.get("rule", "C1"),
            "c_dist": job.get("c_dist", 12), "stack_mode": job.get("stack_mode", "independent_cap"),
            "reward_profile": job.get("reward_profile", "current16"),
            "strength": job.get("strength", 1.0), "extra_combos": bool(job.get("extra_combos", False)),
            "strategy": job["strategy"], "seed": job["seed"],
            "runtime_s": round(time.time() - t0, 3),
            "combo_instances": len(inst_final),
            "combo_types": len(cnt_final),
            "combo_counts": json.dumps(dict(sorted(cnt_final.items())), ensure_ascii=False),
            "first_combo_day": first_combo_day if first_combo_day is not None else "",
            "shared_building_peak": shared_peak,
            "shared_buildings": sum(1 for v in Counter(
                u for i in inst_final for u in i["uids"]).values() if v >= 2),
            "defense_synergy": int("defense_synergy" in sim._combo_flags),
            "memory_points": sum(int(e.get("pts", 1)) for e in mem_events),
            "memory_events": len(mem_events),
            "member_commerce": member_cats.get("commerce", 0),
            "member_residence": member_cats.get("residence", 0),
            "member_production": member_cats.get("production", 0),
            "member_public": member_cats.get("public", 0),
            "member_scenery": member_cats.get("scenery", 0),
            "rebate_cash": round(sim.r120_flow.get("combo_rebate", 0.0), 1),
            "combo_cap_bonus": round(sim._combo_cap_bonus, 1),
        }
        for k in ("final_funds", "total_income", "net_assets", "building_residual", "final_pop",
                  "coverage_total", "effective_served", "served_rate", "actions", "moves",
                  "combo_count", "richness", "unsold", "life_short"):
            out[k] = row.get(k)
        out["first_build_day"] = row.get("first_build_day")
        out["valid"] = True
        return out
    except Exception as e:
        import traceback
        return {"kind": "combo", "phase": "phase2", "valid": False, "error": str(e),
                "trace": traceback.format_exc()[-800:]}


# ---- catalog audit ----------------------------------------------------------
def catalog_audit():
    sim = sim_from_config(config="B0")
    cats = {b: _cat_of(sim, b) for b in sim.by_id}
    rows = []
    sets = {c["id"]: set(c["members"]) for c in cb.COMBO_DEFS}
    for c in cb.COMBO_DEFS:
        shared = {oid: sorted(sets[oid] & sets[c["id"]]) for oid in sets
                  if oid != c["id"] and len(sets[oid] & sets[c["id"]]) >= 2}
        rows.append({
            "combo_id": c["id"], "name": c["name"], "source": "r120_original",
            "members": ";".join(c["members"]),
            "member_cats": ";".join(cats.get(m, "missing") for m in c["members"]),
            "all_members_exist": int(all(m in sim.by_id for m in c["members"])),
            "rewards": json.dumps(c["rewards"], ensure_ascii=False, sort_keys=True),
            "reward_score": round(cb.combo_score(c), 3),
            "shared_ge2_with": ";".join("%s(%s)" % (k, ",".join(v)) for k, v in shared.items()),
            "visual_prop_suggestion": VISUAL_PROPS.get(c["id"], ""),
            "runnable": 1, "status": "existing",
        })
    for c in NEW_COMBOS:
        shared = {oid: sorted(set(oc["members"]) & set(c["members"])) for oid, oc in
                  ((x["id"], x) for x in all_combos(False))
                  if len(set(oc["members"]) & set(c["members"])) >= 2}
        rows.append({
            "combo_id": c["id"], "name": c["name"], "source": "r1201_new_candidate",
            "members": ";".join(c["members"]),
            "member_cats": ";".join(cats.get(m, "missing") for m in c["members"]),
            "all_members_exist": int(all(m in sim.by_id for m in c["members"])),
            "rewards": json.dumps(c["rewards"], ensure_ascii=False, sort_keys=True),
            "reward_score": round(cb.combo_score(c), 3),
            "shared_ge2_with": ";".join("%s(%s)" % (k, ",".join(v)) for k, v in shared.items()),
            "visual_prop_suggestion": VISUAL_PROPS.get(c["id"], ""),
            "runnable": 1, "status": "candidate",
        })
    for c in MISSING_COMBOS:
        rows.append({
            "combo_id": c["id"], "name": c["name"], "source": "r1201_missing_catalog_candidate",
            "members": ";".join(c["members"]), "member_cats": "missing",
            "all_members_exist": 0, "rewards": "{}", "reward_score": 0.0,
            "shared_ge2_with": "", "visual_prop_suggestion": "", "runnable": 0,
            "status": "missing_building",
        })
    # missing building list rows
    for mb in MISSING_BUILDINGS:
        rows.append({
            "combo_id": "building:" + mb, "name": mb, "source": "catalog_gap",
            "members": mb, "member_cats": "missing", "all_members_exist": 0, "rewards": "{}",
            "reward_score": 0.0, "shared_ge2_with": "", "visual_prop_suggestion": "",
            "runnable": 0, "status": "not_in_formal_catalog",
        })
    C.write_csv(os.path.join(C.RESULTS, "R1201_combinations_catalog.csv"), rows)
    return rows


# ---- job matrix -------------------------------------------------------------
STRATS = ["balanced", "commercial", "beautify", "combo", "district", "mixed_city"]


def phase2_jobs():
    jobs = []
    # C0 control: m1 off (run through T1-like config handled in job via config C0)
    for st in STRATS:
        for seed in (1101, 1102):
            jobs.append({"tag": "rule", "config": "C0", "rule": "C0", "strategy": st, "seed": seed})
    # C1, C2, C3, C5, C6, C7 with current16 rewards at dist 12
    for rule in ("C1", "C2", "C3", "C5", "C6", "C7"):
        for st in STRATS:
            for seed in (1101, 1102):
                jobs.append({"tag": "rule", "config": "C1", "rule": rule, "c_dist": 12,
                             "stack_mode": "independent_cap", "reward_profile": "current16",
                             "strength": 1.0, "strategy": st, "seed": seed})
    # C4 category substitutes
    for st in STRATS:
        for seed in (1101, 1102):
            jobs.append({"tag": "rule", "config": "C1", "rule": "C4", "c_dist": 12,
                         "stack_mode": "independent_cap", "reward_profile": "current16",
                         "strength": 1.0, "strategy": st, "seed": seed})
    # distance scan on C1
    for d in (8, 12, 16, 20, 24):
        for st in STRATS:
            for seed in (1101, 1102):
                if d == 12 and True:
                    continue
                jobs.append({"tag": "distance", "config": "C1", "rule": "C1", "c_dist": d,
                             "stack_mode": "independent_cap", "reward_profile": "current16",
                             "strength": 1.0, "strategy": st, "seed": seed})
    # stacking scans at dist 12
    for stack, extra in (("independent_cap", {}), ("once_per_district", {}), ("diminish", {}),
                         ("building_cap", {"participant_cap": 1}), ("building_cap", {"participant_cap": 2}),
                         ("building_cap", {"participant_cap": 3}), ("cap_scaled", {}),
                         ("repeat", {}), ("unlimited", {})):
        for st in STRATS:
            for seed in (1101, 1102):
                if stack == "independent_cap":
                    continue
                j = {"tag": "stacking", "config": "C1", "rule": "C1", "c_dist": 12,
                     "stack_mode": stack, "reward_profile": "current16", "strength": 1.0,
                     "strategy": st, "seed": seed}
                j.update(extra)
                if stack == "building_cap":
                    j["tag"] = "stacking_cap%d" % extra["participant_cap"]
                jobs.append(j)
    # reward type scan: profile x strength on C1 dist 12, balanced/commercial/combo/district
    for prof in ("none", "sales_capacity", "profit", "production_speed", "residence_income",
                 "distance_loss", "service_capacity", "inventory_turnover", "defense_synergy",
                 "memory_once", "memory_ongoing"):
        for strength in (0.5, 1.0, 1.5):
            for st in ("balanced", "commercial", "combo", "district"):
                for seed in (1101, 1102):
                    if prof == "none" and strength != 1.0:
                        continue
                    jobs.append({"tag": "reward", "config": "C1", "rule": "C1", "c_dist": 12,
                                 "stack_mode": "independent_cap", "reward_profile": prof,
                                 "strength": strength, "strategy": st, "seed": seed})
    # candidate expansion: 16 vs 16+8 combos
    for extra in (False, True):
        for st in STRATS:
            for seed in (1101, 1102, 1103):
                jobs.append({"tag": "expansion", "config": "C1", "rule": "C1", "c_dist": 12,
                             "stack_mode": "independent_cap", "reward_profile": "current16",
                             "strength": 1.0, "extra_combos": extra, "strategy": st, "seed": seed})
    # validation seeds for headline configs (C0, C1, C7, building_cap2)
    for tag, rule, stack, extra in (("valid", "C0", "independent_cap", {}),
                                    ("valid", "C1", "independent_cap", {}),
                                    ("valid", "C7", "independent_cap", {})):
        for st in STRATS:
            for seed in (2201, 2202, 2203):
                j = {"tag": tag, "config": "C1", "rule": rule, "c_dist": 12, "stack_mode": stack,
                     "reward_profile": "current16", "strength": 1.0, "strategy": st, "seed": seed}
                if rule == "C0":
                    j["config"] = "C0"
                jobs.append(j)
    for st in STRATS:
        for seed in (2201, 2202, 2203):
            jobs.append({"tag": "valid", "config": "C1", "rule": "C1", "c_dist": 12,
                         "stack_mode": "building_cap", "participant_cap": 2,
                         "reward_profile": "current16", "strength": 1.0, "strategy": st, "seed": seed})
    return jobs


# ---- checks: rebate farming, natural discovery ------------------------------
def rebate_farming_check():
    """Build a country_market combo, then move and demolish/rebuild a member to measure rebate repeats."""
    rows = []
    for rule in ("C1", "C7"):
        for loop in ("move_cycle", "demolish_rebuild_cycle", "build_once_control"):
            flags = {"m1": True, "m2": "C", "m3": False, "m4": False, "m5": False}
            m1 = {"rule": rule, "c_dist": 12, "stack_mode": "independent_cap",
                  "reward_profile": "current16", "strength": 1.0}
            sim = sim_from_config(config="B1", flags=flags, params={"m1": m1})
            warm = TownStrategy("balanced", skill="optimizer", seed=1101)
            warm.bind(sim)
            while sim.t < 5 * int(sim.rules["day_seconds"]):
                sim._tick(warm)
            sim.funds = 50000.0
            _ensure_demo_road(sim, warm, ["farm", "ranch", "market"])
            base_rebate = sim.r120_flow.get("combo_rebate", 0.0)
            mem_before = len([e for e in sim._memory_events if e.get("type") == "combo_once"])
            placed = _place_demo_combo(sim, ["farm", "ranch", "market"])
            sim._recompute()
            base_funds = sim.funds
            for _ in range(3):
                sim._tick(None)
            rebate1 = sim.r120_flow.get("combo_rebate", 0.0)
            mem_after_place = len([e for e in sim._memory_events if e.get("type") == "combo_once"])
            member_uid = placed[0] if placed else None
            if loop == "move_cycle" and member_uid is not None:
                uid = member_uid
                b = sim.by_uid[uid]
                for k in range(3):
                    sim.move(uid, b.x, b.y + (1 if k % 2 == 0 else 0))  # one-step moves (may fail if blocked)
                    sim._recompute()
            elif loop == "demolish_rebuild_cycle" and member_uid is not None:
                uid = member_uid
                b = sim.by_uid[uid]
                old_xy = (b.x, b.y, b.bid)
                for k in range(3):
                    sim.demolish(uid, quiet=True)
                    sim.dirty_routes = True
                    sim._recompute()
                    nb = sim.place(old_xy[2], old_xy[0], old_xy[1], free=False, quiet=True, active=True)
                    sim.dirty_routes = True
                    sim._recompute()
                    if nb is None:
                        break
                    uid = nb.uid
                    old_xy = (nb.x, nb.y, nb.bid)
            after_rebate = sim.r120_flow.get("combo_rebate", 0.0)
            mem_after = len([e for e in sim._memory_events if e.get("type") == "combo_once"])
            rows.append({"rule": rule, "loop": loop, "placed_members": len([u for u in placed if u]),
                         "combo_after_place": len([i for i in sim._combo_instances if i["trigger"] != "C7_persist"]),
                         "rebate_first": round(rebate1 - base_rebate, 1),
                         "rebate_total": round(after_rebate - base_rebate, 1),
                         "rebate_extra_from_loops": round(after_rebate - rebate1, 1),
                         "memory_first": mem_after_place - mem_before,
                         "memory_total": mem_after - mem_before,
                         "memory_extra": mem_after - mem_after_place,
                         "repeat_farm_risk": int((after_rebate - rebate1) > 1.0 or (mem_after - mem_after_place) > 0)})
    C.write_csv(os.path.join(C.RESULTS, "R1201_combinations_farming.csv"), rows)
    return rows


def _ensure_demo_road(sim, warm, bids):
    """Extend the road skeleton to the farthest block that has free slots for all combo members."""
    from r120lib.policies import _slots, get_skeleton
    blocks, _parents = get_skeleton()
    for bi in range(len(blocks) - 1, -1, -1):
        ok = True
        for bid in bids:
            if not any(bi in s["adj"] and sim.can_place(bid, s["x"], s["y"]) for s in _slots().get(bid) or []):
                ok = False
                break
        if not ok:
            continue
        warm.ensure_block(sim, bi, max_new=600)
        sim._recompute()
        if all(any(bi in s["adj"] and sim.can_place(bid, s["x"], s["y"]) for s in _slots().get(bid) or [])
               for bid in bids):
            return bi
    return None


def _place_demo_combo(sim, bids):
    """Anchor at a far built skeleton block; place combo members on road-adjacent slots until detected."""
    from r120lib.policies import _slots, infer_built_blocks, get_skeleton
    blocks, _parents = get_skeleton()
    built_list = sorted(infer_built_blocks(sim), reverse=True)
    built_set = set(built_list)
    for bi in built_list[:80]:
        placed = []
        first = None
        ok_all = True
        for idx, bid in enumerate(bids):
            cand = []
            for s in _slots().get(bid) or []:
                if not any(x in built_set for x in s["adj"]):
                    continue
                if idx == 0 and bi not in s["adj"]:
                    continue
                if not sim.can_place(bid, s["x"], s["y"]):
                    continue
                if first is None:
                    gap = abs(s["x"] - blocks[bi][0]) + abs(s["y"] - blocks[bi][1])
                else:
                    gap = rect_dist(first.x, first.y, first.w, first.h, s["x"], s["y"], s["w"], s["h"])
                cand.append((round(gap, 2), s["x"], s["y"]))
            cand.sort()
            b_ok = None
            for gap, x, y in cand[:20]:
                b = sim.place(bid, x, y, quiet=True, active=True)
                if b is None:
                    continue
                sim.dirty_routes = True
                sim._recompute()
                if first is None:
                    first = b
                b_ok = b
                break
            if b_ok is None:
                ok_all = False
                break
            placed.append(b_ok.uid)
        sim._recompute()
        if ok_all and any(i["combo"] == "country_market" for i in sim._combo_instances):
            return placed
        for u in placed:
            sim.demolish(u, quiet=True)
        sim.dirty_routes = True
        sim._recompute()
    return [None] * len(bids)


def run_phase2(workers=14):
    C.ensure_dir(PHASE2_DIR)
    cat = catalog_audit()
    farm = rebate_farming_check()
    rows = C.run_jobs("phase2", phase2_jobs(), "r1201lib.combos2:combo_run_job", workers=workers)
    good = [r for r in rows if r.get("valid") and not r.get("error")]
    cols = ["run_id", "tag", "config", "rule", "c_dist", "stack_mode", "reward_profile", "strength",
            "extra_combos", "strategy", "seed", "combo_instances", "combo_types", "combo_counts",
            "first_combo_day", "shared_building_peak", "shared_buildings", "defense_synergy",
            "memory_points", "memory_events", "member_commerce", "member_residence", "member_production",
            "member_public", "member_scenery", "rebate_cash", "combo_cap_bonus", "final_funds",
            "total_income", "net_assets", "building_residual", "final_pop", "coverage_total",
            "effective_served", "served_rate", "actions", "moves", "combo_count", "richness",
            "unsold", "life_short", "runtime_s"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_combinations.csv"), good, cols)
    agg = aggregate(good)
    C.write_csv(os.path.join(C.RESULTS, "R1201_combinations_agg.csv"), agg)
    disc = natural_discovery(good)
    C.write_csv(os.path.join(C.RESULTS, "R1201_combinations_discovery.csv"), disc)
    md = write_summary_md(agg, disc, farm, cat)
    io.open(os.path.join(C.RESULTS, "R1201_combinations_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(md))
    C.jdump(os.path.join(PHASE2_DIR, "summary.json"),
            {"n_jobs": len(phase2_jobs()), "n_valid": len(good),
             "errors": [r.get("error") for r in rows if r.get("error")][:5],
             "catalog_rows": len(cat), "farming": farm})
    return {"n_valid": len(good), "agg": agg, "discovery": disc, "farming": farm}


def aggregate(rows):
    keys = ["tag", "config", "rule", "c_dist", "stack_mode", "reward_profile", "strength",
            "extra_combos", "strategy"]
    g = defaultdict(list)
    for r in rows:
        g[tuple(r.get(k) for k in keys)].append(r)
    out = []
    nums = ["combo_instances", "combo_types", "shared_building_peak", "shared_buildings",
            "defense_synergy", "memory_points", "rebate_cash", "final_funds", "total_income",
            "net_assets", "final_pop", "coverage_total", "effective_served", "served_rate",
            "actions", "combo_count", "first_combo_day"]
    for key, rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        row = dict(zip(keys, key))
        row["n"] = len(rs)
        for c in nums:
            row[c + "_mean"] = C.mean(r.get(c) for r in rs)
        out.append(row)
    return out


def natural_discovery(rows):
    """Per combo: how often it forms per strategy (passive discovery) and first day."""
    occ = defaultdict(lambda: defaultdict(int))
    first = defaultdict(list)
    runs = defaultdict(int)
    for r in rows:
        if not r.get("combo_counts"):
            continue
        try:
            cnt = json.loads(r["combo_counts"])
        except Exception:
            continue
        key = (r.get("rule"), r.get("c_dist"), r.get("strategy"))
        runs[key] += 1
        for cid, n in cnt.items():
            occ[cid][key] += 1
    defs = all_combos(True)
    out = []
    for c in defs:
        cid = c["id"]
        by_strat = {}
        for skey, n in sorted(occ.get(cid, {}).items(), key=lambda kv: str(kv[0])):
            rule, cdist, strat = skey
            if rule in ("C0", "C1") and str(cdist) == "12":
                by_strat[strat] = round(n / float(max(1, runs[skey])), 3)
        total_c12 = sum(occ.get(cid, {}).values())
        out.append({"combo_id": cid, "name": c["name"], "source": "new" if c in NEW_COMBOS else "original",
                    "runs_formed_c1_d12": total_c12,
                    "share_balanced": by_strat.get("balanced", 0.0),
                    "share_commercial": by_strat.get("commercial", 0.0),
                    "share_beautify": by_strat.get("beautify", 0.0),
                    "share_combo": by_strat.get("combo", 0.0),
                    "share_district": by_strat.get("district", 0.0),
                    "share_mixed_city": by_strat.get("mixed_city", 0.0),
                    "natural_discovery": int(sum(1 for v in by_strat.values() if v > 0) >= 1)})
    return out


def write_summary_md(agg, disc, farm, cat):
    lines = ["# R12.0.1 Phase 2：街角组合（摘要）", ""]
    lines.append("## 规则 C0–C7（dist=12, independent_cap, current16 奖励, 4 策略均值）")
    lines.append("")
    lines.append("| 规则 | 组合数 | 组合种类 | 首次组合日 | 资金 | 净资产 | 累计收入 | 共用建筑峰值 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|")
    for rule in ("C0", "C1", "C2", "C3", "C4", "C5", "C6", "C7"):
        rs = [a for a in agg if a["tag"] == "rule" and a["rule"] == rule]
        if not rs:
            continue
        lines.append("| %s | %s | %s | %s | %s | %s | %s | %s |" % (
            rule, C.mean(a["combo_instances_mean"] for a in rs), C.mean(a["combo_types_mean"] for a in rs),
            C.mean(a["first_combo_day_mean"] for a in rs if a["first_combo_day_mean"] is not None),
            C.mean(a["final_funds_mean"] for a in rs), C.mean(a["net_assets_mean"] for a in rs),
            C.mean(a["total_income_mean"] for a in rs), C.mean(a["shared_building_peak_mean"] for a in rs)))
    lines.append("")
    lines.append("## 距离扫描（C1）")
    lines.append("")
    lines.append("| 距离 | 组合数 | 组合种类 | 资金 | 累计收入 | 首次组合日 |")
    lines.append("|---:|---:|---:|---:|---:|---:|")
    allrows = [a for a in agg if (a["tag"] == "rule" and a["rule"] == "C1") or a["tag"] == "distance"]
    for d in (8, 12, 16, 20, 24):
        rs = [a for a in allrows if a["c_dist"] == d]
        if not rs:
            continue
        lines.append("| %d | %s | %s | %s | %s | %s |" % (
            d, C.mean(a["combo_instances_mean"] for a in rs), C.mean(a["combo_types_mean"] for a in rs),
            C.mean(a["final_funds_mean"] for a in rs), C.mean(a["total_income_mean"] for a in rs),
            C.mean(a["first_combo_day_mean"] for a in rs if a["first_combo_day_mean"] is not None)))
    lines.append("")
    lines.append("## 叠加方式（dist=12）")
    lines.append("")
    lines.append("| 叠加 | 组合数 | 共用建筑峰值 | 资金 | 累计收入 | 组合类策略资金 |")
    lines.append("|---|---:|---:|---:|---:|---:|")
    for stack in ("independent_cap", "once_per_district", "diminish", "cap_scaled", "repeat", "unlimited"):
        rs = [a for a in agg if a["tag"] == "stacking" and a["stack_mode"] == stack]
        if not rs:
            continue
        combo_st = [a for a in rs if a["strategy"] == "combo"]
        lines.append("| %s | %s | %s | %s | %s | %s |" % (
            stack, C.mean(a["combo_instances_mean"] for a in rs), C.mean(a["shared_building_peak_mean"] for a in rs),
            C.mean(a["final_funds_mean"] for a in rs), C.mean(a["total_income_mean"] for a in rs),
            C.mean(a["final_funds_mean"] for a in combo_st) if combo_st else ""))
    for cap in (1, 2, 3):
        rs = [a for a in agg if a["stack_mode"] == "building_cap" and a.get("tag") == "stacking_cap%d" % cap]
        if not rs:
            continue
        lines.append("| building_cap=%d | %s | %s | %s | %s | %s |" % (
            cap, C.mean(a["combo_instances_mean"] for a in rs), C.mean(a["shared_building_peak_mean"] for a in rs),
            C.mean(a["final_funds_mean"] for a in rs), C.mean(a["total_income_mean"] for a in rs),
            C.mean(a["final_funds_mean"] for a in rs if a["strategy"] == "combo")))
    lines.append("")
    lines.append("## 奖励类型 × 强度（相对 C0 的资金差，4 策略均值）")
    lines.append("")
    base_funds = C.mean(a["final_funds_mean"] for a in agg if a["rule"] == "C0")
    lines.append("| 奖励 | 0.5x Δ | 1.0x Δ | 1.5x Δ | 组合数(1x) | 组合种类(1x) |")
    lines.append("|---|---:|---:|---:|---:|---:|")
    for prof in REWARD_TYPE_KEYS:
        cells = []
        cnt = typ = None
        for s in (0.5, 1.0, 1.5):
            rs = [a for a in agg if a["tag"] == "reward" and a["reward_profile"] == prof and float(a["strength"]) == s]
            if rs:
                delta = C.mean(a["final_funds_mean"] for a in rs) - base_funds
                cells.append("%+.0f" % delta if delta is not None else "")
                if s == 1.0:
                    cnt = C.mean(a["combo_instances_mean"] for a in rs)
                    typ = C.mean(a["combo_types_mean"] for a in rs)
            else:
                cells.append("")
        lines.append("| %s | %s | %s | %s | %s | %s |" % (prof, cells[0], cells[1], cells[2],
                                                         "%.2f" % cnt if cnt is not None else "",
                                                         "%.2f" % typ if typ is not None else ""))
    lines.append("")
    lines.append("## 组合自然发现（C1 dist12 各策略触发率）")
    lines.append("")
    lines.append("| 组合 | 来源 | balanced | commercial | beautify | combo | district | mixed |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|")
    for d in disc:
        lines.append("| %s | %s | %s | %s | %s | %s | %s | %s |" % (
            d["combo_id"], d["source"], d["share_balanced"], d["share_commercial"], d["share_beautify"],
            d["share_combo"], d["share_district"], d["share_mixed_city"]))
    lines.append("")
    lines.append("## 返利/记忆刷取检查")
    lines.append("")
    lines.append("| 规则 | 循环 | 首次返利 | 循环新增返利 | 循环新增记忆 | 刷取风险 |")
    lines.append("|---|---|---:|---:|---:|---:|")
    for f in farm:
        lines.append("| %s | %s | %s | %s | %s | %d |" % (
            f["rule"], f["loop"], f["rebate_first"], f["rebate_extra_from_loops"],
            f["memory_extra"], f["repeat_farm_risk"]))
    lines.append("")
    lines.append("## 视觉道具建议（本轮不出贴图）")
    lines.append("")
    lines.append("| 组合 | 建议道具 |")
    lines.append("|---|---|")
    for c in cat:
        if c.get("runnable"):
            lines.append("| %s %s | %s |" % (c["combo_id"], c["name"], c["visual_prop_suggestion"]))
    lines.append("")
    return lines
