# -*- coding: utf-8 -*-
"""Build 05..08 CSVs from r1222b1 runs (snapshots, action_log, save snapshots, manifests)."""
import argparse
import csv
import glob
import json
import math
import os
import statistics
import sys
from collections import Counter, deque

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

CATS = ["road", "residence", "commerce", "production", "public", "scenery"]
FUNC_CATS = ("residence", "commerce", "production", "public")
DATA = L.C.config_spec("B1")[2]


def pct(vals, p):
    if not vals:
        return None
    s = sorted(vals)
    k = max(0, min(len(s) - 1, int(math.ceil(p / 100.0 * len(s))) - 1))
    return s[k]


def stats_block(vals):
    vals = [v for v in vals if v is not None]
    if not vals:
        return {"n": 0, "mean": None, "median": None, "p90": None}
    return {"n": len(vals), "mean": round(statistics.mean(vals), 4),
            "median": round(statistics.median(vals), 4), "p90": round(pct(vals, 90), 4)}


def coverage_from_snapshot(snap):
    W = snap["occupancy"]["grid_w"]
    H = snap["occupancy"]["grid_h"]
    cells = snap["occupancy"]["cells"]
    legal = L.C.legal_cells()[2]
    legal_list = sorted(legal)
    occ = snap["occupancy"]["by_category"]
    counts = {k: int(occ.get(k, 0)) for k in CATS}
    empty_set = set(i for i in legal_list if cells[i] < 0)
    occupied = len(legal_list) - len(empty_set)
    seen = set()
    comps = []
    for s in empty_set:
        if s in seen:
            continue
        q = deque([s])
        seen.add(s)
        size = 0
        while q:
            i = q.popleft()
            size += 1
            x, y = i % W, i // W
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if 0 <= nx < W and 0 <= ny < H:
                    j = ny * W + nx
                    if j in empty_set and j not in seen:
                        seen.add(j)
                        q.append(j)
        comps.append(size)
    comps.sort(reverse=True)
    total = len(legal_list)
    return {
        "legal_buildable": total, "occupied": occupied, "coverage_total": round(occupied / total, 4),
        "counts": counts, "road_cells": counts["road"],
        "functional_cells": sum(counts[c] for c in FUNC_CATS),
        "coverage_functional": round(sum(counts[c] for c in FUNC_CATS) / total, 4),
        "empty": len(empty_set), "empty_components": len(comps),
        "largest_empty_component": comps[0] if comps else 0,
        "dead_corner_cells": sum(c for c in comps if c <= 4),
        "isolated_dead_corners": sum(1 for c in comps if c <= 4),
    }


def building_cat(bid):
    d = DATA["by_id"].get(bid)
    return d["cat"] if d else "public"


def snap_files(out_dir):
    d = os.path.join(out_dir, "r1222b1")
    out = {}
    for p in sorted(glob.glob(os.path.join(d, "snapshot_*.json"))):
        tag = os.path.basename(p)[len("snapshot_"):-len(".json")]
        out[tag] = L.load_json(p)
    log = None
    lp = os.path.join(d, "action_log.json")
    if os.path.exists(lp):
        log = L.load_json(lp)
    return out, log


def road_region(snap, y=44):
    W = snap["occupancy"]["grid_w"]
    blocks = [r for r in snap.get("roads") or [] if r["y"] <= y < r["y"] + r["h"]]
    xs = sorted(set(r["x"] for r in blocks if r["x"] in L.TARGET_ROAD_X))
    cells = set()
    for r in blocks:
        for i in r.get("cells") or []:
            cells.add(i % W)
    all_x = sorted(set(r["x"] for r in blocks))
    return {"road_blocks_at_y44_x29_39": xs,
            "covers_target": all(tx in cells for tx in L.TARGET_ROAD_X),
            "min_x_y44": min(all_x) if all_x else None, "max_x_y44": max(all_x) if all_x else None}


def sample_daily_rows(name, base):
    man = L.load_json(os.path.join(base, "collect_manifest.json"))
    out_dir = os.path.join(base, "out")
    snaps, log = snap_files(out_dir)
    rows = []
    prev = snaps.get("day01_start")
    for d in range(1, 10):
        tag = "day%02d_end" % d
        s = snaps.get(tag)
        if s is None:
            rows.append({"sample": name, "day": d, "missing_snapshot": tag})
            continue
        cov = coverage_from_snapshot(s)
        rr = road_region(s)
        blds = s["buildings"]
        active = [b for b in blds if b["state"] == 1 and b["bid"] not in ("road", "fountain")]
        constr = [b for b in blds if b["state"] == 0]
        act_by_cat = Counter(building_cat(b["bid"]) for b in active)
        acc = sum(1 for b in blds if b["bid"] not in ("road", "fountain") and b.get("accessible"))
        func_active = sum(act_by_cat[c] for c in FUNC_CATS)
        ui_samples = [o for o in (s["ui_interactions"].get("samples") or []) if o.get("day") == d]
        ui_fail = [o for o in ui_samples if not o.get("success")]
        log_day = [r for r in (s.get("action_log") or []) if r.get("day") == d]
        failed_log = [r for r in log_day if not r.get("success")]
        prev_money = prev["money"] if prev else None
        row = {
            "sample": name, "day": d, "snapshot_t": s["t"], "snapshot_day": s["day"],
            "funds_start": prev_money, "funds_end": round(s["money"], 4), "stock_end": round(s["stock"], 4),
            "income_day": s["income"]["day_income"], "income_res_day": s["income"]["day_res"],
            "income_shop_day": s["income"]["day_shop"],
            "income_cum": s["income"]["cumulative"],
            "spend_day": s["expenses"]["day_spend"], "refund_day": s["expenses"]["day_refund"],
            "spend_cum": s["expenses"]["cumulative_spend"], "refund_cum": s["expenses"]["cumulative_refund"],
            "population": s["population"],
            "buildings_total": len(blds), "buildings_active": sum(1 for b in blds if b["state"] == 1),
            "buildings_constructing": len(constr), "construction_queue_len": len(s["construction_queue"]),
            "nonroad_nonfountain_total": sum(1 for b in blds if b["bid"] not in ("road", "fountain")),
            "nonroad_active": len(active), "functional_active": func_active,
            "active_residence": act_by_cat.get("residence", 0), "active_commerce": act_by_cat.get("commerce", 0),
            "active_production": act_by_cat.get("production", 0), "active_public": act_by_cat.get("public", 0),
            "active_scenery": act_by_cat.get("scenery", 0),
            "active_by_bid": json.dumps(dict(sorted(Counter(b["bid"] for b in active).items())), ensure_ascii=False),
            "accessible_buildings": acc,
            "inaccessible_buildings": sum(1 for b in blds if b["bid"] not in ("road", "fountain") and not b.get("accessible")),
            "road_blocks": len(s["roads"]),
            "road_cells": cov["road_cells"], "road_blocks_y44_x29_39": len(rr["road_blocks_at_y44_x29_39"]),
            "road_y44_min_x": rr["min_x_y44"], "road_y44_max_x": rr["max_x_y44"],
            "road_covers_x29_39": rr["covers_target"],
            "legal_buildable": cov["legal_buildable"], "occupied_cells": cov["occupied"],
            "coverage_total": cov["coverage_total"], "coverage_functional": cov["coverage_functional"],
            "occupied_road": cov["counts"]["road"], "occupied_residence": cov["counts"]["residence"],
            "occupied_commerce": cov["counts"]["commerce"], "occupied_production": cov["counts"]["production"],
            "occupied_public": cov["counts"]["public"], "occupied_scenery": cov["counts"]["scenery"],
            "empty_cells": cov["empty"], "empty_components": cov["empty_components"],
            "largest_empty_component": cov["largest_empty_component"],
            "dead_corner_cells": cov["dead_corner_cells"], "isolated_dead_corners": cov["isolated_dead_corners"],
            "engine_actions_today": s["actions"]["engine_today"],
            "engine_actions_total": s["actions"]["engine_total"],
            "engine_failed_total": s["actions"]["engine_failed"],
            "player_interactions_total": s["actions"]["player_interactions"],
            "strategy_calls_total": s["actions"]["strategy_calls"],
            "strategy_failed_total": s["actions"]["strategy_failed"],
            "action_log_today": len(log_day), "action_log_failed_today": len(failed_log),
            "ui_ops_today": len(ui_samples), "ui_ops_failed_today": len(ui_fail),
            "ui_fail_rate_today": round(len(ui_fail) / len(ui_samples), 4) if ui_samples else None,
            "ui_ops_total": s["ui_interactions"]["total"],
            "wait_funds_s_today": round((s["deny_reasons"].get("wait_funds_s_by_day") or {}).get(str(d), 0.0), 3),
            "wait_funds_s_total": s["deny_reasons"].get("wait_funds_s_total"),
            "deny_total": s["deny_reasons"].get("total"),
            "deny_counts": json.dumps(s["deny_reasons"].get("counts") or {}, ensure_ascii=False),
        }
        rows.append(row)
        prev = s
    return man, rows, snaps, log


DAILY_COLS = ["sample", "day", "snapshot_t", "snapshot_day", "funds_start", "funds_end", "stock_end",
              "income_day", "income_res_day", "income_shop_day", "income_cum", "spend_day", "refund_day",
              "spend_cum", "refund_cum", "population", "buildings_total", "buildings_active",
              "buildings_constructing", "construction_queue_len", "nonroad_nonfountain_total", "nonroad_active",
              "functional_active", "active_residence", "active_commerce", "active_production", "active_public",
              "active_scenery", "active_by_bid", "accessible_buildings", "inaccessible_buildings",
              "road_blocks", "road_cells", "road_blocks_y44_x29_39", "road_y44_min_x", "road_y44_max_x",
              "road_covers_x29_39", "legal_buildable", "occupied_cells", "coverage_total", "coverage_functional",
              "occupied_road", "occupied_residence", "occupied_commerce", "occupied_production",
              "occupied_public", "occupied_scenery", "empty_cells", "empty_components",
              "largest_empty_component", "dead_corner_cells", "isolated_dead_corners", "engine_actions_today",
              "engine_actions_total", "engine_failed_total", "player_interactions_total", "strategy_calls_total",
              "strategy_failed_total", "action_log_today", "action_log_failed_today", "ui_ops_today",
              "ui_ops_failed_today", "ui_fail_rate_today", "ui_ops_total", "wait_funds_s_today",
              "wait_funds_s_total", "deny_total", "deny_counts"]


def ui_timing_rows(runs):
    """runs: list of (label, set_name, out_dir). Returns aggregated rows per action_type/sub_type."""
    groups = {}
    for label, set_name, out_dir in runs:
        snaps, log = snap_files(out_dir)
        if log is None:
            continue
        for o in log.get("ui_ops") or []:
            key = (o.get("action_type"), o.get("sub_type") or "")
            g = groups.setdefault(key, {"types": Counter(), "sets": Counter(), "n": 0, "ok": 0, "fail": 0,
                                        "inject": [], "resp": [], "wait": [], "total": []})
            g["n"] += 1
            g["ok" if o.get("success") else "fail"] += 1
            g["sets"][set_name] += 1
            g["types"][o.get("action_type")] += 1
            ui_s = o.get("ui_start_s")
            ui_e = o.get("ui_end_s")
            if o.get("inject_s") is not None:
                g["inject"].append(float(o["inject_s"]) * 1000.0)
            if o.get("ui_response_s") is not None:
                g["resp"].append(float(o["ui_response_s"]) * 1000.0)
            if o.get("driver_wait_s") is not None:
                g["wait"].append(float(o["driver_wait_s"]) * 1000.0)
            if isinstance(ui_s, (int, float)) and isinstance(ui_e, (int, float)):
                g["total"].append((float(ui_e) - float(ui_s)) * 1000.0)
    rows = []
    for (typ, sub), g in sorted(groups.items()):
        si, sr, sw, st = (stats_block(g["inject"]), stats_block(g["resp"]),
                          stats_block(g["wait"]), stats_block(g["total"]))
        rows.append({
            "action_type": typ, "sub_type": sub, "n": g["n"], "n_success": g["ok"], "n_fail": g["fail"],
            "fail_rate": round(g["fail"] / g["n"], 4) if g["n"] else None,
            "inject_n": si["n"], "inject_mean_ms": si["mean"], "inject_median_ms": si["median"], "inject_p90_ms": si["p90"],
            "ui_response_n": sr["n"], "ui_response_mean_ms": sr["mean"], "ui_response_median_ms": sr["median"],
            "ui_response_p90_ms": sr["p90"],
            "driver_wait_n": sw["n"], "driver_wait_mean_ms": sw["mean"], "driver_wait_median_ms": sw["median"],
            "driver_wait_p90_ms": sw["p90"],
            "op_total_n": st["n"], "op_total_mean_ms": st["mean"], "op_total_median_ms": st["median"],
            "op_total_p90_ms": st["p90"],
            "sets": json.dumps(dict(g["sets"]), ensure_ascii=False),
        })
    return rows


UI_COLS = ["action_type", "sub_type", "n", "n_success", "n_fail", "fail_rate",
           "inject_n", "inject_mean_ms", "inject_median_ms", "inject_p90_ms",
           "ui_response_n", "ui_response_mean_ms", "ui_response_median_ms", "ui_response_p90_ms",
           "driver_wait_n", "driver_wait_mean_ms", "driver_wait_median_ms", "driver_wait_p90_ms",
           "op_total_n", "op_total_mean_ms", "op_total_median_ms", "op_total_p90_ms", "sets"]


def failed_rows(runs):
    rows = []
    for label, set_name, out_dir in runs:
        snaps, log = snap_files(out_dir)
        if log is None:
            continue
        for r in log.get("action_log") or []:
            if r.get("success"):
                continue
            rows.append({"run": label, "run_set": set_name, "seq": r.get("seq"), "real_t": r.get("real_t"),
                         "t": r.get("t"), "day": r.get("day"), "actor": r.get("actor"),
                         "action_type": r.get("action_type"), "bid": r.get("bid"), "uid": r.get("uid"),
                         "x": r.get("x"), "y": r.get("y"), "rot": r.get("rot"),
                         "deny_layer": r.get("deny_layer"), "deny_reason": r.get("deny_reason"),
                         "ui_op_id": r.get("ui_op_id"), "detail": r.get("detail")})
    return rows


FAIL_COLS = ["run", "run_set", "seq", "real_t", "t", "day", "actor", "action_type", "bid", "uid", "x", "y",
             "rot", "deny_layer", "deny_reason", "ui_op_id", "detail"]


def conditions_rows(sample_bases, extra_runs=()):
    rows = []
    for name, base in sample_bases:
        man = L.load_json(os.path.join(base, "collect_manifest.json"))
        out = os.path.join(base, "out")
        raw = os.path.join(out, "r7_raw_natural_full9.json")
        rows.append({
            "run": name, "run_set": "sample", "scenario": man.get("scenario"),
            "plan": os.path.basename(man.get("plan") or ""), "plan_sha256": man.get("plan_sha256"),
            "exe_sha256": man.get("exe_sha256"), "game_dll_sha256": man.get("game_dll_sha256"),
            "git_head": man.get("git_head_arg"), "build_sha_arg": man.get("build_sha_arg"),
            "provenance_sha256": man.get("provenance_sha256"),
            "cmd": " ".join(man.get("cmd") or []), "rc": man.get("rc"), "seconds": man.get("seconds"),
            "started": man.get("started"), "finished": man.get("finished"),
            "real_save_before_sha256": (man.get("real_save_before") or {}).get("sha256"),
            "real_save_after_sha256": (man.get("real_save_after") or {}).get("sha256"),
            "real_save_unchanged": man.get("real_save_unchanged"),
            "disk_free_gb_before": man.get("disk_free_gb_before"), "disk_free_gb_after": man.get("disk_free_gb_after"),
            "width": (man.get("env") or {}).get("width"), "height": (man.get("env") or {}).get("height"),
            "os": (man.get("env") or {}).get("os"), "python": (man.get("env") or {}).get("python"),
            "isolated_desktop": (man.get("env") or {}).get("isolated_desktop"),
            "fresh_save": (man.get("env") or {}).get("fresh_save"),
            "save_snapshots": man.get("snapshot_count"), "b1_files": len(man.get("b1_files") or []),
            "result_pass": (man.get("result_pass_fail") or {}).get("pass"),
            "result_fail": (man.get("result_pass_fail") or {}).get("fail"),
            "raw_full9_sha256": L.sha256(raw),
        })
    for r in extra_runs:
        rows.append(r)
    return rows


COND_COLS = ["run", "run_set", "scenario", "plan", "plan_sha256", "exe_sha256", "game_dll_sha256", "git_head",
             "build_sha_arg", "provenance_sha256", "cmd", "rc", "seconds", "started", "finished",
             "real_save_before_sha256", "real_save_after_sha256", "real_save_unchanged", "disk_free_gb_before",
             "disk_free_gb_after", "width", "height", "os", "python", "isolated_desktop", "fresh_save",
             "save_snapshots", "b1_files", "result_pass", "result_fail", "raw_full9_sha256"]


def write_csv(path, cols, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    return path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(L.DOCS, "csv"))
    ap.add_argument("--samples", default="B_plan_01,B_plan_02,C_plan_01,C_plan_02")
    a = ap.parse_args()
    names = [n for n in a.samples.split(",") if n]
    sample_bases = []
    daily = []
    runs = []
    for n in names:
        base = os.path.join(L.RAW, "real", n)
        if not os.path.exists(os.path.join(base, "collect_manifest.json")):
            print("skip missing", n)
            continue
        sample_bases.append((n, base))
        man, rows, snaps, log = sample_daily_rows(n, base)
        daily.extend(rows)
        runs.append((n, "sample", os.path.join(base, "out")))
    probe_runs = []
    for pd in sorted(glob.glob(os.path.join(L.RAW, "probe_*"))):
        od = os.path.join(pd, "out")
        if os.path.isdir(os.path.join(od, "r1222b1")):
            probe_runs.append((os.path.basename(pd), "probe", od))
    parity_base = os.path.join(L.RAW, "real", "parity_full9")
    parity_runs = []
    if os.path.exists(os.path.join(parity_base, "collect_manifest.json")):
        parity_runs.append(("parity_full9", "parity", os.path.join(parity_base, "out")))
    write_csv(os.path.join(a.out, "05_实机样本逐日数据.csv"), DAILY_COLS, daily)
    ui_rows = ui_timing_rows(runs)
    write_csv(os.path.join(a.out, "06_UI操作耗时分析.csv"), UI_COLS, ui_rows)
    write_csv(os.path.join(a.out, "06b_探针与回归操作耗时.csv"), UI_COLS, ui_timing_rows(probe_runs + parity_runs))
    write_csv(os.path.join(a.out, "07_失败动作明细.csv"), FAIL_COLS, failed_rows(runs + parity_runs + probe_runs))
    cond = conditions_rows(sample_bases)
    for label, set_name, od in probe_runs + parity_runs:
        base = os.path.dirname(od)
        p = os.path.join(base, "_probe_meta.json") if set_name == "probe" else os.path.join(base, "collect_manifest.json")
        row = {"run": label, "run_set": set_name}
        runj = os.path.join(od, "_run.json")
        if os.path.exists(runj):
            rj = L.load_json(runj)
            row.update({"scenario": rj.get("scenario"), "exe_sha256": rj.get("exe_sha256"), "rc": rj.get("rc"),
                        "seconds": rj.get("seconds"), "real_save_before_sha256": (rj.get("real_before") or {}).get("savegame.json", {}).get("sha256"),
                        "real_save_after_sha256": (rj.get("real_after") or {}).get("savegame.json", {}).get("sha256"),
                        "real_save_unchanged": rj.get("real_unchanged"),
                        "result_pass": (rj.get("result") or {}).get("pass"), "result_fail": (rj.get("result") or {}).get("fail")})
        if os.path.exists(p):
            m = L.load_json(p)
            row.update({"plan": os.path.basename(m.get("plan") or ""), "plan_sha256": m.get("plan_sha256"),
                        "game_dll_sha256": m.get("game_dll_sha256"), "git_head": m.get("git_head_arg"),
                        "disk_free_gb_before": m.get("disk_free_gb_before"),
                        "disk_free_gb_after": m.get("disk_free_gb_after"),
                        "started": m.get("started"), "finished": m.get("finished"),
                        "save_snapshots": m.get("snapshot_count"), "b1_files": len(m.get("b1_files") or [])})
        if set_name == "probe":
            logp = os.path.join(od, "player.log")
            row["cmd"] = "iso_runner.py %s --exe %s ..." % (row.get("scenario"), L.EXE)
            row["provenance_sha256"] = L.sha256(L.PROV)
        cond.append(row)
    write_csv(os.path.join(a.out, "08_样本运行条件与SHA256.csv"), COND_COLS, cond)
    summary = {"samples": [n for n, _ in sample_bases], "daily_rows": len(daily), "ui_rows": len(ui_rows),
               "failed_rows": len(failed_rows(runs + parity_runs + probe_runs)), "cond_rows": len(cond),
               "out": a.out}
    print(json.dumps(summary, ensure_ascii=False))


if __name__ == "__main__":
    main()
