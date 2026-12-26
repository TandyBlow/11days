# -*- coding: utf-8 -*-
"""Extra experiment groups: coverage targets, day-map series, baseline parity rerun, battle suite, fixed-plan adaptation."""
import json
import os
import time

from . import baseline
from . import policies
from . import metrics
from . import battle
from .policies import TownStrategy
from .features import make_r120_sim

LEGAL = None


def _occupied_cells(sim):
    global LEGAL
    if LEGAL is None:
        m = baseline.load_map()
        plaza = set(baseline.PLAZA_CELLS)
        LEGAL = set(i for i in range(m.w * m.h) if m.cells[i] == 0 and (i % m.w, i // m.w) not in plaza)
    n = 0
    for b in sim.buildings:
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                if yy * sim.w + xx in LEGAL:
                    n += 1
    return n


def coverage_target_run(strategy, target, seed=1101, flags=None, params=None):
    sim = policies.make_strategy_sim(flags=flags, params=params)
    st = TownStrategy(strategy, skill="optimizer", seed=seed)
    st.bind(sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    threshold = target * 4729.0
    reach_t = -1
    reach_day = -1
    reach_ops = -1
    reach_spend = -1
    prev_actions = -1
    while sim.t < total:
        sim._tick(st)
        if sim.actions != prev_actions:
            prev_actions = sim.actions
            if reach_t < 0 and _occupied_cells(sim) >= threshold - 1e-6:
                reach_t = sim.t
                reach_day = sim.day
                reach_ops = sim.actions
                reach_spend = sim.flow["spend"]
    sim._finalize_game()
    s = sim.summary_data
    cov = metrics.coverage(sim)
    return {"strategy": strategy, "target": target, "seed": seed,
            "reached": reach_t >= 0, "reach_day": reach_day, "reach_t": reach_t,
            "reach_ops": reach_ops, "reach_spend": round(reach_spend, 2) if reach_spend >= 0 else None,
            "final_coverage": cov["coverage_total"], "final_funds": s["final_funds"],
            "final_pop": s["final_pop"], "daily_build_scale": round(sum(1 for b in sim.buildings if not b.is_road) / 9.0, 2),
            "dead_corners": cov["isolated_dead_corners"],
            "coverage_functional": cov["coverage_functional"],
            "defense_cover": s["defense"]["defense_cover_pct"],
            "evac": s["defense"]["evac_coverage"]}


def coverage_targets(out_json, strategies=("balanced", "residence", "compact", "organic", "mixed_city"),
                     targets=(0.50, 0.65, 0.75, 0.85, 0.90), seeds=(1101, 1102)):
    rows = []
    for target in targets:
        for st in strategies:
            for seed in seeds:
                rows.append(coverage_target_run(st, target, seed))
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    return rows


def day_map_series(out_dir, strategy="balanced", seed=1101, flags=None, params=None, days=(1, 3, 5, 7, 9)):
    os.makedirs(out_dir, exist_ok=True)
    sim = policies.make_strategy_sim(flags=flags, params=params)
    st = TownStrategy(strategy, skill="optimizer", seed=seed)
    st.bind(sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    targets = {d * 120: d for d in days}
    out = []
    snapshots = {}
    while sim.t < total:
        if sim.t in targets:
            d = targets[sim.t]
            p = os.path.join(out_dir, "day%d_%s_s%d.png" % (d, strategy, seed))
            metrics.render_category_map(sim, p, "R12.0 offline sim day%d %s (not a game screenshot)" % (d, strategy))
            cov = metrics.coverage(sim)
            out.append({"day": d, "strategy": strategy, "seed": seed, "png": p,
                        "coverage_total": cov["coverage_total"], "counts": cov["counts"],
                        "funds": round(sim.funds, 2), "pop": int(sim.total_pop())})
            metrics.save_layout(sim, os.path.join(out_dir, "day%d_%s_s%d.json" % (d, strategy, seed)))
        sim._tick(st)
    # day-9 end snapshot at t == total
    if days and days[-1] * 120 == total and not any(r["day"] == days[-1] for r in out):
        d = days[-1]
        p = os.path.join(out_dir, "day%d_%s_s%d.png" % (d, strategy, seed))
        metrics.render_category_map(sim, p, "R12.0 offline sim day%d %s (not a game screenshot)" % (d, strategy))
        cov = metrics.coverage(sim)
        out.append({"day": d, "strategy": strategy, "seed": seed, "png": p,
                    "coverage_total": cov["coverage_total"], "counts": cov["counts"],
                    "funds": round(sim.funds, 2), "pop": int(sim.total_pop())})
        metrics.save_layout(sim, os.path.join(out_dir, "day%d_%s_s%d.json" % (d, strategy, seed)))
    with open(os.path.join(out_dir, "day_series.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    return out


def baseline_parity(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    res = {}
    for name, fixtures in (("parity12", os.path.join(baseline.R120, "fixtures", "parity_cases")),
                           ("realmap5", os.path.join(baseline.R120, "fixtures", "realmap_sanitized"))):
        out = os.path.join(out_dir, "cs_%s.json" % name)
        r = baseline.run_cs_check(fixtures, out)
        rep = r.get("report") or {}
        res[name] = {"rc": r.get("rc"), "report_json": out,
                     "summary": {k: rep.get(k) for k in ("total", "passed", "failed", "validateErrors") if k in rep}}
        if "cases" in rep:
            res[name]["cases"] = {c.get("name"): c.get("pass", c.get("ok")) for c in rep["cases"]}
    cmp_rows = baseline.compare_r1162b()
    res["r1162b_replay"] = cmp_rows
    mi = baseline.map_info()
    res["map_info"] = mi
    with open(os.path.join(out_dir, "baseline_audit.json"), "w", encoding="utf-8") as f:
        json.dump(res, f, ensure_ascii=False, indent=1)
    return res


def battle_suite(out_dir, seeds=None, flags=None, params=None):
    os.makedirs(out_dir, exist_ok=True)
    snap_dir = os.path.join(out_dir, "snapshots")
    out_b = os.path.join(out_dir, "out")
    seeds = seeds or [20261217, 20261218, 20261219, 20261220, 20261221]
    manifest = battle.generate_battle_snapshots(snap_dir, flags=flags, params=params)
    t0 = time.time()
    battle.run_battle(snap_dir, out_b, seeds)
    rows = battle.load_battle_rows(out_b)
    meta_by_id = {m["id"]: m for m in manifest}
    for r in rows:
        m = meta_by_id.get(r["snap"], {})
        rm = m.get("road_metrics") or {}
        r["road_tiles"] = rm.get("road_tiles")
        r["res_road_mean"] = (rm.get("residence") or {}).get("mean")
        r["res_road_median"] = (rm.get("residence") or {}).get("median")
        r["res_road_max"] = (rm.get("residence") or {}).get("max")
        r["res_connected_rate"] = (rm.get("residence") or {}).get("connected_rate")
        r["shop_road_mean"] = (rm.get("shop") or {}).get("mean")
        r["snapshot_pop"] = m.get("pop")
        r["snapshot_funds"] = m.get("funds")
        r["n_nonroad"] = m.get("n_nonroad")
    with open(os.path.join(out_dir, "battle_rows.json"), "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
    with open(os.path.join(out_dir, "snapshots_manifest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    return {"manifest": manifest, "rows": rows, "seconds": round(time.time() - t0, 1),
            "seeds": seeds}

def m2_update_benchmark(out_json):
    """Dense-town recompute timing: baseline vs M2 C/E; count road-reach BFS calls per recompute."""
    import copy
    import time
    from types import MethodType
    base_sim = policies.make_strategy_sim()
    base_sim, _st = policies.run_strategy(base_sim, "compact", seed=1101)
    base_sim._recompute()
    out = {"state": {"strategy": "compact", "seed": 1101,
                     "buildings": len(base_sim.buildings),
                     "roads": sum(1 for b in base_sim.buildings if b.is_road),
                     "shops": len(base_sim.active_shop), "res": len(base_sim.active_res)},
           "modes": {}}
    for label, m2mode in (("off_A", "A"), ("B_r20", "B"), ("C_r20", "C"), ("E_r20", "E")):
        s = copy.deepcopy(base_sim)
        s.flag["m2"] = m2mode
        s.p.setdefault("m2", {})["range"] = 20
        calls = [0]
        orig = s.__class__._road_reach_dist
        def wrapped(self, facility, r_eff, cache):
            calls[0] += 1
            return orig(self, facility, r_eff, cache)
        s.__class__._road_reach_dist = wrapped
        try:
            s._recompute()
            calls[0] = 0
            ts = []
            for _ in range(3):
                s.dirty = True
                s.dirty_routes = True
                t0 = time.perf_counter()
                s._recompute()
                ts.append((time.perf_counter() - t0) * 1000.0)
            bfs = calls[0] / 3.0
            # one road add and remove on an empty legal cell
            add_ms = None
            for y in range(s.h):
                for x in range(s.w):
                    if s.can_place("road", x, y):
                        t0 = time.perf_counter()
                        b = s.place("road", x, y, quiet=True)
                        s.dirty = True
                        s.dirty_routes = True
                        s._recompute()
                        add_ms = (time.perf_counter() - t0) * 1000.0
                        if b is not None:
                            s.demolish(b.uid, quiet=True)
                            s.dirty = True
                            s.dirty_routes = True
                            s._recompute()
                        break
                if add_ms is not None:
                    break
            out["modes"][label] = {"recompute_ms_mean": round(sum(ts) / len(ts), 3),
                                   "recompute_ms_max": round(max(ts), 3),
                                   "public_road_bfs_calls_per_recompute": round(bfs, 1),
                                   "road_add_recompute_ms": round(add_ms, 3) if add_ms is not None else None}
        finally:
            s.__class__._road_reach_dist = orig
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    return out

