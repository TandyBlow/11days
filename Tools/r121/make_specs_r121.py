# -*- coding: utf-8 -*-
"""R12.1: write player scenario specs under Tools/r121/specs/."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
S = ROOT / "Tools/r121/specs"
S.mkdir(parents=True, exist_ok=True)
STORE = "Builds/Windows_Unity6/R12.1试玩存档"
COMMON = ["-r61formal", "1", "-r72ignorefocus", "-r10ignoreinput"]


def write(name, data):
    (S / name).write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print("wrote", name, len(data))


def town(name, seed, plan, timeout=400, width=1600, height=900, fresh_save=False, args=None):
    d = {"name": name, "scenario": "r7_town", "args": COMMON + list(args or []), "plan": plan, "timeout": timeout, "width": width, "height": height}
    if seed:
        d["seed"] = seed
    if fresh_save:
        d["fresh_save"] = True
    return d


# new game day 1 (tutorial) with an overview shot before the day closes
new_plan = {"town": "r121_new_day1", "mode": "new", "days": [],
            "shots": [{"day": 1, "file": "r121_new_day1.png", "cx": 50, "cy": 65, "ortho": 14, "at_remaining": 112.0}],
            "stop": {"type": "day_end", "day": 1, "save_remaining": 105.0}}
(S / "plan_r121_new_day1.json").write_text(json.dumps(new_plan, ensure_ascii=False, indent=1), encoding="utf-8")
write("r121_player_d_new.json", [town("r121_player_d_new", None, "Tools/r121/specs/plan_r121_new_day1.json", 300, 1600, 900, True)])

# relocation plan on natural day-9 morning save
write("r121_player_e_relocate.json", [town("r121_player_e_relocate", STORE + "/seed_relocation", "Tools/r121/specs/plan_r121_relocate.json", 300)])

# combos and day progression shots
write("r121_player_f_combos.json", [town("r121_player_f_combos", STORE + "/seed_combos", "Tools/r121/specs/plan_r121_combos_shots.json", 300)])
day_specs = []
for d in (3, 5, 7, 9):
    day_specs.append(town("r121_day%d_shot" % d, STORE + "/seed_day%d" % d, "Tools/r121/specs/plan_r121_seed_day%d_shots.json" % d, 220))
write("r121_day_shots.json", day_specs)

# 4 fixed window resolutions for HUD/world validation (plus r5_res RT suite)
res_names = [(1600, 900), (1920, 1080), (1600, 720), (1200, 900)]
res_specs = []
for w, h in res_names:
    p = {"town": "r121_res_%dx%d" % (w, h), "mode": "continue", "days": [],
         "shots": [{"day": 9, "file": "r121_res_%dx%d.png" % (w, h), "cx": 50, "cy": 65, "ortho": 14, "at_remaining": 999}],
         "stop": {"type": "day_end", "day": 9, "save_remaining": 110.0}}
    fn = "Tools/r121/specs/plan_r121_res_%dx%d.json" % (w, h)
    (ROOT / fn).write_text(json.dumps(p, ensure_ascii=False, indent=1), encoding="utf-8")
    res_specs.append(town("r121_res_%dx%d" % (w, h), STORE + "/seed_day9", fn, 220, w, h))
write("r121_res4.json", res_specs)

# UI regression scenarios
write("r121_regress.json", [
    {"name": "r121_r5res", "scenario": "r5_res", "args": COMMON + ["-r5ressizes", "1600x900,1920x1080,1600x720,1200x900"], "fresh_save": True, "timeout": 400},
    {"name": "r121_catalog", "scenario": "r114_catalog", "args": COMMON, "seed": STORE + "/seed_combos", "timeout": 400},
])
