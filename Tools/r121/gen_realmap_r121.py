# -*- coding: utf-8 -*-
"""Regenerate realmap replay fixtures with the R12.1 reference (R121Sim, B1 + anti-farm rebate).

Original R11.7.1 fixtures are backed up to Tools/r121/fixtures_r1171_baseline/ before overwrite.
"""
import copy
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
for p in (os.path.join(ROOT, "Tools", "EconomyR3"), os.path.join(ROOT, "Tools", "r120"),
          os.path.join(ROOT, "Tools", "r120", "r120lib")):
    if p not in sys.path:
        sys.path.insert(0, p)
sys.path.insert(0, HERE)

import gen_realmap  # noqa: E402
import gen_fixtures  # noqa: E402
from r120lib.baseline import fz  # noqa: E402
from r121lib.common import R121Sim, DATA_OVERRIDES_R12  # noqa: E402

DATA = gen_fixtures.DATA
for _bid, _patch in DATA_OVERRIDES_R12.items():
    DATA["by_id"][_bid].update(copy.deepcopy(_patch))
    for _d in DATA["buildings"]:
        if _d["id"] == _bid:
            _d.update(copy.deepcopy(_patch))
            break


class R121RealCase(gen_realmap.RealCase):
    def __init__(self, name, desc, playthrough=1, fps=False):
        self.name = name
        self.desc = desc
        self.m = gen_realmap.load_real_map()
        self.playthrough = playthrough
        self.fps = fps
        self.sim = R121Sim(self.m, DATA, playthrough=playthrough, init_fountain=True)
        self.sim.tick_log = []
        self.sim.snapshot_days = True
        self.actions = []
        self.restore_at = None
        self.restore_state = None
        self.setup = {}

    def checkpoint(self):
        state = self.sim.export_state()
        self.restore_at = int(self.sim.t)
        self.restore_state = copy.deepcopy(state)
        import econlab.maps as emaps
        orig_make = emaps.make_map
        real = self.m
        emaps.make_map = lambda kind, seed: real if kind == "unity_sample_scene" else orig_make(kind, seed)
        try:
            restored = R121Sim.from_state(state, DATA)
        finally:
            emaps.make_map = orig_make
        restored.tick_log = self.sim.tick_log
        restored.snapshot_days = True
        self.sim = restored


def main():
    gen_realmap.RealCase = R121RealCase
    outdir = gen_realmap.OUTDIR
    backup = os.path.join(HERE, "fixtures_r1171_baseline")
    os.makedirs(backup, exist_ok=True)
    if os.path.isdir(outdir):
        for fn in os.listdir(outdir):
            src = os.path.join(outdir, fn)
            dst = os.path.join(backup, fn)
            if os.path.isfile(src) and not os.path.exists(dst):
                shutil.copy2(src, dst)
    os.makedirs(outdir, exist_ok=True)
    cases = [
        gen_realmap.run_real("real_p1_9day", "real SampleScene map: scripted 9-day P1", gen_realmap.real_p1_items(), 1080, playthrough=1, fps=True),
        gen_realmap.run_real("real_p2_9day", "real SampleScene map: scripted 9-day NG+ normal/true mix + heart_of_sea", gen_realmap.real_p2_items(), 1080, playthrough=2, fps=True),
        gen_realmap.run_real("real_save_restore", "real map: save/restore at day-4 start t=360", gen_realmap.real_p1_items(), 1080, playthrough=1, restore_at_day=4),
        gen_realmap.run_real("real_save_mid", "real map: save/restore mid-day-5 t=500", gen_realmap.real_p1_items(), 1080, playthrough=1, restore_at_tick=500),
        gen_realmap.run_all32(),
    ]
    mirror = os.path.join(HERE, "fixtures_r121")
    os.makedirs(mirror, exist_ok=True)
    for c in cases:
        d = c.to_dict()
        d["expected"]["summary"] = d["expected"].get("summary")
        p = os.path.join(outdir, c.name + ".json")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
        with open(os.path.join(mirror, c.name + ".json"), "w", encoding="utf-8") as f:
            json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
        daily = d["expected"]["daily"]
        last = daily[-1] if daily else None
        print(f"{c.name}: actions={len(d['actions'])} ticks={d['ticks']} "
              f"final_funds={(last or {}).get('funds')} stock={(d['expected']['ticks'][-1][2] if d['expected']['ticks'] else None)} "
              f"pop={(d['expected']['ticks'][-1][3] if d['expected']['ticks'] else None)}")


if __name__ == "__main__":
    main()
