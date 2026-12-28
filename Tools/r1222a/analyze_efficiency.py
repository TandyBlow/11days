# -*- coding: utf-8 -*-
"""Phase D: build-action efficiency, constraint decomposition, order_interval=3.0 analysis."""
import collections
import csv
import json
import math
import os
import statistics
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221"))
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221_ab"))
from r120lib import baseline, metrics as RM, policies  # noqa: E402
from r1221lib import strategies, overrides  # noqa: E402

OUT = os.path.join(L.RAW, "analysis")
DOCS = L.DOCS
os.makedirs(OUT, exist_ok=True)
os.makedirs(DOCS, exist_ok=True)
CATS = ("residence", "commerce", "production", "public", "scenery")
FUNC = ("residence", "commerce", "production", "public")


def run_pair(seed, ov=None):
    sim_data, policy_data, ctx = overrides.build_context(ov or {})
    sim = L.C.make_sim(config="B1", data=sim_data)
    st = strategies.make_strategy("balanced", seed)
    st.bind(sim)
    while sim.t < 1080:
        sim._tick(st)
    sim._finalize_game()
    return sim, st


def dead_hist(sim):
    cov = RM.coverage(sim)
    return {"empty_components": cov["empty_components"], "dead_corner_cells": cov["dead_corner_cells"],
            "largest_empty_component": cov["largest_empty_component"]}


def sim_detail(sim, st):
    cov = RM.coverage(sim)
    active = [b for b in sim.buildings if b.state == 1]
    res_active = [b for b in active if b.d["cat"] == "residence"]
    res_acc = [b for b in res_active if b.accessible]
    com_active = [b for b in active if b.d["cat"] == "commerce"]
    com_acc = [b for b in com_active if b.accessible]
    by_bid = collections.Counter(b.bid for b in active if not b.is_road and b.bid != "fountain")
    pop_by_bid = collections.defaultdict(float)
    for b in res_active:
        pop_by_bid[b.bid] += float(b.b.get("pop", 0))
    cat_cnt = collections.Counter(b.d["cat"] for b in active if not b.is_road and b.bid != "fountain")
    bt_sum = 0.0
    for b in sim.buildings:
        if b.is_road or b.bid == "fountain" or b.is_gift:
            continue
        bt_sum += (sim.rules["stall_build_time"] if b.d.get("fast_build") else sim.rules["build_time"])
    W, H, legal = L.C.legal_cells()
    # empty-legal cell decomposition by Python slot universe
    occ = set(b.uid for b in sim.buildings)
    occupied = set()
    for b in sim.buildings:
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                occupied.add(yy * W + xx)
    empty = legal - occupied
    slots = policies._slots()
    cell_owner = {}
    valid_func_cells = set()
    valid_decor_cells = set()
    blocked_func_cells = set()
    slot_any_cells = set()
    for bid, lst in slots.items():
        d = sim.by_id.get(bid)
        if not d or bid == "fountain" or not sim.unlocked(bid):
            continue
        w, h = d["w"], d["h"]
        cat = d["cat"]
        for s in lst:
            cells = set()
            ok_foot = True
            for yy in range(s["y"], s["y"] + h):
                for xx in range(s["x"], s["x"] + w):
                    i = yy * W + xx
                    if i not in legal:
                        ok_foot = False
                    cells.add(i)
            if not ok_foot:
                continue
            slot_any_cells |= cells
            valid = sim.can_place(bid, s["x"], s["y"])
            if valid:
                if cat in FUNC:
                    valid_func_cells |= cells
                else:
                    valid_decor_cells |= cells
            elif cat in FUNC:
                blocked_func_cells |= cells
    empty_slot_any = empty & slot_any_cells
    empty_valid_func = empty & valid_func_cells
    empty_valid_decor = empty & valid_decor_cells
    empty_blocked_func = empty & blocked_func_cells
    empty_outside = empty - slot_any_cells
    s = sim.summary_data
    return {
        "actions": sim.actions, "policy_fails": st.stats.get("fails", 0),
        "failed_actions": sim.failed_actions,
        "funds": round(float(sim.funds), 2), "pop": int(sim.total_pop()),
        "nonroad_active": sum(1 for b in active if not b.is_road and b.bid != "fountain"),
        "res_count": len(res_active), "res_accessible": len(res_acc), "res_inaccessible": len(res_active) - len(res_acc),
        "com_count": len(com_active), "com_accessible": len(com_acc),
        "pop_access_sum": int(sum(b.b.get("pop", 0) for b in res_acc)),
        "pop_by_bid": {k: round(v, 1) for k, v in sorted(pop_by_bid.items())},
        "counts_by_bid": dict(sorted(by_bid.items())),
        "cat_counts": dict(sorted(cat_cnt.items())),
        "cat_cells": dict(cov["counts"]),
        "coverage_total": cov["coverage_total"], "occupied": cov["occupied"], "empty": cov["empty"],
        "empty_components": cov["empty_components"], "largest_empty_component": cov["largest_empty_component"],
        "dead_corner_cells": cov["dead_corner_cells"],
        "road_cells": cov["counts"]["road"], "road_share_occupied": round(cov["counts"]["road"] / max(1, cov["occupied"]), 4),
        "construction_seconds_sum": round(bt_sum, 1),
        "wait_can_buy_s": round(float(s.get("wait_can_buy", 0.0)), 1),
        "wait_broke_s": round(float(s.get("wait_broke", 0.0)), 1),
        "saving_ticks": s.get("saving_ticks"), "observing_ticks": s.get("observing_ticks"),
        "cooldown_ticks": s.get("cooldown_ticks"), "idle_ticks": s.get("idle_ticks"),
        "available_types_by_day": s.get("available_types_by_day"),
        "daily": [{k: r.get(k) for k in ("day", "funds", "gross_income", "spend", "pop", "actions",
                                          "building_count", "wait_can_buy", "wait_broke", "saving_ticks",
                                          "observing_ticks", "cooldown_ticks")} for r in sim.daily],
        "empty_decomposition": {
            "empty_legal_cells": len(empty),
            "empty_in_any_slot": len(empty_slot_any),
            "empty_outside_any_slot": len(empty_outside),
            "empty_in_valid_functional_slot": len(empty_valid_func),
            "empty_in_valid_decor_slot_only": len(empty_valid_decor - empty_valid_func),
            "empty_in_blocked_functional_slot": len(empty_blocked_func - empty_valid_func - empty_valid_decor),
        },
    }


def ab_load():
    rows = L.load_json(os.path.join(L.BASE, "docs", "r1221_ab", "AB_raw_runs.json"))
    by = collections.defaultdict(list)
    for r in rows:
        by[r["arm_id"]].append(r)
    return rows, by


def mean(xs):
    xs = [x for x in xs if x is not None]
    return round(sum(xs) / len(xs), 4) if xs else None


def arm_summary(by):
    out = {}
    for arm, rs in sorted(by.items()):
        def g(k):
            return [float(r.get(k) or 0) for r in rs]
        rec = {
            "n": len(rs),
            "coverage_total": mean(g("coverage_total")),
            "funds": mean(g("final_funds")), "pop": mean(g("final_pop")),
            "nonroad": mean(g("final_nonroad")), "buildings": mean(g("final_buildings")),
            "actions": mean(g("actions")), "road_cells": mean(g("road_cells")),
            "total_spend": mean(g("total_spend")), "total_income": mean(g("total_income")),
            "dead_corner_cells": mean([r["coverage_detail"]["dead_corner_cells"] for r in rs]),
            "empty_components": mean([r["coverage_detail"]["empty_components"] for r in rs]),
            "largest_empty_component": mean([r["coverage_detail"]["largest_empty_component"] for r in rs]),
            "occupied": mean([r["coverage_detail"]["occupied"] for r in rs]),
            "policy_fails": mean(g("policy_fails")),
            "zero_action_days": mean(g("zero_action_days")),
        }
        rec["covered_cells_per_action"] = round(rec["occupied"] / max(1e-9, rec["actions"]), 3)
        rec["pop_per_action"] = round(rec["pop"] / max(1e-9, rec["actions"]), 3)
        rec["spend_per_action"] = round(rec["total_spend"] / max(1e-9, rec["actions"]), 2)
        rec["income_per_action"] = round(rec["total_income"] / max(1e-9, rec["actions"]), 2)
        rec["road_share_occupied"] = mean([r["coverage_detail"]["counts"]["road"] / max(1, r["coverage_detail"]["occupied"]) for r in rs])
        rec["cat_cells_share"] = {}
        for c in ("residence", "commerce", "production", "public", "scenery"):
            rec["cat_cells_share"][c] = mean([r["coverage_detail"]["counts"][c] / max(1, r["coverage_detail"]["occupied"]) for r in rs])
        rec["cat_counts"] = {}
        for c in ("residence", "commerce", "production", "public", "scenery"):
            rec["cat_counts"][c] = mean([r["coverage_detail"]["counts"][c] for r in rs])
        cnt = collections.defaultdict(list)
        for r in rs:
            for k, v in (r.get("counts") or {}).items():
                cnt[k].append(int(v))
        rec["mean_counts_by_bid"] = {k: round(statistics.mean(v), 2) for k, v in sorted(cnt.items())}
        out[arm] = rec
    return out


def paired_delta(by, arm, base="baseline_balanced"):
    a = {r["seed"]: r for r in by[arm]}
    b = {r["seed"]: r for r in by[base]}
    seeds = sorted(set(a) & set(b))
    fields = {
        "coverage_total": lambda r: r["coverage_total"],
        "final_funds": lambda r: r["final_funds"], "final_pop": lambda r: r["final_pop"],
        "final_nonroad": lambda r: r["final_nonroad"], "final_buildings": lambda r: r["final_buildings"],
        "actions": lambda r: r["actions"], "road_cells": lambda r: r["road_cells"],
        "total_spend": lambda r: r["total_spend"], "total_income": lambda r: r["total_income"],
        "dead_corner_cells": lambda r: r["coverage_detail"]["dead_corner_cells"],
        "empty_components": lambda r: r["coverage_detail"]["empty_components"],
        "largest_empty_component": lambda r: r["coverage_detail"]["largest_empty_component"],
        "occupied": lambda r: r["coverage_detail"]["occupied"],
        "road_share_occupied": lambda r: r["coverage_detail"]["counts"]["road"] / max(1, r["coverage_detail"]["occupied"]),
        "res_cells": lambda r: r["coverage_detail"]["counts"]["residence"],
        "com_cells": lambda r: r["coverage_detail"]["counts"]["commerce"],
        "prod_cells": lambda r: r["coverage_detail"]["counts"]["production"],
        "public_cells": lambda r: r["coverage_detail"]["counts"]["public"],
        "scenery_cells": lambda r: r["coverage_detail"]["counts"]["scenery"],
        "res_bldg": lambda r: r["coverage_detail"]["counts"]["residence"],
        "policy_fails": lambda r: r["policy_fails"],
    }
    out = {"arm": arm, "base": base, "n": len(seeds)}
    for k, f in fields.items():
        d = [f(a[s]) - f(b[s]) for s in seeds]
        out[k] = {"base_mean": mean([f(b[s]) for s in seeds]), "arm_mean": mean([f(a[s]) for s in seeds]),
                  "delta_mean": mean(d), "delta_min": min(d), "delta_max": max(d),
                  "n_pos": sum(1 for x in d if x > 1e-9), "n_neg": sum(1 for x in d if x < -1e-9)}
    # per-bid count deltas
    bids = sorted(set().union(*[(r.get("counts") or {}).keys() for r in list(a.values()) + list(b.values())]))
    out["bid_counts"] = {}
    for bid in bids:
        da = [int((a[s].get("counts") or {}).get(bid, 0)) for s in seeds]
        db = [int((b[s].get("counts") or {}).get(bid, 0)) for s in seeds]
        out["bid_counts"][bid] = {"base_mean": mean(db), "arm_mean": mean(da), "delta_mean": mean([x - y for x, y in zip(da, db)])}
    # category by bid groups
    out["res_bldg_count"] = {
        "base": mean([sum(int((b[s].get("counts") or {}).get(k, 0)) for k in ("harbor_hut", "garden_cabin", "stone_house", "stilt_house", "courtyard_house", "row_house", "villa", "apartment")) for s in seeds]),
        "arm": mean([sum(int((a[s].get("counts") or {}).get(k, 0)) for k in ("harbor_hut", "garden_cabin", "stone_house", "stilt_house", "courtyard_house", "row_house", "villa", "apartment")) for s in seeds]),
    }
    out["res_bldg_count"]["delta"] = round(out["res_bldg_count"]["arm"] - out["res_bldg_count"]["base"], 3)
    return out


def daily_means(by, arm):
    rs = by[arm]
    n = len(rs)
    rows = []
    for d in range(1, 10):
        cur = [r["daily"][d - 1] for r in rs if r.get("daily") and len(r["daily"]) >= d]
        rec = {"day": d}
        for k in ("funds", "gross_income", "spend", "net_cash", "pop", "actions", "building_count", "nonroad",
                  "coverage_total", "occupied", "empty", "empty_components", "largest_empty_component", "dead_corner_cells"):
            rec[k] = mean([x.get(k) for x in cur])
        rows.append(rec)
    return rows


def building_table():
    sim_data, policy_data, ctx = overrides.build_context({})
    data = sim_data
    rows = L.load_json(os.path.join(L.BASE, "docs", "r1221", "raw", "baseline_runs.json"))
    bal = [r for r in rows if r.get("strategy") == "balanced"]
    n = len(bal)
    freq = collections.Counter()
    first = collections.defaultdict(list)
    for r in bal:
        for bid, c in (r.get("counts") or {}).items():
            freq[bid] += int(c)
        for bid, day in (r.get("first_build_day") or {}).items():
            if bid in ("fountain",):
                continue
            first[bid].append(int(day))
    raw = L.load_json(os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json"))
    f9cnt = collections.Counter(b["bid"] for b in raw["engine"]["buildings"] if b["bid"] != "fountain")
    out = []
    for bid, d in sorted(data["by_id"].items(), key=lambda kv: (kv[1]["cat"], kv[1]["cost"], kv[0])):
        if bid == "fountain" or d.get("cat") == "road" or bid.startswith("r61_"):
            continue
        area = int(d["w"]) * int(d["h"])
        cost = float(d["cost"])
        pop = float(d.get("pop", 0)) + float(d.get("coast_pop", 0) or 0)
        inc = float(d.get("income", 0) or 0)
        price = float(d.get("price", 0) or 0)
        sales = float(d.get("sales", 0) or 0)
        out_v = float(d.get("out", 0) or 0)
        cyc = float(d.get("cycle", 0) or 0)
        nominal_rev = inc if d["cat"] == "residence" else (price * sales if d["cat"] == "commerce" else ((out_v / cyc * 60.0) if cyc > 0 else 0.0))
        out.append({
            "bid": bid, "name": d.get("name"), "cat": d["cat"], "day_unlock": d.get("day"),
            "w": d["w"], "h": d["h"], "area_cells": area, "cost": cost,
            "cost_per_cell": round(cost / area, 2),
            "pop_base": float(d.get("pop", 0)), "coast_pop": float(d.get("coast_pop", 0) or 0),
            "pop_per_cell": round(pop / area, 3),
            "income_cfg": inc, "price": price, "sales": sales, "out": out_v, "cycle": cyc,
            "nominal_rev_per_min": round(nominal_rev, 3),
            "nominal_rev_per_min_per_cell": round(nominal_rev / area, 4),
            "baseline_balanced_purchases_total_30runs": freq.get(bid, 0),
            "baseline_purchases_per_run": round(freq.get(bid, 0) / n, 2),
            "purchase_rate_runs": round(100.0 * sum(1 for r in bal if int((r.get("counts") or {}).get(bid, 0)) > 0) / n, 1),
            "first_build_day_mean_when_built": round(statistics.mean(first[bid]), 2) if first.get(bid) else None,
            "first_build_day_min": min(first[bid]) if first.get(bid) else None,
            "first_build_day_max": max(first[bid]) if first.get(bid) else None,
            "full9_count": f9cnt.get(bid, 0),
        })
    return out


def main():
    rows_ab, by = ab_load()
    arms = arm_summary(by)
    # direct pair runs
    seeds = [5101, 5102, 5103, 5104, 5105, 5106]
    pair_detail = []
    for sd in seeds:
        s0, st0 = run_pair(sd, {})
        d0 = sim_detail(s0, st0)
        s3, st3 = run_pair(sd, {"order_interval": 3.0})
        d3 = sim_detail(s3, st3)
        pair_detail.append({"seed": sd, "baseline": d0, "interval_3_0": d3})
    # verify direct baseline matches AB baseline row for same seed
    base_rows = {r["seed"]: r for r in by["baseline_balanced"]}
    v3 = []
    a3_rows = {r["seed"]: r for r in by["A1_interval_3.0"]}
    for pd in pair_detail:
        ab0 = base_rows[pd["seed"]]
        ab3 = a3_rows[pd["seed"]]
        v3.append({
            "seed": pd["seed"],
            "direct_base_cov": pd["baseline"]["coverage_total"], "ab_base_cov": ab0["coverage_total"],
            "direct_base_pop": pd["baseline"]["pop"], "ab_base_pop": ab0["final_pop"],
            "direct_base_actions": pd["baseline"]["actions"], "ab_base_actions": ab0["actions"],
            "direct_3_cov": pd["interval_3_0"]["coverage_total"], "ab_3_cov": ab3["coverage_total"],
            "direct_3_pop": pd["interval_3_0"]["pop"], "ab_3_pop": ab3["final_pop"],
            "direct_3_actions": pd["interval_3_0"]["actions"], "ab_3_actions": ab3["actions"],
        })
    deltas = {arm: paired_delta(by, arm) for arm in ("A1_interval_4.0", "A1_interval_3.0", "A1_interval_2.0",
                                                      "A1_interval_1.0", "A2_cap_24", "A3_build_time_3.0",
                                                      "B1_skeleton_450", "B3_road_batch_1", "B4_rotated_slot_candidates")}
    daily = {"baseline_balanced": daily_means(by, "baseline_balanced"),
             "A1_interval_3.0": daily_means(by, "A1_interval_3.0"),
             "A1_interval_1.0": daily_means(by, "A1_interval_1.0")}
    bt = building_table()
    out = {"arms": arms, "paired_deltas": deltas, "daily_means": daily, "pair_detail": pair_detail,
           "pair_direct_vs_ab": v3, "building_table": bt}
    L.dump_json(os.path.join(OUT, "efficiency.json"), out)
    print("arms:", list(arms.keys()))
    for k in ("baseline_balanced", "A1_interval_3.0", "A1_interval_2.0", "A1_interval_1.0"):
        a = arms[k]
        print(k, {kk: a[kk] for kk in ("coverage_total", "funds", "pop", "nonroad", "buildings", "actions", "road_cells", "dead_corner_cells", "empty_components", "covered_cells_per_action", "pop_per_action", "spend_per_action", "road_share_occupied", "policy_fails")})
    print("delta 3.0:", json.dumps({k: deltas["A1_interval_3.0"][k] for k in ("coverage_total", "final_funds", "final_pop", "final_nonroad", "actions", "occupied", "dead_corner_cells", "empty_components", "largest_empty_component", "res_cells", "com_cells", "prod_cells", "scenery_cells", "road_cells", "road_share_occupied", "policy_fails", "res_bldg_count")}, ensure_ascii=False))
    print("bid delta 3.0:", json.dumps({k: v["delta_mean"] for k, v in deltas["A1_interval_3.0"]["bid_counts"].items() if abs(v["delta_mean"]) > 0.5}, ensure_ascii=False))
    for pd in pair_detail[:2]:
        for tag in ("baseline", "interval_3_0"):
            d = pd[tag]
            print(pd["seed"], tag, {k: d[k] for k in ("actions", "nonroad_active", "res_count", "res_accessible", "res_inaccessible", "pop", "pop_access_sum", "coverage_total", "dead_corner_cells", "empty_components", "road_cells", "wait_can_buy_s", "wait_broke_s", "saving_ticks", "observing_ticks", "cooldown_ticks", "construction_seconds_sum")})
            print("  empty_decomp:", d["empty_decomposition"])
            print("  pop_by_bid:", d["pop_by_bid"])
            print("  cat_counts:", d["cat_counts"])
    print("verify direct vs AB:", json.dumps(v3[:3], ensure_ascii=False))


if __name__ == "__main__":
    main()
