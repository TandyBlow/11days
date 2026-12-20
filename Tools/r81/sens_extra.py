# -*- coding: utf-8 -*-
"""R8.1 Part 2 extra: independent decor price sweep + NG+ cost_ng control."""
import itertools
import json
import multiprocessing as mp
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import core as C  # noqa: E402
import sens as S  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r81", "out")
STRATS = ("balanced", "commercial", "garden")


def _decor_job(args):
    base, dm = args
    r = S.run_combo((0, base[0], base[1], base[2], base[3], dm))
    r["base"] = list(base)
    return r


def decor_sweep():
    bases = [(0.69, 1.10, 800, 120), (0.69, 1.05, 800, 120), (0.72, 1.10, 800, 120), (0.75, 1.10, 800, 120)]
    jobs = [(b, round(dm, 2)) for b in bases for dm in (1.00, 0.90, 0.80, 0.75, 0.69)]
    res = []
    with mp.Pool(processes=6) as pool:
        for r in pool.imap_unordered(_decor_job, jobs):
            res.append(r)
    res.sort(key=lambda r: (r["base"], -r["decor_mult"]))
    with open(os.path.join(OUT, "sens_decor.json"), "w", encoding="utf-8") as f:
        json.dump({"bases": bases, "decor_mults": [1.0, 0.9, 0.8, 0.75, 0.69], "results": res}, f, ensure_ascii=False)
    print("decor sweep done:", len(res))


def ngplus_control():
    grid = C.load_grid()[2]
    cfgs = {
        "old": os.path.join(C.REF, "r2_rec_config.old.json"),
        "r8": os.path.join(C.REF, "r2_rec_config.r8.json"),
    }
    # note: ER3Engine.UnitCost computes round(cost * ng_mult) at runtime; cost_ng in JSON is validation-only
    # (ER3Data checks cost_ng == round(cost * ng_mult)), so an "R8 cost + old cost_ng" file has no runtime effect.
    out = {"configs": {}, "towns": {}}
    for name, path in cfgs.items():
        data = C.load_data("old", cfg_path=path, r61_path=os.path.join(C.REF, "r61_decoration_economy.old.json" if name == "old" else "r61_decoration_economy.r8.json"))
        by = data["by_id"]
        ng = {}
        for bid, d in by.items():
            if d.get("cat") in ("residence", "commerce") and not d.get("gift"):
                ng[bid] = {"cost": d["cost"], "cost_ng": d.get("cost_ng", d["cost"])}
        out["configs"][name] = {"ng_true_costs": ng,
                                "heart_of_sea": {"cost": by["heart_of_sea"]["cost"], "cost_ng": by["heart_of_sea"].get("cost_ng")},
                                "rules_ng_mult": data["rules"]["ng_mult"]}
    for cfgname, path in cfgs.items():
        r61 = os.path.join(C.REF, "r61_decoration_economy.old.json" if cfgname == "old" else "r61_decoration_economy.r8.json")
        data = C.load_data("old", cfg_path=path, r61_path=r61)
        out["towns"][cfgname] = {}
        for s in STRATS:
            plan = C.load_plan("r8", s)
            res = C.replay(plan, data, mode="delayed", stop_t=C.STOP_SAVE_T, grid=grid, defs=data["by_id"],
                           playthrough=2, true_mode=True)
            snap = res["snap_1079"]
            n_ok = sum(1 for r in res["actions_log"] if r["ok"])
            true_n = sum(1 for b in res["sim"].buildings if b.is_true)
            true_spend = res["sim"].true_spend
            # full-layout NG+ cost: every residence/commerce in the plan as true, others normal, road tiles as normal
            full_cost = 0.0
            true_cnt = 0
            for d in plan["days"]:
                for a in d["actions"]:
                    if a["op"] == "place":
                        bid = a["bid"]
                        dd = data["by_id"][bid]
                        if dd.get("cat") in ("residence", "commerce") and not dd.get("gift"):
                            full_cost += data["by_id"][bid]["cost_ng"]
                            true_cnt += 1
                        else:
                            full_cost += dd["cost"]
                    elif a["op"] == "road":
                        full_cost += float(data["by_id"]["road"]["cost"]) * len({tuple(c) for c in a["cells"]})
            out["towns"][cfgname][s] = {
                "ok": n_ok, "executed": len(res["actions_log"]), "failed": len(res["failures"]),
                "left": len(res["pending_left"]), "total_wait": res["total_wait"],
                "funds": snap["funds"], "stock": snap["stock"], "pop": snap["pop"], "buildings": snap["buildings"],
                "coverage_pct": snap["coverage"]["coverage_pct"], "true_buildings": true_n,
                "true_spend": round(true_spend, 2),
                "full_layout_true_buildings": true_cnt, "full_layout_ng_cost": round(full_cost, 2),
                "fail_reasons": {r["reason"]: sum(1 for x in res["failures"] if x["reason"] == r["reason"])
                                 for r in res["failures"]},
            }
            print("NG+", cfgname, s, "ok=%d/%d left=%d cov=%.1f%% funds=%.0f true=%d true_spend=%.0f full_ng_cost=%.0f" % (
                n_ok, len(res["actions_log"]), len(res["pending_left"]), snap["coverage"]["coverage_pct"],
                snap["funds"], true_n, true_spend, full_cost))
    with open(os.path.join(OUT, "ngplus.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    which = sys.argv[1] if len(sys.argv) > 1 else "all"
    t0 = time.time()
    if which in ("all", "decor"):
        decor_sweep()
    if which in ("all", "ng"):
        ngplus_control()
    print("done %.1fs" % (time.time() - t0))
