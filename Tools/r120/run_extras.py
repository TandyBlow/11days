# -*- coding: utf-8 -*-
"""Extra R12.0 experiments: M3 data-override-only, extra search budget, optional equal-revenue control."""
import argparse
import copy
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from r120lib import experiments as ex  # noqa: E402
from r120lib import policies, config as C  # noqa: E402


def extra_search_jobs():
    jobs = []
    full_p = {"m4": {"move_scheme": "C"}}
    full_p.update(ex.m3e_params())
    cfgs = [("baseline", {}, {}, None), ("m1", ex.CONFIG_M1, {}, None),
            ("full", {"m1": True, "m2": "C", "m3": True, "m4": True}, full_p, "E")]
    for name, flags, params, ds in cfgs:
        for seed in ex.SEEDS:
            job = {"kind": "search", "phase": "search_extra", "method": "local", "config": name,
                   "flags": flags, "params": params, "seed": seed, "iters": 110}
            if ds:
                job["data_scheme"] = ds
            jobs.append(job)
    return jobs


def m3_override_jobs():
    jobs = []
    for s in policies.STRATEGIES:
        for seed in ex.SEEDS2:
            jobs.append({"kind": "strategy", "phase": "m3_overrides", "config": "m3_overrides",
                         "flags": {"m3": True},
                         "params": {"m3": {"scheme": "E", "demand_mult": {}, "traffic": False,
                                           "amenity_penalty": 0.0}},
                         "data_scheme": "E", "strategy": s, "seed": seed})
    return jobs


def design_jobs():
    jobs = []
    # Design B: M1 + M2-C r20 + M4-C + M3 data overrides only (no demand/traffic/amenity change)
    for s in policies.STRATEGIES:
        for seed in ex.SEEDS:
            jobs.append({"kind": "strategy", "phase": "designs", "config": "design_B",
                         "flags": {"m1": True, "m2": "C", "m3": False, "m4": True},
                         "params": {"m4": {"move_scheme": "C"}}, "data_scheme": "E",
                         "strategy": s, "seed": seed})
    # Design C: Design B + M5 terrain + growth_days (long-term planning)
    for s in policies.STRATEGIES:
        for seed in ex.SEEDS2:
            jobs.append({"kind": "strategy", "phase": "designs", "config": "design_C",
                         "flags": {"m1": True, "m2": "C", "m3": False, "m4": True, "m5": True},
                         "params": {"m4": {"move_scheme": "C"},
                                    "m5": {"terrain": True, "growth": True, "growth_mode": "days"}},
                         "data_scheme": "E", "strategy": s, "seed": seed})
    return jobs


ROAD_LAYOUT_MIX = [
    ("garden_cabin", 8), ("row_house", 4), ("stilt_house", 4), ("stall", 10), ("grocery", 4),
    ("bakery", 2), ("cafe", 2), ("farm", 6), ("orchard", 2), ("well", 1), ("clinic", 1),
    ("big_tree", 2), ("flower_shop", 1),
]


def _road_plan(mode="expand"):
    plan = []
    for bid, count in ROAD_LAYOUT_MIX:
        for _ in range(count):
            m = mode
            if mode == "res_outer_shop_center":
                m = "compact" if bid in ("stall", "grocery", "bakery", "cafe", "well", "clinic",
                                         "flower_shop", "big_tree") else "expand"
            elif mode == "mixed":
                m = "compact" if (len(plan) % 2 == 0) else "expand"
            plan.append((bid, "pumpkin" if bid == "farm" else None, m, None))
    return plan


def _layout_roads():
    from r120lib import battle
    P = battle.path_waypoints
    specs = {
        "short_straight": P([(30, 44), (44, 44)]),
        "grid": P([(30, 44), (30, 32), (44, 32), (44, 44), (30, 44), (30, 56), (44, 56), (44, 44)]),
        "main_artery": P([(16, 44), (56, 44)]),
        "ring": P([(30, 44), (30, 30), (44, 30), (44, 56), (18, 56), (18, 30), (30, 30)]),
        "radial": P([(30, 44), (16, 44), (30, 44), (30, 28), (30, 44), (48, 44), (30, 44), (30, 62)]),
        "tree": P([(30, 44), (44, 44), (44, 60), (30, 60), (30, 44), (18, 44), (18, 58)]),
        "multi_center": P([(30, 44), (44, 44), (44, 70), (60, 70)]),
        "res_outer_shop_center": P([(30, 44), (30, 32), (44, 32), (44, 44), (30, 44), (18, 44),
                                    (18, 62), (44, 62), (44, 44)]),
        "mixed": P([(30, 44), (30, 32), (44, 32), (44, 44), (30, 44), (18, 44),
                    (18, 62), (44, 62), (44, 44)]),
        "snake": P([(30, 44), (54, 44), (54, 30), (18, 30), (18, 56), (44, 56), (44, 70)]),
        "ring_shortcut": P([(30, 44), (30, 30), (44, 30), (44, 56), (18, 56), (18, 30), (30, 30),
                            (30, 44), (44, 44)]),
        "ring_detour": P([(30, 44), (30, 30), (44, 30), (44, 56), (18, 56), (18, 30), (30, 30),
                          (30, 44), (56, 44), (56, 62), (16, 62), (16, 44), (30, 44)]),
        "overpave": P([(16, 44), (56, 44), (56, 44), (56, 28), (56, 56), (16, 44), (16, 28), (16, 56),
                       (30, 44), (30, 28), (30, 60), (44, 44), (44, 28), (44, 60)]),
    }
    modes = {"res_outer_shop_center": "res_outer_shop_center", "mixed": "mixed"}
    return {k: {"roads": v, "mode": modes.get(k, "expand")} for k, v in specs.items()}


def road_layout_jobs():
    from r120lib import battle
    jobs = []
    layouts = _layout_roads()
    rules = [("baseline", {}, {}), ("m2_C_r20", {"m2": "C"}, {"m2": {"range": 20}}),
             ("m2_D_r20", {"m2": "D"}, {"m2": {"range": 20}})]
    for name, spec in layouts.items():
        roads = spec["roads"]
        for seed in ex.SEEDS:
            plans = {"expand": _road_plan("expand")}
            if spec["mode"] != "expand":
                plans = {spec["mode"]: _road_plan(spec["mode"])}
            for pname, plan in plans.items():
                for rname, flags, params in rules:
                    jobs.append({"kind": "road_layout", "phase": "m2_roads", "config": name,
                                 "rule": rname, "strategy": "script_layout", "seed": seed,
                                 "flags": flags, "params": params,
                                 "road_blocks": len(roads),
                                 "spec": {"name": name, "roads": roads, "buildings": plan,
                                          "tutorial": True, "road_batch": 16}})
    return jobs


def holdout_jobs():
    jobs = []
    seeds = [2201, 2202, 2203, 3301, 3302, 3303]
    full_p = {"m4": {"move_scheme": "C"}}
    full_p.update(ex.m3e_params())
    cfgs = [
        ("ho_baseline", {}, {}, None),
        ("ho_design_A", {"m2": "C", "m4": True}, {"m4": {"move_scheme": "C"}}, None),
        ("ho_design_B", {"m1": True, "m2": "C", "m3": False, "m4": True},
         {"m4": {"move_scheme": "C"}}, "E"),
        ("ho_design_C", {"m1": True, "m2": "C", "m3": False, "m4": True, "m5": True},
         {"m4": {"move_scheme": "C"},
          "m5": {"terrain": True, "growth": True, "growth_mode": "days"}}, "E"),
        ("ho_full_ablation", {"m1": True, "m2": "C", "m3": True, "m4": True}, full_p, "E"),
    ]
    for name, flags, params, ds in cfgs:
        for s in policies.STRATEGIES:
            for seed in seeds:
                job = {"kind": "strategy", "phase": "validation_holdout", "config": name,
                       "flags": flags, "params": params, "strategy": s, "seed": seed}
                if ds:
                    job["data_scheme"] = ds
                jobs.append(job)
    return jobs


def equal_rev_jobs(boost):
    jobs = []
    for s in policies.STRATEGIES:
        for seed in ex.SEEDS:
            jobs.append({"kind": "strategy", "phase": "equal_rev", "config": "equal_rev_%.4f" % boost,
                         "flags": {"revenue_boost": boost}, "params": {},
                         "strategy": s, "seed": seed})
    return jobs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(C.ROOT, "_r120", "full"))
    ap.add_argument("--workers", type=int, default=8)
    ap.add_argument("--only", default="m3_overrides,search_extra")
    ap.add_argument("--equal-boost", type=float, default=None)
    a = ap.parse_args()
    base = os.path.abspath(a.out)
    ex.OUT = base
    ex.RES = os.path.join(base, "results")
    ex.CKPT = os.path.join(base, "checkpoints")
    os.makedirs(ex.RES, exist_ok=True)
    os.makedirs(ex.CKPT, exist_ok=True)
    only = [x.strip() for x in a.only.split(",") if x.strip()]
    t0 = time.time()
    if "m3_overrides" in only:
        rows = ex.run_phase("m3_overrides", m3_override_jobs(), workers=a.workers)
        print("m3_overrides", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    if "designs" in only:
        rows = ex.run_phase("designs", design_jobs(), workers=a.workers)
        print("designs", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    if "search_extra" in only:
        rows = ex.run_phase("search_extra", extra_search_jobs(), workers=a.workers)
        print("search_extra", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    if "m2_roads" in only:
        rows = ex.run_phase("m2_roads", road_layout_jobs(), workers=a.workers)
        print("m2_roads", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    if "validation_holdout" in only:
        rows = ex.run_phase("validation_holdout", holdout_jobs(), workers=a.workers)
        print("validation_holdout", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    if a.equal_boost is not None:
        rows = ex.run_phase("equal_rev", equal_rev_jobs(a.equal_boost), workers=a.workers)
        print("equal_rev", len(rows), "errors", sum(1 for r in rows if "error" in r), flush=True)
    print("EXTRAS DONE", round(time.time() - t0, 1), "s", flush=True)


if __name__ == "__main__":
    main()
