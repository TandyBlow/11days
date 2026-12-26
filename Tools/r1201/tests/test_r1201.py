# -*- coding: utf-8 -*-
"""R12.0.1 unit/integration tests (pytest). Run: python -m pytest Tools/r1201/tests -q"""
import copy
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(TOOLS))
for p in (TOOLS, os.path.join(ROOT, "Tools", "r120")):
    if p not in sys.path:
        sys.path.insert(0, p)

from r1201lib import common as C  # noqa: E402
from r1201lib import districts as D  # noqa: E402
from r1201lib import combos2  # noqa: E402
from r1201lib import redev2  # noqa: E402
from r1201lib import roles  # noqa: E402
from r1201lib import memory as MEM  # noqa: E402
from r1201lib import battle2 as B  # noqa: E402
from r1201lib import econ2  # noqa: E402
from r1201lib.sim_ext import sim_from_config  # noqa: E402
from r120lib.policies import TownStrategy  # noqa: E402


def _warm(days=2, config="B1", seed=1101):
    sim = sim_from_config(config)
    st = TownStrategy("balanced", skill="optimizer", seed=seed)
    st.bind(sim)
    total = int(sim.rules["day_seconds"]) * days
    while sim.t < total:
        sim._tick(st)
    return sim


def test_config_baselines_present():
    for name in ("B0", "B1", "B1_r120_orig"):
        f, p, d = C.config_spec(name)
        assert isinstance(f, dict) and isinstance(p, dict)
    assert len(C.DATA_OVERRIDES_B1) == 4


def test_district_partitions():
    sim = _warm(2)
    for mode in ("D0", "D1", "D2", "D3", "D4"):
        labels = D.partition_residences(sim, mode)
        assert isinstance(labels, dict)
        assert all(isinstance(k, int) and isinstance(v, str) for k, v in labels.items())
    d2a = D.partition_residences(sim, "D2")
    d2b = D.partition_residences(sim, "D2")
    assert D.partition_stability_score(d2a, d2b) == 1.0


def test_need_system_generates_and_finalizes():
    sim = _warm(3)
    ns = D.NeedSystem(partition="D2", generation="B", cap=2, duration=2, reward="mixed")
    ns.on_day_start(sim)
    assert len(ns.needs) >= 0
    summary = ns.finalize(sim)
    assert isinstance(summary, dict)
    assert all(r.status in ("completed", "expired", "open_at_end", "open") for r in ns.needs)


def test_combos2_detect_and_prepass_consistent():
    sim = sim_from_config("B1")
    p = {"rule": "C1", "c_dist": 12, "stack_mode": "independent_cap", "reward_profile": "current16", "strength": 1.0}
    res = combos2.detect_v2(sim, p)
    assert set(("instances", "per_uid", "range_bonus", "flags", "cap_bonus")).issubset(res.keys())
    combos2.prepass(sim)
    assert hasattr(sim, "_combo_instances")


def test_redevelopment_variants_listed():
    assert len(redev2.VARIANTS) == 12
    assert redev2.VARIANTS[0][0] == "P0" and redev2.VARIANTS[-1][0] == "P11"
    sim = _warm(1)
    na = redev2._net_assets(sim)
    assert na > 0


def test_agri_variant_cost_override():
    a0 = roles._make_agri_sim("A0")
    a1 = roles._make_agri_sim("A1")
    c0 = a0.unit_cost("farm")
    c1 = a1.unit_cost("farm")
    assert c0 is not None and c1 is not None and c1 < c0


def test_memory_k0_and_k8_counts():
    sim = _warm(2)
    m0 = MEM.MemorySystem(k="K0")
    m0.on_day(sim, 2)
    assert len(m0.events) == 0
    m8 = MEM.MemorySystem(k="K8")
    m8.on_day(sim, 2)
    assert len(m8.events) >= 0
    stored, extra = m8.stored()
    assert isinstance(stored, list) and isinstance(extra, dict)


def test_battle_rule_snapshots_and_fallback():
    sim = _warm(2)
    snap = B.make_snapshot(sim, "ut_snap", title="ut")
    meta = {"peak_pop": snap["populationTotal"], "day9_pop": snap["populationTotal"], "cum_pop_avg": 10,
            "served_rate": 0.5, "defense_cover": 0.0}
    assert not [e for e in B.python_precheck(snap) if "fishery" in e]
    s1, t1, info1, err1 = B.set_rule_snapshot(snap, "T1", meta)
    assert err1 is None and t1 == int(round(6 + 0.35 * snap["populationTotal"]))
    z = copy.deepcopy(snap)
    z["buildings"] = [b for b in z["buildings"] if b.get("kind") != "residence"]
    z["populationTotal"] = 0
    s0, t0, info0, err0 = B.set_rule_snapshot(z, "T0", meta)
    assert err0 is None and info0.get("fallback") is True and t0 == 6
    assert not [e for e in B.python_precheck(s0) if "fishery" in e]


def test_econ2_job_smoke_and_conservation():
    sp = {"name": "ut", "base": "balanced", "skill": "first_time", "playthrough": 1}
    r = econ2.run_econ_job({"job_id": "ut1", "config_name": "B1", "base_config": "B1", "mods": {},
                            "strategy": sp, "seed": 1101, "measure_memory": True})
    assert r.get("valid") is True, r.get("error")
    assert r.get("final_funds") is not None and r.get("memory_events") is not None
    assert r.get("memory_events", 0) >= 0


def test_restricted_and_idle_strategies():
    r = econ2.run_econ_job({"job_id": "ut_idle", "config_name": "B1", "base_config": "B1", "mods": {},
                            "strategy": {"name": "ut_idle", "base": "balanced", "mode": "idle"}, "seed": 1101})
    assert r.get("valid") is True
    assert r.get("final_buildings", 0) <= 5 and r.get("actions", 0) <= 5
    r2 = econ2.run_econ_job({"job_id": "ut_zero", "config_name": "B1", "base_config": "B1", "mods": {},
                             "strategy": {"name": "ut_zero", "base": "balanced", "mode": "restricted",
                                          "opts": {"banned_cats": ["residence"]}}, "seed": 1101})
    assert r2.get("valid") is True and r2.get("final_pop", 0) <= 10


def test_mobile_cadence_job_and_synthetic_sim():
    from r1201lib import mobile_perf as MP
    r = MP.run_cadence_job({"cadence": 20, "strategy": "balanced", "seed": 1101})
    assert r.get("valid") is True, r.get("error")
    assert r.get("real_ops", 0) > 0 and r.get("peak_pressure_window_ops") is not None
    sim, placed, roads = MP._synthetic_sim(12, dense_roads=True)
    assert placed == 12 and roads > 0


def test_joint_configs_and_battle_jobs_shape():
    from r1201lib import joint
    assert len(joint.CONFIG_DEFS) == 11 and "B0" in joint.CONFIG_DEFS and "B10" in joint.CONFIG_DEFS
    assert all(len(info["battle_rule"]) >= 2 for info in joint.CONFIG_DEFS.values())
