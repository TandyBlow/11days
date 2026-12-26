# -*- coding: utf-8 -*-
"""R12.0 experiment orchestrator: parallel job runner, checkpoint/resume, phase builders and CSV aggregation."""
import copy
import csv
import json
import os
import time
import traceback
from multiprocessing import Pool

from . import baseline
from . import config as C
from . import policies
from . import m3
from . import redevelop
from . import metrics
from . import battle
from . import search
from .baseline import load_plan, replay_plan, formal_data

OUT = os.path.join(C.ROOT, "_r120", "full")
RES = os.path.join(OUT, "results")
CKPT = os.path.join(OUT, "checkpoints")
SEEDS = [1101, 1102, 1103]
SEEDS2 = [1101, 1102]
CONFIG_M1 = {"m1": True}
CONFIG_M2 = {"m2": "C"}
CONFIG_M3 = {"m3": True}
CONFIG_M4 = {"m4": True}
M4_PARAMS = {"m4": {"move_scheme": "C"}}
FULL_FLAGS = {"m1": True, "m2": "C", "m3": True, "m4": True}


def _worker_init():
    try:
        policies._slots()
    except Exception:
        pass


def _safe_cov(sim):
    try:
        return metrics.coverage(sim)
    except Exception:
        return {"coverage_total": 0.0, "coverage_functional": 0.0, "isolated_dead_corners": 0}


def _strat_row(job, sim, st, dt):
    s = sim.summary_data
    cov = _safe_cov(sim)
    fc = s.get("final_counts", {})
    nonroad = {k: v for k, v in fc.items() if k not in ("road", "fountain")}
    r120 = s.get("r120", {})
    return {
        "kind": "strategy", "phase": job["phase"], "config": job.get("config"),
        "flags": job.get("flags"), "params": job.get("params"),
        "strategy": job["strategy"], "skill": job.get("skill", "optimizer"), "seed": job["seed"],
        "final_funds": s["final_funds"], "final_pop": s["final_pop"],
        "total_income": s["total_income"], "income_res": s["income_res"], "income_shop": s["income_shop"],
        "total_spend": s["total_spend"], "total_refund": s["total_refund"],
        "unsold": s["total_unsold"], "life_short": s["total_life_short"],
        "shortage_seconds": s.get("shortage_seconds", 0), "shortage_events": s["shortage_events"],
        "stockout_events": s["stockout_events"], "waste": s["total_waste"],
        "actions": s["actions"], "failed_actions": s["failed_actions"],
        "policy_fails": st.stats["fails"] if st is not None else 0,
        "final_buildings": s["final_buildings"], "final_area": s["final_area"],
        "coverage_total": cov["coverage_total"], "coverage_functional": cov["coverage_functional"],
        "dead_corners": cov.get("isolated_dead_corners", 0),
        "richness": len(nonroad), "counts": nonroad,
        "combo_count": r120.get("combo_count", 0), "combo_types": r120.get("combo_types", []),
        "flow": r120.get("flow", {}),
        "defense_towers": s["defense"]["defense_tower_count"],
        "defense_cover": s["defense"]["defense_cover_pct"],
        "evac": s["defense"]["evac_coverage"],
        "moves": getattr(st, "stats", {}).get("moves", 0) if st is not None else 0,
        "demolishes": getattr(st, "stats", {}).get("demolishes", 0) if st is not None else 0,
        "move_fee": r120.get("move_fee", 0.0),
        "runtime_s": round(dt, 3), "valid": True,
    }


def run_job(job):
    kind = job["kind"]
    t0 = time.time()
    try:
        if kind == "strategy":
            flags = job.get("flags") or {}
            params = copy.deepcopy(job.get("params") or {})
            data = m3.scheme_data(job["data_scheme"]) if job.get("data_scheme") else None
            sim = policies.make_strategy_sim(flags=flags, params=params, data=data,
                                             playthrough=job.get("playthrough", 1))
            sim, st = policies.run_strategy(sim, job["strategy"], skill=job.get("skill", "optimizer"),
                                            seed=job["seed"], params=params)
            row = _strat_row(job, sim, st, time.time() - t0)
            if job.get("keep_daily"):
                row["daily"] = [{k: r[k] for k in ("day", "funds", "gross_income", "spend", "pop", "sold",
                                                    "unsold", "life_short", "actions", "building_count",
                                                    "wait_broke", "wait_can_buy", "idle_ticks", "saving_ticks")}
                                for r in sim.daily]
            if job.get("keep_layout"):
                row["layout"] = [[b.uid, b.bid, b.x, b.y, b.w, b.h, b.state] for b in sim.buildings]
            return row
        if kind == "road_layout":
            from . import battle
            flags = job.get("flags") or {}
            params = copy.deepcopy(job.get("params") or {})
            sim = policies.make_r120_sim(flags=flags, params=params,
                                         playthrough=job.get("playthrough", 1))
            baseline.place_tutorial(sim)
            spec = job["spec"]
            st = battle.ScriptedStrategy(job.get("config", "script"), spec, seed=job["seed"])
            st.bind(sim)
            total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
            while sim.t < total:
                sim._tick(st)
            sim._finalize_game()
            row = _strat_row(job, sim, st, time.time() - t0)
            row["strategy"] = job.get("strategy", "script_layout")
            row["rule"] = job.get("rule")
            row["road_blocks"] = job.get("road_blocks", len(spec.get("roads") or []))
            row["road_tiles"] = sim.summary_data.get("final_counts", {}).get("road", 0)
            try:
                snap = battle.snapshot_from_sim(sim, "tmp", "tmp", "", "road_layout")
                row["road_metrics"] = battle.effective_road_distance(snap)
            except Exception:
                row["road_metrics"] = None
            return row
        if kind == "fixed_plan":
            flags = job.get("flags") or {}
            params = copy.deepcopy(job.get("params") or {})
            fdata = m3.scheme_data(job["data_scheme"]) if job.get("data_scheme") else None
            sim = policies.make_r120_sim(data=fdata, flags=flags, params=params)
            baseline.place_tutorial(sim)
            plan = load_plan(job["plan"])
            sim, fails = replay_plan(plan, sim, record_road_actions=True)
            s = sim.summary_data
            cov = _safe_cov(sim)
            return {"kind": "fixed_plan", "phase": job["phase"], "config": job.get("config"),
                    "flags": flags, "params": params, "plan": job["plan"], "seed": job["seed"],
                    "final_funds": s["final_funds"], "final_pop": s["final_pop"],
                    "total_income": s["total_income"], "total_spend": s["total_spend"],
                    "final_buildings": s["final_buildings"], "actions": s["actions"],
                    "replay_fails": len(fails), "coverage_total": cov["coverage_total"],
                    "combo_count": s.get("r120", {}).get("combo_count", 0),
                    "runtime_s": round(time.time() - t0, 3), "valid": True}
        if kind == "paired":
            r = m3.paired_run(job["target"], job["mode"], job["scheme"], job["seed"])
            r["kind"] = "paired"
            r["phase"] = job["phase"]
            r["valid"] = "error" not in r
            return r
        if kind == "redev_scheme":
            r = redevelop.run_redev_scheme(job["scheme"], seed=job["seed"],
                                           strategy=job.get("strategy", "redevelopment"))
            r["kind"] = "redev_scheme"
            r["phase"] = job["phase"]
            r["valid"] = True
            return r
        if kind == "redev_variant":
            r = redevelop.run_variant(job["variant"], scheme=job["scheme"], seed=job["seed"])
            r["kind"] = "redev_variant"
            r["phase"] = job["phase"]
            r["valid"] = True
            return r
        if kind == "search":
            sdata = m3.scheme_data(job["data_scheme"]) if job.get("data_scheme") else None
            if job["method"] == "beam":
                r = search.beam_search(flags=job.get("flags"), params=job.get("params"),
                                       seed=job["seed"], beam=3, branches=4, data=sdata)
            else:
                r = search.local_search(flags=job.get("flags"), params=job.get("params"),
                                        seed=job["seed"], iters=job.get("iters", 150), data=sdata)
            r["kind"] = "search"
            r["phase"] = job["phase"]
            r["config"] = job.get("config")
            r["flags"] = job.get("flags")
            r["valid_evals"] = int(r.get("evals", 0))
            r["valid"] = True
            return r
        if kind == "daily":
            flags = job.get("flags") or {}
            params = copy.deepcopy(job.get("params") or {})
            ddata = m3.scheme_data(job["data_scheme"]) if job.get("data_scheme") else None
            sim = policies.make_strategy_sim(data=ddata, flags=flags, params=params)
            sim, st = policies.run_strategy(sim, job["strategy"], seed=job["seed"])
            rows = []
            for r in sim.daily:
                rows.append({"kind": "daily", "phase": job["phase"], "config": job.get("config"),
                             "strategy": job["strategy"], "seed": job["seed"], "day": r["day"],
                             "funds": r["funds"], "gross_income": r["gross_income"], "spend": r["spend"],
                             "pop": r["pop"], "sold": r["sold"], "unsold": r["unsold"],
                             "life_short": r["life_short"], "actions": r["actions"],
                             "building_count": r["building_count"], "wait_broke": r["wait_broke"],
                             "wait_can_buy": r["wait_can_buy"], "idle_ticks": r["idle_ticks"],
                             "saving_ticks": r["saving_ticks"]})
            return {"kind": "daily_batch", "rows": rows, "valid": True}
        return {"kind": kind, "error": "unknown kind", "valid": False}
    except Exception as e:
        return {"kind": kind, "job": job, "error": str(e), "trace": traceback.format_exc()[-500:], "valid": False}


def _ckpt_path(phase):
    os.makedirs(CKPT, exist_ok=True)
    return os.path.join(CKPT, phase + ".jsonl")


def _job_key(job):
    return json.dumps(job, sort_keys=True, ensure_ascii=False)


def run_phase(phase, jobs, workers=4, keep_daily=False):
    os.makedirs(RES, exist_ok=True)
    os.makedirs(CKPT, exist_ok=True)
    done = set()
    res_path = os.path.join(RES, phase + ".jsonl")
    if os.path.exists(_ckpt_path(phase)) and os.path.exists(res_path):
        with open(_ckpt_path(phase), encoding="utf-8") as f:
            for line in f:
                try:
                    done.add(json.loads(line)["key"])
                except Exception:
                    pass
    todo = [j for j in jobs if _job_key(j) not in done]
    print("[%s] jobs=%d todo=%d workers=%d" % (phase, len(jobs), len(todo), workers), flush=True)
    t0 = time.time()
    out_rows = []
    n = 0
    if todo:
        with Pool(processes=workers, initializer=_worker_init) as pool:
            with open(_ckpt_path(phase), "a", encoding="utf-8") as cf, open(res_path, "a", encoding="utf-8") as rf:
                for job, res in zip(todo, pool.imap(run_job, todo, chunksize=2)):
                    cf.write(json.dumps({"key": _job_key(job)}) + "\n")
                    cf.flush()
                    if res.get("kind") == "daily_batch":
                        for row in res["rows"]:
                            rf.write(json.dumps(row, ensure_ascii=False) + "\n")
                            out_rows.append(row)
                    else:
                        res["_job"] = job
                        rf.write(json.dumps(res, ensure_ascii=False) + "\n")
                        out_rows.append(res)
                    n += 1
                    if n % 50 == 0:
                        print("[%s] %d/%d %.1fs" % (phase, n, len(todo), time.time() - t0), flush=True)
                    rf.flush()
    print("[%s] done new=%d elapsed=%.1fs" % (phase, n, time.time() - t0), flush=True)
    return out_rows


def load_phase(phase):
    res_path = os.path.join(RES, phase + ".jsonl")
    rows = []
    if os.path.exists(res_path):
        with open(res_path, encoding="utf-8") as f:
            for line in f:
                try:
                    rows.append(json.loads(line))
                except Exception:
                    pass
    return rows


# ---------------- job builders ----------------
def m3e_params():
    return copy.deepcopy(m3.SCHEMES["E"]["params"])


def ablation_flags(i):
    m1 = bool(i & 1)
    m2 = "C" if (i & 2) else "A"
    m3on = bool(i & 4)
    m4on = bool(i & 8)
    flags = {"m1": m1, "m2": m2, "m3": m3on, "m4": m4on}
    params = {}
    if m4on:
        params.update(copy.deepcopy(M4_PARAMS))
    if m3on:
        params.update(m3e_params())
    name = "m1%d_m2%s_m3%d_m4%d" % (int(m1), m2, int(m3on), int(m4on))
    return name, flags, params, ("E" if m3on else None)


def phase_ablation(seeds=SEEDS):
    jobs = []
    for i in range(16):
        name, flags, params, ds = ablation_flags(i)
        for s in policies.STRATEGIES:
            for seed in seeds:
                job = {"kind": "strategy", "phase": "ablation", "config": name, "flags": flags,
                       "params": params, "strategy": s, "seed": seed}
                if ds:
                    job["data_scheme"] = ds
                jobs.append(job)
    return jobs


def phase_m1():
    jobs = []
    for trig in ("A", "B", "C", "D"):
        for stack in ("repeat", "building_once", "diminish", "share_capacity", "independent_cap"):
            for s in policies.STRATEGIES:
                for seed in SEEDS:
                    jobs.append({"kind": "strategy", "phase": "m1", "config": "m1_%s_%s" % (trig, stack),
                                 "flags": {"m1": True},
                                 "params": {"m1": {"trigger": trig, "stack_mode": stack}},
                                 "strategy": s, "seed": seed})
    return jobs


def phase_m2():
    jobs = []
    for mode in ("B", "C", "D", "E"):
        for s in policies.STRATEGIES:
            for seed in SEEDS:
                jobs.append({"kind": "strategy", "phase": "m2", "config": "m2_%s_r20" % mode,
                             "flags": {"m2": mode}, "params": {"m2": {"range": 20}},
                             "strategy": s, "seed": seed})
    for rng in (8, 12, 16, 20, 24, 32, 48, "all"):
        for s in policies.STRATEGIES:
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "m2", "config": "m2_C_r%s" % rng,
                             "flags": {"m2": "C"}, "params": {"m2": {"range": rng}},
                             "strategy": s, "seed": seed})
    return jobs


def phase_m3():
    jobs = []
    for scheme in ("A", "B", "C", "D", "E"):
        flags, params, data = m3.scheme_config(scheme)
        for s in policies.STRATEGIES:
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "m3", "config": "m3_%s" % scheme,
                             "flags": flags, "params": params, "data_scheme": scheme,
                             "strategy": s, "seed": seed})
    return jobs


def phase_m3paired():
    jobs = []
    for scheme in ("B", "C", "D", "E"):
        for target in m3.FOCUS:
            for mode in ("A", "B", "C", "D"):
                for seed in SEEDS:
                    jobs.append({"kind": "paired", "phase": "m3paired", "target": target,
                                 "mode": mode, "scheme": scheme, "seed": seed})
    return jobs


def phase_m4():
    jobs = []
    for scheme in ("A", "B", "C", "D", "E", "F", "G", "H"):
        flags = {"m4": True}
        params = {"m4": {"move_scheme": scheme, "fee_after_quota": 0.05}}
        for s in policies.STRATEGIES:
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "m4", "config": "m4_%s" % scheme,
                             "flags": flags, "params": params, "strategy": s, "seed": seed})
        for variant in ("never_move", "daily_tidy", "mid_replan", "day9_replan"):
            for seed in SEEDS2:
                jobs.append({"kind": "redev_variant", "phase": "m4", "scheme": scheme,
                             "variant": variant, "seed": seed})
    return jobs


def phase_m5():
    jobs = []
    cfgs = [("terrain", {"m5": True}, {"m5": {"terrain": True}}),
            ("growth_days", {"m5": True}, {"m5": {"growth": True, "growth_mode": "days"}}),
            ("growth_combo", {"m5": True}, {"m5": {"growth": True, "growth_mode": "combo"}}),
            ("terrain_growth", {"m5": True}, {"m5": {"terrain": True, "growth": True, "growth_mode": "days"}})]
    for name, flags, params in cfgs:
        for s in policies.STRATEGIES:
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "m5", "config": "m5_" + name,
                             "flags": flags, "params": params, "strategy": s, "seed": seed})
    return jobs


def phase_skill():
    jobs = []
    for skill in ("first_time", "novice", "optimizer", "ng_defender", "extreme"):
        pt = 2 if skill == "ng_defender" else 1
        for s in policies.STRATEGIES:
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "skill", "config": "skill_" + skill,
                             "flags": {}, "params": {}, "strategy": s, "seed": seed,
                             "skill": skill, "playthrough": pt})
    return jobs


def phase_freq():
    jobs = []
    for freq in (3, 6, 10, 15, 20):
        cad = max(1, int(round(freq / 5.0)))
        for s in ("balanced", "residence", "commercial", "agriculture", "beautify", "defense"):
            for seed in SEEDS2:
                jobs.append({"kind": "strategy", "phase": "freq", "config": "freq_%ds" % freq,
                             "flags": {}, "params": {"cadence": cad}, "strategy": s, "seed": seed,
                             "skill": "optimizer"})
    return jobs


def phase_daily():
    jobs = []
    cfgs = [("baseline", {}, {}, None), ("m1", CONFIG_M1, {}, None), ("m2C", CONFIG_M2, {}, None),
            ("m3E", {"m3": True}, m3e_params(), "E"),
            ("m4C", CONFIG_M4, M4_PARAMS, None),
            ("m5", {"m5": True}, {"m5": {"terrain": True, "growth": True}}, None)]
    for name, flags, params, ds in cfgs:
        for s in policies.STRATEGIES:
            job = {"kind": "daily", "phase": "daily", "config": name, "flags": flags,
                   "params": params, "strategy": s, "seed": 1101}
            if ds:
                job["data_scheme"] = ds
            jobs.append(job)
    return jobs


def phase_fixed():
    jobs = []
    full_f = {"m1": True, "m2": "C", "m3": True, "m4": True}
    full_p = {"m4": {"move_scheme": "C"}}
    full_p.update(m3e_params())
    cfgs = [("baseline", {}, {}, None), ("m1", CONFIG_M1, {}, None), ("m2C", CONFIG_M2, {}, None),
            ("m3", {"m3": True}, m3e_params(), "E"), ("m4C", CONFIG_M4, M4_PARAMS, None),
            ("full", full_f, full_p, "E")]
    for name, flags, params, ds in cfgs:
        for p in baseline.R1162B_STRATS:
            job = {"kind": "fixed_plan", "phase": "fixed", "config": name, "flags": flags,
                   "params": params, "plan": p, "seed": 1101}
            if ds:
                job["data_scheme"] = ds
            jobs.append(job)
    return jobs


def phase_search():
    jobs = []
    full_p = {"m4": {"move_scheme": "C"}}
    full_p.update(m3e_params())
    cfgs = [("baseline", {}, {}, None), ("m1", CONFIG_M1, {}, None), ("m2C", CONFIG_M2, {}, None),
            ("m1_m2C", {"m1": True, "m2": "C"}, {}, None),
            ("full", {"m1": True, "m2": "C", "m3": True, "m4": True}, full_p, "E"),
            ("m3E", {"m3": True}, m3e_params(), "E")]
    for name, flags, params, ds in cfgs:
        for seed in SEEDS:
            for method in ("beam", "local"):
                job = {"kind": "search", "phase": "search", "method": method, "config": name,
                       "flags": flags, "params": params, "seed": seed}
                if method == "local":
                    job["iters"] = 150
                if ds:
                    job["data_scheme"] = ds
                jobs.append(job)
    # extra local-search budget on baseline and full
    for name, flags, params, ds in [cfgs[0], cfgs[4]]:
        for seed in SEEDS:
            job = {"kind": "search", "phase": "search_extra", "method": "local", "config": name,
                   "flags": flags, "params": params, "seed": seed, "iters": 200}
            if ds:
                job["data_scheme"] = ds
            jobs.append(job)
    return jobs


# ---------------- aggregation ----------------
def write_csv(path, rows, cols=None):
    if not rows:
        with open(path, "w", encoding="utf-8-sig", newline="") as f:
            f.write("")
        return
    if cols is None:
        keys = []
        for r in rows:
            for k in r:
                if k not in keys and not isinstance(r[k], (dict, list)):
                    keys.append(k)
        cols = keys
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in cols})
    return cols


def agg_strategy(rows, group_keys):
    from collections import defaultdict
    g = defaultdict(list)
    for r in rows:
        if r.get("kind") != "strategy" or not r.get("valid", True) or "error" in r:
            continue
        g[tuple(r.get(k) for k in group_keys)].append(r)
    out = []
    for key, rs in sorted(g.items(), key=lambda z: str(z[0])):
        row = dict(zip(group_keys, key))
        n = len(rs)
        row.update({
            "n": n,
            "final_funds_mean": round(sum(r["final_funds"] for r in rs) / n, 2),
            "final_funds_max": round(max(r["final_funds"] for r in rs), 2),
            "final_pop_mean": round(sum(r["final_pop"] for r in rs) / n, 1),
            "total_income_mean": round(sum(r["total_income"] for r in rs) / n, 2),
            "total_spend_mean": round(sum(r["total_spend"] for r in rs) / n, 2),
            "actions_mean": round(sum(r["actions"] for r in rs) / n, 1),
            "coverage_mean": round(sum(r["coverage_total"] for r in rs) / n, 4),
            "richness_mean": round(sum(r["richness"] for r in rs) / n, 1),
            "combo_mean": round(sum(r["combo_count"] for r in rs) / n, 2),
            "evac_mean": round(sum(r["evac"] for r in rs) / n, 4),
            "defense_cover_mean": round(sum(r["defense_cover"] for r in rs) / n, 4),
            "moves_mean": round(sum(r.get("moves", 0) for r in rs) / n, 1),
            "move_fee_mean": round(sum(r.get("move_fee", 0) for r in rs) / n, 1),
            "runtime_s_mean": round(sum(r.get("runtime_s", 0) for r in rs) / n, 3),
        })
        out.append(row)
    return out


def strategy_counts(rows):
    """Building usage share across runs (for building usage diversity analysis)."""
    from collections import Counter
    c = Counter()
    total_runs = 0
    for r in rows:
        if r.get("kind") != "strategy" or "error" in r or r.get("valid") is False:
            continue
        total_runs += 1
        counts = r.get("counts") or {}
        for bid, n in counts.items():
            c[bid] += n
    return {"runs": total_runs, "counts": dict(c)}
