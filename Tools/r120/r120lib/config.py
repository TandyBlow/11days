# -*- coding: utf-8 -*-
"""R12.0 experimental configuration (all new mechanics are switches; all off == R11.7.1 rules)."""
import copy
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
R120 = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(R120))
CONFIG_PATH = os.path.join(R120, "config", "r120_config.json")

DEFAULT_CONFIG = {
    "version": "r120-1",
    "flags": {
        "m1": False,       # combos (M1)
        "m2": "A",         # road service model: A baseline, B fixed range, C decay, D decay+capacity, E decay+capacity+public
        "m3": False,       # building differentiation overlay (data overrides + demand/traffic rules)
        "m4": False,       # redevelopment rules (move fee/downtime/quota); batch planner is offline tool
        "m5": False,       # terrain & growth (exploratory)
        "revenue_boost": 0.0,  # equal-revenue control: flat residence income / shop price multiplier add
    },
    "m1": {
        "trigger": "C",          # A footprint adjacency | B fixed radius | C road distance | D same street (no plaza hub)
        "adj_gap": 1.0,
        "b_radius": 8.0,
        "c_dist": 12,
        "d_dist": 14,
        "stack_mode": "independent_cap",  # repeat | building_once | diminish | share_capacity | independent_cap
        "repeat_cap": 3,
        "diminish_cap": 4,
        "diminish_curve": [1.0, 0.6, 0.35, 0.15],
        "share_cap": 2,
    },
    "m2": {
        "range": 20,
        "halflife": 10.0,
        "decay": "exp",
        "service_slots": {"stall": 3, "bakery": 5, "grocery": 8, "fish_shop": 5,
                          "flower_shop": 4, "cafe": 5, "pottery_shop": 3, "coastal_restaurant": 8},
        "public_radius_mult": 1.0,
        "coverage_bonus": 0.30,
        "coverage_items": {"clinic": 0.08, "market": 0.12, "well": 0.05, "clock_tower": 0.06,
                           "lookout": 0.06, "lamp": 0.05, "big_tree": 0.04, "bench": 0.04,
                           "flowerbed": 0.04},
    },
    "m3": {
        "scheme": "E",           # A | B | C | D | E (see m3.py)
        "demand_mult": {},
        "traffic": False,
        "min_traffic": {"bakery": 40, "grocery": 60, "fish_shop": 50, "flower_shop": 40,
                        "cafe": 60, "pottery_shop": 60, "coastal_restaurant": 100},
        "amenity_penalty": 0.0,
    },
    "m4": {
        "move_scheme": "A",      # A current | B fully free | C 1 free/day | D 3 free/day | E 5% | F 10% | G 20% | H first free
        "fee_after_quota": 0.05,
        "free_per_day": 0,
        "fee_pct": 0.0,
        "first_free": False,
        "keep_downtime": True,
    },
    "m5": {
        "terrain": False,
        "growth": False,
        "growth_mode": "days",   # days | combo | sales
        "growth_per_day": 0.02,
        "growth_cap": 0.20,
        "lose_growth_on_move": False,
        "terrain_bonus": {
            "fountain": {"range": 14.0, "bonus": 0.10, "ids": ["stall", "bakery", "grocery", "fish_shop", "flower_shop", "cafe"]},
            "intersection": {"range": 4.0, "bonus": 0.08, "ids": ["stall", "grocery", "bakery"]},
            "rock": {"range": 6.0, "bonus": 0.10, "ids": ["garden_cabin", "courtyard_house", "orchard", "cafe"]},
            "coast": {"range": 6.0, "bonus": 0.08, "ids": ["fishery", "stilt_house", "villa"]},
        },
    },
    "baseline": {
        "strategies": ["balanced_c", "residence_c", "commercial_c", "agriculture_c", "compact_c",
                       "beautify_c", "defense", "organic", "expansion", "mixed_city"],
        "seeds": [1200, 1201, 1202],
    },
    "experiment": {
        "train_seeds": [1101, 1102, 1103],
        "valid_seeds": [2201, 2202, 2203],
        "holdout_seeds": [3301, 3302, 3303],
        "battle_seeds": [20261217, 20261218, 20261219, 20261220, 20261221],
        "workers": 4,
        "decision_frequencies_s": [3, 6, 10, 15, 20],
        "revenue_control_threshold": 0.15,
        "m2_ranges": [8, 12, 16, 20, 24, 32, 48, "all"],
        "coverage_targets": [0.50, 0.65, 0.75, 0.85, 0.90],
        "min_valid_runs": 10000,
    },
}


def deep_update(base, over):
    for k, v in (over or {}).items():
        if isinstance(v, dict) and isinstance(base.get(k), dict):
            deep_update(base[k], v)
        else:
            base[k] = v
    return base


def load_config(path=None):
    cfg = copy.deepcopy(DEFAULT_CONFIG)
    p = path or CONFIG_PATH
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            deep_update(cfg, json.load(f))
    return cfg


def save_config(cfg, path=None):
    p = path or CONFIG_PATH
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "w", encoding="utf-8") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=1)
