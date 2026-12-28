# -*- coding: utf-8 -*-
"""R12.2.1 runner: smoke, R12.2.0 calibration, and (later) baseline / intervention stages."""
import argparse
import copy
import csv
import hashlib
import json
import math
import os
import sys
import time
import traceback
from collections import Counter
from multiprocessing import Pool

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
R1221 = HERE
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r1201lib import common as C  # noqa: E402
from r120lib import baseline  # noqa: E402
from r1221lib import metrics, overrides, render, strategies  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r1221")
CONFIG_DIR = os.path.join(R1221, "config")
SEEDS_PATH = os.path.join(CONFIG_DIR, "seeds.json")
ARMS_PATH = os.path.join(CONFIG_DIR, "arms.json")
PROBES_PATH = os.path.join(CONFIG_DIR, "probes.json")
STRAT_MD_PATH = os.path.join(CONFIG_DIR, "strategy_definitions.md")
SKEL450_PATH = os.path.join(CONFIG_DIR, "road_skeleton_450.json")


def ensure_out():
    for sub in ("raw", "csv", "raw/calibration", "raw/smoke", "raw/consistency"):
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def write_freeze():
    ensure_out()
    files = [SEEDS_PATH, ARMS_PATH, PROBES_PATH, STRAT_MD_PATH, SKEL450_PATH,
             os.path.join(TOOLS, "r120", "config", "road_skeleton.json"),
             os.path.join(R1221, "r1221lib", "strategies.py"),
             os.path.join(R1221, "r1221lib", "overrides.py")]
    out = {"schema": "r1221-strategy-freeze-1",
           "files": {os.path.relpath(p, ROOT).replace("\\", "/"): sha256_file(p) for p in files}}
    path = os.path.join(OUT, "raw", "strategy_freeze.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    return out


def _daily_compact(sim):
    keys = ("day", "funds", "gross_income", "spend", "pop", "sold", "unsold", "life_short",
            "actions", "building_count", "wait_broke", "wait_can_buy")
    return [{k: r.get(k) for k in keys} for r in sim.daily]


def _run_sim(sim, st):
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(st)
    sim._finalize_game()
    return sim


def run_calibration_job(job):
    t0 = time.time()
    try:
        overrides.install_context(overrides.formal_policy_data(), skeleton="base")
        name = job["strategy"]
        seed = int(job["seed"])
        terrain = bool(job.get("terrain", False))
        flags = {"m5": True} if terrain else None
        params = {"m5": {"terrain": True, "growth": False}} if terrain else None
        sim = C.make_sim(config="B1", flags=flags, params=params)
        st = strategies.make_strategy(name, seed)
        st.bind(sim)
        sim = _run_sim(sim, st)
        row = C.summarize(sim, st, t0)
        cov = metrics.coverage_detail(sim)
        row.pop("daily", None)
        row["strategy"] = name
        row["seed"] = seed
        row["terrain"] = terrain
        row["coverage_detail"] = cov
        row["coverage_total"] = cov["coverage_total"]
        row["daily"] = _daily_compact(sim)
        row["counts"] = dict(Counter(b.bid for b in sim.buildings
                                     if not b.is_road and b.bid != "fountain" and b.state == 1))
        row["road_cells"] = cov["counts"].get("road", 0)
        row["layout"] = [[b.uid, b.bid, int(b.x), int(b.y), int(b.w), int(b.h), int(b.state)]
                         for b in sim.buildings]
        row["runtime_s"] = round(time.time() - t0, 2)
        return row
    except Exception as e:
        return {"strategy": job.get("strategy"), "seed": job.get("seed"),
                "terrain": bool(job.get("terrain", False)), "error": str(e),
                "trace": traceback.format_exc()[-1200:]}


def run_arm_job(job):
    t0 = time.time()
    try:
        ov = copy.deepcopy(job.get("overrides") or {})
        sim_data, policy_data, ctx = overrides.build_context(ov)
        sim = C.make_sim(config="B1", data=sim_data, flags=None, params=None)
        strategy_name = job.get("probe") or job["strategy"]
        st = strategies.make_strategy(strategy_name, int(job["seed"]), arm_overrides=ov,
                                     probe_overrides=ov.get("probe_overrides"))
        st.bind(sim)
        sim = _run_sim(sim, st)
        row = C.summarize(sim, st, t0)
        cov = metrics.coverage_detail(sim)
        am = metrics.arm_metrics(sim, cov)
        row.pop("daily", None)
        row["daily"] = _daily_compact(sim)
        row.update({
            "kind": job.get("kind", "arm"),
            "group": job.get("group"),
            "arm_id": job.get("arm_id"),
            "probe": job.get("probe"),
            "strategy": strategy_name,
            "seed": int(job["seed"]),
            "overrides": ov,
            "coverage_detail": cov,
            "coverage_total": cov["coverage_total"],
            "counts": dict(Counter(b.bid for b in sim.buildings
                                   if not b.is_road and b.bid != "fountain" and b.state == 1)),
            "road_cells": cov["counts"].get("road", 0),
            "arm_metrics": am,
            "skeleton_blocks": ctx["skeleton_blocks"],
            "runtime_s": round(time.time() - t0, 2),
        })
        if job.get("keep_layout"):
            row["layout"] = [[b.uid, b.bid, int(b.x), int(b.y), int(b.w), int(b.h), int(b.state)]
                             for b in sim.buildings]
        if job.get("map_path"):
            row["map_path"] = render.render_day_map(sim, job["map_path"], job.get("map_title", strategy_name))
        return row
    except Exception as e:
        return {"kind": job.get("kind", "arm"), "group": job.get("group"), "arm_id": job.get("arm_id"),
                "probe": job.get("probe"), "strategy": job.get("strategy"),
                "seed": job.get("seed"), "error": str(e), "trace": traceback.format_exc()[-1200:]}


def run_jobs(jobs, out_path, fn, workers=8, log_every=20):
    ensure_out()
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    t0 = time.time()
    if workers <= 1 or len(jobs) <= 1:
        rows = [fn(j) for j in jobs]
    else:
        with Pool(processes=min(workers, len(jobs))) as pool:
            rows = []
            for i, r in enumerate(pool.imap(fn, jobs, chunksize=1), 1):
                rows.append(r)
                if log_every and (i % log_every == 0 or i == len(jobs)):
                    print("[run] %d/%d %.1fs" % (i, len(jobs), time.time() - t0), flush=True)
    with open(out_path, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, default=str)
    errs = [r for r in rows if r.get("error")]
    print("done %d jobs (%d errors) %.1fs -> %s" % (len(rows), len(errs), time.time() - t0, out_path), flush=True)
    return rows


def calibration_jobs():
    cfg = load_json(ARMS_PATH)
    seeds = load_json(SEEDS_PATH)["calibration"]
    jobs = []
    for s in cfg["strategies"]:
        for sd in seeds:
            jobs.append({"strategy": s, "seed": sd, "terrain": False})
    for s in cfg["terrain_strategies"]:
        for sd in seeds:
            jobs.append({"strategy": s, "seed": sd, "terrain": True})
    return jobs


def smoke_jobs():
    jobs = []
    for s in ["balanced", "district", "grid_infill", "themed_districts", "civic_beautify", "max_coverage"]:
        jobs.append({"kind": "smoke", "group": "baseline", "arm_id": "smoke_" + s, "strategy": s,
                     "seed": 1101, "overrides": {}})
    for p in ["civic_probe", "decor_probe", "civic_decor_probe"]:
        jobs.append({"kind": "smoke", "group": "probe", "arm_id": "smoke_" + p, "probe": p,
                     "strategy": p, "seed": 1101, "overrides": {}})
    jobs.append({"kind": "smoke", "group": "A", "arm_id": "smoke_A2_cap24", "strategy": "balanced",
                 "seed": 1101, "overrides": {"order_interval": 1.0, "daily_action_cap": 24}})
    jobs.append({"kind": "smoke", "group": "B", "arm_id": "smoke_B1_skeleton450", "strategy": "balanced",
                 "seed": 1101, "overrides": {"skeleton": "450"}})
    jobs.append({"kind": "smoke", "group": "B", "arm_id": "smoke_B4_rotated", "strategy": "balanced",
                 "seed": 1101, "overrides": {"rotated_slots": True}})
    jobs.append({"kind": "smoke", "group": "C", "arm_id": "smoke_C1_early", "probe": "civic_probe",
                 "strategy": "civic_probe", "seed": 1101,
                 "overrides": {"public_unlock": {"well": 1, "clinic": 1, "market": 2, "clock_tower": 3, "lookout": 4}}})
    jobs.append({"kind": "smoke", "group": "D", "arm_id": "smoke_D1_cost05", "probe": "decor_probe",
                 "strategy": "decor_probe", "seed": 1101, "overrides": {"decor_cost_mult": 0.5}})
    jobs.append({"kind": "smoke", "group": "baseline", "arm_id": "smoke_balanced_map", "strategy": "balanced",
                 "seed": 1101, "overrides": {},
                 "map_path": os.path.join(OUT, "raw", "smoke", "smoke_balanced_day9.png"),
                 "map_title": "R12.2.1 smoke balanced seed1101 Day9"})
    return jobs


def _numeric_close(a, b, tol=1e-6):
    if isinstance(a, bool) or isinstance(b, bool):
        return a == b
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        if math.isnan(float(a)) and math.isnan(float(b)):
            return True
        return abs(float(a) - float(b)) <= tol * max(1.0, abs(float(a)), abs(float(b)))
    return a == b


def _diff_recursive(a, b, path="", tol=1e-6, out=None, max_items=20):
    if out is None:
        out = []
    if len(out) >= max_items:
        return out
    if isinstance(a, dict) and isinstance(b, dict):
        for k in sorted(set(a) & set(b)):
            _diff_recursive(a[k], b[k], path + "." + str(k), tol, out, max_items)
        for k in sorted(set(a) - set(b)):
            out.append({"field": path + "." + str(k), "ours": a[k], "hist": "<missing>"})
        for k in sorted(set(b) - set(a)):
            out.append({"field": path + "." + str(k), "ours": "<missing>", "hist": b[k]})
        return out
    if isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            out.append({"field": path + ".len", "ours": len(a), "hist": len(b)})
            return out
        for i, (x, y) in enumerate(zip(a, b)):
            _diff_recursive(x, y, "%s[%d]" % (path, i), tol, out, max_items)
            if len(out) >= max_items:
                break
        return out
    if not _numeric_close(a, b, tol):
        out.append({"field": path, "ours": a, "hist": b})
    return out


def compare_calibration(rows):
    hist_path = os.path.join(ROOT, "docs", "r122", "R122_strategy_runs.json")
    ab_path = os.path.join(ROOT, "docs", "r122", "R122_maxcov_ablation.csv")
    hist = {}
    if os.path.exists(hist_path):
        for r in load_json(hist_path):
            if not r.get("error"):
                hist[(r["strategy"], int(r["seed"]), bool(r.get("terrain", False)))] = r
    ab = {}
    if os.path.exists(ab_path):
        with open(ab_path, encoding="utf-8-sig") as f:
            for r in csv.DictReader(f):
                ab[(r["strategy"], int(r["seed"]), bool(int(r.get("terrain", 0))))] = r
    skip = {"runtime_s", "map_path", "terrain_audit", "trace", "error"}
    comp_rows = []
    details = []
    matched_hist = 0
    matched_ab = 0
    new_runs = 0
    diffs = []
    for row in rows:
        if row.get("error"):
            comp_rows.append({"strategy": row.get("strategy"), "seed": row.get("seed"),
                              "terrain": int(bool(row.get("terrain"))), "source": "error",
                              "status": "error", "first_diff": "", "detail": row["error"]})
            continue
        key = (row["strategy"], int(row["seed"]), bool(row.get("terrain", False)))
        source = "new"
        status = "new"
        first = ""
        detail = ""
        if key in hist:
            h = hist[key]
            diffs = _diff_recursive({k: v for k, v in row.items() if k not in skip},
                                    {k: v for k, v in h.items() if k not in skip}, tol=1e-5)
            matched_hist += 1
            source = "historical_run"
            status = "match" if not diffs else "diff"
            if diffs:
                first = diffs[0]["field"]
                detail = json.dumps(diffs[:3], ensure_ascii=False, default=str)
                diffs.append({"strategy": key[0], "seed": key[1], "terrain": key[2], "diffs": diffs[:10]})
        elif key in ab:
            r = ab[key]
            checks = {
                "coverage_total": row["coverage_total"], "final_funds": row["final_funds"],
                "final_pop": row["final_pop"], "nonroad": row["final_nonroad"],
                "road_cells": row["road_cells"],
                "residence_cells": row["coverage_detail"]["counts"]["residence"],
                "commerce_cells": row["coverage_detail"]["counts"]["commerce"],
                "production_cells": row["coverage_detail"]["counts"]["production"],
                "public_cells": row["coverage_detail"]["counts"]["public"],
                "scenery_cells": row["coverage_detail"]["counts"]["scenery"],
                "empty": row["coverage_detail"]["empty"],
                "empty_components": row["coverage_detail"]["empty_components"],
                "dead_corner_cells": row["coverage_detail"]["dead_corner_cells"],
                "richness": row["richness"],
            }
            dd = []
            for k, v in checks.items():
                hv = r[k]
                if isinstance(v, (int, float)) and isinstance(hv, (int, float)):
                    if not _numeric_close(v, hv, 1e-5):
                        dd.append({"field": k, "ours": v, "hist": hv})
                elif str(v) != str(hv):
                    dd.append({"field": k, "ours": v, "hist": hv})
            matched_ab += 1
            source = "ablation"
            status = "match" if not dd else "diff"
            if dd:
                first = dd[0]["field"]
                detail = json.dumps(dd[:3], ensure_ascii=False, default=str)
                diffs.append({"strategy": key[0], "seed": key[1], "terrain": key[2], "diffs": dd[:10]})
        else:
            new_runs += 1
        comp_rows.append({"strategy": key[0], "seed": key[1], "terrain": int(key[2]),
                          "source": source, "status": status, "first_diff": first, "detail": detail})
    summary = {
        "schema": "r1221-calibration-compare-1",
        "calibration_runs": len(rows),
        "matched_historical_runs": matched_hist,
        "matched_ablation_runs": matched_ab,
        "new_unmatched_runs": new_runs,
        "diff_count": len([d for d in comp_rows if d["status"] == "diff"]),
        "error_count": len([d for d in comp_rows if d["status"] == "error"]),
        "diffs": diffs,
        "historical_available": os.path.exists(hist_path),
        "ablation_available": os.path.exists(ab_path),
    }
    ensure_out()
    with open(os.path.join(OUT, "csv", "calibration_compare.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["strategy", "seed", "terrain", "source", "status", "first_diff", "detail"])
        w.writeheader()
        for r in comp_rows:
            w.writerow(r)
    with open(os.path.join(OUT, "calibration_summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    return summary


def materialize_primary_jobs(seeds, arms_cfg, groups=None):
    """Full-matrix job list with control reuse and C/D joint-control dedupe."""
    jobs = []
    for s in arms_cfg["strategies"]:
        for sd in seeds:
            jobs.append({"kind": "baseline", "group": "baseline", "arm_id": "baseline_" + s,
                         "strategy": s, "seed": int(sd), "overrides": {}})
    seen = set()
    for g in arms_cfg["groups"]:
        gid = g["id"]
        if groups is not None and gid not in groups:
            continue
        if gid in ("A", "B"):
            for arm in g["arms"]:
                for sd in seeds:
                    jobs.append({"kind": "arm", "group": gid, "arm_id": arm["id"], "strategy": g["strategy"],
                                 "seed": int(sd), "overrides": arm["overrides"]})
        else:
            for probe in g["probes"]:
                for arm in g["arms"]:
                    canon = json.dumps({"probe": probe, "overrides": arm["overrides"]}, sort_keys=True, ensure_ascii=False)
                    for sd in seeds:
                        key = (canon, int(sd))
                        if key in seen:
                            continue
                        seen.add(key)
                        jobs.append({"kind": "arm", "group": gid, "arm_id": arm["id"], "probe": probe,
                                     "strategy": probe, "seed": int(sd), "overrides": arm["overrides"]})
    return jobs


def _write_csv(path, rows, cols=None):
    ensure_out()
    if not rows:
        with open(path, "w", encoding="utf-8-sig") as f:
            f.write("")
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
            w.writerow({k: (json.dumps(r[k], ensure_ascii=False) if isinstance(r.get(k), (dict, list)) else r.get(k, ""))
                        for k in cols})


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", choices=["smoke", "calibration", "baseline", "interventions", "all"], default="smoke")
    ap.add_argument("--workers", type=int, default=8)
    args = ap.parse_args()
    ensure_out()
    freeze = write_freeze()
    print("strategy freeze:", json.dumps(freeze["files"], ensure_ascii=False)[:300], flush=True)
    if args.stage == "smoke":
        rows = run_jobs(smoke_jobs(), os.path.join(OUT, "raw", "smoke_runs.json"), run_arm_job, workers=args.workers)
        _write_csv(os.path.join(OUT, "csv", "smoke_runs.csv"), [r for r in rows if not r.get("error")])
        for r in rows:
            if r.get("error"):
                print("SMOKE ERROR", r.get("arm_id"), r.get("error"), r.get("trace", "")[-400:])
            else:
                print("SMOKE %-28s %-16s cov=%.4f funds=%.0f pop=%d bld=%d road=%d rich=%d %.1fs" % (
                    r.get("arm_id"), r.get("strategy"), r.get("coverage_total", 0), r.get("final_funds", 0),
                    r.get("final_pop", 0), r.get("final_buildings", 0), r.get("road_cells", 0),
                    r.get("richness", 0), r.get("runtime_s", 0)))
        return
    if args.stage == "calibration":
        rows = run_jobs(calibration_jobs(), os.path.join(OUT, "raw", "calibration_runs.json"),
                        run_calibration_job, workers=args.workers)
        summary = compare_calibration(rows)
        print("CALIBRATION SUMMARY:", json.dumps(summary, ensure_ascii=False, indent=1))
        for r in rows:
            if r.get("error"):
                print("CAL ERROR", r.get("strategy"), r.get("seed"), r.get("error"), r.get("trace", "")[-400:])
        return
    if args.stage in ("baseline", "interventions", "all"):
        seeds = load_json(SEEDS_PATH)["primary"]
        all_seeds = seeds["train"] + seeds["valid"] + seeds["holdout"]
        arms_cfg = load_json(ARMS_PATH)
        if args.stage == "baseline":
            jobs = [{"kind": "baseline", "group": "baseline", "arm_id": "baseline_" + s,
                     "strategy": s, "seed": int(sd), "overrides": {}} for s in arms_cfg["strategies"] for sd in all_seeds]
            rows = run_jobs(jobs, os.path.join(OUT, "raw", "baseline_runs.json"), run_arm_job, workers=args.workers)
            _write_csv(os.path.join(OUT, "csv", "baseline_runs.csv"), [r for r in rows if not r.get("error")])
            return
        jobs = materialize_primary_jobs(all_seeds, arms_cfg, groups=None)
        if args.stage == "interventions":
            jobs = [j for j in jobs if j["kind"] == "arm"]
            rows = run_jobs(jobs, os.path.join(OUT, "raw", "interventions_runs.jsonl"), run_arm_job, workers=args.workers)
            return
        rows = run_jobs(jobs, os.path.join(OUT, "raw", "primary_runs.json"), run_arm_job, workers=args.workers)
        _write_csv(os.path.join(OUT, "csv", "primary_runs.csv"), [r for r in rows if not r.get("error")])


if __name__ == "__main__":
    main()
