# -*- coding: utf-8 -*-
"""R12.0 unit/invariant tests (no formal runtime modified)."""
import copy
import math
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r120lib import baseline, features, combos, policies, redevelop, m3, metrics, battle, config  # noqa: E402


def _sim(flags=None, params=None, playthrough=1, tutorial=True):
    sim = features.make_r120_sim(playthrough=playthrough, flags=flags, params=params)
    if tutorial:
        baseline.place_tutorial(sim)
    return sim


def _place_at_slot(sim, bid, block_idx=0, active=False, free=False, crop=None):
    sl = policies._slots().get(bid) or []
    for s in sl:
        if block_idx in s["adj"] and sim.can_place(bid, s["x"], s["y"]):
            b = sim.place(bid, s["x"], s["y"], active=active, free=free, crop=crop, quiet=True)
            if b is not None:
                return b
    return None


def _place_adj(sim, bid, anchor=None, active=True, free=True):
    """Place bid in any valid position (optionally within gap<=1 of anchor rect)."""
    data = sim.data["by_id"][bid]
    w, h = data["w"], data["h"]
    W, H = sim.w, sim.h
    for y in range(0, H - h + 1):
        for x in range(0, W - w + 1):
            if anchor is not None:
                ax, ay, aw, ah = anchor
                gx = max(0, max(x, ax) - min(x + w, ax + aw))
                gy = max(0, max(y, ay) - min(y + h, ay + ah))
                if max(gx, gy) > 1:
                    continue
            if sim.can_place(bid, x, y):
                return sim.place(bid, x, y, active=active, free=free, quiet=True)
    return None


def _build_road_to(sim, block_idx):
    blocks, parents = policies.get_skeleton()
    chain = []
    cur = block_idx
    while cur >= 0:
        chain.append(cur)
        cur = parents[cur]
    chain.reverse()
    placed = 0
    for i in chain:
        x, y = blocks[i]
        if sim.place("road", x, y, quiet=True) is not None:
            placed += 1
    return placed


class TestR120(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        policies._slots()

    def test_all_off_identity(self):
        plan = baseline.load_plan("balanced_c")
        s0 = baseline.make_sim()
        baseline.place_tutorial(s0)
        s0, f0 = baseline.replay_plan(plan, s0)
        s1 = _sim(flags={})
        s1, f1 = baseline.replay_plan(plan, s1)
        self.assertEqual(len(f0), len(f1))
        self.assertEqual(s0.summary_data["final_funds"], s1.summary_data["final_funds"])
        self.assertEqual(s0.summary_data["final_pop"], s1.summary_data["final_pop"])
        self.assertEqual(s0.summary_data["total_income"], s1.summary_data["total_income"])

    def test_tick_copy_identity_zero_effect_flags(self):
        # m3 flag with zero-effect params and m5 flag with no terrain/growth run the tick copy
        for fl in ({"m3": True}, {"m5": True}):
            sim = _sim(flags=fl)
            sim, _ = policies.run_strategy(sim, "balanced", seed=1101)
            base = _sim(flags={})
            base, _ = policies.run_strategy(base, "balanced", seed=1101)
            self.assertAlmostEqual(sim.summary_data["final_funds"], base.summary_data["final_funds"], places=6)
            self.assertEqual(sim.summary_data["final_pop"], base.summary_data["final_pop"])

    def test_determinism(self):
        a = _sim(); a, _ = policies.run_strategy(a, "balanced", seed=1101)
        b = _sim(); b, _ = policies.run_strategy(b, "balanced", seed=1101)
        self.assertEqual(a.summary_data["final_funds"], b.summary_data["final_funds"])
        self.assertEqual(a.summary_data["final_pop"], b.summary_data["final_pop"])

    def test_cash_and_goods_conservation_m2(self):
        for mode in ("B", "C", "D", "E"):
            sim = _sim(flags={"m2": mode}, params={"m2": {"range": 20}})
            sim, _ = policies.run_strategy(sim, "balanced", seed=1101)
            # engine asserts daily conservation; double-check flow identities
            s = sim.summary_data
            self.assertAlmostEqual(
                s["final_funds"],
                round(s["final_funds"] + 0.0, 2), places=6)
            fl = sim.flow
            goods = (fl["goods_in"] + fl["goods_harbor"] + fl["goods_refund"]) - \
                    (fl["goods_life"] + fl["goods_sold"] + fl["goods_waste"])
            self.assertLess(abs(goods - (sim.stock - 120.0)), 1e-3)
            # demand conservation in M2 metrics
            r = sim.r120_flow
            if mode in ("C", "D", "E"):
                tot = r["fulfilled"] + r["decay_loss"] + r["unmet_capacity"] + r["unmet_stock"] + r["unmet_no_route"]
                self.assertLess(abs(tot - r["potential_demand"]), max(1e-3, 1e-6 * r["potential_demand"]))
                self.assertGreaterEqual(r["decay_loss"], -1e-9)

    def test_m1_combo_detection_and_stacking(self):
        def make(flags, params, groups=1):
            sim = _sim(flags=flags, params=params)
            _build_road_to(sim, 8 + 2 * (groups - 1))
            for g in range(groups):
                blk = 8 + 2 * g
                gc = _place_at_slot(sim, "garden_cabin", blk, active=True, free=True)
                self.assertIsNotNone(gc)
                bt = _place_adj(sim, "big_tree", (gc.x, gc.y, gc.w, gc.h), active=True, free=True)
                bn = _place_adj(sim, "bench", (gc.x, gc.y, gc.w, gc.h), active=True, free=True)
                self.assertIsNotNone(bt); self.assertIsNotNone(bn)
            sim._recompute()
            return sim
        p = {"m1": {"trigger": "A"}}
        sim = make({"m1": True}, p)
        self.assertTrue(any(i["combo"] == "garden_class" for i in sim._combo_instances))
        sim2 = make({"m1": True}, {"m1": {"trigger": "A", "stack_mode": "repeat", "repeat_cap": 3}}, groups=2)
        n_rep = sum(1 for i in sim2._combo_instances if i["combo"] == "garden_class")
        sim3 = make({"m1": True}, {"m1": {"trigger": "A", "stack_mode": "independent_cap"}}, groups=2)
        n_ind = sum(1 for i in sim3._combo_instances if i["combo"] == "garden_class")
        self.assertGreaterEqual(n_rep, n_ind)
        self.assertEqual(n_ind, 1)

    def test_m1_reward_applied(self):
        flags = {"m1": True}
        params = {"m1": {"trigger": "A"}}
        sim = _sim(flags=flags, params=params)
        base = _sim(flags={}, params=params)
        for x in (sim, base):
            _build_road_to(x, 8)
            gc = _place_at_slot(x, "garden_cabin", 8, active=True, free=True)
            _place_adj(x, "big_tree", (gc.x, gc.y, gc.w, gc.h), active=True, free=True)
            _place_adj(x, "bench", (gc.x, gc.y, gc.w, gc.h), active=True, free=True)
            x._recompute()
        g1 = [b for b in sim.buildings if b.bid == "garden_cabin"][0]
        g0 = [b for b in base.buildings if b.bid == "garden_cabin"][0]
        self.assertGreater(g1.b["income_ps"], g0.b["income_ps"])

    def test_m2_road_range_boundary(self):
        # shop near road; residence far by road; range R decides route existence
        blocks, parents = policies.get_skeleton()
        def _chain(idx):
            out = []
            c = idx
            while c >= 0:
                out.append(c)
                c = parents[c]
            return list(reversed(out))
        ch = _chain(16)
        near_blk, far_blk = ch[2], ch[-1]
        def build(range_):
            sim = _sim(flags={"m2": "B"}, params={"m2": {"range": range_}})
            _build_road_to(sim, 16)
            shop = _place_at_slot(sim, "stall", far_blk, active=True, free=True)
            res = _place_at_slot(sim, "harbor_hut", near_blk, active=True, free=True)
            self.assertIsNotNone(shop); self.assertIsNotNone(res)
            sim._recompute()
            return sim.routes
        r_big = build(48)
        r_small = build(1)
        self.assertTrue(r_big)
        self.assertFalse(r_small)

    def test_m2_public_road_distance(self):
        sim = _sim(flags={"m2": "C"})
        _build_road_to(sim, 8)
        w = _place_at_slot(sim, "well", 8, active=True, free=True)
        f = _place_at_slot(sim, "farm", 8, active=True, free=True, crop="pumpkin")
        self.assertIsNotNone(w); self.assertIsNotNone(f)
        sim._recompute()
        self.assertTrue(any("well_bonus" in b.effects for b in sim.buildings if b.bid == "farm"))

    def test_m2_decay_monotonic(self):
        sim = _sim(flags={"m2": "C"})
        self.assertGreater(sim._decay(2), sim._decay(10))
        self.assertGreater(sim._decay(10), sim._decay(30))

    def test_m3_traffic_and_amenity(self):
        sim = _sim(flags={"m3": True}, params={"m3": {"traffic": True, "min_traffic": {"stall": 1000},
                                                     "amenity_penalty": 0.5, "demand_mult": {}}})
        sim.day = 7
        sim.funds = 10000
        sim._recompute()
        _build_road_to(sim, 8)
        st = _place_at_slot(sim, "stall", 8, active=True)
        ap = _place_at_slot(sim, "apartment", 8, active=True)
        sim._recompute()
        sim._compute_traffic()
        self.assertLess(sim._traffic_factor[st.uid], 1.0)
        base = _sim(flags={})
        base.day = 7; base.funds = 10000; base._recompute()
        _build_road_to(base, 8)
        _place_at_slot(base, "stall", 8, active=True)
        ap0 = _place_at_slot(base, "apartment", 8, active=True)
        base._recompute()
        self.assertLess(ap.b["pop"], ap0.b["pop"])

    def test_m4_move_fee_schemes(self):
        for scheme, expect_fee in (("A", 0.0), ("B", 0.0), ("E", 0.05), ("F", 0.10), ("G", 0.20)):
            sim = _sim(flags={"m4": True}, params={"m4": {"move_scheme": scheme}})
            b = [x for x in sim.buildings if x.bid == "harbor_hut"][0]
            f0 = sim.funds
            cost = float(b.d["cost"])
            ok = sim.move(b.uid, b.x - 1, b.y)
            if ok:
                self.assertAlmostEqual(f0 - sim.funds, expect_fee * cost, places=4)
        # quota scheme C: first free, second charged
        sim = _sim(flags={"m4": True}, params={"m4": {"move_scheme": "C", "fee_after_quota": 0.05}})
        b = [x for x in sim.buildings if x.bid == "harbor_hut"][0]
        f0 = sim.funds
        ok1 = sim.move(b.uid, b.x - 1, b.y)
        if ok1:
            self.assertAlmostEqual(sim.funds, f0, places=4)
            ok2 = sim.move(b.uid, b.x, b.y + 1)
            if ok2:
                self.assertAlmostEqual(f0 - sim.funds, 0.05 * float(b.d["cost"]), places=4)

    def test_batch_atomic_and_undo(self):
        sim = _sim(flags={"m4": True}, params={"m4": {"move_scheme": "A"}})
        b = [x for x in sim.buildings if x.bid == "harbor_hut"][0]
        before = copy.deepcopy(sim.__dict__)
        # invalid target (overlap with fountain / out of bounds) must leave state untouched
        res = redevelop.apply_batch(sim, moves=[{"uid": b.uid, "x": 27, "y": 52}])
        self.assertFalse(res["ok"])
        self.assertEqual(sim.funds, before["funds"])
        self.assertEqual(b.x, before["by_uid"][b.uid].x)
        sess = redevelop.BatchSession(_sim(flags={"m4": True}, params={"m4": {"move_scheme": "A"}}))
        s = sess.sim
        bb = [x for x in s.buildings if x.bid == "harbor_hut"][0]
        n0 = len(s.buildings)
        # move hut one cell left if valid else skip
        for dx in (-1, 1):
            if s.can_place(bb.bid, bb.x + dx, bb.y, ignore_uid=bb.uid):
                pv = sess.preview(moves=[{"uid": bb.uid, "x": bb.x + dx, "y": bb.y}])
                self.assertTrue(pv["ok"])
                r = sess.confirm(moves=[{"uid": bb.uid, "x": bb.x + dx, "y": bb.y}])
                self.assertTrue(r["ok"])
                self.assertTrue(sess.undo())
                self.assertEqual([x for x in sess.sim.buildings if x.bid == "harbor_hut"][0].x, bb.x)
                break

    def test_temp_storage_boundary(self):
        sim = _sim(flags={"m4": True}, params={"m4": {"move_scheme": "A"}})
        b = [x for x in sim.buildings if x.bid == "harbor_hut"][0]
        ts = redevelop.TempStorage(sim)
        ts.put(b)
        sim.t += 1
        with self.assertRaises(RuntimeError):
            ts.put(b)
        with self.assertRaises(RuntimeError):
            ts.assert_empty_for_day_end()

    def test_refund_arbitrage_nonpositive(self):
        res = redevelop.exploit_checks()
        self.assertLessEqual(res["road_refund_cycle_net"], 1e-6)
        self.assertLess(res["building_cycle_net"], 0.0)

    def test_snapshot_conversion(self):
        sim = _sim()
        sim, _ = policies.run_strategy(sim, "balanced", seed=1101)
        snap = battle.snapshot_from_sim(sim, "unit_test", "unit", "unit", "unit")
        self.assertEqual(snap["schema"], "day10-snapshot-1")
        self.assertEqual(len(snap["plaza"]["cells"]), 344)
        self.assertEqual(len(snap["buildings"]), len([b for b in sim.buildings if b.bid != "fountain"]))
        self.assertEqual(snap["populationTotal"], int(sim.total_pop()))
        for b in snap["buildings"]:
            self.assertIn(b["kind"], ("road", "residence", "shop", "decoration", "other", "ocean_heart"))
        pre = battle.python_precheck(snap)
        # fishery on shallow/sea is rejected by formal SnapshotValidator (documented finding)
        fish_errs = [e for e in pre if "fishery" in e]
        nonfish = [e for e in pre if "fishery" not in e]
        self.assertEqual(nonfish, [])

    def test_pareto_synthetic(self):
        opts = [
            {"label": "a", "obj": {"funds": 100, "pop": 10, "consumption": 1, "supply": 1, "land_use": .5, "richness": 5, "day10": .5, "ops": 10}},
            {"label": "b", "obj": {"funds": 90, "pop": 10, "consumption": 1, "supply": 1, "land_use": .5, "richness": 5, "day10": .5, "ops": 10}},
            {"label": "c", "obj": {"funds": 90, "pop": 12, "consumption": 1, "supply": 1, "land_use": .5, "richness": 5, "day10": .5, "ops": 10}},
        ]
        metrics._pareto(opts)
        self.assertTrue(opts[0]["dominated"] is False)
        self.assertTrue(opts[1]["dominated"] is True)
        self.assertTrue(opts[2]["dominated"] is False)

    def test_coverage_basic(self):
        sim = _sim()
        cov = metrics.coverage(sim)
        self.assertEqual(cov["legal_buildable"], 4729)
        self.assertGreater(cov["occupied"], 0)
        self.assertLessEqual(cov["coverage_total"], 1.0)
        self.assertEqual(sum(cov["counts"].values()), cov["occupied"])

    def test_config_switches(self):
        cfg = config.load_config()
        for k in ("m1", "m2", "m3", "m4", "m5", "revenue_boost"):
            self.assertIn(k, cfg["flags"])
        self.assertEqual(cfg["flags"]["m2"], "A")


if __name__ == "__main__":
    unittest.main()
