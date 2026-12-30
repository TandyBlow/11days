# -*- coding: utf-8 -*-
"""R12.3.5 package tests: configs, parity, planner clock/determinism, stats alignment, cafe, datasets."""
import csv
import gzip
import hashlib
import io
import json
import os
import sys
import unittest
from pathlib import Path

PKG = Path(os.environ.get("R1235_PACKAGE", Path(__file__).resolve().parents[1]))
SCRIPTS = PKG / "scripts" / "pacing"
DATA = PKG / "data"
CONFIGS = PKG / "configs"
FIX = PKG / "tests" / "fixtures"
if str(SCRIPTS) not in sys.path:
    sys.path.insert(0, str(SCRIPTS))


def sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def read_csv(path):
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


class R1235Tests(unittest.TestCase):
    def test_configs(self):
        ver = json.load(open(CONFIGS / "verification.json", encoding="utf-8"))
        self.assertTrue(ver["all_pass"])
        self.assertTrue(all(ver["checks"].values()))
        a = json.load(open(CONFIGS / "A_baseline.json", encoding="utf-8"))
        e = json.load(open(CONFIGS / "E_combined.json", encoding="utf-8"))
        legacy = json.load(open(CONFIGS / "legacy_E_combined.json", encoding="utf-8"))
        self.assertEqual(e["manual"]["residence_cycle_sec"], 28.0)
        self.assertTrue(e["manual"]["residence_accumulate"])
        self.assertEqual(e["manual"]["shop_open_max_sec"], 60.0)
        self.assertEqual(a["manual"]["residence_cycle_sec"], 14.0)
        self.assertEqual(a["manual"]["shop_open_max_sec"], 30.0)
        self.assertFalse(a["manual"]["residence_accumulate"])
        rb_a = a["manual"]["restock_by_bid"]
        rb_e = e["manual"]["restock_by_bid"]
        self.assertEqual(sorted(rb_a), sorted(rb_e))
        for k in rb_a:
            self.assertAlmostEqual(rb_e[k], rb_a[k] * 1.5, places=6)
        self.assertEqual(e["manual"]["stages_by_bid"], a["manual"]["stages_by_bid"])
        self.assertEqual(e["manual"]["stages_by_bid"].get("courtyard_house"), 3)
        # equal-time income unchanged: building income inputs identical A vs E
        ba = {b["id"]: b for b in a["buildings"]}
        be = {b["id"]: b for b in e["buildings"]}
        self.assertEqual(sorted(ba), sorted(be))
        for k in ba:
            for f in ("income", "pop", "price", "sales", "cycle", "out", "yield"):
                if f in ba[k] or f in be[k]:
                    self.assertEqual(ba[k].get(f), be[k].get(f), (k, f))
        self.assertEqual(legacy["manual"]["residence_cycle_sec"], 28.0)
        self.assertEqual(legacy["manual"]["restock_by_bid"], rb_e)

    def test_parity_report(self):
        rep = json.load(open(DATA / "parity.json", encoding="utf-8"))
        s = rep["summary"]
        self.assertEqual(s["total"], 26)
        self.assertEqual(s["passed"], 26)
        self.assertEqual(s["failed"], 0)
        self.assertEqual(s["max_abs_diff"], 0.0)
        names = {x["name"] for x in rep["scenarios"]}
        for need in ("s09_day_boundary", "s17_cross_day_shop_lots_E", "s18_pending_accumulate_E",
                     "s19_speed_ticks_pause", "s20_rapid_clicks", "s21_day_boundary_clicks",
                     "s22_save_load_roundtrip", "s23_cfg_BC_accumulate"):
            self.assertIn(need, names)
        self.assertTrue(any("fa226a31" in n for n in rep.get("notes", [])))
        self.assertTrue(any("120 vs 112" in n for n in rep.get("notes", [])))

    def test_planner_clock_and_determinism(self):
        import experiment_r1235 as ex
        from econlab.engine import Sim
        from free_player import FreePlayer
        # decision clock: action chain does not double-count into decision waiting
        d, gm = ex._load("A")
        sim = Sim(gm, d, manual=True)
        p = FreePlayer(sim, gm, "casual_planning", 5, 0, config_key="A", total_t=300, road=ex._road(gm))
        p._start_action({"type": "place", "bid": "stall", "x": 0, "y": 0}, 10.0)
        self.assertAlmostEqual(p.next_decision, 15.0, places=6)
        self.assertAlmostEqual(p.busy_until, 10.0 + 2.6757, places=4)
        # determinism + no auto violations on a short real-map run
        def run_once():
            d2, gm2 = ex._load("A")
            sim2 = Sim(gm2, d2, manual=True)
            pp = FreePlayer(sim2, gm2, "casual_planning", 3, 0, config_key="A", total_t=300, road=ex._road(gm2))
            pp.run()
            ids = [a["action_id"] for a in pp.action_log]
            fails = pp.rejects.get("place:place_fail", 0)
            auto_col = abs(int(sim2.stats_actions.get("collect", 0)) - int(pp.success.get("collect", 0)))
            auto_adv = abs(int(sim2.stats_actions.get("advance", 0)) - int(pp.success.get("advance", 0)))
            return ids, round(sim2.funds, 4), len(sim2.buildings), auto_col, auto_adv, fails
        a = run_once()
        b = run_once()
        self.assertEqual(a, b)
        self.assertEqual(a[3], 0)
        self.assertEqual(a[4], 0)
        self.assertEqual(a[5], 0)
        self.assertGreater(a[2], 4)

    def test_full9_stats_alignment(self):
        al = json.load(open(DATA / "full9_stats_alignment.json", encoding="utf-8"))
        self.assertFalse(al["engine"]["manual_action_count_increments_day_actions"])
        self.assertTrue(al["engine"]["place_road_increment_day_actions"])
        bal = al["strategies"]["balance"]
        self.assertIn(2, bal["mismatch_days_engine_zero_but_ui_actions"])
        self.assertGreater(bal["total_ui_action_rows"], bal["total_engine_daily_actions"] * 10)
        self.assertEqual(bal["end_start_duplicate_count"], 8)
        self.assertFalse(bal["has_day09_pre_end"])
        self.assertGreaterEqual(bal["actions_failed"], 1)
        c = al["new_runner_contract"]
        self.assertFalse(c["has_fixed_queue"])
        self.assertFalse(c["has_road_tries_limit"])
        for k in ("has_casual_planning", "has_day09_pre_end", "has_day10_enter", "has_action_id",
                  "has_stall_reasons", "has_category_stats", "has_daily_alignment", "has_boundary_check"):
            self.assertTrue(c[k], k)
        # fixture evidence
        daily = read_csv(FIX / "old_full9_balance" / "daily.csv")
        actions = read_csv(FIX / "old_full9_balance" / "full9_actions.csv")
        self.assertEqual(len(daily), 9)
        self.assertEqual(len(actions), 286)
        by_day = {}
        for a in actions:
            by_day[int(float(a["day"]))] = by_day.get(int(float(a["day"])), 0) + 1
        self.assertEqual(by_day[9], 32)
        self.assertEqual(daily[1]["actions"], "0")

    def test_datasets(self):
        runs = read_csv(DATA / "free_runs.csv")
        self.assertEqual(len(runs), 640)
        self.assertEqual(sum(1 for r in runs if r["error"]), 0)
        self.assertEqual(sum(1 for r in runs if r["valid"] != "True"), 0)
        self.assertEqual(sum(int(r["auto_collect_violations"]) + int(r["auto_build_violations"]) + int(r["future_info_violations"]) for r in runs), 0)
        cells = {(r["config"], int(r["interval"]), r["strategy"]) for r in runs}
        self.assertEqual(len(cells), 64)
        self.assertTrue(all(sum(1 for r in runs if (r["config"], int(r["interval"]), r["strategy"]) == c) == 10 for c in cells))
        dups = [r for r in runs if r["is_duplicate"] == "1"]
        self.assertTrue(all(r["duplicate_of"] for r in dups))
        self.assertEqual(sum(1 for r in runs if r["is_duplicate"] == "1"), json.load(open(DATA / "free_summary.json", encoding="utf-8"))["duplicate_runs"])
        self.assertEqual(len(read_csv(DATA / "fixed_pairs.csv")), 960)
        self.assertEqual(len(read_csv(DATA / "free_control.csv")), 320)
        self.assertEqual(len(read_csv(DATA / "free_pairs.csv")), 640)
        self.assertEqual(len(read_csv(DATA / "free_daily.csv")), 5760)
        self.assertGreater(len(read_csv(DATA / "stall_reasons.csv")), 500)
        with gzip.open(DATA / "actions.csv.gz", "rt", encoding="utf-8") as f:
            r = csv.reader(f)
            hdr = next(r)
            n = sum(1 for _ in r)
        self.assertIn("action_id", hdr)
        self.assertGreater(n, 100000)

    def test_cafe(self):
        before = json.load(open(FIX / "construction_config_before_cafe.json", encoding="utf-8"))
        after = json.load(open(FIX / "construction_config_after_cafe.json", encoding="utf-8"))
        self.assertEqual(after["schema"], "r123-construction-1")
        for k in ("v2_o0", "v2_o1"):
            ent = after["variants"]["cafe"][k]
            old = before["variants"]["cafe"][k]
            self.assertEqual(ent["ref_base_width"], 841 if k == "v2_o0" else 843)
            self.assertNotEqual(ent["ref_base_width"], old["ref_base_width"])
            self.assertEqual(ent["stages"], 3)
            for sp in ent["sprites"]:
                self.assertEqual((sp["width"], sp["height"]), (1200, 1200))
                self.assertEqual(sp["anchor"], [0.5, 0.04333])
                self.assertEqual(sp["front"], [600, 1147])
                self.assertAlmostEqual(sp["scale"], round(ent["ref_base_width"] / float(sp["base_width"]), 4), places=4)
        # 34 other groups unchanged
        other = 0
        for bid, ent in after.get("buildings", {}).items():
            self.assertEqual(json.dumps(ent, sort_keys=True), json.dumps(before["buildings"][bid], sort_keys=True))
            other += 1
        for bid, vd in after.get("variants", {}).items():
            for vk, ent in vd.items():
                if bid == "cafe" and vk in ("v2_o0", "v2_o1"):
                    continue
                self.assertEqual(json.dumps(ent, sort_keys=True), json.dumps(before["variants"][bid][vk], sort_keys=True))
                other += 1
        self.assertEqual(other, 34)
        # installed stage PNGs: 1200x1200 and expected pack hashes
        expected = {"v2_o0/01": "c65872c95fe0b7f3e2eb5fe47b5c8dda9908f09013234b819610701a1fb1bdaf",
                    "v2_o0/02": "d3446487c2c9df8d367cefc1b3588a6d0fd20002fabb8d3d485ea56c33a027d6",
                    "v2_o0/03": "3d6c596671220b271a0eea038a40174d6feebd1da6a9fd1b4e8c0573de24e51e",
                    "v2_o1/01": "c65872c95fe0b7f3e2eb5fe47b5c8dda9908f09013234b819610701a1fb1bdaf",
                    "v2_o1/02": "d3446487c2c9df8d367cefc1b3588a6d0fd20002fabb8d3d485ea56c33a027d6",
                    "v2_o1/03": "497e761b7237419a77af4a7fc16d31b8caf2aad78dd7186dbd36498be8c2fdb8"}
        for rel, h in expected.items():
            p = PKG / "assets" / "R123" / "Construction" / "cafe" / (rel + ".png")
            self.assertTrue(p.exists(), p)
            self.assertEqual(sha(p), h)
        # metrics: body constant vs completion, awning grows, stage03 aligns
        rows = read_csv(DATA / "cafe_alignment.csv")
        new = {(r["orientation"], r["stage"]): r for r in rows if r["cohort"] == "new"}
        ref = {(r["orientation"], r["stage"]): r for r in rows if r["cohort"] == "completion"}
        for o in ("o0", "o1"):
            r = ref[(o, "04_reference")]
            for st in ("01", "02", "03"):
                n = new[(o, st)]
                self.assertAlmostEqual(float(n["engine_base_width"]), float(r["engine_base_width"]), delta=1.0)
                self.assertLessEqual(abs(float(n["engine_front_x_rel"]) - float(r["engine_front_x_rel"])), 2.0)
                self.assertLessEqual(abs(float(n["engine_front_y_rel"]) - float(r["engine_front_y_rel"])), 1.5)
            aw = [float(new[(o, st)]["awning_overhang_per_side_px"]) for st in ("01", "02", "03")]
            self.assertLess(aw[0], aw[1])
            self.assertLess(aw[1], aw[2])
            self.assertLess(aw[2], float(r["awning_overhang_per_side_px"]) + 1.0)
        reg = json.load(open(DATA / "cafe_regression.json", encoding="utf-8"))
        self.assertEqual(reg["other_groups_unchanged"], 34)
        self.assertTrue(reg["all_groups_files_ok"])
        self.assertTrue(reg["preserved_ok"])

    def test_real_machine_blocked_records(self):
        rows = read_csv(DATA / "real_runs.csv")
        self.assertTrue(any(r["status"] == "blocked_disk" for r in rows))
        self.assertTrue(all(r.get("note") for r in rows))


if __name__ == "__main__":
    unittest.main(verbosity=2)
