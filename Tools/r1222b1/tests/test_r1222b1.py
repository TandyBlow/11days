# -*- coding: utf-8 -*-
"""Unit tests for R12.2.2-B1 tooling (run: python -m unittest discover -s Tools/r1222b1/tests)."""
import copy
import json
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)
import b1_lib as L  # noqa: E402
import analyze as AN  # noqa: E402
import replay as RP  # noqa: E402
import snapshot as S  # noqa: E402

PROBE = os.path.join(L.RAW, "probe_06", "out")


def _probe_snap(tag):
    return L.load_json(os.path.join(PROBE, "r1222b1", "snapshot_%s.json" % tag))


class SchemaTests(unittest.TestCase):
    def test_probe_snapshots_valid(self):
        for tag in ("day01_start", "day01_after_road", "final"):
            snap = _probe_snap(tag)
            self.assertEqual(S.validate_snapshot(snap), [], tag)
            self.assertEqual(snap["schema"], L.SCHEMA)
            self.assertEqual(snap["source"], "unity")
            self.assertIsNotNone(snap["build_sha"])
            self.assertIsNotNone(snap["git_head"])

    def test_probe_final_has_all_action_types_seen(self):
        snap = _probe_snap("final")
        types = {r["action_type"] for r in snap["action_log"]}
        for t in ("building_place", "road_block_place", "road_path_drag", "move",
                  "demolish", "ui_navigation", "ui_catalog_open", "ui_card_select", "ui_camera_pan",
                  "ui_preview", "ui_confirm"):
            self.assertIn(t, types)
        players = [r for r in snap["action_log"] if r["actor"] == "player" and r["action_type"] == "road_path_drag"]
        engines = [r for r in snap["action_log"] if r["actor"] == "engine" and r["action_type"] == "road_block_place"]
        self.assertEqual(len(players), 1)
        self.assertEqual(len(engines), 6)
        self.assertTrue(all(e["ui_op_id"] == players[0]["ui_op_id"] for e in engines))

    def test_validator_rejects_mutations(self):
        base = _probe_snap("final")
        m = copy.deepcopy(base)
        del m["buildings"][0]["paid"]
        self.assertTrue(any("paid" in e for e in S.validate_snapshot(m)))
        m = copy.deepcopy(base)
        m["action_log"][0]["action_type"] = "bogus"
        self.assertTrue(any("action_type" in e for e in S.validate_snapshot(m)))
        m = copy.deepcopy(base)
        m["occupancy"]["occupied"] += 1
        self.assertTrue(any("occupied" in e for e in S.validate_snapshot(m)))
        m = copy.deepcopy(base)
        m["action_log"][0]["success"] = False
        m["action_log"][0]["deny_reason"] = None
        self.assertTrue(any("deny_reason" in e for e in S.validate_snapshot(m)))
        m = copy.deepcopy(base)
        m["action_log"][0]["deny_layer"] = "weird_layer"
        self.assertTrue(any("deny_layer" in e for e in S.validate_snapshot(m)))


class PythonSnapshotTests(unittest.TestCase):
    def test_python_snapshot_matches_unity_day01_start(self):
        if not os.path.exists(os.path.join(PROBE, "r1222b1", "snapshot_day01_start.json")):
            self.skipTest("probe_06 not available")
        u = _probe_snap("day01_start")
        sim = L.new_sim()
        while sim.t < u["t"] and sim.day == u["day"]:
            sim._tick(None)
        py = S.python_snapshot(sim, action_log=None)
        self.assertEqual(S.validate_snapshot(py, strict_driver=False), [])
        self.assertIsNone(py["deny_reasons"]["counts"])
        self.assertIsNone(py["ui_interactions"]["total"])
        self.assertIsNone(py["ui_interactions"]["samples"])
        r = S.compare_snapshots(u, py)
        self.assertTrue(r["ok"], r["diffs"][:5])
        self.assertGreater(r["checked"], 50)

    def test_compare_detects_money_diff(self):
        u = _probe_snap("final")
        py = copy.deepcopy(u)
        py["money"] = u["money"] + 1.0
        r = S.compare_snapshots(u, py)
        self.assertFalse(r["ok"])
        self.assertTrue(any(d["path"] == "money" for d in r["diffs"]))


class ReplayTests(unittest.TestCase):
    def test_engine_action_separation_and_replay(self):
        sim0 = L.new_sim()
        stall_xy = None
        for y in range(30, 60):
            for x in range(10, 50):
                if sim0.can_place("stall", x, y):
                    stall_xy = (x, y)
                    break
            if stall_xy:
                break
        self.assertIsNotNone(stall_xy)
        log = [
            {"seq": 1, "t": 12, "actor": "player", "action_type": "road_path_drag", "bid": "road", "x": 29, "y": 44,
             "rot": 0, "success": True, "deny_reason": None, "deny_layer": None, "ui_op_id": "op_0001", "detail": "drag"},
            {"seq": 2, "t": 12, "actor": "engine", "action_type": "road_block_place", "bid": "road", "uid": 5,
             "x": 29, "y": 44, "rot": 0, "success": True, "deny_reason": None, "deny_layer": None, "ui_op_id": "op_0001"},
            {"seq": 3, "t": 12, "actor": "engine", "action_type": "road_block_place", "bid": "road", "uid": 6,
             "x": 31, "y": 44, "rot": 0, "success": True, "deny_reason": None, "deny_layer": None, "ui_op_id": "op_0001"},
            {"seq": 4, "t": 20, "actor": "engine", "action_type": "building_place", "bid": "stall", "uid": 7,
             "x": stall_xy[0], "y": stall_xy[1], "rot": 0, "success": True, "deny_reason": None, "deny_layer": None, "ui_op_id": "op_0002"},
            {"seq": 5, "t": 20, "actor": "strategy", "action_type": "building_place", "bid": "stall", "uid": None,
             "x": stall_xy[0], "y": stall_xy[1], "rot": 0, "success": True, "deny_reason": None, "deny_layer": None, "ui_op_id": None},
        ]
        by_t, notes = RP.engine_actions(log)
        self.assertEqual(notes, [])
        self.assertEqual(len(by_t[12]), 2)
        sim = L.new_sim()
        rp = RP.Replay(by_t)
        while sim.t < 22:
            sim._tick(rp)
        self.assertEqual(rp.applied, 3)
        self.assertEqual(rp.failed, 0)
        self.assertEqual(rp.uid_mismatch, 0)
        roads = [b for b in sim.buildings if b.is_road]
        self.assertEqual(sorted((b.x, b.y) for b in roads), [(25, 44), (29, 44), (31, 44)])
        stall = [b for b in sim.buildings if b.bid == "stall"]
        self.assertEqual(len(stall), 2)
        snap = S.python_snapshot(sim, action_log=log)
        self.assertEqual(snap["actions"]["player_by_type"], {"road_path_drag": 1})
        self.assertEqual(snap["actions"]["engine_by_type"], {"road_block_place": 2, "building_place": 1})
        self.assertEqual(snap["actions"]["strategy_calls"], 1)
        self.assertEqual(snap["actions"]["engine_total"], sim.actions)
        self.assertEqual(S.validate_snapshot(snap, strict_driver=False), [])


class PlanTests(unittest.TestCase):
    def test_plans_cover_target_road_region(self):
        for name in ("B_plan_01", "B_plan_02", "C_plan_01", "C_plan_02"):
            p = os.path.join(L.PLANS, name + ".json")
            d = L.load_json(p)
            parts = d["full9"].split(";")
            self.assertEqual(len(parts), d["meta"]["records"], name)
            r13 = []
            for part in parts:
                f = part.split(",")
                self.assertEqual(len(f), 5, part)
                int(f[0]); int(f[2]); int(f[3]); int(f[4])
                if int(f[0]) == 13 and f[1] == "road":
                    r13.append((int(f[2]), int(f[3])))
            for x in L.TARGET_ROAD_X:
                self.assertIn((x, 44), r13, "%s missing road x=%d" % (name, x))
            self.assertTrue(all(r[1] == 44 for r in r13))


class AnalyzeTests(unittest.TestCase):
    def test_pct_and_stats(self):
        self.assertEqual(AN.pct([], 50), None)
        self.assertEqual(AN.pct([1.0, 2.0, 3.0, 4.0], 90), 4.0)
        self.assertEqual(AN.pct([5.0], 50), 5.0)
        s = AN.stats_block([1.0, None, 3.0])
        self.assertEqual(s["n"], 2)
        self.assertEqual(s["median"], 2.0)

    def test_coverage_from_probe_snapshot(self):
        snap = _probe_snap("final")
        cov = AN.coverage_from_snapshot(snap)
        self.assertEqual(cov["legal_buildable"], snap["occupancy"]["legal_cells"])
        self.assertEqual(cov["occupied"], snap["occupancy"]["occupied"])
        self.assertEqual(cov["empty"], cov["legal_buildable"] - cov["occupied"])
        self.assertEqual(cov["counts"]["road"], snap["occupancy"]["by_category"]["road"])
        rr = AN.road_region(snap)
        self.assertEqual(rr["road_blocks_at_y44_x29_39"], [29, 31, 33, 35, 37, 39])
        self.assertTrue(rr["covers_target"])


if __name__ == "__main__":
    unittest.main()
