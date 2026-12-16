# -*- coding: utf-8 -*-
"""Generate R58 shot plans for the lab runtime."""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import SIM, MAIN_ROOT, GEN, REVISED, INPUT, EVAL

SHOTS = SIM / "shots"
SHOTS.mkdir(parents=True, exist_ok=True)


def p(path):
    return str(path).replace("\\", "/")


def r57_cams(plan_name):
    data = json.load(open(MAIN_ROOT / "_simshots/r57" / plan_name, encoding="utf-8"))
    return {s["name"]: s for s in data["shots"]}


def main():
    rnd = r57_cams("plan_random.json")
    vis = r57_cams("plan_visual.json")
    town60_cam = {k: vis["r56_town60_mixed"][k] for k in ("camX", "camY", "ortho")}

    verify = {
        "outDir": p(SHOTS / "verify"),
        "shots": [
            {"name": "mask_r58", "layout": p(REVISED / "town60_mixed_rev.json"), "camX": town60_cam["camX"], "camY": town60_cam["camY"],
             "ortho": town60_cam["ortho"], "progress": 0.25, "delay": 0.8, "grid": True, "maskDump": True, "dump": True},
            {"name": "reject_town60", "layout": p(INPUT / "r56_town60_mixed.json"), "camX": town60_cam["camX"], "camY": town60_cam["camY"],
             "ortho": town60_cam["ortho"], "progress": 0.25, "delay": 0.8, "dump": True},
            {"name": "reject_5602", "layout": p(INPUT / "random_5602.json"), "camX": rnd["random_5602"]["camX"], "camY": rnd["random_5602"]["camY"],
             "ortho": rnd["random_5602"]["ortho"], "progress": 0.25, "delay": 0.6, "dump": True},
            {"name": "reject_5606", "layout": p(INPUT / "random_5606.json"), "camX": rnd["random_5606"]["camX"], "camY": rnd["random_5606"]["camY"],
             "ortho": rnd["random_5606"]["ortho"], "progress": 0.25, "delay": 0.6, "dump": True},
            {"name": "compat_5605_clean", "layout": p(INPUT / "random_5605.json"), "camX": rnd["random_5605"]["camX"], "camY": rnd["random_5605"]["camY"],
             "ortho": rnd["random_5605"]["ortho"], "progress": 0.25, "delay": 0.6, "dump": True},
        ],
        "stopPlayWhenDone": True,
    }
    json.dump(verify, open(SHOTS / "plan_verify.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    visual = {
        "outDir": p(SHOTS / "visual"),
        "shots": [
            {"name": "home_r58_town60_rev", "layout": p(REVISED / "town60_mixed_rev.json"), "camX": town60_cam["camX"], "camY": town60_cam["camY"],
             "ortho": town60_cam["ortho"], "progress": 0.25, "delay": 0.8, "grid": True, "dump": True},
            {"name": "home_r58_multitree", "layout": p(GEN / "r58_multi_tree_mix.json"), "camX": town60_cam["camX"], "camY": town60_cam["camY"],
             "ortho": town60_cam["ortho"], "progress": 0.25, "delay": 0.8, "grid": True, "dump": True},
            {"name": "east_r58_fixed", "layout": p(REVISED / "town60_mixed_rev.json"), "camX": 11.5414, "camY": 1.3711, "ortho": 2.0,
             "progress": 0.25, "delay": 0.7, "grid": True, "dump": True},
            {"name": "east_r58_snug_close", "layout": p(GEN / "r58_edge_snug.json"), "camX": 9.25, "camY": 1.05, "ortho": 1.45,
             "progress": 0.25, "delay": 0.7, "grid": True, "dump": True},
            {"name": "trees_r58_cluster", "layout": p(GEN / "r58_multi_tree_mix.json"), "camX": 4.65, "camY": 1.15, "ortho": 1.85,
             "progress": 0.25, "delay": 0.7, "grid": True, "dump": True},
            {"name": "trees_r58_cypress_maple", "layout": p(GEN / "r58_multi_tree_mix.json"), "camX": 4.45, "camY": 1.1, "ortho": 1.05,
             "progress": 0.25, "delay": 0.7, "grid": False, "dump": False},
            {"name": "trees_r58_oak_pink_palm", "layout": p(GEN / "r58_multi_tree_mix.json"), "camX": 4.3, "camY": 0.55, "ortho": 1.55,
             "progress": 0.25, "delay": 0.7, "grid": False, "dump": False},
            {"name": "town60_rev_dusk", "layout": p(REVISED / "town60_mixed_rev.json"), "camX": town60_cam["camX"], "camY": town60_cam["camY"],
             "ortho": town60_cam["ortho"], "progress": 0.62, "delay": 0.8, "grid": False, "dump": False},
        ],
        "stopPlayWhenDone": True,
    }
    json.dump(visual, open(SHOTS / "plan_visual.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

    seeds = {"outDir": p(SHOTS / "seeds"), "shots": [], "stopPlayWhenDone": True}
    for i in range(5601, 5621):
        name = f"random_{i}"
        c = rnd[name]
        seeds["shots"].append({
            "name": f"r58_{name}", "layout": p(REVISED / f"random_{i}_rev.json"),
            "camX": c["camX"], "camY": c["camY"], "ortho": c["ortho"],
            "progress": 0.25, "delay": 0.6, "grid": False, "dump": True,
        })
    json.dump(seeds, open(SHOTS / "plan_seeds.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("plans written")


if __name__ == "__main__":
    main()
