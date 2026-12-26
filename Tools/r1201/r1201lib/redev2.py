# -*- coding: utf-8 -*-
"""Phase 3: redevelopment value — paired same-state counterfactuals Day2-Day9, P0-P11, fee schemes, maps."""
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
from r120lib import metrics, policies, redevelop  # noqa: E402
from r120lib.baseline import EPS, INF, rect_dist  # noqa: E402
from r120lib.policies import TownStrategy, _slots, get_skeleton, infer_built_blocks  # noqa: E402

PHASE3_DIR = os.path.join(C.WORK, "phase3")
MAP_LAYOUT_DIR = os.path.join(PHASE3_DIR, "map_layouts")

VARIANTS = [
    ("P0", "维持现状"),
    ("P1", "扩建一栋"),
    ("P2", "移动一栋"),
    ("P3", "交换两栋"),
    ("P4", "局部修路"),
    ("P5", "小街区重排"),
    ("P6", "同类别升级"),
    ("P7", "高阶替换释放土地"),
    ("P8", "围绕公共设施重组"),
    ("P9", "围绕组合重组"),
    ("P10", "为第十日防御重组"),
    ("P11", "搜索上限"),
]
VARIANT_NAME = dict(VARIANTS)
BRACKETS = ["<25%", "25-45%", "45-65%", "65-80%", ">80%"]


def bracket_of(cov):
    if cov < 0.25:
        return "<25%"
    if cov < 0.45:
        return "25-45%"
    if cov < 0.65:
        return "45-65%"
    if cov < 0.80:
        return "65-80%"
    return ">80%"


def _active(sim):
    return [b for b in sim.buildings if b.state == 1 and not b.is_gift and b.bid != "fountain"]


def _res(sim):
    return [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and not b.is_gift]


def _shops(sim):
    return [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce" and not b.is_gift]


def _net_assets(sim):
    nonroad = sum(b.paid for b in sim.buildings if not b.is_road and b.bid != "fountain")
    road = sum(b.paid for b in sim.buildings if b.is_road)
    return float(sim.funds) + 0.7 * nonroad + road + float(sim.stock)


def _layout(sim):
    return [[b.bid, b.x, b.y] for b in sim.buildings if b.bid != "fountain"]


def _centroid_rect(bs, size=4):
    if not bs:
        return None
    cx = sum(b.x + b.w * 0.5 for b in bs) / len(bs)
    cy = sum(b.y + b.h * 0.5 for b in bs) / len(bs)
    return (max(0, int(cx - size / 2)), max(0, int(cy - size / 2)), size, size)


def _nearest_slot(sim, bid, rect, max_gap=None, covered_mask=None):
    best = None
    for s in _slots().get(bid) or []:
        if not sim.can_place(bid, s["x"], s["y"]):
            continue
        gx = max(0, max(s["x"], rect[0]) - min(s["x"] + s["w"], rect[0] + rect[2]))
        gy = max(0, max(s["y"], rect[1]) - min(s["y"] + s["h"], rect[1] + rect[3]))
        gap = math.hypot(gx, gy)
        if max_gap is not None and gap > max_gap:
            continue
        if covered_mask is not None:
            cx = s["x"] + s["w"] // 2
            cy = s["y"] + s["h"] // 2
            if not covered_mask[cy * sim.w + cx]:
                continue
        key = (round(gap, 2), s["x"], s["y"])
        if best is None or key < best[0]:
            best = (key, s)
    return best[1] if best else None


def _set_scheme(sim, scheme):
    sim.flag["m4"] = True
    sim.p.setdefault("m4", {})
    sim.p["m4"]["move_scheme"] = scheme
    sim.p["m4"]["fee_after_quota"] = 0.05


def _continue(sim, seed, marks=True):
    st = TownStrategy("balanced", skill="optimizer", seed=seed)
    policies.bind_synced(st, sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    t0 = sim.t
    day0 = sim.day
    f60 = None
    fde = None
    while sim.t < total:
        sim._tick(st)
        if marks and f60 is None and sim.t - t0 >= 60:
            f60 = sim.funds
        if marks and fde is None and sim.day != day0:
            fde = sim.funds
    sim._finalize_game()
    row = C.summarize(sim, st, None, full=False)
    defn = (sim.summary_data or {}).get("defense", {}) or {}
    combos = sorted(set(i["combo"] for i in sim._combo_instances if i.get("trigger") != "C7_persist"))
    row["combos"] = combos
    row["memory_points"] = sum(int(e.get("pts", 0)) for e in getattr(sim, "_memory_events", []))
    row["defense_cover"] = defn.get("defense_cover_pct", 0.0)
    row["evac"] = defn.get("evac_coverage", 0.0)
    if f60 is None:
        f60 = sim.funds
    if fde is None:
        fde = sim.funds
    row["funds_60s"] = round(f60, 2)
    row["funds_day_end"] = round(fde, 2)
    return row


def _quick60(sim, seed):
    """Lookahead proxy for P11: net assets after 60s of the paired continuation policy."""
    s = copy.deepcopy(sim)
    st = TownStrategy("balanced", skill="optimizer", seed=seed)
    policies.bind_synced(st, s)
    t_end = min(int(s.rules["days"]) * int(s.rules["day_seconds"]), s.t + 60)
    while s.t < t_end:
        s._tick(st)
    return _net_assets(s)


# ---- variant transforms: fn(sim, ctx) -> (status, ops, info) -----------------
def v_p0(sim, ctx):
    return "ok", 0, {"note": "status_quo"}


def v_p1(sim, ctx):
    st = TownStrategy("balanced", skill="optimizer", seed=ctx["seed"])
    policies.bind_synced(st, sim)
    ops = 0
    for _ in range(3):
        before = sim.actions
        ok = st._one_action(sim)
        if not ok:
            break
        ops += 1
    if ops == 0:
        return "no_opportunity", 0, {}
    return "ok", ops, {"note": "balanced_next_actions"}


def v_p2(sim, ctx):
    shops = _shops(sim)
    res = [b for b in _res(sim) if b.accessible]
    if not shops or not res:
        return "no_opportunity", 0, {}
    shop = min(shops, key=lambda b: (round(b.income_total, 2), b.uid))
    rect = _centroid_rect(res, 4)
    slot = _nearest_slot(sim, shop.bid, rect, max_gap=24)
    if slot is None:
        return "no_opportunity", 0, {"shop": shop.bid}
    ok = sim.move(shop.uid, slot["x"], slot["y"], quiet=True)
    if not ok:
        return "apply_failed", 0, {"shop": shop.bid}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", 1, {"moved": shop.bid, "uid": shop.uid}


def _swap(sim, u1, u2):
    """Swap two buildings (same footprint), charging fees sequentially per M4 scheme."""
    b1 = sim.by_uid.get(u1)
    b2 = sim.by_uid.get(u2)
    if b1 is None or b2 is None or (b1.w, b1.h) != (b2.w, b2.h):
        return False
    x1, y1, x2, y2 = b1.x, b1.y, b2.x, b2.y
    if not sim.flag.get("m4") and sim.flag.get("m4") is not False:
        fee = 0.0
    else:
        fee = 0.0
    fees = []
    if sim.flag.get("m4"):
        for b in (b1, b2):
            f = sim._move_fee(b)
            fees.append(f)
            sim._moves_today += 1
            sim._moves_total += 1
            sim._first_move_used = True
    total_fee = sum(fees)
    if sim.funds + EPS < total_fee:
        return False
    redevelop._detach(sim, b1)
    redevelop._detach(sim, b2)
    redevelop._attach(sim, b1, x2, y2)
    redevelop._attach(sim, b2, x1, y1)
    if total_fee > 0:
        sim.funds -= total_fee
        if sim.day_stats is not None:
            sim.day_stats["spend"] += total_fee
            sim.day_stats["spend_by_type"]["move"] = sim.day_stats["spend_by_type"].get("move", 0.0) + total_fee
        sim.ledger_add("move", cash=-total_fee, note="swap")
        sim.r120_flow["move_fee"] += total_fee
    for b in (b1, b2):
        b.moved_at = sim.t
        if b.d["cat"] == "commerce":
            b.down_until = max(b.down_until, sim.t + float(sim.rules["move_downtime"]))
    sim._tile_cache = None
    sim.dirty = True
    sim.dirty_routes = True
    sim._recompute()
    return True


def v_p3(sim, ctx):
    shops = _shops(sim)
    res = [b for b in _res(sim) if b.accessible]
    if len(shops) < 1 or len(res) < 1:
        return "no_opportunity", 0, {}
    shop = min(shops, key=lambda b: (round(b.income_total, 2), b.uid))
    cands = [r for r in res if (r.w, r.h) == (shop.w, shop.h)]
    if cands:
        def shop_dist(r):
            rl = sim.routes.get(r.uid) or []
            return min((d for d, _s in rl), default=99.0)
        r_pick = max(cands, key=lambda r: (shop_dist(r), r.uid))
        ok = _swap(sim, shop.uid, r_pick.uid)
        if not ok:
            return "apply_failed", 0, {}
        return "ok", 2, {"swapped": [shop.bid, r_pick.bid]}
    # fallback: swap a higher-tier residence at a worse position with a lower-tier same-footprint residence near shops
    def shop_dist2(r):
        rl = sim.routes.get(r.uid) or []
        return min((d for d, _s in rl), default=99.0)
    by_fp = defaultdict(list)
    for r in res:
        by_fp[(r.w, r.h)].append(r)
    best = None
    for fp, rs in by_fp.items():
        for a in rs:
            for b in rs:
                if a.uid >= b.uid or a.bid == b.bid:
                    continue
                va = float(a.d.get("income", 0)) / max(1.0, float(a.d.get("cost", 1)))
                vb = float(b.d.get("income", 0)) / max(1.0, float(b.d.get("cost", 1)))
                if (va - vb) * (shop_dist2(b) - shop_dist2(a)) > 0:
                    score = abs(va - vb) * abs(shop_dist2(b) - shop_dist2(a))
                    if best is None or score > best[0]:
                        best = (score, a, b)
    if best is None:
        return "no_opportunity", 0, {"reason": "no_same_footprint_pair"}
    _s, a, b = best
    ok = _swap(sim, a.uid, b.uid)
    if not ok:
        return "apply_failed", 0, {}
    return "ok", 2, {"swapped": [a.bid, b.bid], "fallback": "residence_pair"}


def v_p4(sim, ctx):
    res = _res(sim)
    if not res:
        return "no_opportunity", 0, {}
    def rdist(b):
        rl = sim.routes.get(b.uid) or []
        if not b.accessible or not rl:
            return 999.0
        return min(d for d, _s in rl)
    target = max(res, key=lambda b: (rdist(b), b.uid))
    blocks, parents = get_skeleton()
    built = infer_built_blocks(sim)
    tc = (target.x + target.w * 0.5, target.y + target.h * 0.5)
    best = None
    for i, (bx, by) in enumerate(blocks):
        if i in built:
            continue
        dd = math.hypot(bx - tc[0], by - tc[1])
        if best is None or dd < best[0]:
            best = (dd, i)
    if best is None or best[0] > 14:
        return "no_opportunity", 0, {"res": target.bid}
    chain = []
    cur = best[1]
    while cur >= 0 and cur not in built:
        chain.append(cur)
        cur = parents[cur]
    chain.reverse()
    chain = chain[:4]
    ops = 0
    for bi in chain:
        bx, by = blocks[bi]
        if sim.funds + 1e-9 < 5.0:
            break
        b = sim.place("road", bx, by, quiet=True)
        if b is not None:
            ops += 1
    if ops == 0:
        return "no_opportunity", 0, {}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", ops, {"near": target.bid, "road_blocks": ops}


def v_p5(sim, ctx):
    shops = _shops(sim)
    res = [b for b in _res(sim) if b.accessible]
    if not shops or len(res) < 2:
        return "no_opportunity", 0, {}
    shop = min(shops, key=lambda b: (round(b.income_total, 2), b.uid))
    near = sorted(res, key=lambda r: (-rect_dist(r.x, r.y, r.w, r.h, shop.x, shop.y, shop.w, shop.h), r.uid))[:2]
    ops = 0
    for r in near:
        slot = _nearest_slot(sim, r.bid, (shop.x, shop.y, shop.w, shop.h), max_gap=8)
        if slot is None or (slot["x"] == r.x and slot["y"] == r.y):
            continue
        if sim.move(r.uid, slot["x"], slot["y"], quiet=True):
            ops += 1
    if ops == 0:
        return "no_opportunity", 0, {}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", ops, {"shop": shop.bid, "moved": ops}


def _upgrade_candidates(sim, funds_after_refund, min_income=0.0):
    out = []
    for bid, d in sim.by_id.items():
        if d["cat"] != "residence" or d.get("gift"):
            continue
        if not sim.unlocked(bid):
            continue
        if float(d.get("income", 0.0)) <= float(min_income) + EPS:
            continue
        c = sim.unit_cost(bid)
        if c is None or funds_after_refund + EPS < c:
            continue
        out.append(bid)
    out.sort(key=lambda b: (-float(sim.by_id[b].get("income", 0)) / max(1.0, sim.unit_cost(b)), b))
    return out


def v_p6(sim, ctx):
    res = [b for b in _res(sim) if b.accessible and b.bid in ("harbor_hut", "garden_cabin", "stone_house")]
    if not res:
        return "no_opportunity", 0, {}
    old = min(res, key=lambda b: (round(b.income_total / max(1.0, b.d.get("cost", 1.0)), 3), b.uid))
    refund = old.paid * float(sim.rules["refund"])
    cands = _upgrade_candidates(sim, sim.funds + refund, min_income=old.d.get("income", 0.0))
    if not cands:
        return "no_opportunity", 0, {"old": old.bid}
    newbid = cands[0]
    ox, oy, ow, oh = old.x, old.y, old.w, old.h
    sim.demolish(old.uid, quiet=True)
    slot = _nearest_slot(sim, newbid, (ox, oy, ow, oh), max_gap=10)
    if slot is None:
        return "apply_failed", 1, {"old": old.bid, "new": newbid}
    nb = sim.place(newbid, slot["x"], slot["y"], quiet=True)
    if nb is None:
        return "apply_failed", 1, {"old": old.bid, "new": newbid}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", 2, {"old": old.bid, "new": newbid}


def v_p7(sim, ctx):
    low = [b for b in _res(sim) if b.accessible and b.bid in ("harbor_hut", "garden_cabin")]
    if len(low) < 2:
        return "no_opportunity", 0, {}
    low.sort(key=lambda b: (b.d.get("cost", 0), b.uid))
    a, b = low[0], low[1]
    refund = (a.paid + b.paid) * float(sim.rules["refund"])
    cands = _upgrade_candidates(sim, sim.funds + refund, min_income=max(a.d.get("income", 0.0), b.d.get("income", 0.0)))
    high = [c for c in cands if sim.by_id[c]["cat"] == "residence"
            and sim.by_id[c].get("pop", 0) >= max(a.d.get("pop", 0), b.d.get("pop", 0))]
    if not high:
        return "no_opportunity", 0, {}
    newbid = max(high, key=lambda c: (float(sim.by_id[c].get("pop", 0)), -sim.unit_cost(c), c))
    ax, ay = a.x, a.y
    sim.demolish(a.uid, quiet=True)
    sim.demolish(b.uid, quiet=True)
    slot = _nearest_slot(sim, newbid, (ax, ay, a.w, a.h), max_gap=12)
    if slot is None:
        return "apply_failed", 2, {"new": newbid}
    nb = sim.place(newbid, slot["x"], slot["y"], quiet=True)
    if nb is None:
        return "apply_failed", 2, {"new": newbid}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", 3, {"removed": [a.bid, b.bid], "new": newbid}


def v_p8(sim, ctx):
    facs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "public"
            and b.bid in ("clinic", "market", "clock_tower", "lookout", "well") and b.d.get("radius", 0) > 0]
    if not facs:
        res0 = [b for b in _res(sim) if b.accessible]
        if not res0 or not sim.unlocked("clinic") or sim.funds + EPS < (sim.unit_cost("clinic") or 1e9):
            return "no_opportunity", 0, {}
        slot = _nearest_slot(sim, "clinic", _centroid_rect(res0, 8) or (27, 52, 8, 8), max_gap=14)
        if slot is None or sim.place("clinic", slot["x"], slot["y"], quiet=True) is None:
            return "no_opportunity", 0, {}
        sim.dirty_routes = True
        sim._recompute()
        facs = [b for b in sim.buildings if b.state == 1 and b.bid == "clinic"]
    fac = max(facs, key=lambda b: (float(b.d.get("radius", 0)), -b.uid))
    rad = float(fac.d.get("radius", 0))
    res = [b for b in _res(sim) if b.accessible]
    outside = [r for r in res if rect_dist(r.x, r.y, r.w, r.h, fac.x, fac.y, fac.w, fac.h) > rad - EPS]
    if not outside:
        return "no_opportunity", 0, {"facility": fac.bid}
    outside.sort(key=lambda r: (rect_dist(r.x, r.y, r.w, r.h, fac.x, fac.y, fac.w, fac.h), r.uid))
    ops = 0
    for r in outside[:2]:
        # slots inside facility radius: use slot center <= rad - 1
        slot = _nearest_slot(sim, r.bid, (fac.x, fac.y, fac.w, fac.h), max_gap=rad)
        if slot is None:
            continue
        cx = slot["x"] + slot["w"] * 0.5
        cy = slot["y"] + slot["h"] * 0.5
        if rect_dist(cx, cy, 1, 1, fac.x, fac.y, fac.w, fac.h) > rad - 0.5:
            continue
        if sim.move(r.uid, slot["x"], slot["y"], quiet=True):
            ops += 1
    if ops == 0:
        return "no_opportunity", 0, {"facility": fac.bid}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", ops, {"facility": fac.bid, "moved": ops}


def v_p9(sim, ctx):
    by_id = defaultdict(list)
    for b in _active(sim):
        if b.d["cat"] in ("residence", "commerce") and not b.accessible:
            continue
        by_id[b.bid].append(b)
    for combo in cb.COMBO_DEFS:
        members = combo["members"]
        present = [m for m in members if by_id.get(m)]
        missing = [m for m in members if not by_id.get(m)]
        if len(present) == 2 and len(missing) == 1:
            mb = missing[0]
            if not sim.unlocked(mb) or sim.funds + EPS < (sim.unit_cost(mb) or 1e9):
                continue
            anc = by_id[present[0]][0]
            slot = _nearest_slot(sim, mb, (anc.x, anc.y, anc.w, anc.h), max_gap=8)
            if slot is None:
                continue
            nb = sim.place(mb, slot["x"], slot["y"], quiet=True)
            if nb is None:
                continue
            sim.dirty_routes = True
            sim._recompute()
            return "ok", 1, {"combo": combo["id"], "built": mb}
        if len(present) == 1 and len(missing) == 2:
            m1, m2 = missing
            if not (sim.unlocked(m1) and sim.unlocked(m2)):
                continue
            c1 = sim.unit_cost(m1) or 1e9
            c2 = sim.unit_cost(m2) or 1e9
            if sim.funds + EPS < c1 + c2:
                continue
            anc = by_id[present[0]][0]
            ops = 0
            for mb in (m1, m2):
                slot = _nearest_slot(sim, mb, (anc.x, anc.y, anc.w, anc.h), max_gap=8)
                if slot is None:
                    continue
                nb = sim.place(mb, slot["x"], slot["y"], quiet=True)
                if nb is not None:
                    ops += 1
            if ops == len(missing):
                sim.dirty_routes = True
                sim._recompute()
                return "ok", ops, {"combo": combo["id"], "built": [m1, m2]}
            # partial attempt on trial is discarded by caller only if failed; mark partial
            return "apply_failed", ops, {"combo": combo["id"]}
    return "no_opportunity", 0, {}


def v_p10(sim, ctx):
    mask = sim.defense_mask()
    W = sim.w
    res = [b for b in _res(sim) if b.accessible]
    uncovered = []
    for r in res:
        cx = r.x + r.w // 2
        cy = r.y + r.h // 2
        if not mask[cy * W + cx]:
            uncovered.append(r)
    if not uncovered or not res:
        return "no_opportunity", 0, {"covered_all": 1}
    ops = 0
    for r in uncovered[:2]:
        slot = _nearest_slot(sim, r.bid, (r.x, r.y, r.w, r.h), max_gap=20, covered_mask=mask)
        if slot is None:
            continue
        if sim.move(r.uid, slot["x"], slot["y"], quiet=True):
            ops += 1
    if ops == 0:
        return "no_opportunity", 0, {}
    sim.dirty_routes = True
    sim._recompute()
    return "ok", ops, {"moved_uncovered": ops}


VAR_FN = {"P0": v_p0, "P1": v_p1, "P2": v_p2, "P3": v_p3, "P4": v_p4, "P5": v_p5,
          "P6": v_p6, "P7": v_p7, "P8": v_p8, "P9": v_p9, "P10": v_p10}


def v_p11(sim, ctx):
    """Greedy 60s-net-asset search over single transforms (up to 3 accepted steps)."""
    seed = ctx["seed"]
    seq = []
    total_ops = 0
    sub = ("P2", "P4", "P6", "P8", "P9")
    for _round in range(3):
        base_score = _quick60(sim, seed)
        best = None
        for vk in sub:
            trial = copy.deepcopy(sim)
            status, ops, info = VAR_FN[vk](trial, ctx)
            if status != "ok" or ops <= 0:
                continue
            sc = _quick60(trial, seed)
            gain = sc - base_score
            if gain > 1.0 and (best is None or gain > best[0]):
                best = (gain, trial, vk, ops, info)
        if best is None:
            break
        gain, trial, vk, ops, info = best
        sim.__dict__.clear()
        sim.__dict__.update(trial.__dict__)
        seq.append(vk)
        total_ops += ops
    if not seq:
        return "no_opportunity", 0, {}
    return "ok", total_ops, {"steps": seq}


VAR_FN["P11"] = v_p11


# ---- job definitions ---------------------------------------------------------
def natural_states():
    states = []
    plan = [
        ("balanced", 1101, [2, 3, 4, 5, 6, 7, 8, 9]),
        ("balanced", 1102, [4, 6, 8, 9]),
        ("commercial", 1101, [4, 6, 8]),
        ("residence", 1101, [4, 6, 8]),
        ("district", 1102, [4, 6, 8]),
        ("mixed_city", 1101, [6, 8]),
        ("combo", 1101, [6, 8]),
        ("expansion", 1102, [6, 8]),
        ("redevelopment", 1101, [6, 8]),
        ("beautify", 1101, [6, 8]),
    ]
    for strat, seed, days in plan:
        for d in days:
            states.append({"state_id": "nat_%s_%d_d%d" % (strat, seed, d), "strategy": strat, "seed": seed,
                           "day": d, "artificial": False, "target_cov": None, "fee_scan": d in (4, 7, 9)})
    art_plan = [("balanced", 1101, 6), ("mixed_city", 1102, 8)]
    targets = [("25-45%", 0.36), ("45-65%", 0.56), ("65-80%", 0.72), (">80%", 0.88)]
    for strat, seed, day in art_plan:
        for bname, tc in targets:
            states.append({"state_id": "art_%s_%d_d%d_%s" % (strat, seed, day, bname.replace("%", "").replace(">", "gt")),
                           "strategy": strat, "seed": seed, "day": day, "artificial": True,
                           "target_cov": tc, "fee_scan": False})
    return states


def _filler_bid():
    sim = sim_from_config("B0", tutorial=False)
    best = None
    for bid, d in sim.by_id.items():
        if bid.startswith("r61_"):
            area = int(d["w"]) * int(d["h"])
            key = (area, -float(d.get("cost", 0)), bid)
            if best is None or key > best[0]:
                best = (key, bid)
    return best[1] if best else "big_tree"


def _fill_to_coverage(sim, target, filler):
    W, H, legal = C.legal_cells()
    cells_list = sorted(legal, key=lambda i: ((i // W) % 7, i // W, i % W))
    for i in cells_list:
        if sim.t >= int(sim.rules["days"]) * int(sim.rules["day_seconds"]):
            break
        occ, cov = C.coverage_light(sim)
        if cov >= target:
            break
        if sim.occ[i] >= 0:
            continue
        x, y = i % W, i // W
        for bid in (filler, "r61_picnic_mat", "big_tree"):
            if sim.can_place(bid, x, y):
                sim.place(bid, x, y, free=True, quiet=True, active=True)
                break
    sim.dirty_routes = True
    sim._recompute()
    return C.coverage_light(sim)[1]


def _harvest_state(job):
    if job.get("_state") is not None:
        return copy.deepcopy(job["_state"])
    sim = sim_from_config("B1")
    st = TownStrategy(job["strategy"], skill="optimizer", seed=job["seed"])
    st.bind(sim)
    t_target = (int(job["day"]) - 1) * int(sim.rules["day_seconds"])
    while sim.t < t_target:
        sim._tick(st)
    if job.get("artificial"):
        filler = _filler_bid()
        _fill_to_coverage(sim, float(job["target_cov"]), filler)
    return sim


def run_state_job(job):
    t0 = time.time()
    try:
        sid = job["state_id"]
        state = _harvest_state(job)
        occ, cov = C.coverage_light(state)
        bracket = bracket_of(cov)
        save_layouts = (sid in MAP_STATES_PLACEHOLDER)
        schemes = ["A", "C", "D", "E"] if job.get("fee_scan") else ["C"]
        rows = []
        for scheme in schemes:
            base_sim = copy.deepcopy(state)
            _set_scheme(base_sim, scheme)
            base = _continue(base_sim, job["seed"])
            base_na = base["net_assets"]
            base_combos = set(base["combos"])
            base_funds_10 = state.funds
            for vk, vname in VARIANTS:
                trial = copy.deepcopy(state)
                _set_scheme(trial, scheme)
                f_before = trial.funds
                na_before = _net_assets(trial)
                if vk == "P0":
                    status, ops, info = "ok", 0, {"note": "status_quo"}
                else:
                    status, ops, info = VAR_FN[vk](trial, {"seed": job["seed"], "strategy": job["strategy"],
                                                           "day": job["day"]})
                f_after = trial.funds
                na_after = _net_assets(trial)
                if save_layouts and scheme == "C":
                    os.makedirs(MAP_LAYOUT_DIR, exist_ok=True)
                    C.jdump(os.path.join(MAP_LAYOUT_DIR, "%s_%s_before.json" % (sid, vk)), _layout(state))
                    C.jdump(os.path.join(MAP_LAYOUT_DIR, "%s_%s_after.json" % (sid, vk)), _layout(trial))
                if status != "ok":
                    rows.append({
                        "state_id": sid, "strategy": job["strategy"], "seed": job["seed"], "day": job["day"],
                        "artificial": int(bool(job.get("artificial"))), "coverage_d0": round(cov, 4),
                        "bracket": bracket, "scheme": scheme, "variant": vk, "variant_name": vname,
                        "status": status, "ops": ops, "action_time_s": round(ops * float(state.rules["order_interval"]), 1),
                        "immediate_cost": round(f_before - f_after, 2),
                        "immediate_asset_delta": round(na_after - na_before, 2),
                        "gain_60s": None, "gain_day_end": None,
                        "day9_funds": None, "day9_net_assets": None, "delta_funds": None,
                        "delta_net_assets": None, "delta_pop": None, "delta_served": None,
                        "freed_land": None, "new_combos": None, "memory_gain": None,
                        "battle_change": None, "cover_change": None, "clear_value": 0,
                        "base_net_assets": base_na, "info": json.dumps(info, ensure_ascii=False),
                    })
                    continue
                cont = _continue(trial, job["seed"])
                delta_na = round(cont["net_assets"] - base_na, 2)
                clear = int(delta_na > max(500.0, 0.02 * base_na))
                row = {
                    "state_id": sid, "strategy": job["strategy"], "seed": job["seed"], "day": job["day"],
                    "artificial": int(bool(job.get("artificial"))), "coverage_d0": round(cov, 4),
                    "bracket": bracket, "scheme": scheme, "variant": vk, "variant_name": vname,
                    "status": status, "ops": ops, "action_time_s": round(ops * float(state.rules["order_interval"]), 1),
                    "immediate_cost": round(f_before - f_after, 2),
                    "immediate_asset_delta": round(na_after - na_before, 2),
                    "gain_60s": round(cont["funds_60s"] - base["funds_60s"], 2),
                    "gain_day_end": round(cont["funds_day_end"] - base["funds_day_end"], 2),
                    "day9_funds": round(cont["final_funds"], 2),
                    "day9_net_assets": round(cont["net_assets"], 2),
                    "delta_funds": round(cont["final_funds"] - base["final_funds"], 2),
                    "delta_net_assets": delta_na,
                    "delta_pop": round((cont["final_pop"] or 0) - (base["final_pop"] or 0), 1),
                    "delta_served": round((cont["effective_served"] or 0) - (base["effective_served"] or 0), 1),
                    "freed_land": int(base["coverage_occ"] - cont["coverage_occ"]),
                    "new_combos": len(set(cont["combos"]) - base_combos),
                    "memory_gain": int(cont["memory_points"] - base["memory_points"]),
                    "battle_change": round(float(cont["evac"]) - float(base["evac"]), 4),
                    "cover_change": round(float(cont["defense_cover"]) - float(base["defense_cover"]), 4),
                    "clear_value": clear,
                    "base_net_assets": base_na,
                    "base_funds": round(base["final_funds"], 2),
                    "base_funds_60s": base["funds_60s"],
                    "base_funds_day_end": base["funds_day_end"],
                    "info": json.dumps(info, ensure_ascii=False),
                }
                rows.append(row)
        return {"kind": "redev2", "phase": "phase3", "state_id": sid, "valid": True,
                "runtime_s": round(time.time() - t0, 2), "rows": rows}
    except Exception as e:
        import traceback
        return {"kind": "redev2", "phase": "phase3", "valid": False, "error": str(e),
                "trace": traceback.format_exc()[-900:], "job": {k: v for k, v in job.items() if k != "_state"}}


# states whose decision-time layouts are saved for map export
MAP_STATE_FILE = os.path.join(PHASE3_DIR, "map_states.json")


def _load_map_states():
    try:
        with open(MAP_STATE_FILE, encoding="utf-8") as f:
            return set(json.load(f))
    except Exception:
        return set()


MAP_STATES = _load_map_states()


class _MapStatesProxy:
    def __contains__(self, item):
        if not MAP_STATES:
            MAP_STATES.update(_default_map_states())
        return item in MAP_STATES


def _default_map_states():
    ids = {"nat_balanced_1101_d6", "nat_balanced_1102_d8", "nat_commercial_1101_d6",
           "nat_district_1102_d8", "nat_mixed_city_1101_d6"}
    for s in natural_states():
        if s.get("artificial"):
            ids.add(s["state_id"])
    return ids


MAP_STATES_PLACEHOLDER = _MapStatesProxy()


# ---- aggregation / report ----------------------------------------------------
def aggregate(rows):
    ok = [r for r in rows if r.get("status") == "ok" and r.get("delta_net_assets") is not None]
    g = defaultdict(list)
    for r in ok:
        g[(r["variant"], r["scheme"], r["artificial"])].append(r)
    out = []
    for (v, s, art), rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        out.append({
            "variant": v, "variant_name": VARIANT_NAME[v], "scheme": s, "artificial": art, "n_states": len(rs),
            "ops_mean": C.mean(r["ops"] for r in rs),
            "action_time_s_mean": C.mean(r["action_time_s"] for r in rs),
            "immediate_cost_mean": C.mean(r["immediate_cost"] for r in rs),
            "gain_60s_mean": C.mean(r["gain_60s"] for r in rs),
            "gain_day_end_mean": C.mean(r["gain_day_end"] for r in rs),
            "delta_funds_mean": C.mean(r["delta_funds"] for r in rs),
            "delta_net_assets_mean": C.mean(r["delta_net_assets"] for r in rs),
            "delta_net_assets_median": C.median(r["delta_net_assets"] for r in rs),
            "delta_net_assets_p10": C.quantile([r["delta_net_assets"] for r in rs], 0.1),
            "delta_net_assets_p90": C.quantile([r["delta_net_assets"] for r in rs], 0.9),
            "delta_pop_mean": C.mean(r["delta_pop"] for r in rs),
            "delta_served_mean": C.mean(r["delta_served"] for r in rs),
            "freed_land_mean": C.mean(r["freed_land"] for r in rs),
            "new_combos_mean": C.mean(r["new_combos"] for r in rs),
            "memory_gain_mean": C.mean(r["memory_gain"] for r in rs),
            "battle_change_mean": C.mean(r["battle_change"] for r in rs),
            "cover_change_mean": C.mean(r["cover_change"] for r in rs),
            "clear_value_rate": round(sum(r["clear_value"] for r in rs) / float(len(rs)), 3),
            "positive_rate": round(sum(1 for r in rs if r["delta_net_assets"] > 0) / float(len(rs)), 3),
            "negative_rate": round(sum(1 for r in rs if r["delta_net_assets"] < 0) / float(len(rs)), 3),
        })
    return out


def natural_value_share(rows):
    """Share of natural states where at least one P1-P11 variant gives clear value."""
    best = defaultdict(lambda: (None, -1e18, None))
    for r in rows:
        if r.get("scheme") != "C" or r.get("artificial"):
            continue
        if r.get("status") != "ok" or r.get("delta_net_assets") is None or r["variant"] == "P0":
            continue
        if r["delta_net_assets"] > best[r["state_id"]][1]:
            best[r["state_id"]] = (r["variant"], r["delta_net_assets"], r["clear_value"])
    states = {}
    for r in rows:
        if r.get("artificial") or r.get("scheme") != "C":
            continue
        states.setdefault(r["state_id"], {"strategy": r["strategy"], "day": r["day"], "bracket": r["bracket"],
                                          "coverage": r["coverage_d0"]})
    n = len(states)
    clear = sum(1 for sid in states if sid in best and best[sid][2] == 1)
    pos = sum(1 for sid in states if sid in best and best[sid][1] > 0)
    per = []
    for sid, info in sorted(states.items()):
        b = best.get(sid, (None, None, 0))
        per.append({"state_id": sid, "strategy": info["strategy"], "day": info["day"],
                    "bracket": info["bracket"], "coverage_d0": info["coverage"],
                    "best_variant": b[0], "best_delta_net_assets": b[1], "clear_value": b[2]})
    return {"n_natural_states": n, "n_clear_value": clear,
            "share_clear_value": round(clear / float(max(1, n)), 3),
            "n_positive": pos, "share_positive": round(pos / float(max(1, n)), 3), "per_state": per}


def run_phase3(workers=12):
    C.ensure_dir(PHASE3_DIR)
    states = natural_states()
    rows = C.run_jobs("phase3", states, "r1201lib.redev2:run_state_job", workers=workers)
    all_rows = []
    errs = []
    for r in rows:
        if "state_id" in r and "status" in r:
            all_rows.append(r)
        elif r.get("error") is not None:
            errs.append(r.get("error") or r.get("trace", "")[-200:])
    cols = ["state_id", "strategy", "seed", "day", "artificial", "coverage_d0", "bracket", "scheme",
            "variant", "variant_name", "status", "ops", "action_time_s", "immediate_cost",
            "immediate_asset_delta", "gain_60s", "gain_day_end", "day9_funds", "day9_net_assets",
            "delta_funds", "delta_net_assets", "delta_pop", "delta_served", "freed_land", "new_combos",
            "memory_gain", "battle_change", "cover_change", "clear_value", "base_net_assets",
            "base_funds", "base_funds_60s", "base_funds_day_end", "info"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_redevelopment.csv"), all_rows, cols)
    agg = aggregate(all_rows)
    C.write_csv(os.path.join(C.RESULTS, "R1201_redevelopment_agg.csv"), agg)
    nv = natural_value_share(all_rows)
    C.write_csv(os.path.join(C.RESULTS, "R1201_redevelopment_state_value.csv"), nv["per_state"])
    md = write_summary_md(all_rows, agg, nv)
    io.open(os.path.join(C.RESULTS, "R1201_redevelopment_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(md))
    C.jdump(os.path.join(PHASE3_DIR, "summary.json"),
            {"n_states": len(states), "n_rows": len(all_rows), "errors": errs[:5],
             "natural_value": {k: v for k, v in nv.items() if k != "per_state"}})
    return {"n_rows": len(all_rows), "agg": agg, "natural_value": {k: v for k, v in nv.items() if k != "per_state"}}


def write_summary_md(rows, agg, nv):
    lines = ["# R12.0.1 Phase 3：再开发价值（摘要）", ""]
    lines.append("自然状态数 %d，其中至少一个 P1–P11 变体产生明确净值增益（>2%%且>500）的比例 %.1f%%（%d/%d）；净值正增益比例 %.1f%%。" % (
        nv["n_natural_states"], 100 * nv["share_clear_value"], nv["n_clear_value"], nv["n_natural_states"],
        100 * nv["share_positive"]))
    lines.append("")
    lines.append("## 变体（scheme C：1 次免费+5%，全部状态）")
    lines.append("")
    lines.append("| 变体 | 状态数 | 操作数 | 立即成本 | 60s 增益 | 当日增益 | Day9 净值Δ均值 | 中位 | P10 | P90 | 明确增益率 | 正/负 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|")
    for a in agg:
        if a["scheme"] != "C" or a["artificial"] or a["variant"] == "P0":
            continue
        lines.append("| %s %s | %d | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s/%s |" % (
            a["variant"], a["variant_name"], a["n_states"], a["ops_mean"], a["immediate_cost_mean"],
            a["gain_60s_mean"], a["gain_day_end_mean"], a["delta_net_assets_mean"],
            a["delta_net_assets_median"], a["delta_net_assets_p10"], a["delta_net_assets_p90"],
            a["clear_value_rate"], a["positive_rate"], a["negative_rate"]))
    lines.append("")
    lines.append("## 搬迁费用方案（P2/P3/P5/P8 移动类，fee_scan 状态）")
    lines.append("")
    lines.append("| 方案 | 变体 | 状态数 | 立即成本 | Day9 净值Δ | 正/负 |")
    lines.append("|---|---|---:|---:|---:|---|")
    for a in agg:
        if a["scheme"] == "C" or a["artificial"] or a["variant"] not in ("P2", "P3", "P5", "P8", "P9", "P10", "P11"):
            continue
        lines.append("| %s | %s | %d | %s | %s | %s/%s |" % (
            a["scheme"], a["variant"], a["n_states"], a["immediate_cost_mean"],
            a["delta_net_assets_mean"], a["positive_rate"], a["negative_rate"]))
    lines.append("")
    lines.append("## 人工压力状态（覆盖率档位）")
    lines.append("")
    lines.append("| 档位 | 状态数 | P6 净值Δ | P7 净值Δ | P11 净值Δ |")
    lines.append("|---|---:|---:|---:|---:|")
    for br in BRACKETS:
        rs = [r for r in rows if r.get("artificial") and r.get("bracket") == br and r.get("scheme") == "C"
              and r.get("status") == "ok" and r.get("delta_net_assets") is not None]
        if not rs:
            continue
        n_st = len(set(r["state_id"] for r in rs))
        def m(v):
            vals = [r["delta_net_assets"] for r in rs if r["variant"] == v]
            return C.mean(vals) if vals else ""
        lines.append("| %s | %d | %s | %s | %s |" % (br, n_st, m("P6"), m("P7"), m("P11")))
    lines.append("")
    lines.append("## 反例（无增益/负增益/无机会/保持现状）")
    lines.append("")
    lines.append("| 状态 | 变体 | 状态结果 | 立即成本 | Day9 净值Δ |")
    lines.append("|---|---|---|---:|---:|")
    cnt = 0
    for r in rows:
        if r.get("scheme") != "C" or r.get("variant") == "P0":
            continue
        if r["status"] != "ok":
            lines.append("| %s | %s | %s | %s | %s |" % (r["state_id"], r["variant"], r["status"],
                                                        r["immediate_cost"], r["delta_net_assets"]))
            cnt += 1
        elif r["delta_net_assets"] is not None and r["delta_net_assets"] <= 0:
            lines.append("| %s | %s | ok_no_gain | %s | %s |" % (r["state_id"], r["variant"],
                                                               r["immediate_cost"], r["delta_net_assets"]))
            cnt += 1
        if cnt >= 20:
            break
    lines.append("")
    return lines


# ---- map export --------------------------------------------------------------
def _sim_from_layout(layout):
    sim = sim_from_config("B0", tutorial=False)
    for bid, x, y in layout:
        if bid == "fountain":
            continue
        sim.place(bid, x, y, free=True, quiet=True, active=True)
    return sim


def render_maps(pairs, out_dir):
    """pairs: [(state_id, variant, category_label)]; renders before/after via metrics.render_category_map."""
    os.makedirs(out_dir, exist_ok=True)
    out = []
    for sid, vk, cat in pairs:
        bpath = os.path.join(MAP_LAYOUT_DIR, "%s_%s_before.json" % (sid, vk))
        apath = os.path.join(MAP_LAYOUT_DIR, "%s_%s_after.json" % (sid, vk))
        if not (os.path.exists(bpath) and os.path.exists(apath)):
            continue
        before = _sim_from_layout(C.jload(bpath))
        after = _sim_from_layout(C.jload(apath))
        bpng = os.path.join(out_dir, "%s_%s_before.png" % (sid, vk))
        apng = os.path.join(out_dir, "%s_%s_after.png" % (sid, vk))
        metrics.render_category_map(before, bpng, title="Before: %s (state %s)" % (vk, sid))
        metrics.render_category_map(after, apng, title="After %s: %s (%s)" % (vk, sid, cat))
        out.append({"state_id": sid, "variant": vk, "category": cat, "before_png": C.rel(bpng),
                    "after_png": C.rel(apng)})
    C.write_csv(os.path.join(C.RESULTS, "R1201_redev_maps.csv"), out)
    return out
