# -*- coding: utf-8 -*-
"""R8: photo-only day-9 saves + shot plans for real-player screenshots of commercial / garden.

Photo saves keep the exact simulated buildings/pop/funds; only the displayed day-9 remaining time
(day_timer) may be raised so the player renders daytime lighting instead of night.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import offline_save as OS  # noqa: E402
from make_plans import PAN, closeups  # noqa: E402
from sim_core import load_data  # noqa: E402

PLANS = os.path.join(ROOT, "docs", "r8", "plans")
# stop_t: engine ticks done when all day-9 actions are finished.
# day_timer: override only when the natural remaining time is night; shots_start = first shot remaining.
VIEW = {
    "commercial": {"stop_t": 1069, "day_timer": 40.0, "shots_start": 37.6},
    "garden": {"stop_t": 1040, "day_timer": None, "shots_start": 37.2},
}


def main():
    data = load_data()
    unlock = OS.unlock_names()
    os.makedirs(PLANS, exist_ok=True)
    meta = {}
    for s, cfg in VIEW.items():
        res, sim = OS.build_sim(s, data, stop_t=cfg["stop_t"])
        _, _, m = OS.write_save(s, sim, unlock, sub="offline_view", kind="offline_simulation_view_save",
                                day_timer=cfg["day_timer"])
        start = cfg["shots_start"]
        cu = closeups(res["layout"], data)
        shots = [{"day": 9, "file": "%s_d9_panorama.png" % s, "at_remaining": start, **PAN, "label": "day9 panorama"}]
        for k, name in enumerate(("residential", "commercial", "fountain", "farmland", "coast")):
            key = {"residential": "residence", "commercial": "commerce", "farmland": "production"}.get(name, name)
            cx, cy, ortho = cu[key]
            shots.append({"day": 9, "file": "%s_d9_%s.png" % (s, name), "at_remaining": round(start - 0.1 * (k + 1), 2),
                          "cx": round(cx, 2), "cy": round(cy, 2), "ortho": ortho, "label": "day9 " + name})
        plan = {"town": s + "_view", "mode": "continue", "days": [], "shots": shots,
                "stop": {"type": "day_end", "day": 9, "save_remaining": 0.25}}
        pp = os.path.join(PLANS, "plan_%s_view.json" % s)
        with open(pp, "w", encoding="utf-8") as f:
            json.dump(plan, f, ensure_ascii=False, indent=1)
        meta[s] = {"stop_t": cfg["stop_t"], "day_timer": m["day_timer"], "natural_day_timer":
                   round(120.0 - ((cfg["stop_t"] - 960) + 0.8), 3), "day_timer_overridden": m["day_timer_overridden"],
                   "funds": m["funds"], "pop": m["pop"], "buildings": m["buildings"],
                   "coverage_cells": m["coverage_cells"], "shots": shots}
        print("==", s, "stop_t", cfg["stop_t"], "day_timer", m["day_timer"], "overridden", m["day_timer_overridden"],
              "funds", m["funds"], "pop", m["pop"], "bld", m["buildings"])
        for sh in shots:
            print("   ", sh["file"], "at", sh["at_remaining"], "cam", sh["cx"], sh["cy"], sh["ortho"])
    json.dump(meta, open(os.path.join(PLANS, "views_meta.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
