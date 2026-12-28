# -*- coding: utf-8 -*-
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (R1221, os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import r1221_run as run  # noqa: E402
from r120lib import policies  # noqa: E402
from r120lib import baseline  # noqa: E402
from r1201lib import common as C  # noqa: E402
from r120lib import combos  # noqa: E402
from r1221lib import overrides  # noqa: E402


def _load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def test_seed_split_isolated():
    s = _load(run.SEEDS_PATH)
    tr, va, ho = s["primary"]["train"], s["primary"]["valid"], s["primary"]["holdout"]
    assert len(tr) == 18 and len(va) == 6 and len(ho) == 6
    assert len(set(tr) | set(va) | set(ho)) == 30
    assert not (set(tr) & set(va) or set(tr) & set(ho) or set(va) & set(ho))
    assert s["map_seed"] in va and s["map_seed"] not in ho
    assert not (set(s["calibration"]) & (set(tr) | set(va) | set(ho)))


def test_arm_counts_and_control_reuse():
    arms = _load(run.ARMS_PATH)
    seeds = _load(run.SEEDS_PATH)["primary"]
    all_seeds = seeds["train"] + seeds["valid"] + seeds["holdout"]
    jobs = run.materialize_primary_jobs(all_seeds, arms)
    assert len(jobs) == 1560
    by_group = {}
    for j in jobs:
        by_group[j["group"]] = by_group.get(j["group"], 0) + 1
    assert by_group["baseline"] == 180
    assert by_group["A"] == 300
    assert by_group["B"] == 210
    assert by_group["C"] + by_group["D"] == 870
    # controls are reused, not re-run inside A/B
    assert all(j["strategy"] == "balanced" for j in jobs if j["group"] in ("A", "B"))
    c_arms = [g for g in arms["groups"] if g["id"] == "C"][0]["arms"]
    d_arms = [g for g in arms["groups"] if g["id"] == "D"][0]["arms"]
    assert len(c_arms) == 8 and len(d_arms) == 7
    joint = [j for j in jobs if j.get("probe") == "civic_decor_probe"]
    # unique arm ids in joint: C control + 7 C variants + 6 D variants = 14
    assert len({j["arm_id"] for j in joint}) == 14
    assert len(joint) == 14 * 30
    # A2 cap scan has 24/48/96; cap 120 is A1 interval 1.0, no duplicate
    a_ids = [a["id"] for a in [g for g in arms["groups"] if g["id"] == "A"][0]["arms"]]
    assert len(a_ids) == 10 and sum(1 for x in a_ids if x.startswith("A2_")) == 3
    b_ids = [a["id"] for a in [g for g in arms["groups"] if g["id"] == "B"][0]["arms"]]
    assert len(b_ids) == 7 and "B4_rotated_slot_candidates" in b_ids


def test_calibration_jobs_exact_60():
    jobs = run.calibration_jobs()
    assert len(jobs) == 60
    assert sum(1 for j in jobs if j["terrain"]) == 24
    assert sum(1 for j in jobs if not j["terrain"]) == 36
    assert {j["strategy"] for j in jobs if not j["terrain"]} == {
        "balanced", "district", "grid_infill", "themed_districts", "civic_beautify", "max_coverage"}


def test_base_slots_parity_with_r120():
    policies._CACHE.clear()
    orig = copy.deepcopy(policies._slots())
    blocks, _parents = overrides.load_skeleton("base")
    mine = overrides.build_slots(overrides.formal_policy_data(), blocks)
    assert set(orig) == set(mine)
    for bid in orig:
        assert orig[bid] == mine[bid], bid


def test_skeleton450_valid():
    blocks, parents = overrides.load_skeleton("450")
    assert len(blocks) == 450 and len(parents) == 450
    assert len(set(blocks)) == 450
    assert all(p < i for i, p in enumerate(parents) if i > 0) and parents[0] == -1
    m = baseline.load_map()
    plaza = set(baseline.PLAZA_CELLS)
    for x, y in blocks:
        assert 0 <= x <= m.w - 2 and 0 <= y <= m.h - 2
        for yy in range(y, y + 2):
            for xx in range(x, x + 2):
                assert m.cells[yy * m.w + xx] == 0, (x, y)
                assert (xx, yy) not in plaza, (x, y)


def test_overrides_apply_and_rotated():
    sim_d, pol_d = overrides.base_sim_data(), overrides.formal_policy_data()
    before = copy.deepcopy(pol_d["by_id"]["road"]["cost"])
    ov = {"order_interval": 2.0, "build_time": 2.0, "road_cost": 3.0,
          "public_cost_mult": 0.5, "public_aura_mult": 1.5,
          "public_footprint": {"clinic": [4, 4]}, "decor_cost_mult": 0.5,
          "decor_adjacency_mult": 1.5, "rotated_slots": True}
    overrides.apply_overrides(sim_d, pol_d, ov)
    assert sim_d["rules"]["order_interval"] == 2.0 and sim_d["rules"]["build_time"] == 2.0
    assert sim_d["by_id"]["road"]["cost"] == 3.0 and pol_d["by_id"]["road"]["cost"] == 3.0
    assert sim_d["by_id"]["road"]["cost"] != before
    assert abs(pol_d["by_id"]["clinic"]["cost"] - 483 * 0.5) < 1e-9
    assert abs(pol_d["by_id"]["clinic"]["clinic_life_discount"] - 0.25 * 1.5) < 1e-9
    assert pol_d["by_id"]["clinic"]["w"] == 4 and pol_d["by_id"]["clinic"]["h"] == 4
    assert abs(pol_d["by_id"]["big_tree"]["cost"] - 28 * 0.5) < 1e-9
    assert abs(pol_d["by_id"]["big_tree"]["adj_res_income"] - 0.05 * 1.5) < 1e-9
    assert "stone_house__r90" in pol_d["by_id"] and pol_d["by_id"]["stone_house__r90"]["w"] == 6
    assert "garden_cabin__r90" not in pol_d["by_id"]
    slots = overrides.build_slots(pol_d, overrides.load_skeleton("base")[0])
    assert "stone_house__r90" in slots and slots["stone_house__r90"]


def test_rules_parity_r12_json_vs_python_b1():
    rules = _load(os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json"))
    b1 = C.CONFIGS["B1"]
    assert b1["data_overrides"] == rules["overrides"]
    assert b1["params"]["m1"]["c_dist"] == rules["m1"]["c_dist"]
    assert b1["params"]["m1"]["stack_mode"] == rules["m1"]["stack_mode"]
    assert b1["params"]["m2"]["range"] == rules["m2"]["range"]
    assert b1["params"]["m2"]["halflife"] == rules["m2"]["halflife"]
    assert b1["params"]["m2"]["decay"] == rules["m2"]["decay"]
    assert b1["params"]["m4"]["move_scheme"] == rules["m4"]["move_scheme"]
    assert b1["params"]["m4"]["fee_after_quota"] == rules["m4"]["fee_after_quota"]
    py_combos = {c["id"]: c for c in combos.COMBO_DEFS}
    for c in rules["combos"]:
        pc = py_combos.get(c["id"])
        assert pc is not None, c["id"]
        assert pc["members"] == c["members"]
        assert pc["rewards"] == c["rewards"]
    assert len(py_combos) == len(rules["combos"])
