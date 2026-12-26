# -*- coding: utf-8 -*-
"""R12.1 formal reference tests (B1 rules + 4 data overrides + anti-farm rebate + dirty_routes fix)."""
import os
import sys

import pytest

HERE = os.path.dirname(os.path.abspath(__file__))
R121 = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(R121))
for p in (R121, os.path.join(ROOT, "Tools", "r120")):
    if p not in sys.path:
        sys.path.insert(0, p)

from r121lib import common as C  # noqa: E402
import econlab.maps as emaps  # noqa: E402


def _sim(funds=20000, playthrough=1, stock=None):
    s = C.make_r121_sim(playthrough=playthrough)
    s.free_mode = True
    s.funds = funds
    s.day_stats["start_funds"] = funds
    if stock is not None:
        s.stock = stock
        s.day_stats["start_stock"] = stock
    return s


def _roads(s):
    for x in range(30, 44, 2):
        assert s.place("road", x, 44, quiet=True) is not None
    for y in range(44, 74, 2):
        assert s.place("road", 44, y, quiet=True) is not None


def _place_near(s, bid, x0, y0, rad=14, **kw):
    for d in range(rad + 1):
        for dy in range(-d, d + 1):
            for dx in range(-d, d + 1):
                if max(abs(dx), abs(dy)) != d:
                    continue
                x, y = x0 + dx, y0 + dy
                if s.can_place(bid, x, y):
                    b = s.place(bid, x, y, **kw)
                    if b is not None:
                        return b
    return None


def _roundtrip(sim, state):
    orig = emaps.make_map
    emaps.make_map = lambda kind, seed: sim.map if kind == "unity_sample_scene" else orig(kind, seed)
    try:
        return C.R121Sim.from_state(state, sim.data)
    finally:
        emaps.make_map = orig


def test_data_overrides_and_rules():
    s = _sim()
    by = s.data["by_id"]
    assert by["stilt_house"]["cost"] == 330
    assert by["stilt_house"]["coast_pop"] == 5
    assert by["villa"]["income"] == 300
    assert by["pottery_shop"]["price"] == 46
    assert by["coastal_restaurant"]["sales"] == 24
    rules = C.load_r12_rules()
    assert rules["schema"] == "r12-rules-1"
    assert len(rules["combos"]) == 16
    assert s.flag["m2"] == "C" and s.p["m2"]["range"] == 20 and s.p["m2"]["halflife"] == 10
    assert s.p["m1"]["c_dist"] == 12
    assert s.p["m4"]["move_scheme"] == "C" and s.p["m4"]["fee_after_quota"] == 0.05
    assert s._decay(11) == pytest.approx(0.5)
    assert s._decay(1) == 1.0


def test_move_fee_free_once_then_5pct_state_roundtrip_and_day_reset():
    s = _sim(funds=5000)
    _roads(s)
    stall = _place_near(s, "stall", 46, 46, rad=4, active=True)
    assert stall is not None
    f0 = s.funds
    assert s.move(stall.uid, stall.x, stall.y + 4, quiet=True)
    assert s.funds == pytest.approx(f0), "first move of day free"
    assert s._moves_today == 1
    rx, ry = stall.x, stall.y + 4
    while not s.can_place("stall", rx, ry + 4):
        ry += 2
    assert s.move(stall.uid, rx, ry + 4, quiet=True)
    assert s.funds == pytest.approx(f0 - 0.05 * 69)
    assert s.r120_flow["move_fee"] == pytest.approx(0.05 * 69)
    r = _roundtrip(s, s.export_state())
    assert r._moves_today == 2
    assert r._moves_total == 2
    f1 = r.funds
    nx = r.by_uid[stall.uid].x
    ny = r.by_uid[stall.uid].y
    while not r.can_place("stall", nx, ny + 4):
        ny += 2
    assert r.move(stall.uid, nx, ny + 4, quiet=True)
    assert r.funds == pytest.approx(f1 - 0.05 * 69), "reload must not reset free move quota"
    while r.t < 119:
        r._tick(None)
    r._tick(None)
    assert r.day == 2 and r._moves_today == 0
    assert r._move_fee(r.by_uid[stall.uid]) == 0.0


def test_combo_rebate_paid_once_antifarm_and_state_roundtrip():
    s = _sim()
    _roads(s)
    farm = s.place("farm", 46, 46, active=True)
    ranch = s.place("ranch", 46, 50, active=True)
    assert farm is not None and ranch is not None
    assert not s._combo_instances
    market = s.place("market", 46, 56, active=True)
    assert market is not None
    s._recompute()
    assert any(i["combo"] == "country_market" for i in s._combo_instances)
    rebate = 0.10 * (69 + 690 + 759)
    assert s.r120_flow["combo_rebate"] == pytest.approx(rebate)
    assert "country_market" in s._combo_rebated_types
    s.demolish(farm.uid)
    s._recompute()
    assert not any(i["combo"] == "country_market" for i in s._combo_instances)
    farm2 = s.place("farm", 46, 46, active=True)
    assert farm2 is not None
    s._recompute()
    assert any(i["combo"] == "country_market" for i in s._combo_instances)
    assert s.r120_flow["combo_rebate"] == pytest.approx(rebate), "rebate never repeats for same combo type"
    r = _roundtrip(s, s.export_state())
    assert "country_market" in r._combo_rebated_types
    assert r.r120_flow["combo_rebate"] == pytest.approx(rebate)
    f_uid = next(b.uid for b in r.buildings if b.bid == "farm")
    r.demolish(f_uid)
    r._recompute()
    r.place("farm", 46, 46, active=True)
    r._recompute()
    assert r.r120_flow["combo_rebate"] == pytest.approx(rebate)


def test_dirty_routes_fix_detects_combo_when_production_placed_last():
    s = _sim()
    _roads(s)
    stall = s.place("stall", 46, 44, active=True)
    bakery = s.place("bakery", 46, 50, active=True)
    assert stall is not None and bakery is not None
    s._recompute()
    assert not any(i["combo"] == "sweet_corner" for i in s._combo_instances)
    orchard = s.place("orchard", 46, 56, active=True)
    assert orchard is not None
    s._recompute()
    assert any(i["combo"] == "sweet_corner" for i in s._combo_instances), "dirty_routes refreshes on every recompute"
    assert bakery.b["price"] == pytest.approx(15.4 * 1.08)
    assert orchard.b["yield"] == pytest.approx(30.0 * 1.08)
    assert s.inventory_cap() == pytest.approx(400.0 + 30.0)


def test_routes_decay_and_spill():
    s = _sim(stock=100)
    _roads(s)
    stalls = [s.place("stall", 46, y, active=True) for y in (44, 56)]
    huts = [_place_near(s, "harbor_hut", 46, 62, rad=6, active=True),
            _place_near(s, "harbor_hut", 46, 66, rad=8, active=True)]
    assert all(stalls) and all(huts)
    s._recompute()
    routed = [u for u in s.routes]
    assert len(routed) >= 1
    rl = s.routes[routed[0]]
    w = s._decay(rl[0][0])
    assert w == pytest.approx(0.5 ** ((rl[0][0] - 1) / 10.0))
    s._tick(None)
    f = s.r120_flow
    assert f["potential_demand"] > 0 and f["fulfilled"] > 0
    assert f["reachable_demand"] + f["decay_loss"] + f["unmet_no_route"] == pytest.approx(f["potential_demand"], abs=1e-9)
    assert f["fulfilled"] + f["unmet_capacity"] + f["unmet_stock"] == pytest.approx(f["reachable_demand"], abs=1e-9)


def test_formal_fixtures_regenerated():
    import json
    p = os.path.join(ROOT, "Tools", "EconomyR3", "fixtures", "realmap", "real_p1_9day.json")
    with open(p, encoding="utf-8") as fh:
        fx = json.load(fh)
    sm = fx["expected"]["summary"]
    assert sm["final_funds"] == pytest.approx(9978.33)
    assert sm["final_stock"] == pytest.approx(587.07)
    assert sm["final_pop"] == 317
    assert len(fx["actions"]) == 177
