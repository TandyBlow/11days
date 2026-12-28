# -*- coding: utf-8 -*-
"""Batch gate for R12.2.1 A/B: checks errors, funds, zero-action days, caps, skeletons, layouts."""
import argparse
import json
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(TOOLS)
for _p in (HERE, os.path.join(TOOLS, "r1221"), os.path.join(TOOLS, "r120"),
           os.path.join(TOOLS, "r1201"), os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import ab_run as R  # noqa: E402
import ab_analyze as A  # noqa: E402

BASE_RAW = os.path.join(ROOT, "docs", "r1221", "raw", "baseline_runs.json")


def check_control(control):
    base = {int(r["seed"]): r for r in A.load(BASE_RAW)
            if r.get("strategy") == "balanced" and not r.get("error")}
    diffs = []
    if len(control) != 30:
        diffs.append("control_count=%d" % len(control))
    for r in control:
        if r.get("error"):
            diffs.append("seed=%s error=%s" % (r.get("seed"), r.get("error")))
            continue
        ref = base.get(int(r["seed"]))
        if ref is None:
            diffs.append("seed=%s missing_ref" % r.get("seed"))
            continue
        for k in ("coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings",
                  "actions", "failed_actions", "policy_fails", "road_cells", "counts",
                  "layout_sha256", "daily", "layout", "coverage_detail", "arm_metrics"):
            d = A.diff_recursive(r.get(k), ref.get(k), k, max_items=5)
            if d:
                diffs.append("seed=%s %s" % (r["seed"], "; ".join(d[:3])))
                break
    return diffs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--group", choices=["A", "B"], required=True)
    args = ap.parse_args()
    R.verify_frozen()
    cfg, groups = R.load_arms()
    gid = args.group
    rows_path = os.path.join(R.RAW, gid.lower() + "_runs.json")
    rows = A.load(rows_path) if os.path.exists(rows_path) else []
    control = A.load(os.path.join(R.RAW, "control_runs.json")) if os.path.exists(os.path.join(R.RAW, "control_runs.json")) else []
    expected = set(("baseline_balanced", sd) for sd, _sp in R.load_primary_seeds())
    for arm in groups[gid]["arms"]:
        for sd, _sp in R.load_primary_seeds():
            expected.add((arm["id"], sd))
    got = set((r.get("arm_id"), int(r["seed"])) for r in rows if not r.get("error"))
    got_control = set((r.get("arm_id"), int(r["seed"])) for r in control if not r.get("error"))
    errors = [r for r in rows if r.get("error")]
    ctrl_diffs = check_control(control) if control else ["control_missing"]
    catmap = {bid: d.get("cat") for bid, d in R.FORMAL_BY_ID.items()}
    flat = [A.flatten_run(r, catmap) for r in rows if not r.get("error")]
    hash_counts = Counter((f["arm_id"], f["layout_sha256"]) for f in flat)
    hard = []
    obs = []
    for aid, sd in sorted(expected - got - got_control):
        hard.append({"arm_id": aid, "seed": sd, "reason": "missing_expected_run"})
    for r in errors:
        hard.append({"arm_id": r.get("arm_id"), "seed": r.get("seed"), "reason": "run_error",
                     "details": str(r.get("error"))[:200]})
    for d in ctrl_diffs:
        hard.append({"arm_id": "baseline_balanced", "seed": "", "reason": "control_mismatch",
                     "details": d})
    for f in flat:
        aid, sd = f["arm_id"], f["seed"]
        if f["failed_actions"] > 0:
            hard.append({"arm_id": aid, "seed": sd, "reason": "failed_actions", "value": f["failed_actions"]})
        if f["zero_action_days"] > 0:
            item = {"arm_id": aid, "seed": sd, "reason": "zero_action_day",
                    "value": f["zero_action_days"],
                    "details": "cov=%.4f empty=%s policy_fails=%s sat=%s" % (
                        f["coverage_total"], f["empty"], f["policy_fails"], f["saturation_zero_action"])}
            (obs if f["saturation_zero_action"] else hard).append(item)
        if f["final_funds"] < 1000:
            hard.append({"arm_id": aid, "seed": sd, "reason": "funds<1000", "value": f["final_funds"]})
        if f["min_daily_funds"] < 0:
            hard.append({"arm_id": aid, "seed": sd, "reason": "negative_funds", "value": f["min_daily_funds"]})
        if f["cap_violations"] > 0:
            hard.append({"arm_id": aid, "seed": sd, "reason": "cap_violation", "value": f["cap_violations"],
                         "details": f["cap_violation_days"]})
        if not f["skeleton_ok"]:
            hard.append({"arm_id": aid, "seed": sd, "reason": "skeleton", "value": f["skeleton_blocks"]})
        if not f["layout_valid"]:
            hard.append({"arm_id": aid, "seed": sd, "reason": "layout", "details": f["layout_issues"]})
        if hash_counts[(aid, f["layout_sha256"])] > 1:
            hard.append({"arm_id": aid, "seed": sd, "reason": "duplicate_layout_in_arm"})
        nf = A.non_finite_fields(f)
        if nf:
            hard.append({"arm_id": aid, "seed": sd, "reason": "non_finite", "details": ";".join(nf)})
        if f["policy_fails"] > 0:
            obs.append({"arm_id": aid, "seed": sd, "reason": "policy_fails", "value": f["policy_fails"]})
    out = {
        "schema": "r1221-ab-gate-1", "group": gid,
        "expected_rows": len(expected), "got_rows": len(got) + len(got_control),
        "group_rows": len(rows), "control_rows": len(control), "errors": len(errors),
        "control_mismatches": len(ctrl_diffs),
        "hard_count": len(hard), "observation_count": len(obs),
        "hard_by_reason": dict(Counter(h["reason"] for h in hard)),
        "observation_by_reason": dict(Counter(o["reason"] for o in obs)),
        "hard_sample": hard[:30], "observation_sample": obs[:20],
        "passed": len(hard) == 0,
    }
    path = os.path.join(R.OUT, "gate_%s.json" % gid)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("GATE %s: expected=%d got=%d errors=%d control_mismatch=%d hard=%d obs=%d passed=%s" % (
        gid, len(expected), out["got_rows"], len(errors), len(ctrl_diffs), len(hard), len(obs), out["passed"]))
    print("hard_by_reason:", out["hard_by_reason"])
    print("obs_by_reason:", out["observation_by_reason"])
    for h in hard[:10]:
        print("HARD", h)
    return 0 if out["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
