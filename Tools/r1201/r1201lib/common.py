# -*- coding: utf-8 -*-
"""R12.0.1 shared paths, configs (B0/B1), metrics and parallel job runner."""
import copy
import csv
import importlib
import json
import math
import os
import random
import statistics
import sys
import time
import traceback
from collections import Counter, defaultdict
from multiprocessing import Pool

HERE = os.path.dirname(os.path.abspath(__file__))
R1201 = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(R1201))
R120 = os.path.join(ROOT, "Tools", "r120")
for _p in (R120, os.path.dirname(HERE)):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline, policies, features, combos, metrics, m3, battle, redevelop  # noqa: E402
from r120lib import config as r120_config  # noqa: E402
from r120lib.features import make_r120_sim, R120Sim  # noqa: E402
from r120lib.policies import TownStrategy, _slots, get_data, get_skeleton  # noqa: E402

WORK = os.path.join(ROOT, "_r1201")
RESULTS = os.path.join(R1201, "results")
CONFIG_DIR = os.path.join(R1201, "config")

TRAIN_SEEDS = [1101, 1102, 1103]
VALID_SEEDS = [2201, 2202, 2203]
HOLDOUT_SEEDS = [3301, 3302, 3303]
ALL_SEEDS = TRAIN_SEEDS + VALID_SEEDS + HOLDOUT_SEEDS
BATTLE_SEEDS = list(range(20261217, 20261257))  # 40 independent seeds
BATTLE_SEEDS_SMALL = BATTLE_SEEDS[:5]

# Corrected B1: only the four data overrides named in R120_推荐配置.json (not the 9 overrides of scheme E).
DATA_OVERRIDES_B1 = {
    "stilt_house": {"cost": 330, "coast_pop": 5},
    "villa": {"income": 300},
    "pottery_shop": {"price": 46},
    "coastal_restaurant": {"sales": 24},
}
# What R12.0 design B / holdout actually used: all SCHEMES["E"] overrides (9 buildings).
DATA_OVERRIDES_R120_E = copy.deepcopy(m3.SCHEMES["E"]["overrides"])

CONFIGS = {
    "B0": {"label": "正式规则 R11.7.1", "flags": {}, "params": {}, "data_overrides": {}},
    "B1": {"label": "R12.0 推荐配置（修正版：仅 4 项数据覆盖）",
           "flags": {"m1": True, "m2": "C", "m3": False, "m4": True},
           "params": {"m1": {"trigger": "C", "c_dist": 12, "stack_mode": "independent_cap"},
                      "m2": {"range": 20, "halflife": 10.0, "decay": "exp"},
                      "m4": {"move_scheme": "C", "fee_after_quota": 0.05}},
           "data_overrides": DATA_OVERRIDES_B1},
    "B1_r120_orig": {"label": "R12.0 design_B 实际口径（M3 方案 E 全部 9 项覆盖）",
                     "flags": {"m1": True, "m2": "C", "m3": False, "m4": True},
                     "params": {"m1": {"trigger": "C", "c_dist": 12, "stack_mode": "independent_cap"},
                                "m2": {"range": 20, "halflife": 10.0, "decay": "exp"},
                                "m4": {"move_scheme": "C", "fee_after_quota": 0.05}},
                     "data_overrides": DATA_OVERRIDES_R120_E},
}

_LEGAL = None


def rel(path):
    return os.path.relpath(path, ROOT).replace("\\", "/")


def ensure_dir(path):
    os.makedirs(path, exist_ok=True)
    return path


def data_with_overrides(overrides):
    data = copy.deepcopy(baseline.formal_data())
    for bid, patch in (overrides or {}).items():
        if bid in data["by_id"]:
            data["by_id"][bid].update(copy.deepcopy(patch))
    return data


def config_spec(name):
    c = CONFIGS[name]
    return (copy.deepcopy(c["flags"]), copy.deepcopy(c["params"]),
            data_with_overrides(c["data_overrides"]))


def merge_params(base, extra):
    out = copy.deepcopy(base)
    for k, v in (extra or {}).items():
        if isinstance(v, dict) and isinstance(out.get(k), dict):
            out[k].update(copy.deepcopy(v))
        else:
            out[k] = copy.deepcopy(v)
    return out


def make_sim(config="B0", data=None, flags=None, params=None, playthrough=1, tutorial=True):
    cf, cp, cd = config_spec(config) if config in CONFIGS else ({}, {}, None)
    if data is None:
        data = cd
    f = copy.deepcopy(cf)
    f.update(flags or {})
    p = merge_params(cp, params or {})
    sim = make_r120_sim(data=data, playthrough=playthrough, flags=f, params=p)
    if tutorial:
        baseline.place_tutorial(sim)
    return sim


def legal_cells():
    global _LEGAL
    if _LEGAL is None:
        m = baseline.load_map()
        plaza = set(baseline.PLAZA_CELLS)
        cells = set(i for i in range(m.w * m.h) if m.cells[i] == 0 and (i % m.w, i // m.w) not in plaza)
        _LEGAL = (m.w, m.h, cells)
    return _LEGAL


def coverage_light(sim):
    W, H, legal = legal_cells()
    seen = set()
    for b in sim.buildings:
        for yy in range(b.y, b.y + b.h):
            base = yy * W
            for xx in range(b.x, b.x + b.w):
                i = base + xx
                if i in legal:
                    seen.add(i)
    return len(seen), round(len(seen) / float(len(legal)), 4) if legal else 0.0


def summarize(sim, st=None, t0=None, full=True):
    """Extended accounting: cash, cumulative income, liquidation assets, net assets with stock."""
    s = sim.summary_data
    occ, cov = coverage_light(sim)
    nonroad_paid = sum(b.paid for b in sim.buildings if not b.is_road and b.bid != "fountain")
    road_paid = sum(b.paid for b in sim.buildings if b.is_road)
    residual = 0.7 * nonroad_paid + 1.0 * road_paid
    stock_val = float(sim.stock)
    net_assets = float(sim.funds) + residual + stock_val
    counts = Counter(b.bid for b in sim.buildings if not b.is_road and b.bid != "fountain" and b.state == 1)
    pop = s["final_pop"]
    sold = float(s.get("total_sold", 0.0))
    unsold = float(s.get("total_unsold", 0.0))
    served_rate = sold / (sold + unsold) if (sold + unsold) > 1e-9 else 0.0
    r120 = s.get("r120", {}) or {}
    flow = r120.get("flow", {}) or {}
    row = {
        "final_funds": s["final_funds"],
        "total_income": s["total_income"],
        "income_res": s.get("income_res", 0.0),
        "income_shop": s.get("income_shop", 0.0),
        "total_spend": s["total_spend"],
        "total_refund": s.get("total_refund", 0.0),
        "final_stock": s.get("final_stock", 0.0),
        "stock_value": round(stock_val, 2),
        "building_residual": round(residual, 2),
        "net_assets": round(net_assets, 2),
        "final_pop": pop,
        "final_buildings": s["final_buildings"],
        "final_nonroad": int(sum(counts.values())),
        "final_area": s["final_area"],
        "coverage_occ": occ,
        "coverage_total": cov,
        "effective_served": round(pop * served_rate, 1),
        "served_rate": round(served_rate, 4),
        "unsold": s.get("total_unsold", 0.0),
        "life_short": s.get("total_life_short", 0.0),
        "waste": s.get("total_waste", 0.0),
        "shortage_events": s.get("shortage_events", 0),
        "stockout_events": s.get("stockout_events", 0),
        "actions": s["actions"],
        "failed_actions": s["failed_actions"],
        "moves": r120.get("moves_total", 0),
        "move_fee": r120.get("move_fee", 0.0),
        "combo_count": r120.get("combo_count", 0),
        "combo_types": ",".join(r120.get("combo_types", []) or []),
        "defense_towers": s["defense"]["defense_tower_count"],
        "defense_cover": s["defense"]["defense_cover_pct"],
        "evac": s["defense"]["evac_coverage"],
        "richness": len(counts),
        "counts": dict(counts),
        "first_build_day": dict(s.get("first_build_day", {})),
        "served_flow": round(float(flow.get("fulfilled", 0.0)), 2),
        "unmet_capacity": round(float(flow.get("unmet_capacity", 0.0)), 2),
        "unmet_no_route": round(float(flow.get("unmet_no_route", 0.0)), 2),
        "decay_loss": round(float(flow.get("decay_loss", 0.0)), 2),
        "potential_demand": round(float(flow.get("potential_demand", 0.0)), 2),
        "runtime_s": round(time.time() - t0, 3) if t0 else 0.0,
    }
    if st is not None:
        row["policy_fails"] = st.stats.get("fails", 0)
        row["redev_ops"] = st.stats.get("redevelop_ops", 0)
    if full:
        row["daily"] = [{k: r.get(k) for k in ("day", "funds", "gross_income", "spend", "pop", "sold",
                                               "unsold", "life_short", "actions", "building_count",
                                               "wait_broke", "wait_can_buy")} for r in sim.daily]
    return row


def derive_sim_data(sim, strategy_name):
    """Copy of the row plus derived daily stats (funds day1/day2/...); daily already in row."""
    return sim


def run_config_strategy(job):
    """Top-level job: run one named strategy on one config. Job keys:
    config, strategy, seed, flags?, params?, skill?, playthrough?, keep_daily?, keep_layout?, tag?
    """
    t0 = time.time()
    try:
        flags = job.get("flags")
        params = job.get("params")
        data = job.get("data")
        if data is None:
            data = config_spec(job.get("config", "B0"))[2]
        sim = make_sim(config=job.get("config", "B0"), data=data, flags=flags, params=params,
                       playthrough=job.get("playthrough", 1))
        st = TownStrategy(job["strategy"], skill=job.get("skill", "optimizer"),
                          seed=job["seed"], playthrough=job.get("playthrough", 1), params=params)
        st.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        while sim.t < total:
            sim._tick(st)
        sim._finalize_game()
        row = summarize(sim, st, t0)
        row = dict(job, **row)
        row.pop("data", None)
        if job.get("keep_layout"):
            row["layout"] = [[b.uid, b.bid, b.x, b.y, b.w, b.h, b.state] for b in sim.buildings]
        return row
    except Exception as e:
        return {"kind": job.get("kind", "config_run"), "error": str(e),
                "trace": traceback.format_exc()[-600:], "valid": False, **{k: v for k, v in job.items() if k != "data"}}


# ---------------- parallel runner with JSONL checkpoint/resume ----------------
_WORKER_FN = None


def _init_worker(fn_spec):
    global _WORKER_FN
    mod_name, fn_name = fn_spec.split(":")
    mod = importlib.import_module(mod_name)
    _WORKER_FN = getattr(mod, fn_name)
    try:
        _slots()
    except Exception:
        pass


def _call_worker(job):
    try:
        return _WORKER_FN(job)
    except Exception as e:
        return {"error": str(e), "trace": traceback.format_exc()[-600:], "valid": False,
                "job": {k: v for k, v in job.items() if k != "data"}}


def job_key(job):
    return json.dumps({k: v for k, v in job.items() if k not in ("data",)}, sort_keys=True, ensure_ascii=False, default=str)


def run_jobs(phase, jobs, fn_spec, workers=8, out_root=None, log_every=50):
    """Checkpointed parallel execution; one JSON object per job line."""
    root = out_root or os.path.join(WORK, phase)
    res_dir = ensure_dir(root)
    res_path = os.path.join(res_dir, "rows.jsonl")
    ck_path = os.path.join(res_dir, "keys.jsonl")
    done = set()
    if os.path.exists(ck_path):
        with open(ck_path, encoding="utf-8") as f:
            for line in f:
                try:
                    done.add(json.loads(line)["key"])
                except Exception:
                    pass
    todo = [j for j in jobs if job_key(j) not in done]
    print("[%s] jobs=%d todo=%d workers=%d" % (phase, len(jobs), len(todo), workers), flush=True)
    t0 = time.time()
    n = 0
    if todo:
        with Pool(processes=workers, initializer=_init_worker, initargs=(fn_spec,)) as pool:
            with open(ck_path, "a", encoding="utf-8") as cf, open(res_path, "a", encoding="utf-8") as rf:
                for job, res in zip(todo, pool.imap(_call_worker, todo, chunksize=2)):
                    cf.write(json.dumps({"key": job_key(job)}, ensure_ascii=False) + "\n")
                    cf.flush()
                    out = res if isinstance(res, dict) else {"result": res}
                    if not isinstance(out.get("rows"), list):
                        out.setdefault("_phase", phase)
                        if not out.get("error"):
                            out.setdefault("valid", True)
                        rf.write(json.dumps(out, ensure_ascii=False, default=str) + "\n")
                    else:
                        for r in out["rows"]:
                            rf.write(json.dumps(r, ensure_ascii=False, default=str) + "\n")
                    n += 1
                    if n % log_every == 0:
                        print("[%s] %d/%d %.1fs" % (phase, n, len(todo), time.time() - t0), flush=True)
                    rf.flush()
    print("[%s] done new=%d elapsed=%.1fs" % (phase, n, time.time() - t0), flush=True)
    return load_rows(phase, root=root)


def load_rows(phase, root=None):
    p = os.path.join(root or os.path.join(WORK, phase), "rows.jsonl")
    rows = []
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line:
                    continue
                try:
                    rows.append(json.loads(line))
                except Exception:
                    pass
    return rows


def write_csv(path, rows, cols=None):
    ensure_dir(os.path.dirname(path))
    if not rows:
        open(path, "w", encoding="utf-8-sig").write("")
        return
    if cols is None:
        cols = []
        for r in rows:
            for k in r:
                if k not in cols and not isinstance(r[k], (dict, list)):
                    cols.append(k)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: _csv_val(r.get(k, "")) for k in cols})
    return cols


def _csv_val(v):
    if isinstance(v, bool):
        return int(v)
    if isinstance(v, float):
        return round(v, 4)
    if isinstance(v, (list, tuple)):
        return ";".join(str(x) for x in v)
    if isinstance(v, dict):
        return json.dumps(v, ensure_ascii=False, sort_keys=True)
    return v


def jdump(path, obj):
    ensure_dir(os.path.dirname(path))
    with open(path, "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, indent=1, default=str)


def jload(path, default=None):
    if not os.path.exists(path):
        return default
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


# ---------------- statistics helpers ----------------
def mean(vals):
    vals = [float(v) for v in vals if v is not None and _finite(v)]
    return round(sum(vals) / len(vals), 3) if vals else None


def median(vals):
    vals = [float(v) for v in vals if v is not None and _finite(v)]
    return round(statistics.median(vals), 3) if vals else None


def quantile(vals, q):
    vals = sorted(float(v) for v in vals if v is not None and _finite(v))
    if not vals:
        return None
    if len(vals) == 1:
        return round(vals[0], 3)
    pos = (len(vals) - 1) * q
    lo = int(math.floor(pos))
    hi = int(math.ceil(pos))
    if lo == hi:
        return round(vals[lo], 3)
    return round(vals[lo] + (vals[hi] - vals[lo]) * (pos - lo), 3)


def _finite(v):
    try:
        return math.isfinite(float(v))
    except Exception:
        return False


def bootstrap_ci(diffs, n_boot=2000, alpha=0.05, seed=12345):
    """Paired-difference bootstrap CI (deterministic seed)."""
    d = [float(x) for x in diffs if x is not None and _finite(x)]
    if not d:
        return {"n": 0, "mean": None, "lo": None, "hi": None, "p_positive": None}
    rng = random.Random(seed)
    n = len(d)
    stats = []
    for _ in range(n_boot):
        s = 0.0
        for _i in range(n):
            s += d[rng.randrange(n)]
        stats.append(s / n)
    stats.sort()
    lo = stats[int(n_boot * alpha / 2)]
    hi = stats[min(n_boot - 1, int(n_boot * (1 - alpha / 2)))]
    pos = sum(1 for x in stats if x > 0) / float(n_boot)
    return {"n": n, "mean": round(sum(d) / n, 3), "lo": round(lo, 3), "hi": round(hi, 3),
            "p_positive": round(pos, 4)}


def wilson_ci(k, n, z=1.96):
    if n <= 0:
        return {"k": 0, "n": 0, "rate": None, "lo": None, "hi": None}
    p = k / float(n)
    den = 1 + z * z / n
    c = (p + z * z / (2 * n)) / den
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / den
    return {"k": k, "n": n, "rate": round(p, 4), "lo": round(max(0.0, c - h), 4), "hi": round(min(1.0, c + h), 4)}
