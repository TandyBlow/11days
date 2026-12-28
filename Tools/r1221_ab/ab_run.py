# -*- coding: utf-8 -*-
"""R12.2.1 A/B experiment runner: frozen arms, paired seeds, full daily snapshots and layout hashes."""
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
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
R1221 = os.path.join(TOOLS, "r1221")
for _p in (R1221, os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r1201lib import common as C  # noqa: E402
from r120lib import baseline, policies  # noqa: E402
from r1221lib import metrics, overrides, strategies  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r1221_ab")
RAW = os.path.join(OUT, "raw")
SMOKE = os.path.join(OUT, "smoke")
CONFIG_DIR = os.path.join(R1221, "config")
ARMS_PATH = os.path.join(CONFIG_DIR, "arms.json")
SEEDS_PATH = os.path.join(CONFIG_DIR, "seeds.json")
CAL_RAW = os.path.join(ROOT, "docs", "r1221", "raw", "calibration_runs.json")
SMOKE_RAW = os.path.join(ROOT, "docs", "r1221", "raw", "smoke_runs.json")

# R12.2.1 frozen file hashes (docs/r1221/raw/strategy_freeze.json); checked before every run.
FROZEN_SHA = {
    "Tools/r1221/config/seeds.json": "b21eda4fab18b8eda71bef78ddd769ec4b37f8eac21ab98f6edac031ee4559f2",
    "Tools/r1221/config/arms.json": "7263c16d29ed57578f4afcf2ec1960a95db83cd1d9e8ce0a0854be0b8ab5a8e1",
    "Tools/r1221/config/probes.json": "668c80f87cf3ee63f909f9b121e4d5c9bce2b61338f3936cbc57602404f12263",
    "Tools/r1221/config/strategy_definitions.md": "928d5664d975e9bb6b3d4cae78c0811865c28d74bfaf09f418936982f9454f45",
    "Tools/r1221/config/road_skeleton_450.json": "f27c5efce084760bd79dd58a3f389db2bcf23eeddf2ec1c6f683823b6a3c67df",
    "Tools/r120/config/road_skeleton.json": "67fd5dbd2835c1c20dc71095d30143a7b1eabe2fe7e174d6fac696c9e6c178e0",
    "Tools/r1221/r1221lib/strategies.py": "fd3292afb097e8393aa39dcfb15d5d1c1423507a727ee88bba13e02c76bf8c57",
    "Tools/r1221/r1221lib/overrides.py": "740ca2cb9d771ac1b92614325e844e18e53fb923a4c86618150a6ca861999dcf",
}

FORMAL_BASE = overrides.formal_policy_data()
FORMAL_BY_ID = FORMAL_BASE["by_id"]
MAP = baseline.load_map()
_CTX_CACHE = {}


def ensure_dirs():
    for d in (OUT, RAW, SMOKE):
        os.makedirs(d, exist_ok=True)


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def verify_frozen():
    bad = []
    for rel, expected in FROZEN_SHA.items():
        p = os.path.join(ROOT, rel)
        actual = sha256_file(p) if os.path.exists(p) else "MISSING"
        if actual != expected:
            bad.append({"file": rel, "expected": expected, "actual": actual})
    if bad:
        raise RuntimeError("frozen R12.2.1 files changed: " + json.dumps(bad, ensure_ascii=False))
    return dict(FROZEN_SHA)


def action_limit(ov):
    if ov.get("daily_action_cap") is not None:
        return int(ov["daily_action_cap"])
    interval = float(ov.get("order_interval", 5.0))
    return int(math.floor(119.0 / interval + 1e-9)) + 1


def _ctx_key(ov):
    return json.dumps(ov or {}, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def _get_context(ov):
    key = _ctx_key(ov)
    ent = _CTX_CACHE.get(key)
    if ent is None:
        sim_data, policy_data, info = overrides.build_context(ov)
        skel_mode = (ov or {}).get("skeleton", "base")
        blocks, parents = overrides.load_skeleton(skel_mode)
        ent = {
            "sim_data": sim_data,
            "slots": policies._CACHE["slots"],
            "data": policy_data,
            "blocks": blocks,
            "parents": parents,
            "skeleton_blocks": int(info["skeleton_blocks"]),
        }
        if len(_CTX_CACHE) >= 2:
            _CTX_CACHE.clear()
        _CTX_CACHE[key] = ent
    else:
        policies._CACHE["skel"] = (ent["blocks"], ent["parents"])
        policies._CACHE["slots"] = ent["slots"]
        policies._CACHE["data"] = ent["data"]
    return copy.deepcopy(ent["sim_data"]), ent["skeleton_blocks"]


def _snapshot(sim, daily_row):
    cov = metrics.coverage_detail(sim)
    counts = Counter(b.bid for b in sim.buildings
                     if not b.is_road and b.bid != "fountain" and b.state == 1)
    return {
        "day": daily_row.get("day"),
        "funds": daily_row.get("funds"),
        "gross_income": daily_row.get("gross_income"),
        "spend": daily_row.get("spend"),
        "net_cash": daily_row.get("net_cash"),
        "pop": daily_row.get("pop"),
        "actions": daily_row.get("actions"),
        "building_count": daily_row.get("building_count"),
        "nonroad": int(sum(counts.values())),
        "coverage_total": cov["coverage_total"],
        "occupied": cov["occupied"],
        "empty": cov["empty"],
        "empty_components": cov["empty_components"],
        "largest_empty_component": cov["largest_empty_component"],
        "dead_corner_cells": cov["dead_corner_cells"],
        "category_cells": {k: cov["counts"].get(k, 0)
                           for k in ("road", "residence", "commerce", "production", "public", "scenery")},
        "coverage_by_cat": dict(cov["coverage_by_cat"]),
        "districts": cov["districts"],
        "counts": dict(counts),
    }


def validate_layout(layout, sim):
    W, H = sim.w, sim.h
    errs = []
    uids = set()
    cells = {}
    overlaps = 0
    for row in layout:
        uid, bid, x, y, w, h, state = row
        if uid in uids:
            errs.append("duplicate_uid=%s" % uid)
        uids.add(uid)
        if x < 0 or y < 0 or x + w > W or y + h > H:
            errs.append("out_of_bounds=%s" % uid)
            continue
        for yy in range(y, y + h):
            base = yy * W
            for xx in range(x, x + w):
                k = base + xx
                if k in cells:
                    overlaps += 1
                else:
                    cells[k] = uid
    if overlaps:
        errs.append("overlap_cells=%d" % overlaps)
    if len(layout) != len(sim.buildings):
        errs.append("layout_count=%d!=sim=%d" % (len(layout), len(sim.buildings)))
    return {"valid": not errs, "errors": errs[:10], "overlap_cells": overlaps}


def rotated_placements(layout):
    n = 0
    for uid, bid, x, y, w, h, state in layout:
        d = FORMAL_BY_ID.get(bid)
        if not d:
            continue
        w0, h0 = int(d["w"]), int(d["h"])
        if w0 != h0 and int(w) == h0 and int(h) == w0:
            n += 1
    return n


def run_job(job):
    t0 = time.time()
    ov = copy.deepcopy(job.get("overrides") or {})
    try:
        sim_data, skeleton_blocks = _get_context(ov)
        sim = C.make_sim(config="B1", data=sim_data, flags=None, params=None)
        tutorial_actions = int(sim.actions)
        st = strategies.make_strategy(job["strategy"], int(job["seed"]), arm_overrides=ov)
        st.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        daily_snapshots = []
        seen = 0
        while sim.t < total:
            sim._tick(st)
            if len(sim.daily) > seen:
                for row in sim.daily[seen:]:
                    daily_snapshots.append(_snapshot(sim, row))
                seen = len(sim.daily)
        sim._finalize_game()
        if len(sim.daily) > seen:
            for row in sim.daily[seen:]:
                daily_snapshots.append(_snapshot(sim, row))
        row = C.summarize(sim, st, t0)
        cov = metrics.coverage_detail(sim)
        am = metrics.arm_metrics(sim, cov)
        row.pop("daily", None)
        layout = [[b.uid, b.bid, int(b.x), int(b.y), int(b.w), int(b.h), int(b.state)]
                  for b in sim.buildings]
        layout_json = json.dumps(layout, ensure_ascii=False, separators=(",", ":"))
        actions = [d.get("actions", 0) for d in daily_snapshots]
        daily_limit = action_limit(ov)
        row.update({
            "kind": job.get("kind", "arm"),
            "group": job.get("group"),
            "arm_id": job.get("arm_id"),
            "strategy": job["strategy"],
            "seed": int(job["seed"]),
            "split": job.get("split"),
            "overrides": ov,
            "coverage_detail": cov,
            "coverage_total": cov["coverage_total"],
            "counts": dict(Counter(b.bid for b in sim.buildings
                                   if not b.is_road and b.bid != "fountain" and b.state == 1)),
            "road_cells": cov["counts"].get("road", 0),
            "arm_metrics": am,
            "skeleton_blocks": skeleton_blocks,
            "daily": daily_snapshots,
            "daily_actions": actions,
            "zero_action_days": int(sum(1 for a in actions if a == 0)),
            "min_daily_actions": int(min(actions)) if actions else 0,
            "max_daily_actions": int(max(actions)) if actions else 0,
            "daily_action_limit": int(daily_limit),
            "tutorial_actions": tutorial_actions,
            "layout": layout,
            "layout_sha256": hashlib.sha256(layout_json.encode("utf-8")).hexdigest(),
            "layout_check": validate_layout(layout, sim),
            "rotated_placements": int(rotated_placements(layout)),
            "runtime_s": round(time.time() - t0, 2),
        })
        return row
    except Exception as e:
        return {
            "kind": job.get("kind", "arm"), "group": job.get("group"),
            "arm_id": job.get("arm_id"), "strategy": job.get("strategy"),
            "seed": job.get("seed"), "split": job.get("split"),
            "overrides": ov, "error": str(e), "trace": traceback.format_exc()[-1500:],
        }


def _job_key(j):
    return (str(j.get("arm_id")), int(j.get("seed")))


def load_jsonl_done(path):
    done = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if not line:
                    continue
                try:
                    r = json.loads(line)
                except Exception:
                    continue
                if "arm_id" in r and "seed" in r:
                    done[(str(r["arm_id"]), int(r["seed"]))] = r
    return done


def run_jobs(jobs, jsonl_path, json_path, workers=8, log_every=10):
    ensure_dirs()
    os.makedirs(os.path.dirname(jsonl_path), exist_ok=True)
    done = load_jsonl_done(jsonl_path)
    todo = [j for j in jobs if _job_key(j) not in done]
    print("jobs=%d done=%d todo=%d workers=%d" % (len(jobs), len(done), len(todo), workers), flush=True)
    t0 = time.time()
    if todo:
        with open(jsonl_path, "a", encoding="utf-8") as jf:
            if workers <= 1 or len(todo) == 1:
                it = (run_job(j) for j in todo)
                pool = None
            else:
                pool = Pool(processes=min(workers, len(todo)))
                it = pool.imap_unordered(run_job, todo, chunksize=1)
            for i, r in enumerate(it, 1):
                done[_job_key(r)] = r
                jf.write(json.dumps(r, ensure_ascii=False, default=str) + "\n")
                jf.flush()
                if log_every and (i % log_every == 0 or i == len(todo)):
                    print("[run] %d/%d %.1fs" % (i, len(todo), time.time() - t0), flush=True)
            if pool is not None:
                pool.close()
                pool.join()
    rows = [done[_job_key(j)] for j in jobs if _job_key(j) in done]
    with open(json_path, "w", encoding="utf-8") as f:
        json.dump(rows, f, ensure_ascii=False, default=str)
    errs = [r for r in rows if r.get("error")]
    print("done %d rows (%d errors) %.1fs -> %s" % (len(rows), len(errs), time.time() - t0, json_path), flush=True)
    for r in errs[:5]:
        print("ERR", r.get("arm_id"), r.get("seed"), r.get("error"), flush=True)
    return rows


def load_arms():
    cfg = load_json(ARMS_PATH)
    groups = {g["id"]: g for g in cfg["groups"]}
    return cfg, groups


def load_primary_seeds():
    p = load_json(SEEDS_PATH)["primary"]
    out = []
    for split in ("train", "valid", "holdout"):
        for sd in p[split]:
            out.append((int(sd), split))
    return out


def control_jobs():
    return [{"kind": "control", "group": "baseline", "arm_id": "baseline_balanced",
             "strategy": "balanced", "seed": sd, "split": split, "overrides": {}}
            for sd, split in load_primary_seeds()]


def group_jobs(gid):
    cfg, groups = load_arms()
    g = groups[gid]
    return [{"kind": "arm", "group": gid, "arm_id": arm["id"], "strategy": g["strategy"],
             "seed": sd, "split": split, "overrides": arm["overrides"]}
            for arm in g["arms"] for sd, split in load_primary_seeds()]


def smoke_jobs():
    cfg, groups = load_arms()
    jobs = [{"kind": "control", "group": "baseline", "arm_id": "baseline_balanced",
             "strategy": "balanced", "seed": 1101, "split": "smoke", "overrides": {}}]
    for gid in ("A", "B"):
        g = groups[gid]
        for arm in g["arms"]:
            jobs.append({"kind": "arm", "group": gid, "arm_id": arm["id"],
                         "strategy": g["strategy"], "seed": 1101, "split": "smoke",
                         "overrides": arm["overrides"]})
    return jobs


def _close(a, b, tol=1e-6):
    if isinstance(a, bool) or isinstance(b, bool):
        return a == b
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        if math.isnan(float(a)) and math.isnan(float(b)):
            return True
        return abs(float(a) - float(b)) <= tol * max(1.0, abs(float(a)), abs(float(b)))
    return a == b


def _compare_fields(ours, ref, keys, tol=1e-6):
    diffs = []
    for k in keys:
        a = ours.get(k)
        b = ref.get(k)
        if isinstance(a, list) and isinstance(b, list):
            if len(a) != len(b):
                diffs.append("%s.len %s!=%s" % (k, len(a), len(b)))
            else:
                for i, (x, y) in enumerate(zip(a, b)):
                    if isinstance(x, dict) and isinstance(y, dict):
                        for kk in sorted(set(x) | set(y)):
                            if kk in ("districts",):
                                continue
                            if not _close(x.get(kk), y.get(kk), tol):
                                diffs.append("%s[%d].%s" % (k, i, kk))
                                break
                    elif not _close(x, y, tol):
                        diffs.append("%s[%d]" % (k, i))
                    if diffs:
                        break
        elif isinstance(a, dict) and isinstance(b, dict):
            for kk in sorted(set(a) | set(b)):
                if not _close(a.get(kk), b.get(kk), tol):
                    diffs.append("%s.%s" % (k, kk))
        elif not _close(a, b, tol):
            diffs.append(k)
        if len(diffs) >= 6:
            break
    return diffs


def smoke_check(rows):
    cfg, groups = load_arms()
    by_id = {r["arm_id"]: r for r in rows}
    ctrl = by_id.get("baseline_balanced")
    cal = None
    if os.path.exists(CAL_RAW):
        for r in load_json(CAL_RAW):
            if r.get("strategy") == "balanced" and int(r.get("seed", 0)) == 1101 and not r.get("terrain"):
                cal = r
                break
    keys = ["coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings",
            "actions", "failed_actions", "policy_fails", "road_cells", "counts", "richness",
            "total_income", "total_spend", "moves", "layout"]
    ctrl_diffs = _compare_fields(ctrl or {}, cal or {}, keys) if (ctrl and cal) else ["no_calibration_ref"]
    # calibration daily is compact; compare common fields
    if ctrl and cal and len(ctrl.get("daily", [])) == len(cal.get("daily", [])):
        for i, (d1, d2) in enumerate(zip(ctrl["daily"], cal["daily"])):
            for k in ("day", "funds", "gross_income", "spend", "pop", "actions", "building_count"):
                if not _close(d1.get(k), d2.get(k)):
                    ctrl_diffs.append("daily[%d].%s" % (i, k))
                    break
            if ctrl_diffs:
                break
    out = []
    ctrl_cov = (ctrl or {}).get("coverage_total")
    ctrl_funds = (ctrl or {}).get("final_funds")
    for j in smoke_jobs():
        r = by_id.get(j["arm_id"])
        if r is None:
            out.append({"arm_id": j["arm_id"], "group": j["group"], "seed": j["seed"],
                        "error": "missing", "hard_fail": True})
            continue
        if r.get("error"):
            out.append({"arm_id": j["arm_id"], "group": j["group"], "seed": j["seed"],
                        "error": r.get("error"), "hard_fail": True})
            continue
        actions = r.get("daily_actions") or []
        tut = int(r.get("tutorial_actions", 0))
        strat_actions = [a - (tut if i == 0 else 0) for i, a in enumerate(actions)]
        lim = int(r.get("daily_action_limit", 999))
        cap_v = [a for a in strat_actions if a > lim]
        lc = r.get("layout_check") or {}
        hard = []
        warn = []
        if len(r.get("daily", [])) != 9:
            hard.append("daily_len")
        if r.get("failed_actions", 0) > 0:
            hard.append("failed_actions")
        sat = (r.get("policy_fails", 0) > 0 and r.get("failed_actions", 0) == 0 and bool(lc.get("valid")))
        if r.get("zero_action_days", 0) > 0:
            if sat:
                warn.append("zero_action_day(saturation)")
            else:
                hard.append("zero_action_day")
        if r.get("final_funds", 0) < 1000:
            hard.append("funds<1000")
        if min((d.get("funds", -1) for d in r.get("daily", [])), default=0) < 0:
            hard.append("negative_funds")
        if cap_v:
            hard.append("cap_violation")
        expected_skel = 450 if j["arm_id"] == "B1_skeleton_450" else 300
        if int(r.get("skeleton_blocks", -1)) != expected_skel:
            hard.append("skeleton")
        if not lc.get("valid"):
            hard.append("layout")
        row = {
            "arm_id": j["arm_id"], "group": j["group"], "seed": j["seed"],
            "error": r.get("error", ""), "coverage_total": round(r.get("coverage_total", 0), 4),
            "final_funds": round(r.get("final_funds", 0), 2), "final_pop": r.get("final_pop"),
            "final_nonroad": r.get("final_nonroad"), "final_buildings": r.get("final_buildings"),
            "actions": r.get("actions"), "failed_actions": r.get("failed_actions"),
            "policy_fails": r.get("policy_fails"),
            "zero_action_days": r.get("zero_action_days"),
            "min_daily_actions": r.get("min_daily_actions"),
            "daily_action_limit": lim,
            "cap_violations": len(cap_v), "skeleton_blocks": r.get("skeleton_blocks"),
            "layout_valid": bool(lc.get("valid")),
            "rotated_placements": r.get("rotated_placements"),
            "delta_coverage_vs_control": round(r.get("coverage_total", 0) - ctrl_cov, 4) if ctrl_cov is not None else "",
            "delta_funds_vs_control": round(r.get("final_funds", 0) - ctrl_funds, 2) if ctrl_funds is not None else "",
            "hard_fail": bool(hard),
            "hard_reasons": "; ".join(hard),
            "warnings": "; ".join(warn),
            "control_match": ("; ".join(ctrl_diffs[:6]) if j["arm_id"] == "baseline_balanced" else ""),
        }
        if j["arm_id"] == "baseline_balanced" and ctrl_diffs:
            row["hard_fail"] = True
            row["hard_reasons"] = (row["hard_reasons"] + "; control_mismatch").strip("; ")
        out.append(row)
    return out


def write_csv(path, rows):
    if not rows:
        open(path, "w", encoding="utf-8-sig").write("")
        return
    cols = []
    for r in rows:
        for k in r:
            if k not in cols and not isinstance(r[k], (dict, list)):
                cols.append(k)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in cols})


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stage", choices=["smoke", "control", "a", "b", "verify-frozen"], required=True)
    ap.add_argument("--workers", type=int, default=8)
    args = ap.parse_args()
    ensure_dirs()
    verify_frozen()
    if args.stage == "verify-frozen":
        print("frozen files OK:", len(FROZEN_SHA))
        return
    if args.stage == "smoke":
        rows = run_jobs(smoke_jobs(), os.path.join(SMOKE, "smoke_runs.jsonl"),
                        os.path.join(SMOKE, "smoke_runs.json"), workers=args.workers, log_every=5)
        chk = smoke_check(rows)
        write_csv(os.path.join(SMOKE, "smoke_check.csv"), chk)
        for r in chk:
            print("SMOKE %-28s %-4s cov=%-7s funds=%-9s pop=%-4s nonroad=%-4s act=%-4s pf=%-4s zero=%s capV=%s skel=%s rot=%-3s layout=%s hard=%s warn=%s %s" % (
                r["arm_id"], r["group"], r.get("coverage_total", ""), r.get("final_funds", ""),
                r.get("final_pop", ""), r.get("final_nonroad", ""), r.get("actions", ""),
                r.get("policy_fails", ""), r.get("zero_action_days", ""), r.get("cap_violations", ""),
                r.get("skeleton_blocks", ""), r.get("rotated_placements", ""),
                r.get("layout_valid", ""), r.get("hard_fail", ""), r.get("warnings", ""), r.get("hard_reasons", "")))
        hard = [r for r in chk if r.get("hard_fail")]
        print("SMOKE RESULT: %d rows, %d hard_fail" % (len(chk), len(hard)))
        if hard:
            sys.exit(3)
        return
    if args.stage == "control":
        run_jobs(control_jobs(), os.path.join(RAW, "control_runs.jsonl"),
                 os.path.join(RAW, "control_runs.json"), workers=args.workers, log_every=5)
    elif args.stage == "a":
        run_jobs(group_jobs("A"), os.path.join(RAW, "a_runs.jsonl"),
                 os.path.join(RAW, "a_runs.json"), workers=args.workers, log_every=10)
    elif args.stage == "b":
        run_jobs(group_jobs("B"), os.path.join(RAW, "b_runs.jsonl"),
                 os.path.join(RAW, "b_runs.json"), workers=args.workers, log_every=10)


if __name__ == "__main__":
    main()
