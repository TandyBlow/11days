# -*- coding: utf-8 -*-
"""Phase 4: building differentiation audit, substitution/marginal-value experiments, function orientations, agriculture A0-A6."""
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
from r1201lib import redev2 as R2  # noqa: E402
from r1201lib.sim_ext import R1201Sim, make_r1201_sim, sim_from_config  # noqa: E402
from r120lib import baseline, policies  # noqa: E402
from r120lib.baseline import EPS, rect_dist  # noqa: E402
from r120lib.policies import TownStrategy, _slots, _summary  # noqa: E402

PHASE4_DIR = os.path.join(C.WORK, "phase4")

FOCUS = ["apartment", "villa", "stilt_house", "clinic", "market", "clock_tower", "lookout",
         "farm", "orchard", "fishery", "ranch", "well", "pottery_shop", "coastal_restaurant"]
AGRI_BIDS = ["farm", "orchard", "ranch", "fishery"]
AGRI_VARIANT_LABELS = {
    "A0": "正式基线",
    "A1": "农业更低建造成本(-20%)",
    "A2": "农业+市场组合销售(市场附近产出+10%)",
    "A3": "独立订单需求(每日按人口收购库存)",
    "A4": "普通与水产两套库存(水产超额不足罚金)",
    "A5": "农业/渔业分开消费需求(25%生活消费须水产)",
    "A6": "农业街区经营(+5%集群产出)+记忆双收益",
}


class AgriSim(R1201Sim):
    def __init__(self, game_map, data, playthrough=1, flags=None, params=None, ledger=False,
                 init_fountain=True, agri_variant="A0"):
        self._agri_variant = agri_variant
        self._aq_carry = 0.0
        self._agri_orders_cash = 0.0
        self._agri_penalty = 0.0
        self._agri_orders_qty = 0.0
        super().__init__(game_map, data, playthrough=playthrough, flags=flags, params=params,
                         ledger=ledger, init_fountain=init_fountain)

    def _agri_cluster_ok(self, b, prod_list):
        return sum(1 for o in prod_list if o.uid != b.uid and
                   rect_dist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= 14.0 + EPS) >= 2

    def _compute_buffs(self):
        super()._compute_buffs()
        v = self._agri_variant
        if v not in ("A2", "A6"):
            return
        active = [b for b in self.buildings if b.state == 1]
        prod = [b for b in active if b.d["cat"] == "production"]
        if v == "A2":
            markets = [b for b in active if b.bid == "market"]
            if not markets:
                return
            for b in prod:
                if any(rect_dist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= 14.0 + EPS for m in markets):
                    b.b["yield"] *= 1.10
                    b.effects.add("agri_market_sale")
        elif v == "A6":
            for b in prod:
                if self._agri_cluster_ok(b, prod):
                    b.b["yield"] *= 1.05
                    b.effects.add("agri_district")

    def _agri_settle(self):
        v = self._agri_variant
        ds = self.day_stats
        flow = self.flow
        if ds is None:
            return
        if v == "A3" and self.day >= 2:
            pop = self.total_pop()
            qty = min(max(0.0, self.stock), 0.02 * pop + 1.0)
            if qty > 0:
                cash = qty * 22.0
                self.stock -= qty
                self.funds += cash
                ds["sold"] += qty
                ds["gross_shop"] += cash
                flow["goods_sold"] += qty
                flow["income_shop"] += cash
                self._agri_orders_cash += cash
                self._agri_orders_qty += qty
        elif v == "A4":
            aq_prod = ds["prod_by_type"].get("fishery", 0.0)
            aq_sold = ds["sold_by_type"].get("fish_shop", 0.0) + ds["sold_by_type"].get("coastal_restaurant", 0.0)
            avail = aq_prod + self._aq_carry
            deficit = max(0.0, aq_sold - avail)
            self._aq_carry = max(0.0, avail - aq_sold)
            if deficit > 0:
                pen = deficit * 6.0
                ds["gross_shop"] -= pen
                self.funds -= pen
                flow["income_shop"] -= pen
                self._agri_penalty += pen
        elif v == "A5":
            life = ds["life"]
            aq_req = 0.25 * life
            aq_prod = ds["prod_by_type"].get("fishery", 0.0)
            miss = max(0.0, aq_req - aq_prod)
            if miss > 0:
                pen = miss * 15.0
                ds["gross_shop"] -= pen
                self.funds -= pen
                flow["income_shop"] -= pen
                self._agri_penalty += pen

    def _finalize_day(self):
        v = self._agri_variant
        if v in ("A3", "A4", "A5"):
            self._agri_settle()
        if v == "A6":
            active = [b for b in self.buildings if b.state == 1 and b.d["cat"] == "production"]
            pts = sum(1 for b in active if self._agri_cluster_ok(b, active))
            pts = min(3, pts)
            if pts:
                self._memory_events.append({"type": "agri_district", "day": self.day, "pts": pts})
        super()._finalize_day()


def _topup(sim, target):
    """Raise funds to a target budget, booked as refund so the engine's daily conservation check stays valid."""
    target = float(target)
    if target > sim.funds + EPS:
        diff = target - sim.funds
        sim.funds = target
        sim.flow["refund"] = sim.flow.get("refund", 0.0) + diff
        if sim.day_stats is not None:
            sim.day_stats["refund"] += diff
        sim.ledger_add("experiment_topup", cash=diff, note="topup")


def _make_agri_sim(variant, seed=0):
    cf, cp, cd = C.config_spec("B1")
    data = copy.deepcopy(cd)
    if variant == "A1":
        for bid in AGRI_BIDS:
            if bid in data["by_id"]:
                data["by_id"][bid]["cost"] = round(float(data["by_id"][bid]["cost"]) * 0.8, 2)
    game_map = baseline.load_map()
    sim = AgriSim(game_map, data, flags=cf, params=cp, agri_variant=variant)
    baseline.place_tutorial(sim)
    return sim


def run_agri_job(job):
    t0 = time.time()
    try:
        variant = job["agri_variant"]
        sim = _make_agri_sim(variant)
        st = TownStrategy(job["strategy"], skill="optimizer", seed=job["seed"])
        st.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        while sim.t < total:
            sim._tick(st)
        sim._finalize_game()
        row = C.summarize(sim, st, t0, full=False)
        cnt = row.get("counts", {})
        out = {
            "run_id": "agri|%s|%s|%s|s%d" % (variant, job["strategy"], job["config"], job["seed"]),
            "agri_variant": variant, "variant_label": AGRI_VARIANT_LABELS[variant],
            "config": "B1", "strategy": job["strategy"], "seed": job["seed"],
            "final_funds": row["final_funds"], "total_income": row["total_income"],
            "net_assets": row["net_assets"], "final_pop": row["final_pop"],
            "effective_served": row["effective_served"], "coverage_total": row["coverage_total"],
            "actions": row["actions"], "farm_n": cnt.get("farm", 0), "orchard_n": cnt.get("orchard", 0),
            "ranch_n": cnt.get("ranch", 0), "fishery_n": cnt.get("fishery", 0),
            "shop_n": sum(v for k, v in cnt.items() if sim.by_id[k]["cat"] == "commerce"),
            "res_n": sum(v for k, v in cnt.items() if sim.by_id[k]["cat"] == "residence"),
            "agri_orders_cash": round(getattr(sim, "_agri_orders_cash", 0.0), 2),
            "agri_penalty": round(getattr(sim, "_agri_penalty", 0.0), 2),
            "memory_points": sum(int(e.get("pts", 0)) for e in getattr(sim, "_memory_events", [])),
            "imported_frac": round(sum(v for k, v in cnt.items() if sim.by_id[k]["cat"] == "production") / 1.0, 0),
            "runtime_s": round(time.time() - t0, 3), "valid": True,
        }
        out["imported_frac"] = round(float(sum(v for k, v in cnt.items() if sim.by_id[k]["cat"] == "production")), 1)
        return out
    except Exception as e:
        import traceback
        return {"valid": False, "error": str(e), "trace": traceback.format_exc()[-700:], "job": job}


# ---- building purchase audit -------------------------------------------------
def audit_jobs():
    jobs = []
    for st in policies.STRATEGIES:
        for seed in (1101, 1102, 1103, 2201):
            jobs.append({"kind": "role_audit", "tag": "audit", "config": "B1", "strategy": st, "seed": seed,
                         "keep_daily": False})
    return jobs


def building_audit_rows():
    jobs = audit_jobs()
    rows = C.run_jobs("phase4_audit", jobs, "r1201lib.common:run_config_strategy", workers=10)
    good = [r for r in rows if r.get("valid", True) and not r.get("error")]
    sim0 = sim_from_config("B1")
    all_bids = [bid for bid, d in sim0.by_id.items() if d["cat"] != "road" and not bid.startswith("r61_")
                and bid not in ("fountain",)]
    out = []
    for bid in sorted(all_bids):
        d = sim0.by_id[bid]
        used = [r for r in good if (r.get("counts") or {}).get(bid, 0) >= 1]
        usage = len(used) / float(max(1, len(good)))
        first_days = [r["first_build_day"].get(bid) for r in good if (r.get("first_build_day") or {}).get(bid)]
        counts = [(r.get("counts") or {}).get(bid, 0) for r in good]
        dist = Counter()
        for n in counts:
            dist["0" if n == 0 else ("1" if n == 1 else ("2-3" if n <= 3 else ("4-9" if n <= 9 else "10+")))] += 1
        by_strat = {}
        for st in policies.STRATEGIES:
            rs = [r for r in good if r["strategy"] == st]
            if rs:
                by_strat[st] = round(sum((r.get("counts") or {}).get(bid, 0) for r in rs) / float(len(rs)), 2)
        out.append({
            "building_id": bid, "name": d.get("name", ""), "cat": d["cat"], "cost": d.get("cost", 0),
            "unlock_day": d.get("day", 0), "w": d.get("w"), "h": d.get("h"), "focus": int(bid in FOCUS),
            "runs": len(good), "usage_rate": round(usage, 3), "mean_count": round(sum(counts) / float(max(1, len(counts))), 2),
            "first_buy_day_median": C.median(first_days), "count_dist": json.dumps(dict(dist), ensure_ascii=False),
            "strategy_mean_counts": json.dumps(by_strat, ensure_ascii=False, sort_keys=True),
            "long_unpurchased": int(usage < 0.15),
        })
    return out, good


# ---- state helpers for substitution / marginal value --------------------------
def _state_after(strategy, seed, day):
    sim = sim_from_config("B1")
    st = TownStrategy(strategy, skill="optimizer", seed=seed)
    st.bind(sim)
    t_target = (day - 1) * int(sim.rules["day_seconds"])
    while sim.t < t_target:
        sim._tick(st)
    return sim


def _stop_day_continue(sim, seed, days=3):
    st = TownStrategy("balanced", skill="optimizer", seed=seed)
    policies.bind_synced(st, sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    end_t = min(total, sim.t + days * int(sim.rules["day_seconds"]))
    while sim.t < end_t:
        sim._tick(st)
    na = R2._net_assets(sim)
    return na, sim.total_pop(), sim.coverage if hasattr(sim, "coverage") else None


def _anchor_rect(sim, bid):
    d = sim.by_id[bid]
    cat = d["cat"]
    if cat in ("residence", "commerce", "production", "public"):
        bs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
    else:
        bs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] in ("residence", "commerce") and b.accessible]
    if not bs:
        return (27, 52, 8, 8)
    if cat == "production":
        bs2 = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "production"]
        if bs2:
            c = R2._centroid_rect(bs2, 6)
            if c:
                return c
    return R2._centroid_rect(bs, 8) or (27, 52, 8, 8)


def _try_place(sim, bid, anchor, max_gap=None):
    if not sim.unlocked(bid):
        return None
    cost = sim.unit_cost(bid)
    if cost is None or sim.funds + EPS < cost:
        return None
    slot = R2._nearest_slot(sim, bid, anchor, max_gap=max_gap)
    if slot is None:
        return None
    b = sim.place(bid, slot["x"], slot["y"], quiet=True)
    if b is not None:
        sim.dirty_routes = True
        sim._recompute()
    return b


def marginal_and_substitution():
    states = [
        ("st_bal1101_d4", _state_after("balanced", 1101, 4)),
        ("st_bal1102_d6", _state_after("balanced", 1102, 6)),
        ("st_agri1101_d5", _state_after("agriculture", 1101, 5)),
        ("st_bal1101_d7", _state_after("balanced", 1101, 7)),
    ]
    sim0 = sim_from_config("B1")
    by_id = sim0.by_id
    focus_ids = list(FOCUS)
    # include long-unpurchased core buildings in the audit-driven list
    audit_path = os.path.join(C.RESULTS, "R1201_building_roles.csv")
    marg_rows = []
    sub_rows = []
    for sid, state in states:
        base_na, base_pop, _ = _stop_day_continue(copy.deepcopy(state), 1101, 3)
        for bid in focus_ids:
            d = by_id[bid]
            cost = float(d.get("cost", 0))
            anchor = _anchor_rect(state, bid)
            # marginal value: place one with current funds (top up to cost to allow same-budget check)
            trial = copy.deepcopy(state)
            _topup(trial, max(trial.funds, cost + 1.0))
            b = _try_place(trial, bid, anchor, max_gap=16)
            if b is None:
                marg_rows.append({"state_id": sid, "building_id": bid, "status": "no_slot_or_locked",
                                  "marginal_net_assets": None, "marginal_pop": None})
                continue
            na, pop, _ = _stop_day_continue(trial, 1101, 3)
            marg_rows.append({"state_id": sid, "building_id": bid, "status": "ok",
                              "cost": cost, "marginal_net_assets": round(na - base_na, 2),
                              "marginal_pop": pop - base_pop,
                              "marginal_per_100_cost": round((na - base_na) / max(1.0, cost) * 100.0, 2)})
            # same-budget substitutes: cost within +-15%
            for other in focus_ids:
                if other == bid:
                    continue
                oc = float(by_id[other].get("cost", 0))
                if oc <= 0 or abs(oc - cost) / max(1.0, cost) > 0.15:
                    continue
                t2 = copy.deepcopy(state)
                _topup(t2, max(t2.funds, max(cost, oc) + 1.0))
                ob = _try_place(t2, other, _anchor_rect(state, other), max_gap=16)
                if ob is None:
                    continue
                na2, pop2, _ = _stop_day_continue(t2, 1101, 3)
                sub_rows.append({
                    "state_id": sid, "kind": "same_budget", "subject": bid, "subject_cost": cost,
                    "substitute": other, "substitute_cost": oc,
                    "subject_net_assets_delta": round(na - base_na, 2),
                    "substitute_net_assets_delta": round(na2 - base_na, 2),
                    "diff_subject_minus_sub": round((na - base_na) - (na2 - base_na), 2),
                })
            # same-land substitutes: identical w*h footprint
            for other in focus_ids:
                if other == bid:
                    continue
                od = by_id[other]
                if (od.get("w"), od.get("h")) != (d.get("w"), d.get("h")):
                    continue
                t3 = copy.deepcopy(state)
                _topup(t3, max(t3.funds, max(cost, float(od.get("cost", 0))) + 1.0))
                ob3 = _try_place(t3, other, _anchor_rect(state, other), max_gap=16)
                if ob3 is None:
                    continue
                na3, _p3, _ = _stop_day_continue(t3, 1101, 3)
                sub_rows.append({
                    "state_id": sid, "kind": "same_land", "subject": bid, "subject_cost": cost,
                    "substitute": other, "substitute_cost": float(od.get("cost", 0)),
                    "subject_net_assets_delta": round(na - base_na, 2),
                    "substitute_net_assets_delta": round(na3 - base_na, 2),
                    "diff_subject_minus_sub": round((na - base_na) - (na3 - base_na), 2),
                })
    return marg_rows, sub_rows


def orientation_rows():
    sim0 = sim_from_config("B1")
    by_id = sim0.by_id
    out = []
    # contexts: dense public state (day 7), early sparse state (day 4)
    st7 = _state_after("balanced", 1101, 7)
    st4 = _state_after("balanced", 1102, 4)
    def ctx(label, base, bid, setup=None, anchor_fn=None):
        trial = copy.deepcopy(base)
        _topup(trial, max(trial.funds, float(by_id[bid].get("cost", 0)) * 1.2 + 50))
        if setup is not None:
            setup(trial)
            trial.dirty_routes = True
            trial._recompute()
        anchor = anchor_fn(trial) if anchor_fn else _anchor_rect(trial, bid)
        base_na, _, _ = _stop_day_continue(copy.deepcopy(trial), 1101, 3)
        b = _try_place(trial, bid, anchor, max_gap=18)
        if b is None:
            out.append({"building_id": bid, "context": label, "status": "no_slot", "delta_net_assets": None})
            return
        na, pop, _ = _stop_day_continue(trial, 1101, 3)
        out.append({"building_id": bid, "context": label, "status": "ok",
                    "delta_net_assets": round(na - base_na, 2), "delta_pop": pop - (0 if False else 0)})
    def add_public(trial, bids):
        res = [b for b in trial.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
        rect = R2._centroid_rect(res, 10) or (27, 52, 10, 10)
        for bid in bids:
            R2._nearest_slot(trial, bid, rect, max_gap=14)
            slot = R2._nearest_slot(trial, bid, rect, max_gap=14)
            if slot:
                trial.place(bid, slot["x"], slot["y"], free=True, quiet=True, active=True)
    # apartment: with clinic+market vs without
    ctx("配套齐全(诊所+市场)", st7, "apartment", setup=lambda s: add_public(s, ["clinic", "market"]))
    ctx("无配套", st7, "apartment")
    # villa: coastal anchor vs inland anchor
    def coast_rect(sim):
        res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
        slots = _slots().get("villa") or []
        best = None
        for sl in slots:
            if not sim.can_place("villa", sl["x"], sl["y"]):
                continue
            wd = min((sim.wdist[(sl["y"] + dy) * sim.w + sl["x"] + dx] for dy in range(sl["h"]) for dx in range(sl["w"])
                      if 0 <= sl["y"] + dy < sim.h and 0 <= sl["x"] + dx < sim.w), default=99)
            key = (wd, sl["x"], sl["y"])
            if best is None or key < best[0]:
                best = (key, (sl["x"] - 3, sl["y"] - 3, sl["w"] + 6, sl["h"] + 6))
        return best[1] if best else (20, 20, 10, 10)
    def inland_rect(sim):
        res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
        return R2._centroid_rect(res, 4) or (27, 52, 8, 8)
    ctx("海岸锚点", st7, "villa", anchor_fn=coast_rect)
    ctx("内陆锚点", st7, "villa", anchor_fn=inland_rect)
    ctx("海岸锚点", st7, "stilt_house", anchor_fn=coast_rect)
    ctx("内陆锚点", st7, "stilt_house", anchor_fn=inland_rect)
    # clinic: high-pop densest cluster vs sparse far cluster
    def dense_rect(sim):
        res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
        return R2._centroid_rect(res, 4) or (27, 52, 8, 8)
    def sparse_rect(sim):
        res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
        if not res:
            return (27, 52, 8, 8)
        res.sort(key=lambda b: (rect_dist(b.x, b.y, b.w, b.h, 31, 56, 1, 1), b.uid))
        return (res[0].x, res[0].y, res[0].w, res[0].h)
    ctx("高密住宅簇", st4, "clinic", anchor_fn=dense_rect)
    ctx("边缘住宅", st4, "clinic", anchor_fn=sparse_rect)
    # market: near production vs near residences
    def prod_rect(sim):
        prod = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "production"]
        return R2._centroid_rect(prod, 6) if prod else dense_rect(sim)
    ctx("农业集中区", st7, "market", anchor_fn=prod_rect)
    ctx("住宅区", st7, "market", anchor_fn=dense_rect)
    # clock_tower: residences vs production
    ctx("住宅区", st7, "clock_tower", anchor_fn=dense_rect)
    ctx("农业区", st7, "clock_tower", anchor_fn=prod_rect)
    # lookout: commerce cluster vs isolated
    def shop_rect(sim):
        shops = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"]
        return R2._centroid_rect(shops, 4) if shops else dense_rect(sim)
    ctx("商业区", st7, "lookout", anchor_fn=shop_rect)
    ctx("住宅区", st7, "lookout", anchor_fn=dense_rect)
    return out


def agri_jobs():
    jobs = []
    for v in AGRI_VARIANT_LABELS:
        for st in ("balanced", "agriculture", "commercial", "district"):
            for seed in (1101, 1102):
                jobs.append({"agri_variant": v, "strategy": st, "config": "B1", "seed": seed})
    return jobs


def run_phase4(workers=12):
    C.ensure_dir(PHASE4_DIR)
    audit_rows, audit_runs = building_audit_rows()
    C.write_csv(os.path.join(C.RESULTS, "R1201_building_roles.csv"), audit_rows)
    marg_rows, sub_rows = marginal_and_substitution()
    C.write_csv(os.path.join(C.RESULTS, "R1201_building_marginal.csv"), marg_rows)
    C.write_csv(os.path.join(C.RESULTS, "R1201_building_substitution.csv"), sub_rows)
    orient = orientation_rows()
    C.write_csv(os.path.join(C.RESULTS, "R1201_building_orientations.csv"), orient)
    arows = C.run_jobs("phase4_agri", agri_jobs(), "r1201lib.roles:run_agri_job", workers=workers)
    good = [r for r in arows if r.get("valid") and not r.get("error")]
    cols = ["run_id", "agri_variant", "variant_label", "config", "strategy", "seed", "final_funds",
            "total_income", "net_assets", "final_pop", "effective_served", "coverage_total", "actions",
            "farm_n", "orchard_n", "ranch_n", "fishery_n", "shop_n", "res_n", "agri_orders_cash",
            "agri_penalty", "memory_points", "runtime_s"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_agri_variants.csv"), good, cols)
    md = write_summary_md(audit_rows, marg_rows, sub_rows, orient, good)
    io.open(os.path.join(C.RESULTS, "R1201_building_roles_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(md))
    C.jdump(os.path.join(PHASE4_DIR, "summary.json"),
            {"audit_runs": len(audit_runs), "audit_rows": len(audit_rows), "agri_valid": len(good),
             "agri_errors": [r.get("error") for r in arows if r.get("error")][:5]})
    return {"audit_rows": len(audit_rows), "agri_valid": len(good)}


def write_summary_md(audit, marg, sub, orient, agri):
    lines = ["# R12.0.1 Phase 4：建筑分化与农业（摘要）", ""]
    lines.append("## 重点建筑购买率（B1，16 策略 × 4 种子 = 64 局）")
    lines.append("")
    lines.append("| 建筑 | 类别 | 成本 | 购买率 | 平均数量 | 首次购买日中位 |")
    lines.append("|---|---|---:|---:|---:|---:|")
    for r in audit:
        if r["focus"]:
            lines.append("| %s | %s | %s | %.2f | %.2f | %s |" % (
                r["building_id"], r["cat"], r["cost"], r["usage_rate"], r["mean_count"],
                r["first_buy_day_median"]))
    lines.append("")
    lines.append("## 长期未购买（购买率 < 15%）")
    lines.append("")
    lines.append(", ".join(r["building_id"] for r in audit if r["long_unpurchased"] and not r["focus"]) or "无")
    lines.append("")
    lines.append("## 边际价值（3 日净值增量，4 个状态均值）")
    lines.append("")
    lines.append("| 建筑 | 有效状态数 | 平均边际净值 | 平均每 100 成本边际 |")
    lines.append("|---|---:|---:|---:|")
    by = defaultdict(list)
    for r in marg:
        if r.get("status") == "ok":
            by[r["building_id"]].append(r)
    for bid in FOCUS:
        rs = by.get(bid, [])
        if rs:
            lines.append("| %s | %d | %s | %s |" % (
                bid, len(rs), C.mean(r["marginal_net_assets"] for r in rs),
                C.mean(r["marginal_per_100_cost"] for r in rs)))
    lines.append("")
    lines.append("## 功能定位（3 日净值增量）")
    lines.append("")
    lines.append("| 建筑 | 语境 | 结果 | Δ净值 |")
    lines.append("|---|---|---|---:|")
    for r in orient:
        lines.append("| %s | %s | %s | %s |" % (r["building_id"], r["context"], r["status"], r.get("delta_net_assets")))
    lines.append("")
    lines.append("## 农业 A0–A6（4 策略 × 2 种子均值）")
    lines.append("")
    lines.append("| 方案 | 资金 | 净资产 | 人口 | 服务 | 农场 | 果园 | 牧场 | 渔场 | 订单现金 | 罚金 | 记忆 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for v in AGRI_VARIANT_LABELS:
        rs = [r for r in agri if r["agri_variant"] == v]
        if not rs:
            continue
        lines.append("| %s %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            v, AGRI_VARIANT_LABELS[v], C.mean(r["final_funds"] for r in rs),
            C.mean(r["net_assets"] for r in rs), C.mean(r["final_pop"] for r in rs),
            C.mean(r["effective_served"] for r in rs), C.mean(r["farm_n"] for r in rs),
            C.mean(r["orchard_n"] for r in rs), C.mean(r["ranch_n"] for r in rs),
            C.mean(r["fishery_n"] for r in rs), C.mean(r["agri_orders_cash"] for r in rs),
            C.mean(r["agri_penalty"] for r in rs), C.mean(r["memory_points"] for r in rs)))
    lines.append("")
    return lines
