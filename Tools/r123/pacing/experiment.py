# -*- coding: utf-8 -*-
"""R12.3.4 pacing experiment runner: main 160-run grid + paired A-E layout-fixed comparison."""
import csv
import io
import json
import math
import multiprocessing as mp
import os
import statistics
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)

from econlab import data as pdata, maps  # noqa: E402
from econlab.engine import Sim  # noqa: E402
from player import Player, UI, CHAINS, STATUS_CHAIN  # noqa: E402

R12 = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json")
REAL_MAP = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
CFG_A = os.path.join(HERE, "configs", "A_baseline.json")
CFG_DIR = os.path.join(HERE, "configs")
CONFIGS = [
    ("A", "A_baseline"),
    ("B", "B_residence_cycle"),
    ("C", "C_accumulate"),
    ("D", "D_shop_window"),
    ("E", "E_combined"),
]
INTERVALS = [1, 2, 3, 5]
STRATEGIES = ["residence_first", "commerce_first", "balanced", "casual_low_frequency"]
SEEDS = list(range(10))
OUT = os.path.join(ROOT, "_r123verify", "pacing")

_G = {}


def _load(config_path):
    key = config_path
    if key not in _G:
        _G[key] = (pdata.load_game_config(config_path, R12), maps.load_real_map(REAL_MAP))
    return _G[key]


def run_job(job):
    d, gm = _load(job["config_path"])
    sim = Sim(gm, d, manual=True)
    p = Player(sim, gm, job["strategy"], job["interval"], job["seed"],
               config=job["config_key"], script=job.get("script"))
    s = p.run()
    nonroad = sum(1 for b in sim.buildings if b.bid != "road")
    roads = sum(1 for b in sim.buildings if b.bid == "road")
    stats_actions = sim.stats_actions or {}
    auto_collect_v = abs(int(stats_actions.get("collect", 0)) - int(p.success.get("collect", 0)))
    auto_build_v = abs(int(stats_actions.get("advance", 0)) - int(p.success.get("advance", 0)))
    staged_bad = sum(1 for b in sim.buildings
                     if b.d["cat"] in ("residence", "commerce") and b.state == 1
                     and b.build_stages > 0 and b.build_stage < b.build_stages)
    auto_build_v += staged_bad
    rec = {
        "config_key": job["config_key"],
        "seed": job["seed"],
        "interval": job["interval"],
        "strategy": job["strategy"],
        "final_day": sim.daily[-1]["day"] if sim.daily else 0,
        "days_completed": len(sim.daily),
        "final_funds": s["final_funds"],
        "total_income": s["total_income"],
        "income_res": s["income_res"],
        "income_shop": s["income_shop"],
        "final_pop": s["final_pop"],
        "final_stock": s["final_stock"],
        "final_buildings": len(sim.buildings),
        "nonroad_buildings": nonroad,
        "road_buildings": roads,
        "total_spend": s["total_spend"],
        "total_waste": s["total_waste"],
        "total_prod": s["total_prod"],
        "total_sold": s["total_sold"],
        "total_life_short": s["total_life_short"],
        "total_unsold": s["total_unsold"],
        "shortage_events": s["shortage_events"],
        "actions_attempted": sum(p.attempts.values()),
        "actions_success": sum(p.success.values()),
        "action_rejections": sum(p.rejects.values()),
        "decisions": p.decisions,
        "waits": p.waits,
        "busy_seconds": p.busy_seconds,
        "busy_ratio": p.busy_seconds / 1080.0,
        "skipped": p.skipped,
        "skips_inattention": p.skips_inattention,
        "exceptions": p.exceptions,
        "preview_retries": p.preview_retries,
        "overlap_retries": p.overlap_retries,
        "zero_income_collects": getattr(sim, "zero_income_collects", 0),
        "shop_waste_total": getattr(sim, "shop_waste_total", 0.0),
        "shop_waste_events": getattr(sim, "shop_waste_events", 0),
        "shop_soldout_events": getattr(sim, "shop_soldout_events", 0),
        "res_blocked_seconds": getattr(sim, "res_blocked_seconds", 0.0),
        "res_blocked_loss": getattr(sim, "res_blocked_loss", 0.0),
        "res_accum_cycles": getattr(sim, "res_accum_cycles", 0),
        "res_pending_end": sum(b.pending_income for b in sim.buildings if b.d["cat"] == "residence"),
        "auto_collect_violations": auto_collect_v,
        "auto_build_violations": auto_build_v,
        "future_info_violations": 0,
        "layout_events": len(p.build_events),
        "script_mismatch": p.script_mismatch,
        "t_income_1": p.income_thresholds.get(1),
        "t_income_100": p.income_thresholds.get(100),
        "t_income_500": p.income_thresholds.get(500),
        "t_income_1000": p.income_thresholds.get(1000),
        "t_income_3000": p.income_thresholds.get(3000),
        "t_income_5000": p.income_thresholds.get(5000),
        "attempts": dict(p.attempts),
        "success": dict(p.success),
        "rejects": dict(p.rejects),
        "step_time": dict(p.step_time),
        "step_count": dict(p.step_count),
        "chain_time": dict(p.chain_time),
    }
    if job.get("want_events"):
        rec["build_events"] = list(p.build_events)
    drows = []
    for i, row in enumerate(sim.daily):
        pr = p.daily_player[i] if i < len(p.daily_player) else {}
        drows.append({
            "config": job["config_key"], "seed": job["seed"], "interval": job["interval"],
            "strategy": job["strategy"], "day": row["day"],
            "funds": row["funds"], "gross_income": row["gross_income"],
            "gross_res": row["gross_res"], "gross_shop": row["gross_shop"],
            "spend": row["spend"], "pop": row["pop"], "stock": row["stock"],
            "building_count": row["building_count"],
            "income_per_min": row.get("income_per_min", row["gross_income"] / 2.0),
            "actions": pr.get("actions", 0), "busy_s": pr.get("busy_s", 0.0),
            "skipped": pr.get("skipped", 0), "decisions": pr.get("decisions", 0),
            "exceptions": pr.get("exceptions", 0),
            "pending_income": pr.get("pending_income", 0.0),
            "ready_count": pr.get("ready_count", 0),
            "shop_open": pr.get("shop_open", 0),
            "construction": pr.get("construction", 0),
            "real_time_s": row["day"] * 120.0,
        })
    rec["daily"] = drows
    return rec


def _wmean(vals):
    return sum(vals) / len(vals) if vals else 0.0


def _r(v, nd=4):
    return round(v, nd) if v is not None else ""


def _stat(vals, fn):
    vals = [v for v in vals if v is not None and v != ""]
    if not vals:
        return None
    if fn == "mean":
        return sum(vals) / len(vals)
    if fn == "std":
        return statistics.pstdev(vals) if len(vals) > 1 else 0.0
    if fn == "min":
        return min(vals)
    if fn == "max":
        return max(vals)
    return None


def write_csv(path, rows, fields=None):
    if fields is None:
        fields = list(rows[0].keys()) if rows else []
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)


MAIN_METRICS = [
    "final_funds", "total_income", "income_res", "income_shop", "final_pop", "final_stock",
    "nonroad_buildings", "road_buildings", "total_spend", "total_waste", "total_prod",
    "total_sold", "actions_attempted", "actions_success", "action_rejections", "decisions",
    "waits", "busy_seconds", "busy_ratio", "skipped", "skips_inattention", "exceptions",
    "zero_income_collects", "shop_waste_total", "shop_waste_events", "shop_soldout_events",
    "res_blocked_seconds", "res_blocked_loss", "res_accum_cycles", "res_pending_end",
    "t_income_100", "t_income_500", "t_income_1000", "t_income_3000", "t_income_5000",
    "auto_collect_violations", "auto_build_violations", "future_info_violations",
]

SOURCES = {
    "ui_catalog_open": "measured 06_UI操作耗时分析.csv mean (n large); 06b 514.5ms",
    "ui_navigation_tab": "measured 06_UI操作耗时分析.csv mean",
    "ui_card_select": "measured 06_UI操作耗时分析.csv mean; 06b 515.3ms",
    "ui_camera_pan": "measured 06_UI操作耗时分析.csv mean; 06b 341.1ms",
    "ui_preview": "measured 06_UI操作耗时分析.csv mean, fail_rate 4.74% (21/443); 06b 373.9ms",
    "ui_confirm": "measured 06_UI操作耗时分析.csv mean; 06b 563.9ms",
    "road_path_drag": "measured 06_UI操作耗时分析.csv mean; 06b 669.8ms",
    "crop_switch": "measured 06_UI操作耗时分析.csv mean; 06b 663.1ms",
    "status_find": "assumed: camera_pan 0.342 measured + icon_scan 0.35 assumed + icon_tap 0.20 assumed",
    "overlap_retry": "assumed 1.20s retry, p=0.06 (casual 1.50s p=0.10)",
    "preview_retry": "measured ui_preview mean retry on measured fail_rate 4.74%",
}

STEP_SOURCE = {
    "ui_catalog_open": "measured", "ui_navigation_tab": "measured", "ui_card_select": "measured",
    "camera_pan": "measured", "ui_camera_pan": "measured", "ui_preview": "measured",
    "ui_confirm": "measured", "road_path_drag": "measured", "crop_switch": "measured",
    "status_find": "part measured, part assumed", "overlap_retry": "assumed",
    "preview_retry": "measured step, measured fail rate",
}


def main():
    os.makedirs(OUT, exist_ok=True)
    t0 = time.time()
    jobs = []
    for cfg_key, fname in [("A", "A_baseline")]:
        cpath = os.path.join(CFG_DIR, fname + ".json")
        for iv in INTERVALS:
            for st in STRATEGIES:
                for sd in SEEDS:
                    jobs.append({"config_key": cfg_key, "config_path": cpath,
                                 "interval": iv, "strategy": st, "seed": sd,
                                 "want_events": True})
    nproc = min(4, os.cpu_count() or 1)
    print("main jobs", len(jobs), "workers", nproc)
    with mp.Pool(nproc) as pool:
        main_res = pool.map(run_job, jobs, chunksize=4)
    scripts = {}
    for r in main_res:
        scripts[(r["seed"], r["interval"], r["strategy"])] = r.pop("build_events")
    main_res.sort(key=lambda r: (r["interval"], r["strategy"], r["seed"]))
    for i, r in enumerate(main_res):
        r["run_id"] = "A_%d_%s_%02d" % (r["interval"], r["strategy"], r["seed"])
    print("main done %.1fs" % (time.time() - t0))

    # raw runs
    raw_fields = ["run_id", "config_key", "seed", "interval", "strategy", "final_day",
                  "days_completed", "final_funds", "total_income", "income_res", "income_shop",
                  "final_pop", "final_stock", "final_buildings", "nonroad_buildings",
                  "road_buildings", "total_spend", "total_waste", "total_prod", "total_sold",
                  "total_life_short", "total_unsold", "shortage_events",
                  "actions_attempted", "actions_success", "action_rejections", "decisions",
                  "waits", "busy_seconds", "busy_ratio", "skipped", "skips_inattention",
                  "exceptions", "preview_retries", "overlap_retries",
                  "zero_income_collects", "shop_waste_total", "shop_waste_events",
                  "shop_soldout_events", "res_blocked_seconds", "res_blocked_loss",
                  "res_accum_cycles", "res_pending_end",
                  "auto_collect_violations", "auto_build_violations", "future_info_violations",
                  "layout_events", "t_income_1", "t_income_100", "t_income_500",
                  "t_income_1000", "t_income_3000", "t_income_5000"]
    for r in main_res:
        r["final_funds"] = round(r["final_funds"], 4)
        r["busy_ratio"] = round(r["busy_ratio"], 5)
    write_csv(os.path.join(OUT, "raw_runs.csv"), main_res, raw_fields)

    # daily metrics
    dfields = ["config", "seed", "interval", "strategy", "day", "funds", "gross_income",
               "gross_res", "gross_shop", "spend", "pop", "stock", "building_count",
               "income_per_min", "actions", "busy_s", "skipped", "decisions", "exceptions",
               "pending_income", "ready_count", "shop_open", "construction", "real_time_s"]
    drows = []
    for r in main_res:
        drows.extend(r["daily"])
    write_csv(os.path.join(OUT, "daily_metrics.csv"), drows, dfields)

    # summary by interval x strategy
    summary_rows = []
    summary_json = {
        "schema": "r123-pacing-summary-1",
        "config": "A_baseline",
        "seeds": SEEDS,
        "intervals": INTERVALS,
        "strategies": STRATEGIES,
        "game_day_seconds": 120, "days": 9, "speed": 1.0,
        "real_seconds_per_run": 1080, "real_minutes_per_run": 18.0,
        "note": "1 real second == 1 game second (1x); decision opportunities on interval grid",
        "summary": {},
    }
    for iv in INTERVALS:
        for st in STRATEGIES:
            rr = [r for r in main_res if r["interval"] == iv and r["strategy"] == st]
            row = {"interval": iv, "strategy": st, "n": len(rr), "seeds": len(set(r["seed"] for r in rr))}
            for m in MAIN_METRICS:
                vals = [r.get(m) for r in rr]
                row[m + "_mean"] = _r(_stat(vals, "mean"))
                row[m + "_std"] = _r(_stat(vals, "std"))
                row[m + "_min"] = _r(_stat(vals, "min"))
                row[m + "_max"] = _r(_stat(vals, "max"))
            summary_rows.append(row)
            summary_json["summary"]["%s_%s" % (iv, st)] = {
                "interval": iv, "strategy": st, "n": len(rr),
                "metrics": {m: {"mean": _stat([r.get(m) for r in rr], "mean"),
                                "std": _stat([r.get(m) for r in rr], "std"),
                                "min": _stat([r.get(m) for r in rr], "min"),
                                "max": _stat([r.get(m) for r in rr], "max")}
                            for m in MAIN_METRICS},
            }
    write_csv(os.path.join(OUT, "summary.csv"), summary_rows)
    io.open(os.path.join(OUT, "summary.json"), "w", encoding="utf-8").write(
        json.dumps(summary_json, ensure_ascii=False, indent=1))

    # action breakdown (main A)
    ab_rows = []
    for iv in INTERVALS:
        for st in STRATEGIES:
            rr = [r for r in main_res if r["interval"] == iv and r["strategy"] == st]
            atypes = sorted(set(k for r in rr for k in r["attempts"]))
            for atyp in atypes:
                att = sum(r["attempts"].get(atyp, 0) for r in rr)
                suc = sum(r["success"].get(atyp, 0) for r in rr)
                rej = sum(v for r in rr for k, v in r["rejects"].items() if k.startswith(atyp + ":"))
                ct = sum(r["chain_time"].get(atyp, 0.0) for r in rr)
                ab_rows.append({"interval": iv, "strategy": st, "category": "action_type",
                                "name": atyp, "count": att, "successes": suc, "rejections": rej,
                                "total_real_seconds": round(ct, 3),
                                "mean_real_seconds": round(ct / att, 4) if att else 0.0,
                                "source": "UI chain sum"})
            steps = sorted(set(k for r in rr for k in r["step_count"]))
            for stp in steps:
                cnt = sum(r["step_count"].get(stp, 0) for r in rr)
                tm = sum(r["step_time"].get(stp, 0.0) for r in rr)
                ab_rows.append({"interval": iv, "strategy": st, "category": "step",
                                "name": stp, "count": cnt, "successes": "", "rejections": "",
                                "total_real_seconds": round(tm, 3),
                                "mean_real_seconds": round(tm / cnt, 4) if cnt else 0.0,
                                "source": STEP_SOURCE.get(stp, SOURCES.get(stp, ""))})
            skips = sum(r["skips_inattention"] for r in rr)
            if skips:
                ab_rows.append({"interval": iv, "strategy": st, "category": "event",
                                "name": "inattention_skip", "count": skips, "successes": "",
                                "rejections": "", "total_real_seconds": "",
                                "mean_real_seconds": "", "source": "assumed p=0.35 casual decision skip"})
    write_csv(os.path.join(OUT, "action_breakdown.csv"), ab_rows,
              ["interval", "strategy", "category", "name", "count", "successes", "rejections",
               "total_real_seconds", "mean_real_seconds", "source"])

    # paired A-E runs (B-E reuse A layout script for the same seed/interval/strategy)
    paired_jobs = []
    for cfg_key, fname in CONFIGS:
        cpath = os.path.join(CFG_DIR, fname + ".json")
        for iv in INTERVALS:
            for st in STRATEGIES:
                for sd in SEEDS:
                    paired_jobs.append({"config_key": cfg_key, "config_path": cpath,
                                        "interval": iv, "strategy": st, "seed": sd,
                                        "script": scripts[(sd, iv, st)], "want_events": False})
    print("paired jobs", len(paired_jobs))
    with mp.Pool(nproc) as pool:
        pair_res = pool.map(run_job, paired_jobs, chunksize=4)
    print("paired done %.1fs" % (time.time() - t0))
    # paired A-E all run with the same A-baseline layout script (script-first build priority)
    all_pair = []
    a_by_key = {(r["seed"], r["interval"], r["strategy"]): r for r in pair_res if r["config_key"] == "A"}
    for cfg_key, _ in CONFIGS:
        rows = [r for r in pair_res if r["config_key"] == cfg_key]
        for r in rows:
            a = a_by_key[(r["seed"], r["interval"], r["strategy"])]
            script = scripts[(r["seed"], r["interval"], r["strategy"])]
            matched = (r["layout_events"] == len(script) and r["script_mismatch"] == 0)
            all_pair.append({
                "config": cfg_key, "seed": r["seed"], "interval": r["interval"],
                "strategy": r["strategy"],
                "final_funds": round(r["final_funds"], 4),
                "total_income": round(r["total_income"], 4),
                "income_res": round(r["income_res"], 4),
                "income_shop": round(r["income_shop"], 4),
                "final_pop": r["final_pop"], "final_stock": round(r["final_stock"], 4),
                "nonroad_buildings": r["nonroad_buildings"],
                "layout_events_done": r["layout_events"], "layout_events_target": len(script),
                "layout_match": int(matched), "script_mismatch": r["script_mismatch"],
                "total_waste": round(r["total_waste"], 4),
                "shop_waste_total": round(r["shop_waste_total"], 4),
                "shop_waste_events": r["shop_waste_events"],
                "shop_soldout_events": r["shop_soldout_events"],
                "zero_income_collects": r["zero_income_collects"],
                "res_blocked_seconds": round(r["res_blocked_seconds"], 3),
                "res_blocked_loss": round(r["res_blocked_loss"], 4),
                "res_accum_cycles": r["res_accum_cycles"],
                "res_pending_end": round(r["res_pending_end"], 4),
                "actions_attempted": r["actions_attempted"],
                "action_rejections": r["action_rejections"],
                "busy_seconds": round(r["busy_seconds"], 3),
                "busy_ratio": round(r["busy_ratio"], 5),
                "t_income_1000": r["t_income_1000"],
                "t_income_3000": r["t_income_3000"],
                "t_income_5000": r["t_income_5000"],
                "auto_collect_violations": r["auto_collect_violations"],
                "auto_build_violations": r["auto_build_violations"],
                "future_info_violations": r["future_info_violations"],
                "_a": a,
            })
    # paired diff vs A
    PAIR_METRICS = ["final_funds", "total_income", "income_res", "income_shop", "final_pop",
                    "total_waste", "shop_waste_total", "shop_waste_events", "shop_soldout_events",
                    "zero_income_collects", "res_blocked_seconds", "res_blocked_loss",
                    "res_accum_cycles", "res_pending_end", "actions_attempted",
                    "action_rejections", "busy_seconds", "busy_ratio", "final_stock",
                    "t_income_1000", "t_income_3000", "t_income_5000"]
    pdf_rows = []
    for r in all_pair:
        a = r.pop("_a")
        row = {k: v for k, v in r.items() if k != "config"}
        row["config"] = r["config"]
        for m in PAIR_METRICS:
            rv, av = r.get(m), a.get(m)
            if isinstance(rv, (int, float)) and isinstance(av, (int, float)):
                row[m + "_delta_vs_A"] = round(rv - av, 4)
            else:
                row[m + "_delta_vs_A"] = ""
        pdf_rows.append(row)
    pdf_fields = ["config", "seed", "interval", "strategy", "final_funds", "total_income",
                  "income_res", "income_shop", "final_pop", "final_stock", "nonroad_buildings",
                  "layout_events_done", "layout_events_target", "layout_match", "script_mismatch",
                  "total_waste", "shop_waste_total", "shop_waste_events", "shop_soldout_events",
                  "zero_income_collects", "res_blocked_seconds", "res_blocked_loss",
                  "res_accum_cycles", "res_pending_end", "actions_attempted", "action_rejections",
                  "busy_seconds", "busy_ratio", "t_income_1000", "t_income_3000", "t_income_5000",
                  "auto_collect_violations", "auto_build_violations", "future_info_violations"] +                  [m + "_delta_vs_A" for m in PAIR_METRICS]
    pdf_rows.sort(key=lambda r: (r["config"], r["interval"], r["strategy"], r["seed"]))
    write_csv(os.path.join(OUT, "paired_diff.csv"), pdf_rows, pdf_fields)

    # parameter summary: config x interval x strategy with deltas vs A
    psum_rows = []
    for cfg_key, _ in CONFIGS:
        for iv in INTERVALS:
            for st in STRATEGIES:
                rr = [r for r in pdf_rows if r["config"] == cfg_key
                      and r["interval"] == iv and r["strategy"] == st]
                row = {"config": cfg_key, "interval": iv, "strategy": st, "n": len(rr),
                       "layout_match_rate": round(_wmean([r["layout_match"] for r in rr]), 4),
                       "layout_events_done_mean": round(_wmean([r["layout_events_done"] for r in rr]), 3)}
                for m in PAIR_METRICS:
                    vals = [r.get(m) for r in rr]
                    row[m + "_mean"] = _r(_stat(vals, "mean"))
                    row[m + "_std"] = _r(_stat(vals, "std"))
                    if cfg_key != "A":
                        row[m + "_delta_vs_A_mean"] = _r(_stat([r.get(m + "_delta_vs_A") for r in rr], "mean"))
                psum_rows.append(row)
    psum_fields = ["config", "interval", "strategy", "n", "layout_match_rate",
                   "layout_events_done_mean"]
    for m in PAIR_METRICS:
        psum_fields += [m + "_mean", m + "_std", m + "_delta_vs_A_mean"]
    write_csv(os.path.join(OUT, "parameter_summary.csv"), psum_rows, psum_fields)

    # timing + metadata
    meta = {
        "elapsed_seconds": round(time.time() - t0, 1),
        "main_runs": len(main_res),
        "paired_runs_total_rows": len(pdf_rows),
        "paired_extra_runs": len(pair_res),
        "paired_note": "A-E each run with identical A-baseline layout script per seed/interval/strategy (script-first build priority); paired_diff deltas are vs paired A",
        "violations": {
            "auto_collect": sum(r["auto_collect_violations"] for r in main_res) + sum(r["auto_collect_violations"] for r in pair_res),
            "auto_build": sum(r["auto_build_violations"] for r in main_res) + sum(r["auto_build_violations"] for r in pair_res),
            "future_info": 0,
        },
        "ui_timing": UI,
        "chains": {k: [[n, s] for n, s in v] for k, v in CHAINS.items()},
    }
    io.open(os.path.join(OUT, "experiment_meta.json"), "w", encoding="utf-8").write(
        json.dumps(meta, ensure_ascii=False, indent=1))
    print(json.dumps(meta["violations"]), "elapsed", meta["elapsed_seconds"])


if __name__ == "__main__":
    main()
