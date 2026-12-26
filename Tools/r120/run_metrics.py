# -*- coding: utf-8 -*-
"""R12.0 post-matrix experiments: baseline parity, coverage targets, maps, decision cases,
redevelopment value, battle correlation suite, redevelopment scheme runs."""
import argparse
import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from r120lib import baseline, policies, metrics, battle, extras, redevelop, experiments as ex, config as C  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(C.ROOT, "_r120", "full"))
    ap.add_argument("--workers", type=int, default=4)
    ap.add_argument("--only", default="")
    ap.add_argument("--force", action="store_true")
    a = ap.parse_args()
    base = os.path.abspath(a.out)
    ex.OUT = base
    ex.RES = os.path.join(base, "results")
    ex.CKPT = os.path.join(base, "checkpoints")
    os.makedirs(ex.RES, exist_ok=True)
    os.makedirs(ex.CKPT, exist_ok=True)
    policies._slots()
    M = os.path.join(base, "metrics")
    os.makedirs(M, exist_ok=True)
    only = set(x.strip() for x in a.only.split(",") if x.strip())
    t0 = time.time()

    def want(name):
        return not only or name in only

    if want("baseline"):
        p = os.path.join(M, "baseline_audit.json")
        if a.force or not os.path.exists(p):
            res = extras.baseline_parity(os.path.join(M, "baseline"))
            print("baseline done", round(time.time() - t0, 1), flush=True)

    if want("m2bench"):
        p = os.path.join(M, "m2_update_benchmark.json")
        if a.force or not os.path.exists(p):
            r = extras.m2_update_benchmark(p)
            print("m2bench done", json.dumps(r, ensure_ascii=False)[:300], round(time.time() - t0, 1), flush=True)

    if want("coverage"):
        p = os.path.join(M, "coverage_targets.json")
        if a.force or not os.path.exists(p):
            rows = extras.coverage_targets(p)
            print("coverage done", len(rows), round(time.time() - t0, 1), flush=True)

    if want("maps"):
        d = os.path.join(base, "maps")
        if a.force or not os.path.exists(os.path.join(d, "day_series.json")):
            extras.day_map_series(os.path.join(d, "day_series"))
        sd = os.path.join(d, "strategies")
        os.makedirs(sd, exist_ok=True)
        for name in policies.STRATEGIES:
            png = os.path.join(sd, "baseline_%s.png" % name)
            if a.force or not os.path.exists(png):
                sim = policies.make_strategy_sim()
                sim, _st = policies.run_strategy(sim, name, seed=1101)
                metrics.render_category_map(sim, png, "R12.0 offline sim baseline %s" % name)
                metrics.save_layout(sim, os.path.join(sd, "baseline_%s.json" % name))
        print("maps done", round(time.time() - t0, 1), flush=True)

    decision_dir = os.path.join(M, "decision_cases")
    if want("decisions"):
        if a.force or not os.path.exists(os.path.join(decision_dir, "decision_cases.json")):
            cases = metrics.run_decision_cases(decision_dir)
            print("decisions done", len(cases), round(time.time() - t0, 1), flush=True)

    redev_dir = os.path.join(M, "redev_value")
    if want("redev_value"):
        p = os.path.join(redev_dir, "redev_value_rows.json")
        if a.force or not os.path.exists(p):
            rows = metrics.redevelopment_state_experiments(redev_dir)
            with open(p, "w", encoding="utf-8") as f:
                json.dump(rows, f, ensure_ascii=False, indent=1)
            print("redev_value done", len(rows), round(time.time() - t0, 1), flush=True)

    if want("redev_schemes"):
        jobs = []
        for scheme in ("A", "B", "C", "D", "E", "F", "G", "H"):
            for seed in (1201, 1202):
                jobs.append({"kind": "redev_scheme", "phase": "redev_scheme", "scheme": scheme,
                             "strategy": "redevelopment", "seed": seed})
        ex.run_phase("redev_scheme", jobs, workers=a.workers)
        print("redev_schemes done", round(time.time() - t0, 1), flush=True)

    if want("exploits"):
        p = os.path.join(M, "exploit_checks.json")
        if a.force or not os.path.exists(p):
            res = redevelop.exploit_checks()
            with open(p, "w", encoding="utf-8") as f:
                json.dump(res, f, ensure_ascii=False, indent=1)
            print("exploits done", json.dumps(res, ensure_ascii=False)[:300], flush=True)

    battle_dir = os.path.join(M, "battle")
    if want("battle"):
        p = os.path.join(battle_dir, "battle_rows.json")
        if a.force or not os.path.exists(p):
            res = extras.battle_suite(battle_dir)
            print("battle done", len(res["rows"]), "rows", res["seconds"], "s", flush=True)

    print("ALL METRICS DONE", round(time.time() - t0, 1), "s", flush=True)


if __name__ == "__main__":
    main()
