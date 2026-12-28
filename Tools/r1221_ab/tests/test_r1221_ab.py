# -*- coding: utf-8 -*-
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R1221_AB = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221_AB)
ROOT = os.path.dirname(TOOLS)
for _p in (R1221_AB, os.path.join(TOOLS, "r1221"), os.path.join(TOOLS, "r120"),
           os.path.join(TOOLS, "r1201"), os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import ab_run  # noqa: E402
from r1221lib import overrides, strategies  # noqa: E402


def _load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def test_frozen_files_match_r1221():
    got = ab_run.verify_frozen()
    assert len(got) == 8
    assert got["Tools/r1221/config/arms.json"] == ab_run.FROZEN_SHA["Tools/r1221/config/arms.json"]


def test_seed_split_and_jobs():
    seeds = _load(ab_run.SEEDS_PATH)["primary"]
    assert len(seeds["train"]) == 18 and len(seeds["valid"]) == 6 and len(seeds["holdout"]) == 6
    assert len(set(seeds["train"] + seeds["valid"] + seeds["holdout"])) == 30
    c = ab_run.control_jobs()
    a = ab_run.group_jobs("A")
    b = ab_run.group_jobs("B")
    assert len(c) == 30 and len(a) == 300 and len(b) == 210
    for jobs, expected in ((c, {"train": 18, "valid": 6, "holdout": 6}),
                           (a, {"train": 180, "valid": 60, "holdout": 60}),
                           (b, {"train": 126, "valid": 42, "holdout": 42})):
        by_split = {}
        for j in jobs:
            by_split[j["split"]] = by_split.get(j["split"], 0) + 1
        assert by_split == expected
    assert all(j["strategy"] == "balanced" for j in c + a + b)
    assert all(j["overrides"] == {} for j in c)
    ids = [j["arm_id"] for j in a + b]
    assert len(set(ids)) == 17


def test_arm_overrides_are_single_variable():
    cfg, groups = ab_run.load_arms()
    for gid, n in (("A", 10), ("B", 7)):
        assert groups[gid]["strategy"] == "balanced"
        assert len(groups[gid]["arms"]) == n
    a = {arm["id"]: arm["overrides"] for arm in groups["A"]["arms"]}
    assert {"A1_interval_4.0", "A1_interval_3.0", "A1_interval_2.0", "A1_interval_1.0"} <= set(a)
    for k in ("A1_interval_4.0", "A1_interval_3.0", "A1_interval_2.0", "A1_interval_1.0"):
        assert set(a[k]) == {"order_interval"}
    for k, cap in (("A2_cap_24", 24), ("A2_cap_48", 48), ("A2_cap_96", 96)):
        assert set(a[k]) == {"order_interval", "daily_action_cap"}
        assert a[k]["order_interval"] == 1.0 and a[k]["daily_action_cap"] == cap
    for k in ("A3_build_time_3.0", "A3_build_time_2.0", "A3_build_time_0.0"):
        assert set(a[k]) == {"build_time"}
    b = {arm["id"]: arm["overrides"] for arm in groups["B"]["arms"]}
    assert b["B1_skeleton_450"] == {"skeleton": "450"}
    assert b["B2_road_cost_3"] == {"road_cost": 3.0}
    assert b["B2_road_cost_8"] == {"road_cost": 8.0}
    for k, n in (("B3_road_batch_1", 1), ("B3_road_batch_4", 4), ("B3_road_batch_16", 16)):
        assert b[k] == {"road_batch": n}
    assert b["B4_rotated_slot_candidates"] == {"rotated_slots": True}


def test_action_limits():
    assert ab_run.action_limit({}) == 24
    assert ab_run.action_limit({"order_interval": 4.0}) == 30
    assert ab_run.action_limit({"order_interval": 3.0}) == 40
    assert ab_run.action_limit({"order_interval": 2.0}) == 60
    assert ab_run.action_limit({"order_interval": 1.0}) == 120
    assert ab_run.action_limit({"order_interval": 1.0, "daily_action_cap": 24}) == 24


def test_strategy_types_for_arms():
    st = strategies.make_strategy("balanced", 5101, arm_overrides={})
    assert type(st) is strategies.TownStrategy
    st = strategies.make_strategy("balanced", 5101, arm_overrides={"daily_action_cap": 48, "order_interval": 1.0})
    assert isinstance(st, strategies.DailyCapStrategy) and st.daily_cap == 48
    st = strategies.make_strategy("balanced", 5101, arm_overrides={"road_batch": 16})
    assert isinstance(st, strategies.RoadBatchStrategy) and st.road_batch == 16
    st = strategies.make_strategy("balanced", 5101, arm_overrides={"rotated_slots": True})
    assert isinstance(st, strategies.RotatedTownStrategy)


def test_overrides_apply_b1_b2_b4():
    sim_d, pol_d = overrides.base_sim_data(), overrides.formal_policy_data()
    overrides.apply_overrides(sim_d, pol_d, {"road_cost": 8.0, "build_time": 0.0})
    assert sim_d["rules"]["build_time"] == 0.0 and pol_d["rules"]["build_time"] == 0.0
    assert sim_d["by_id"]["road"]["cost"] == 8.0 and pol_d["by_id"]["road"]["cost_ng"] == 8.0
    d = overrides.formal_policy_data()
    overrides.add_rotated_variants(d)
    assert "stone_house__r90" in d["by_id"] and d["by_id"]["stone_house__r90"]["w"] == 6
    assert "pottery_shop__r90" in d["by_id"] and d["by_id"]["pottery_shop__r90"]["h"] == 6
    assert "market__r90" not in d["by_id"]
    assert "fountain__r90" not in d["by_id"]
    assert "fishery__r90" not in d["by_id"]
    blocks, parents = overrides.load_skeleton("450")
    assert len(blocks) == 450 and len(parents) == 450


def test_layout_validation():
    class Sim:
        w = 10
        h = 10
        buildings = [None, None]
    layout = [[1, "road", 0, 0, 2, 2, 1], [2, "stall", 2, 0, 2, 2, 1]]
    chk = ab_run.validate_layout(layout, Sim())
    assert chk["valid"]
    bad = [[1, "road", 0, 0, 2, 2, 1], [2, "stall", 1, 1, 2, 2, 1]]
    chk2 = ab_run.validate_layout(bad, Sim())
    assert not chk2["valid"] and chk2["overlap_cells"] > 0
    oob = [[1, "road", 9, 9, 2, 2, 1], [2, "stall", 2, 2, 2, 2, 1]]
    chk3 = ab_run.validate_layout(oob, Sim())
    assert not chk3["valid"]
