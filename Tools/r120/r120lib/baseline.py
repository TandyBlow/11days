# -*- coding: utf-8 -*-
"""R12.0 baseline: formal data/map loading, R11.6.2-B plan replay and Unity/C# parity checks."""
import csv
import json
import os
import sys
from copy import deepcopy

HERE = os.path.dirname(os.path.abspath(__file__))
R120 = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(R120))
for p in (os.path.join(ROOT, "Tools", "r8"), os.path.join(ROOT, "Tools", "EconomyR3")):
    if p not in sys.path:
        sys.path.insert(0, p)

from sim_core import load_data, load_map, make_sim, coverage, FX, FY, PLAZA_CELLS  # noqa: E402
from layout import TUT_ROAD, TUT_STALL, TUT_HUT  # noqa: E402
from econlab import fountain_zone as fz  # noqa: E402
from econlab.engine import Sim, EPS, INF, rect_dist, shared_edge  # noqa: E402
from econlab.maps import GameMap, LAND, SHALLOW, SEA, ROCK  # noqa: E402

REAL_MAP_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
CFG_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R61_PATH = os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")
R1162B_OUT = os.path.join(ROOT, "Tools", "r1162b", "out")
R1162B_PLANS = os.path.join(R1162B_OUT, "plans")
R1162B_STRATS = ["balanced_c", "residence_c", "commercial_c", "agriculture_c", "compact_c",
                 "beautify_c", "defense", "organic", "expansion", "mixed_city"]
DAY_SEC = 120
DAYS = 9
START_FUNDS = 800.0
START_STOCK = 120.0


def rel(path):
    return os.path.relpath(path, ROOT).replace("\\", "/")


def load_config():
    with open(CFG_PATH, encoding="utf-8-sig") as f:
        return json.load(f)


def load_r61():
    with open(R61_PATH, encoding="utf-8-sig") as f:
        return json.load(f)


def formal_data(overrides=None):
    """Formal r2_rec config + R61 decoration economy; no hand-copied values."""
    return load_data(overrides=overrides)


def formal_map():
    return load_map()


def map_info():
    m = load_map()
    land = sum(1 for c in m.cells if c == LAND)
    plaza_land = sum(1 for (x, y) in PLAZA_CELLS if m.cells[y * m.w + x] == LAND)
    water = sum(1 for c in m.cells if c in (SEA, SHALLOW))
    rock = sum(1 for c in m.cells if c == ROCK)
    return {
        "w": m.w, "h": m.h, "land": land, "plaza_cells": len(PLAZA_CELLS),
        "plaza_land": plaza_land, "legal_buildable": land - plaza_land,
        "water": water, "rock": rock, "terrain_hash": m.terrain_hash,
    }


def place_tutorial(sim):
    for bid, (x, y) in (("road", TUT_ROAD), ("stall", TUT_STALL), ("harbor_hut", TUT_HUT)):
        b = sim.place(bid, x, y)
        if b is None:
            raise RuntimeError("tutorial place failed: %s @ %s" % (bid, (x, y)))
    return sim


def load_plan(name):
    with open(os.path.join(R1162B_PLANS, "plan_%s.json" % name), encoding="utf-8") as f:
        return json.load(f)


def plan_ticks(plan):
    """Expand plan days into absolute-tick action list (keeps same-tick order)."""
    out = []
    for d in plan["days"]:
        day = int(d["day"])
        for a in d["actions"]:
            t = int(round((day - 1) * DAY_SEC + (DAY_SEC - float(a["at_remaining"])) + 1e-9))
            out.append((t, day, a))
    return out


def replay_plan(plan, sim, strict_stop_day=False, record_road_actions=False):
    """Replay a plan schedule on a sim; returns (sim, fails). Caller supplies sim with tutorial set up."""
    acts = plan_ticks(plan)
    fails = []
    i = 0
    n = len(acts)
    total_t = DAYS * DAY_SEC
    while sim.t < total_t:
        while i < n and acts[i][0] <= sim.t:
            t, day, a = acts[i]
            i += 1
            op = a["op"]
            if op == "road":
                for x, y in a["cells"]:
                    if sim.place("road", int(x), int(y), quiet=True) is None:
                        fails.append({"t": sim.t, "day": day, "op": "road", "x": int(x), "y": int(y)})
                if record_road_actions:
                    sim.actions += 1
                    if sim.day_stats is not None:
                        sim.day_stats["actions"] += 1
            elif op == "place":
                b = sim.place(a["bid"], int(a["x"]), int(a["y"]), crop=a.get("crop"),
                              is_true=bool(a.get("is_true")))
                if b is None:
                    fails.append({"t": sim.t, "day": day, "op": "place", "bid": a["bid"],
                                  "x": int(a["x"]), "y": int(a["y"]), "funds": round(sim.funds, 2)})
            elif op == "move":
                if not sim.move(int(a["uid"]), int(a["x"]), int(a["y"])):
                    fails.append({"t": sim.t, "day": day, "op": "move", "uid": a.get("uid")})
            elif op == "demolish":
                sim.demolish(int(a["uid"]))
            elif op == "set_crop":
                sim.set_crop(int(a["uid"]), a["crop"])
            else:
                fails.append({"t": sim.t, "day": day, "op": "unknown:" + str(op)})
        if sim.t >= total_t:
            break
        sim._tick(None)
    if not hasattr(sim, "summary_data"):
        sim._finalize_game()
    return sim, fails


def read_csv(path):
    with open(path, encoding="utf-8-sig") as f:
        return list(csv.DictReader(f))


def r1162b_baseline():
    summ = {r["strategy"]: r for r in read_csv(os.path.join(R1162B_OUT, "R1162B_策略汇总.csv"))
            if r["family"] == "new_calibrated"}
    daily = {}
    for r in read_csv(os.path.join(R1162B_OUT, "R1162B_九日经营逐日数据.csv")):
        if r["family"] == "new_calibrated":
            daily.setdefault(r["strategy"], {})[int(r["day"])] = r
    return summ, daily


def compare_r1162b(use_tutorial=True, include_road_actions=False):
    """Replay the ten formal plans in Python and compare against released Unity runs."""
    summ, daily = r1162b_baseline()
    rows = []
    for name in R1162B_STRATS:
        plan = load_plan(name)
        sim = make_sim()
        if use_tutorial:
            place_tutorial(sim)
        sim, fails = replay_plan(plan, sim, record_road_actions=include_road_actions)
        s = sim.summary_data
        real = summ[name]
        day_diff = []
        for day in range(1, DAYS + 1):
            r = sim.daily[day - 1]
            rr = daily[name][day]
            day_diff.append({
                "day": day,
                "d_funds": round(r["funds"] - float(rr["funds"]), 2),
                "d_pop": int(r["pop"]) - int(rr["pop"]),
                "d_gross": round(r["gross_income"] - float(rr["gross_income"]), 2),
                "d_spend": round(r["spend"] - float(rr["spend"]), 2),
                "d_buildings": int(r["building_count"]) - int(rr["building_count"]),
            })
        first_spend_div = next((x["day"] for x in day_diff if abs(x["d_spend"]) > 0.01), DAYS + 1)
        before_deny = [abs(x["d_funds"]) for x in day_diff if x["day"] < first_spend_div]
        rows.append({
            "strategy": name,
            "py_final_funds": round(s["final_funds"], 2),
            "real_final_funds": float(real["end_funds"]),
            "py_final_pop": s["final_pop"],
            "real_final_pop": int(real["final_pop"]),
            "py_total_income": round(s["total_income"], 2),
            "real_total_income": float(real["total_income_9d"]),
            "py_total_spend": round(s["total_spend"], 2),
            "real_total_spend": float(real["total_spend_9d"]),
            "py_failed_actions": len(fails),
            "real_deny_actions": int(real.get("action_log_failed", 0) or 0),
            "first_divergence_day": next((x["day"] for x in day_diff
                                          if abs(x["d_funds"]) > 0.01 or x["d_pop"] != 0
                                          or abs(x["d_spend"]) > 0.01), 0),
            "max_abs_d_funds_before_deny": max(before_deny or [0]),
            "day_diff": day_diff,
            "fails": fails[:8],
        })
    return rows


# ---------------- C# parity cases ----------------

def _case_map():
    with open(REAL_MAP_PATH, encoding="utf-8-sig") as f:
        m = json.load(f)
    return {k: m[k] for k in ("kind", "seed", "w", "h", "rle", "fountain", "terrain_hash")}


def _case(name, desc, ticks, actions, summary, sim=None, setup=None, playthrough=1,
          free_mode=False, use_tutorial=False):
    exp = {"daily": deepcopy(sim.daily)}
    if ticks == DAYS * DAY_SEC:
        exp["summary"] = deepcopy(sim.summary_data)
    return {
        "schema": "economy-r3-case-1", "name": name, "desc": desc, "config": "r2_rec",
        "map": _case_map(), "playthrough": playthrough, "free_mode": free_mode,
        "ticks": ticks, "actions": actions, "expected": exp,
        "setup": setup or {},
        "meta": {"use_tutorial": use_tutorial},
    }


def _act(t, op, **kw):
    d = {"t": int(t), "op": op}
    d.update(kw)
    return d


def _run_case(name, desc, actions, ticks=None, setup=None, playthrough=1, summary=None):
    """Run actions in the Python reference engine and return a C# check case."""
    # CSharpCheck loads only r2_rec_config.json (no R61 runtime apply), so base-only data for parity.
    data = load_data(r61=False)
    sim = make_sim(data, playthrough=playthrough)
    if setup:
        if "funds" in setup:
            sim.funds = float(setup["funds"])
            sim.day_stats["start_funds"] = sim.funds
        if "stock" in setup:
            sim.stock = float(setup["stock"])
            sim.day_stats["start_stock"] = sim.stock
    by_t = {}
    for a in actions:
        by_t.setdefault(int(a["t"]), []).append(a)
    total = ticks if ticks is not None else DAYS * DAY_SEC
    for t in range(total):
        for a in by_t.get(t, []):
            op = a["op"]
            if op == "place":
                sim.place(a["bid"], int(a["x"]), int(a["y"]), crop=a.get("crop"),
                          is_true=bool(a.get("is_true")), free=bool(a.get("free")))
            elif op == "move":
                sim.move(int(a["uid"]), int(a["x"]), int(a["y"]))
            elif op == "demolish":
                sim.demolish(int(a["uid"]))
            elif op == "set_crop":
                sim.set_crop(int(a["uid"]), a["crop"])
        sim._tick(None)
    if total == DAYS * DAY_SEC:
        sim._finalize_game()
    return _case(name, desc, total, actions, None, sim=sim, setup=setup, playthrough=playthrough)


def _road_run(t, x0, y0, n, horiz=True, step=2):
    return [_act(t, "place", bid="road", x=x0 + (i * step if horiz else 0), y=y0 + (0 if horiz else i * step))
            for i in range(n)]


class CaseScript:
    """Build an action script on the Python reference engine, asserting intended actions succeed."""
    def __init__(self, playthrough=1, funds=None, stock=None):
        self.playthrough = playthrough
        self.data = load_data(r61=False)
        self.sim = make_sim(self.data, playthrough=playthrough)
        self.setup = {}
        if funds is not None:
            self.sim.funds = float(funds)
            self.sim.day_stats["start_funds"] = self.sim.funds
            self.setup["funds"] = float(funds)
        if stock is not None:
            self.sim.stock = float(stock)
            self.sim.day_stats["start_stock"] = self.sim.stock
            self.setup["stock"] = float(stock)
        self.actions = []
        self.notes = []

    def tick_to(self, t):
        while self.sim.t < t:
            self.sim._tick(None)

    def place(self, t, bid, x, y, expect_ok=True, **kw):
        self.tick_to(t)
        t = max(int(t), int(self.sim.t))
        b = self.sim.place(bid, int(x), int(y), **kw)
        ok = b is not None
        if expect_ok and not ok:
            raise RuntimeError("case script: place failed %s @%s,%s t=%s" % (bid, x, y, t))
        if not ok:
            self.notes.append("expected_fail:%s@%s,%s" % (bid, x, y))
        a = {"t": int(t), "op": "place", "bid": bid, "x": int(x), "y": int(y)}
        for k in ("crop", "is_true", "free"):
            if kw.get(k):
                a[k] = kw[k]
        self.actions.append(a)
        return b

    def road_line(self, t, x0, y0, n, horiz=True, step=2, expect_ok=True):
        for i in range(n):
            x = x0 + (i * step if horiz else 0)
            y = y0 + (0 if horiz else i * step)
            self.place(t, "road", x, y, expect_ok=expect_ok)

    def uid_at(self, x, y):
        b = self.sim.building_at(int(x), int(y))
        return None if b is None else b.uid

    def move(self, t, x, y, nx, ny, expect_ok=True):
        self.tick_to(t)
        t = max(int(t), int(self.sim.t))
        uid = self.uid_at(x, y)
        if uid is None:
            raise RuntimeError("move source missing %s,%s" % (x, y))
        ok = self.sim.move(uid, int(nx), int(ny))
        if expect_ok and not ok:
            raise RuntimeError("move failed %s,%s -> %s,%s t=%s" % (x, y, nx, ny, t))
        self.actions.append({"t": int(t), "op": "move", "uid": uid, "x": int(nx), "y": int(ny)})

    def demolish(self, t, x, y, expect_ok=True):
        self.tick_to(t)
        t = max(int(t), int(self.sim.t))
        uid = self.uid_at(x, y)
        if uid is None:
            raise RuntimeError("demolish source missing %s,%s" % (x, y))
        self.sim.demolish(uid)
        self.actions.append({"t": int(t), "op": "demolish", "uid": uid})

    def set_crop(self, t, x, y, crop, expect_ok=True):
        self.tick_to(t)
        t = max(int(t), int(self.sim.t))
        uid = self.uid_at(x, y)
        ok = self.sim.set_crop(uid, crop)
        if expect_ok and not ok:
            raise RuntimeError("set_crop failed %s,%s -> %s" % (x, y, crop))
        self.actions.append({"t": int(t), "op": "set_crop", "uid": uid, "crop": crop})

    def advance(self, ticks):
        self.tick_to(ticks)
        if ticks == DAYS * DAY_SEC:
            self.sim._finalize_game()
        return self

    def case(self, name, desc, ticks, summary=None, setup=None):
        exp = {"daily": deepcopy(self.sim.daily)}
        if ticks == DAYS * DAY_SEC:
            exp["summary"] = deepcopy(self.sim.summary_data)
        return {
            "schema": "economy-r3-case-1", "name": name, "desc": desc, "config": "r2_rec",
            "map": _case_map(), "playthrough": self.playthrough, "free_mode": False,
            "ticks": ticks, "actions": self.actions, "expected": exp,
            "setup": setup if setup is not None else self.setup, "notes": self.notes,
        }


def _roads_base(cs, t=0):
    cs.road_line(t, 30, 44, 7)
    cs.road_line(t, 44, 44, 15, horiz=False)


def build_parity_cases(out_dir):
    """Eleven required baseline scenarios (+ NG+) on the real map; expected from the Python reference engine."""
    os.makedirs(out_dir, exist_ok=True)
    cases = []
    built = []

    def add(cs, name, desc, ticks):
        cs.advance(ticks)
        c = cs.case(name, desc, ticks)
        built.append(c)
        return c

    # 1 normal operation (9d)
    cs = CaseScript(); _roads_base(cs)
    cs.place(2, "farm", 46, 46)
    cs.place(2, "harbor_hut", 40, 40)
    cs.place(3, "garden_cabin", 30, 38)
    cs.place(10, "stall", 46, 44)
    cs.place(130, "stone_house", 46, 50)
    cs.place(150, "well", 52, 46)
    cs.place(330, "clinic", 52, 50)
    cs.place(420, "bakery", 46, 58)
    cs.place(560, "orchard", 54, 58)
    cs.place(700, "flower_shop", 46, 66)
    cs.place(840, "grocery", 46, 70)
    cs.advance(1080)
    cases.append(cs.case("r120_normal", "normal mixed operation on real map (9d)", 1080))

    # 2 insufficient funds
    cs = CaseScript()
    cs.place(0, "apartment", 40, 40, expect_ok=False)
    cs.place(0, "harbor_hut", 40, 40)
    cs.road_line(0, 30, 44, 4)
    cs.place(0, "farm", 46, 46)
    cs.advance(150)
    cases.append(cs.case("r120_insufficient_funds", "place apartment with 800 funds -> rejected", 150))

    # 3 broken road
    cs = CaseScript()
    cs.place(0, "harbor_hut", 40, 40)
    cs.place(0, "stall", 46, 42)
    cs.place(0, "farm", 50, 46)
    cs.place(0, "road", 40, 44)
    cs.advance(200)
    cases.append(cs.case("r120_broken_road", "road not rooted at fountain: residence/shop inactive", 200))

    # 4 stock shortage
    cs = CaseScript(funds=3000); _roads_base(cs)
    cs.place(2, "harbor_hut", 40, 40)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "garden_cabin", 46, 46)
    cs.place(2, "harbor_hut", 46, 52)
    cs.place(130, "stone_house", 46, 56)
    cs.advance(300)
    cases.append(cs.case("r120_stock_shortage", "residences exceed initial stock: shortage state", 300))

    # 5 stock overflow
    cs = CaseScript(funds=3000); _roads_base(cs)
    cs.place(2, "farm", 46, 46)
    cs.place(2, "farm", 46, 50)
    cs.place(2, "farm", 46, 54)
    cs.place(2, "farm", 46, 58)
    cs.place(2, "stall", 46, 44)
    cs.advance(360)
    cases.append(cs.case("r120_stock_overflow", "four farms exceed cap: waste accounting", 360))

    # 6 many residences
    cs = CaseScript(funds=5000); _roads_base(cs)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "harbor_hut", 40, 40)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "garden_cabin", 46, 46)
    cs.place(2, "harbor_hut", 46, 52)
    cs.place(130, "stone_house", 46, 56)
    cs.place(2, "garden_cabin", 52, 46)
    cs.place(2, "harbor_hut", 52, 52)
    cs.place(2, "farm", 52, 56)
    cs.place(2, "farm", 58, 58)
    cs.advance(480)
    cases.append(cs.case("r120_many_residences", "many residences with stall/farms", 480))

    # 7 many commerce
    cs = CaseScript(funds=5000); _roads_base(cs)
    cs.place(130, "grocery", 46, 46)
    cs.place(130, "grocery", 46, 50)
    cs.place(130, "grocery", 46, 54)
    cs.place(130, "grocery", 46, 58)
    cs.place(2, "stall", 46, 62)
    cs.place(2, "stall", 46, 64)
    cs.place(2, "stall", 46, 66)
    cs.place(2, "garden_cabin", 36, 38)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "farm", 52, 50)
    cs.advance(480)
    cases.append(cs.case("r120_many_commerce", "many shops sharing limited demand (free_mode off: unlocks limit)", 480))

    # 8 move
    cs = CaseScript(); _roads_base(cs)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "farm", 46, 46)
    cs.move(130, 30, 38, 36, 38)
    cs.move(140, 46, 44, 46, 66)
    cs.move(150, 46, 46, 46, 50)
    cs.advance(300)
    cases.append(cs.case("r120_move", "move residence/shop/farm after day 1", 300))

    # 9 demolish
    cs = CaseScript(); _roads_base(cs)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "farm", 46, 46)
    cs.demolish(130, 30, 38)
    cs.demolish(130, 46, 44)
    cs.place(140, "harbor_hut", 36, 40)
    cs.demolish(260, 46, 46)
    cs.place(270, "farm", 46, 50)
    cs.advance(400)
    cases.append(cs.case("r120_demolish", "demolish after completion then rebuild", 400))

    # 10 road rebuild
    cs = CaseScript(); _roads_base(cs)
    cs.place(2, "garden_cabin", 30, 38)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "farm", 46, 46)
    cs.demolish(130, 36, 44)   # remove road block under garden/at north road (36,44)
    cs.road_line(140, 46, 72, 6)
    cs.place(150, "farm", 46, 58)
    cs.advance(480)
    cases.append(cs.case("r120_road_rebuild", "remove a road block and rebuild elsewhere", 480))

    # 11 dense day-9 town (with valid unlocks / road adjacency)
    cs = CaseScript(funds=8000); _roads_base(cs)
    cs.road_line(0, 60, 44, 15, horiz=False)
    cs.road_line(0, 30, 72, 7)
    cs.road_line(0, 46, 72, 6)
    for i in range(2):
        cs.place(2, "garden_cabin", 30 + i * 6, 38)
    cs.place(2, "harbor_hut", 42, 40)
    cs.place(2, "stall", 46, 44)
    cs.place(2, "farm", 46, 46)
    cs.place(2, "garden_cabin", 46, 50)
    cs.place(2, "harbor_hut", 46, 56)
    cs.place(2, "farm", 52, 46)
    cs.place(2, "farm", 52, 50)
    cs.place(130, "bakery", 46, 60)
    cs.place(130, "grocery", 54, 60)
    cs.place(150, "well", 52, 54)
    cs.place(250, "fish_shop", 62, 46)
    cs.place(270, "orchard", 62, 52)
    cs.place(400, "bench", 50, 58)
    cs.place(400, "big_tree", 52, 64)
    cs.place(520, "flower_shop", 62, 60)
    cs.place(520, "clinic", 62, 66)
    cs.place(640, "cafe", 62, 72)
    cs.place(640, "market", 54, 74)
    cs.place(760, "pottery_shop", 46, 74)
    cs.place(760, "coastal_restaurant", 52, 66)
    cs.place(900, "clock_tower", 66, 60)
    cs.advance(1080)
    cases.append(cs.case("r120_day9_full", "dense 9-day run for snapshot conversion", 1080))

    # extra: NG+ true buildings
    cs = CaseScript(playthrough=2); _roads_base(cs)
    cs.place(2, "garden_cabin", 30, 38, is_true=True)
    cs.place(2, "garden_cabin", 36, 38)
    cs.place(2, "stall", 46, 44, is_true=True)
    cs.place(2, "farm", 46, 46)
    cs.advance(300)
    cases.append(cs.case("r120_ngplus_true", "NG+ true building cost/effects", 300))

    for c in cases:
        with open(os.path.join(out_dir, c["name"] + ".json"), "w", encoding="utf-8") as f:
            json.dump(c, f, ensure_ascii=False)
    return cases


def sanitize_realmap_fixtures(src_dir, dst_dir):
    """Copy existing realmap fixtures without the Python-only daily snapshot debug field."""
    os.makedirs(dst_dir, exist_ok=True)
    n = 0
    for fn in sorted(os.listdir(src_dir)):
        if not fn.endswith(".json"):
            continue
        with open(os.path.join(src_dir, fn), encoding="utf-8") as f:
            c = json.load(f)
        exp = c.get("expected") or {}
        for row in exp.get("daily", []):
            row.pop("snapshot", None)
        rs = c.get("restore_state") or {}
        for row in rs.get("daily", []) if isinstance(rs, dict) else []:
            row.pop("snapshot", None)
        with open(os.path.join(dst_dir, fn), "w", encoding="utf-8") as f:
            json.dump(c, f, ensure_ascii=False)
        n += 1
    return n


def run_cs_check(fixtures_dir, out_path):
    import subprocess
    dll = os.path.join(R120, "cs", "bin", "Release", "net10.0", "R120EconCheck.dll")
    cmd = ["dotnet", dll, "--config", CFG_PATH, "--fixtures", fixtures_dir, "--out", out_path]
    r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace",
                       timeout=600)
    rep = None
    if os.path.exists(out_path):
        with open(out_path, encoding="utf-8") as f:
            rep = json.load(f)
    return {"rc": r.returncode, "stdout_tail": "\n".join(r.stdout.strip().splitlines()[-12:]),
            "stderr_tail": "\n".join(r.stderr.strip().splitlines()[-8:]), "report": rep}


if __name__ == "__main__":
    print(json.dumps(map_info(), ensure_ascii=False, indent=1))
    for r in compare_r1162b():
        print(r["strategy"], r["py_final_funds"], r["real_final_funds"], "pop", r["py_final_pop"], r["real_final_pop"],
              "deny", r["real_deny_actions"], "first_div", r["first_divergence_day"])
