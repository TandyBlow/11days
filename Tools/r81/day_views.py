# -*- coding: utf-8 -*-
"""R8.1 Part 4: day 1/3/6 offline view saves + continue plans for real-Player panoramas."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
import town_r81 as T  # noqa: E402
import towns_run as R  # noqa: E402
import econ_r8 as E  # noqa: E402
import core as C  # noqa: E402
import offline_save as OS  # noqa: E402

DAYS = (1, 3, 6)
PAN = R.PAN
DAY_TIMER = 40.0


def main():
    E.build_items = R.build_items_new
    OS.OUT_ROOT = R.VERIFY
    data = C.load_data("r8")
    unlock = OS.unlock_names()
    meta = {}
    for nm in R.TOWNS:
        t = T.build_layout(nm)
        meta[nm] = {}
        for d in DAYS:
            stop_t = d * 120 - 1
            res = E.run_sim(nm, policy="engine", data=data, layout=t, min_cash=0.0, stop_t=stop_t)
            sim = res["sim"]
            if sim.day != d:
                raise RuntimeError("day mismatch %s %s %s" % (nm, d, sim.day))
            sub = os.path.join("views", "day%d" % d)
            _, _, m = OS.write_save(nm, sim, unlock, sub=sub, kind="offline_simulation_view_save", day_timer=DAY_TIMER)
            plan = {"town": "%s_day%d" % (nm, d), "mode": "continue", "days": [],
                    "shots": [{"day": d, "file": "%s_d%d_panorama.png" % (nm, d), "at_remaining": 37.6, **PAN,
                               "label": "day%d panorama" % d}],
                    "stop": {"type": "day_end", "day": d, "save_remaining": 0.25}}
            pp = os.path.join(R.PLAN_DIR, "plan_r81_%s_day%d.json" % (nm, d))
            with open(pp, "w", encoding="utf-8") as f:
                json.dump(plan, f, ensure_ascii=False, indent=1)
            meta[nm]["day%d" % d] = {"stop_t": stop_t, "buildings": m["buildings"], "coverage_pct": m["coverage_pct"],
                                     "funds": m["funds"], "pop": m["pop"],
                                     "save_dir": os.path.relpath(os.path.join(R.VERIFY, nm, sub), ROOT).replace("\\", "/"),
                                     "plan": os.path.relpath(pp, ROOT).replace("\\", "/")}
            print(nm, "day", d, "stop_t", stop_t, "bld", m["buildings"], "cov", m["coverage_pct"], "funds", m["funds"], "pop", m["pop"])
    with open(os.path.join(R.PLAN_DIR, "dayviews_meta_r81.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
