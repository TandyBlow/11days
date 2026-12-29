# -*- coding: utf-8 -*-
"""Generate A-E manual-rules config variants (full config + manual object) under configs/."""
import copy
import io
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BASE = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
OUT = os.path.join(HERE, "configs")

BASE_RESTOCK = {
    "grocery": 16, "bakery": 10, "fish_shop": 10, "flower_shop": 8,
    "cafe": 12, "pottery_shop": 10, "coastal_restaurant": 18, "stall": 8,
}


def manual(d):
    m = {
        "enabled": True,
        "stage_anim_sec": 0.45,
        "stage_area_rules": [[16.0, 2.0], [24.0, 3.0], [36.0, 4.0], [1000000.0, 5.0]],
        "stages_by_bid": {},
        "residence_cycle_sec": 14.0,
        "residence_accumulate": False,
        "shop_default_restock": 12.0,
        "restock_by_bid": copy.deepcopy(BASE_RESTOCK),
        "shop_open_max_sec": 30.0,
    }
    m.update(d)
    return m


VARIANTS = {
    "A_baseline": {
        "desc": "A baseline: residence cycle 14s, blocking one-pending, shop open 30s, base restock",
        "manual": manual({}),
    },
    "B_residence_cycle": {
        "desc": "B: residence cycle 28s (per-cycle rent doubles, income/min unchanged when collected in time)",
        "manual": manual({"residence_cycle_sec": 28.0}),
    },
    "C_accumulate": {
        "desc": "C: residence accumulation enabled (pending keeps accruing across missed collects, no one-pending block)",
        "manual": manual({"residence_accumulate": True}),
    },
    "D_shop_window": {
        "desc": "D: shop open max 60s + restock batch +50%",
        "manual": manual({
            "shop_open_max_sec": 60.0,
            "shop_default_restock": 18.0,
            "restock_by_bid": {k: v * 1.5 for k, v in BASE_RESTOCK.items()},
        }),
    },
    "E_combined": {
        "desc": "E: B + D + C (residence cycle 28s, accumulate on, shop open 60s, restock +50%); C included because it stabilized high-interval/casual blocking",
        "manual": manual({
            "residence_cycle_sec": 28.0,
            "residence_accumulate": True,
            "shop_open_max_sec": 60.0,
            "shop_default_restock": 18.0,
            "restock_by_bid": {k: v * 1.5 for k, v in BASE_RESTOCK.items()},
        }),
    },
}


def main():
    os.makedirs(OUT, exist_ok=True)
    base = json.load(io.open(BASE, encoding="utf-8"))
    for name, v in VARIANTS.items():
        cfg = copy.deepcopy(base)
        cfg["manual"] = v["manual"]
        cfg["_pacing_variant"] = {"name": name, "desc": v["desc"]}
        io.open(os.path.join(OUT, name + ".json"), "w", encoding="utf-8").write(
            json.dumps(cfg, ensure_ascii=False, indent=1))
        print(name, v["desc"])


if __name__ == "__main__":
    main()
