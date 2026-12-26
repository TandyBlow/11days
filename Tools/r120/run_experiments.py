# -*- coding: utf-8 -*-
"""R12.0 unified entry: quick smoke or full experiment run with checkpoint/resume."""
import argparse
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from r120lib import experiments as ex  # noqa: E402
from r120lib import config as C  # noqa: E402


PHASES = ["baseline_plans", "m2", "m3", "m4", "m5", "skill", "freq", "daily", "fixed",
          "m3paired", "m1", "ablation", "search"]


def set_out(base):
    ex.OUT = base
    ex.RES = os.path.join(base, "results")
    ex.CKPT = os.path.join(base, "checkpoints")
    os.makedirs(ex.RES, exist_ok=True)
    os.makedirs(ex.CKPT, exist_ok=True)


def build_jobs(phase, quick=False):
    if phase == "ablation":
        return ex.phase_ablation()[:(40 if quick else None)]
    if phase == "m1":
        return ex.phase_m1()[:(30 if quick else None)]
    if phase == "m2":
        return ex.phase_m2()[:(30 if quick else None)]
    if phase == "m3":
        return ex.phase_m3()[:(15 if quick else None)]
    if phase == "m3paired":
        return ex.phase_m3paired()[:(16 if quick else None)]
    if phase == "m4":
        return ex.phase_m4()[:(30 if quick else None)]
    if phase == "m5":
        return ex.phase_m5()[:(12 if quick else None)]
    if phase == "skill":
        return ex.phase_skill()[:(12 if quick else None)]
    if phase == "freq":
        return ex.phase_freq()[:(12 if quick else None)]
    if phase == "daily":
        return ex.phase_daily()[:(12 if quick else None)]
    if phase == "fixed":
        return ex.phase_fixed()
    if phase == "search":
        jobs = ex.phase_search()
        return jobs[:(2 if quick else None)]
    if phase == "baseline_plans":
        jobs = []
        for p in ex.baseline.R1162B_STRATS:
            jobs.append({"kind": "fixed_plan", "phase": "baseline_plans", "config": "baseline",
                         "flags": {}, "params": {}, "plan": p, "seed": 1101})
        return jobs
    return []


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--quick", action="store_true")
    ap.add_argument("--phases", default=",".join(PHASES))
    ap.add_argument("--workers", type=int, default=4)
    ap.add_argument("--out", default=os.path.join(C.ROOT, "_r120", "full"))
    a = ap.parse_args()
    set_out(a.out if not a.quick else os.path.join(C.ROOT, "_r120", "quick"))
    phases = [p.strip() for p in a.phases.split(",") if p.strip()]
    t0 = time.time()
    summary = {}
    for ph in phases:
        jobs = build_jobs(ph, quick=a.quick)
        if not jobs:
            print("[%s] no jobs" % ph, flush=True)
            continue
        rows = ex.run_phase(ph, jobs, workers=a.workers)
        ok = sum(1 for r in rows if r.get("valid", True) and "error" not in r)
        err = [r for r in rows if "error" in r]
        summary[ph] = {"jobs": len(jobs), "returned": len(rows), "ok": ok, "errors": len(err)}
        for e in err[:3]:
            print("[%s] ERROR kind=%s job=%s err=%s" % (ph, e.get("kind"), str(e.get("job"))[:160], e.get("error")), flush=True)
    print("DONE", round(time.time() - t0, 1), "s", json.dumps(summary, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
