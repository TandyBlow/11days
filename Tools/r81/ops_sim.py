# -*- coding: utf-8 -*-
"""R8.1 Part 3: real-player operation burden under verified UI pause rules.

Verified flow (see README):
- GameManager.Update decrements dayTimer only when CurrentState == Normal.
- EconomyR3Runtime.Update advances engine only when Normal + timeScale > 0.
- Catalog overlay stays in Normal -> time runs.
- Picking a card enters GameState.Building -> clock and engine freeze.
- Confirm of a non-continuous building exits to Normal; continuous stays paused.
- Road mode stays in Building after confirm (drag path, one commit per segment).
- Day intro sets timeScale 0; transition/flashback state Transitioning (paused).
"""
import json
import math
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import core as C  # noqa: E402
from sim_core import make_sim, EPS  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r81", "out")
DAY = 120
DAYS = 9
TUT_ACTIONS = [
    {"op": "road", "cells": [[26, 50]]},
    {"op": "place", "bid": "stall", "x": 28, "y": 51},
    {"op": "place", "bid": "harbor_hut", "x": 28, "y": 47},
]

# experimental assumptions (NOT user statistics)
TEMPOS = {
    "casual": {  # 8-12s per construction decision
        "menu": 0.8, "tab": 1.2, "card": 1.6, "decide": 2.2,
        "aim": 2.8, "confirm": 0.9, "drag_extra": 1.0, "toggle": 0.8,
        "day_overhead": 25.0, "idle": 10.0, "tutorial": 15.0,
        "intro": 2.25, "trans": 5.0, "fb": {4: 15.0, 6: 22.0, 8: 28.0},
        "cancel_every": 10,
    },
    "normal": {  # 4-7s per construction decision
        "menu": 0.5, "tab": 0.6, "card": 0.8, "decide": 0.9,
        "aim": 1.6, "confirm": 0.5, "drag_extra": 0.6, "toggle": 0.4,
        "day_overhead": 12.0, "idle": 5.0, "tutorial": 8.0,
        "intro": 1.0, "trans": 5.0, "fb": {4: 3.0, 6: 3.0, 8: 3.0},
        "cancel_every": 20,
    },
    "skilled": {  # 2-4s per construction decision
        "menu": 0.25, "tab": 0.3, "card": 0.4, "decide": 0.4,
        "aim": 0.9, "confirm": 0.3, "drag_extra": 0.35, "toggle": 0.2,
        "day_overhead": 5.0, "idle": 2.0, "tutorial": 3.0,
        "intro": 0.5, "trans": 5.0, "fb": {4: 1.0, 6: 1.0, 8: 1.0},
        "cancel_every": 50,
    },
}
SPEEDS = (1.0, 2.0, 3.0)


class PlayerRun:
    def __init__(self, strategy, workflow, tempo_name, speed, data, grid, defs):
        self.strategy = strategy
        self.workflow = workflow  # W1 default order, W2 grouped continuous
        self.tempo_name = tempo_name
        self.T = TEMPOS[tempo_name]
        self.speed = float(speed)
        self.data = data
        self.grid = grid
        self.defs = defs
        self.sim = make_sim(data, playthrough=1)
        self.plan = C.load_plan("r8", strategy)
        self.acc = 0.0
        # state
        self.in_build = False
        self.mode = None
        self.cur_bid = None
        self.continuous_on = False
        self.catalog_open = False
        self.catalog_cat = 0  # R5Catalog starts at residence
        self.place_attempts = 0
        # buckets (real seconds)
        self.real = {"menu_select": 0.0, "aim_confirm": 0.0, "day_overhead": 0.0,
                     "fund_wait": 0.0, "idle": 0.0, "story": 0.0}
        self.ops = {"menu": 0, "tab": 0, "card": 0, "confirm": 0, "road_drag": 0,
                    "exit": 0, "cont_toggle": 0, "cancel": 0, "aim": 0}
        self.actions_log = []
        self.failures = []
        self.day_rows = []
        self.fund_waits = []
        self.pending = []
        self.ticks = 0

    # ---------- time helpers
    def _tick(self):
        self.sim._tick(None)
        self.ticks += 1

    def _boundary(self):
        return ((self.sim.t // DAY) + 1) * DAY if self.sim.t < DAYS * DAY else self.sim.t

    def advance(self, real_sec):
        """Advance Normal-state game time; returns (consumed_real, hit_day_end)."""
        if real_sec <= 0:
            return 0.0, False
        game = real_sec * self.speed
        B = self._boundary()
        vt = self.sim.t + self.acc
        if vt + game > B + 1e-9:
            need = B - self.sim.t
            for _ in range(need):
                self._tick()
            consumed = max(0.0, (B - vt) / self.speed)
            self.acc = 0.0
            return consumed, True
        self.acc += game
        ticks = int(self.acc + 1e-9)
        for _ in range(ticks):
            self._tick()
        self.acc -= ticks
        if abs(self.acc) < 1e-9:
            self.acc = 0.0
        return real_sec, self.sim.t >= B

    def wait_funds(self, cost):
        """Wait in Normal state until funds cover cost or day ends. Returns (real_waited, day_ended)."""
        B = self._boundary()
        real = 0.0
        ended = False
        while self.sim.funds + EPS < cost - 1e-9:
            if self.sim.t >= B or self.sim.t + self.acc >= B - 1e-9:
                ended = True
                break
            need = 1.0 - self.acc
            self.acc = 0.0
            self._tick()
            real += need / self.speed
            if self.sim.t >= B:
                ended = True
                break
        return real, ended

    def exit_to_catalog(self):
        if not self.in_build:
            return
        self.real["aim_confirm"] += self.T["toggle"]
        self.ops["exit"] += 1
        self.in_build = False
        self.mode = None
        self.cur_bid = None
        self.continuous_on = False
        self.catalog_open = True

    def select_cost(self, cat, has_menu):
        """Normal-state selection: optional menu tap + tab switch + card tap + decide."""
        T = self.T
        n = 0.0
        if has_menu:
            n += T["menu"]
            self.ops["menu"] += 1
        if cat != self.catalog_cat:
            n += T["tab"]
            self.ops["tab"] += 1
        n += T["card"] + T["decide"]
        self.ops["card"] += 1
        self.catalog_cat = cat
        return n

    def _cat(self, a):
        if a["op"] == "road":
            return "road"
        return self.defs[a["bid"]]["cat"]

    def _batch_len(self):
        if not self.pending:
            return 0
        a0 = self.pending[0]["a"]
        if a0["op"] != "place":
            return 0
        n = 0
        for e in self.pending:
            a = e["a"]
            if a["op"] == "place" and a["bid"] == a0["bid"]:
                n += 1
            else:
                break
        return n

    def _reorder(self):
        groups = {}
        order = []
        for e in self.pending:
            a = e["a"]
            key = "road" if a["op"] == "road" else a["bid"]
            if key not in groups:
                groups[key] = []
                order.append(key)
            groups[key].append(e)
        self.pending = [e for k in order for e in groups[k]]

    # ---------- snapshots
    def _snap(self):
        cc = C.coverage_of_state(self.sim, self.grid, self.defs)
        return {"t": self.sim.t, "funds": round(self.sim.funds, 2), "stock": round(self.sim.stock, 2),
                "pop": self.sim.total_pop(), "buildings": len(self.sim.buildings),
                "road_tiles": sum(1 for b in self.sim.buildings if b.bid == "road"),
                "coverage_pct": cc["coverage_pct"], "coverage_cells": cc["covered_land"],
                "by_cat": cc["by_cat"], "counts_bid": cc["counts_bid"]}

    # ---------- main loop
    def run(self):
        T = self.T
        for day in range(1, DAYS + 1):
            B = day * DAY
            self.acc = 0.0
            self.in_build = False
            self.mode = None
            self.cur_bid = None
            self.continuous_on = False
            self.catalog_open = False
            # story / paused real time (no game time)
            story = T["intro"]
            if day > 1:
                story += T["trans"]
            if day in T["fb"]:
                story += T["fb"][day]
            self.real["story"] += story
            # queue: carryover + today's actions
            for a in C.load_plan("r8", self.strategy)["days"][day - 1]["actions"]:
                self.pending.append({"a": a, "from_day": day})
            if day == 1:
                for a in reversed(TUT_ACTIONS):
                    self.pending.insert(0, {"a": a, "from_day": 1, "tutorial": True})
            if self.workflow == "W2":
                self._reorder()
            day_real = {k: 0.0 for k in self.real}
            day_ops_done = 0
            day_actions = 0
            # day overhead: observe/read/manage + idle/zone-out
            oh = T["day_overhead"] + T["idle"] + (T["tutorial"] if day == 1 else 0.0)
            consumed, ended = self.advance(oh)
            self.real["day_overhead"] += consumed
            day_real["day_overhead"] += consumed
            # main op loop
            while self.pending and self.sim.t < B:
                a = self.pending[0]["a"]
                op = a["op"]
                is_road = op == "road"
                bid = a.get("bid", "")
                cat = self._cat(a)
                cost = C._plan_cost(self.sim, a)
                # ---- funds check / wait
                if self.sim.funds + EPS < cost - 1e-9:
                    if self.in_build:
                        self.exit_to_catalog()
                        day_real["aim_confirm"] += self.T["toggle"]
                    w0 = self.sim.t
                    wr, ended = self.wait_funds(cost)
                    self.real["fund_wait"] += wr
                    day_real["fund_wait"] += wr
                    self.fund_waits.append({"day": day, "t": w0, "seconds_real": round(wr, 3),
                                            "game_s": self.sim.t - w0, "op": op, "bid": bid,
                                            "cost": round(cost, 2)})
                    if ended or self.sim.t >= B:
                        break
                # ---- decide UI path
                paused_extra = 0.0
                cont_use = False
                if self.in_build:
                    if is_road and self.mode == "road":
                        need_norm = 0.0
                    elif (not is_road) and self.mode == "place" and self.cur_bid == bid and self.continuous_on:
                        need_norm = 0.0
                    else:
                        self.exit_to_catalog()
                        day_real["aim_confirm"] += self.T["toggle"]
                        need_norm = self.select_cost(cat, False)
                    if is_road:
                        paused = self.T["aim"] * 0.8 + self.T["drag_extra"] + self.T["confirm"]
                    else:
                        paused = self.T["aim"] + self.T["confirm"]
                else:
                    if self.in_build is False and self.catalog_open:
                        need_norm = self.select_cost(cat, False)
                    else:
                        need_norm = self.select_cost(cat, True)
                    if is_road:
                        paused = self.T["aim"] * 0.8 + self.T["drag_extra"] + self.T["confirm"]
                    else:
                        paused = self.T["aim"] + self.T["confirm"]
                # continuous batch handling (W2)
                already_cont = (not is_road) and self.in_build and self.mode == "place" \
                    and self.cur_bid == bid and self.continuous_on
                if already_cont:
                    cont_use = True
                elif (not is_road) and self.workflow == "W2" and self._batch_len() >= 2:
                    cont_use = True
                    paused += self.T["toggle"]
                    self.ops["cont_toggle"] += 1
                # cancel / replan expected cycle on placements
                if not is_road:
                    if self.place_attempts > 0 and self.place_attempts % self.T["cancel_every"] == 0:
                        paused += self.T["toggle"] + self.T["aim"]
                        cnorm = 0.5 * self.T["tab"] + 0.5 * self.T["card"]
                        need_norm += cnorm
                        self.ops["cancel"] += 1
                    self.place_attempts += 1
                # ---- Normal selection phase
                if need_norm > 0:
                    consumed, ended = self.advance(need_norm)
                    self.real["menu_select"] += consumed
                    day_real["menu_select"] += consumed
                    if ended or self.sim.t >= B:
                        self.catalog_open = False
                        break
                # ---- paused phase + execute
                self.real["aim_confirm"] += paused
                day_real["aim_confirm"] += paused
                if is_road:
                    self.ops["road_drag"] += 1
                    self.ops["confirm"] += 1
                else:
                    self.ops["aim"] += 1
                    self.ops["confirm"] += 1
                pre_funds = self.sim.funds
                ok, reason, detail, spent = C._do_action(self.sim, a)
                row = {"day": day, "t": self.sim.t, "op": op, "bid": bid, "x": a.get("x"), "y": a.get("y"),
                       "cells": len(a.get("cells", [])) if is_road else None,
                       "ok": bool(ok), "reason": reason, "detail": detail,
                       "funds_before": round(pre_funds, 2), "funds_after": round(self.sim.funds, 2),
                       "from_day": self.pending[0]["from_day"], "tutorial": self.pending[0].get("tutorial", False)}
                self.actions_log.append(row)
                day_ops_done += 1
                day_actions += (len({tuple(c) for c in a["cells"]}) if is_road else 1)
                self.pending.pop(0)
                self.catalog_open = False
                if is_road:
                    if not ok:
                        self.failures.append(row)
                    # road mode persists (chainRoad -> stayInBuildMode)
                    self.in_build = True
                    self.mode = "road"
                    self.cur_bid = "road"
                    self.continuous_on = True
                elif ok:
                    if cont_use:
                        self.in_build = True
                        self.mode = "place"
                        self.cur_bid = bid
                        self.continuous_on = True
                    else:
                        self.in_build = False
                        self.mode = None
                        self.cur_bid = None
                        self.continuous_on = False
                else:
                    self.failures.append(row)
                    # failed confirm: player exits back to catalog (extra tap)
                    self.real["aim_confirm"] += self.T["toggle"]
                    day_real["aim_confirm"] += self.T["toggle"]
                    self.ops["exit"] += 1
                    self.in_build = False
                    self.mode = None
                    self.cur_bid = None
                    self.continuous_on = False
                    self.catalog_open = True
            # queue empty or day ended
            if self.in_build and self.sim.t < B:
                before = self.real["aim_confirm"]
                self.exit_to_catalog()
                day_real["aim_confirm"] += self.real["aim_confirm"] - before
            if self.sim.t < B:
                # idle / free time to day end
                vt = self.sim.t + self.acc
                ticks = B - self.sim.t
                for _ in range(ticks):
                    self._tick()
                self.acc = 0.0
                idle_real = max(0.0, (B - vt) / self.speed)
                self.real["idle"] += idle_real
                day_real["idle"] += idle_real
            snap = self._snap()
            self.day_rows.append({
                "day": day, "pending_end": len(self.pending), "ops_done": day_ops_done,
                "engine_actions_done": day_actions, "snap": snap,
                "real": {k: round(v, 2) for k, v in day_real.items()},
                "game": {"menu_select": round(day_real["menu_select"] * self.speed, 1),
                         "day_overhead": round(day_real["day_overhead"] * self.speed, 1),
                         "fund_wait": round(day_real["fund_wait"] * self.speed, 1),
                         "idle": round(day_real["idle"] * self.speed, 1)},
                "story": round(T["intro"] + (T["trans"] if day > 1 else 0) + (T["fb"].get(day, 0) if day > 1 else 0), 2),
            })
        # finish
        try:
            self.sim.finish_game()
        except Exception:
            pass
        final = self._snap()
        total_real = sum(self.real.values())
        res = {
            "strategy": self.strategy, "workflow": self.workflow, "tempo": self.tempo_name, "speed": self.speed,
            "final": final,
            "ops_done": sum(1 for r in self.actions_log if r["ok"]),
            "ops_executed": len(self.actions_log),
            "failures": len(self.failures),
            "failure_reasons": {r["reason"]: sum(1 for x in self.failures if x["reason"] == r["reason"])
                                for r in self.failures},
            "pending_left": len(self.pending),
            "pending_left_detail": [{"op": e["a"]["op"], "bid": e["a"].get("bid", ""), "from_day": e["from_day"],
                                     "tutorial": e.get("tutorial", False)} for e in self.pending[:80]],
            "ui_counts": dict(self.ops),
            "real": {k: round(v, 2) for k, v in self.real.items()},
            "real_total": round(total_real, 2),
            "real_shares_pct": {k: (round(100.0 * v / total_real, 1) if total_real > 0 else 0.0)
                                for k, v in self.real.items()},
            "construction_op_pct": round(100.0 * (self.real["menu_select"] + self.real["aim_confirm"]) / total_real, 1)
            if total_real > 0 else 0.0,
            "game_normal_total": round(120.0 * DAYS, 1),
            "game_paused_equiv": round(self.real["aim_confirm"] * self.speed, 1),
            "fund_wait_total_real": round(sum(w["seconds_real"] for w in self.fund_waits), 2),
            "fund_wait_events": len(self.fund_waits),
            "fund_waits": self.fund_waits[:60],
            "days": self.day_rows,
            "actions_log": self.actions_log,
        }
        return res


def run_all():
    os.makedirs(OUT, exist_ok=True)
    grid = C.load_grid()[2]
    data = C.load_data("r8")
    defs = data["by_id"]
    results = []
    t0 = time.time()
    for strat in ("balanced", "commercial", "garden"):
        for wf in ("W1", "W2"):
            for tempo in ("casual", "normal", "skilled"):
                for speed in SPEEDS:
                    if strat != "balanced" and (wf, tempo, speed) != ("W1", "casual", 1.0) and \
                       (wf, tempo, speed) != ("W2", "normal", 1.0):
                        continue  # keep full matrix for balanced; spot checks for other towns
                    r = PlayerRun(strat, wf, tempo, speed, data, grid, defs).run()
                    results.append(r)
                    f = r["final"]
                    print("%-10s %s %-7s x%d  ok=%3d/%3d fail=%d left=%2d cov=%5.1f%% pop=%4d funds=%8.1f real=%7.1fs "
                          "const=%4.1f%% wait=%5.1fs idle=%5.1fs story=%5.1fs" % (
                              strat, wf, tempo, speed, r["ops_done"], r["ops_executed"], r["failures"],
                              r["pending_left"], f["coverage_pct"], f["pop"], f["funds"], r["real_total"],
                              r["construction_op_pct"], r["real"]["fund_wait"], r["real"]["idle"], r["real"]["story"]))
    # summary without per-action logs (keep output file small)
    slim = []
    for r in results:
        rr = dict(r)
        rr.pop("actions_log", None)
        slim.append(rr)
    out = {"generated_at": time.strftime("%Y-%m-%d %H:%M:%S"), "tempos": TEMPOS,
           "note": "real seconds; Normal-state game time = real*speed; Paused=Building/story", "runs": slim}
    path = os.path.join(OUT, "ops_sim.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("written", path, os.path.getsize(path), "B  %.1fs" % (time.time() - t0))


if __name__ == "__main__":
    run_all()
