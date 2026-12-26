# -*- coding: utf-8 -*-
"""R11.7.1: write player spec files under Tools/r1171/specs/."""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
S = ROOT / "Tools/r1171/specs"
S.mkdir(parents=True, exist_ok=True)
SEEDS = ROOT / "Tools/r1171/seeds"
BSEEDS = ROOT / "Builds/Windows_Unity6/R11.7.1试玩存档"
COMMON = ["-r61formal", "1", "-r72ignorefocus", "-r10ignoreinput"]


def shot(file, cx, cy, ortho, light=None, day=9):
    d = {"file": file, "cx": cx, "cy": cy, "ortho": ortho, "day": day, "at_remaining": 999}
    if light is not None:
        d["light"] = light
    return d


SHOW = [
    shot("sc_overview.png", 27, 36, 7), shot("sc_zoom.png", 27, 36, 3.2),
    shot("sc_garden.png", 12, 49, 1.8), shot("sc_stilt.png", 24, 44, 1.6),
    shot("sc_wine_old.png", 15, 34, 1.6), shot("sc_wine_new.png", 47, 31, 1.6),
    shot("sc_ice_old.png", 21, 19, 1.6), shot("sc_ice_new.png", 48, 15, 1.6),
    shot("sc_clinic_old.png", 31, 36, 1.6), shot("sc_clinic_new.png", 42, 48, 1.6),
    shot("sc_lemonade.png", 8, 15, 1.4),
]
HIGH = [
    shot("hd_overview.png", 28, 56, 8), shot("hd_plaza.png", 31, 56, 2.4),
    shot("hd_garden_row.png", 13, 56, 1.8), shot("hd_stilt1.png", 4, 74, 1.5),
    shot("hd_stilt2.png", 36, 66, 1.5), shot("hd_mix.png", 30, 38, 2.4),
]
ORG = [
    shot("org_overview.png", 40, 60, 8), shot("org_stilt.png", 46, 86, 1.5),
    shot("org_garden1.png", 50, 48, 2.2), shot("org_garden2.png", 66, 72, 2.4),
]
LIT_HIGH = [shot("hd_day.png", 20, 55, 3.0, 0.30), shot("hd_dusk.png", 20, 55, 3.0, 0.68), shot("hd_night.png", 20, 55, 3.0, 0.95)]
LIT_SHOW = [shot("sc_day.png", 28, 40, 3.0, 0.30), shot("sc_dusk.png", 28, 40, 3.0, 0.68), shot("sc_night.png", 28, 40, 3.0, 0.95)]
NG = [
    shot("ng_overview.png", 27, 36, 7), shot("ng_garden.png", 12, 49, 1.8), shot("ng_stilt.png", 24, 44, 1.6),
    shot("ng_wine_old.png", 15, 34, 1.6), shot("ng_wine_new.png", 47, 31, 1.6),
    shot("ng_ice_old.png", 21, 19, 1.6), shot("ng_ice_new.png", 48, 15, 1.6),
    shot("ng_clinic_old.png", 31, 36, 1.6), shot("ng_clinic_new.png", 42, 48, 1.6),
    shot("ng_lemonade.png", 8, 15, 1.4),
]


def plan(town, shots):
    return {"town": town, "mode": "continue", "days": [], "shots": shots, "stop": {"type": "day_end", "day": 9, "save_remaining": 1.0}}


def town(name, seed, shots, timeout=300):
    return {"name": name, "scenario": "r7_town", "args": COMMON, "seed": seed, "plan": plan(name, shots), "timeout": timeout}


def write(name, data):
    (S / name).write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print("wrote", name, len(data))


write("shots_showcase.json", [town("shots_showcase", str(BSEEDS / "seed_showcase"), SHOW)])
write("shots_highdensity.json", [town("shots_highdensity", str(BSEEDS / "seed_highdensity"), HIGH)])
write("shots_organic.json", [town("shots_organic", str(BSEEDS / "seed_organic_day9"), ORG)])
write("shots_ng.json", [town("shots_ng", str(SEEDS / "seed_showcase_ng"), NG)])
write("shots_lit.json", [town("shots_highdensity_lit", str(BSEEDS / "seed_highdensity"), LIT_HIGH, 200),
                         town("shots_showcase_lit", str(BSEEDS / "seed_showcase"), LIT_SHOW, 200)])
write("r1171_perf.json", [{"name": "r1171_perf", "scenario": "r1171_perf", "args": ["-r7"] + COMMON,
                           "seed": str(BSEEDS / "seed_day10ready"), "timeout": 900}])
write("r1171_cycles.json", [{"name": "r1162_cycles_r1171", "scenario": "r1162_cycles", "args": ["-r7"] + COMMON + ["-r1162rounds", "3"],
                             "seed": "_r1162b/seeds_fix/organic_day9", "timeout": 1500}])
battle = [
    {"name": "day10_battle_full9_compat", "scenario": "r7_battle", "args": ["-r7Town", "formal_natural_full9", "-r7Speed", "2", "-r7Expect", "victory", "-r7ExpectEnding", "good"], "timeout": 900},
    {"name": "day10_battle_full9_r1162", "scenario": "r7_battle", "args": ["-r7Town", "formal_natural_full9_r1162", "-r7Speed", "2"], "timeout": 900},
    {"name": "collapse_show_r1161", "scenario": "r7_r8", "args": ["-r7Town", "debug_CollapseStreet", "-r8mode", "show"], "timeout": 500},
]
for t in ["commerce_first", "decoration_beautify", "natural_management", "peripheral_residential", "residential_dense"]:
    battle.append({"name": "r10_town_" + t, "scenario": "r7_battle", "args": ["-r7Town", "formal_" + t, "-r7Speed", "2"], "timeout": 900})
write("r1171_battle.json", battle)
write("r1171_build8.json", [{"name": "build8_r1171", "scenario": "r1162_build8", "seed": str(BSEEDS / "seed_showcase"),
                             "args": COMMON + ["-r1162ids", "stilt_house,garden_cabin,clinic"], "timeout": 400}])
write("r1171_regress.json", [
    {"name": "r114_catalog", "scenario": "r114_catalog", "args": COMMON, "timeout": 300},
    {"name": "r114_flow", "scenario": "r114_flow", "args": COMMON, "timeout": 400, "save_name": "r114_seq"},
    {"name": "r114_reload", "scenario": "r114_reload", "args": COMMON, "timeout": 300, "save_name": "r114_seq", "keep_save": True},
    {"name": "full9_r1161", "scenario": "r7_full9", "args": ["-r61formal", "1"], "timeout": 2400},
])
