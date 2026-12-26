# -*- coding: utf-8 -*-
"""Shared economy runner for Phase 8 (adversarial strategies) and Phase 9 (joint configs)."""
import copy
import io
import json
import math
import os
import random
import sys
import time
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib import districts as D  # noqa: E402
from r1201lib import memory as MEM  # noqa: E402
from r1201lib.sim_ext import make_r1201_sim  # noqa: E402
from r120lib.policies import TownStrategy, _slots, get_data  # noqa: E402

DEFAULT_NEED_KW = dict(partition="D2", generation="B", cap=2, duration=2, reward="mixed",
                       funds_amount=300.0, ongoing_pct=0.05, ongoing_days=2, memory_pts=1,
                       mixed_funds=150.0, mixed_ongoing_pct=0.04)


def _allowed(sim, bid, opts):
    d = get_data()["by_id"].get(bid) or {}
    cat = d.get("cat")
    if cat in set(opts.get("banned_cats") or ()):
        return False
    if bid in set(opts.get("banned_bids") or ()):
        return False
    mr = opts.get("max_residences")
    if mr is not None and cat == "residence":
        n = sum(1 for b in sim.buildings if b.state == 1 and b.d.get("cat") == "residence" and not b.is_gift and b.bid != "fountain")
        if n >= int(mr):
            return False
    return True


class RestrictedStrategy(TownStrategy):
    def __init__(self, base_name, seed=0, skill="optimizer", playthrough=1, params=None, opts=None):
        self.opts = opts or {}
        super().__init__(base_name, skill=skill, seed=seed, playthrough=playthrough, params=params)

    def choose(self, sim):
        plan = super().choose(sim)
        if plan is None or plan[0] in (None, "__road__"):
            return plan
        if _allowed(sim, plan[0], self.opts):
            return plan
        data = get_data()["by_id"]
        cands = [b for b in self.unlocked_nonroad(sim)
                 if b not in ("fountain", "heart_of_sea") and _allowed(sim, b, self.opts)]
        if not cands:
            return None
        cands.sort(key=lambda b: (float(data[b].get("cost", 0)), b))
        bid = cands[0]
        return (bid, "compact", None, "pumpkin" if bid == "farm" else None, False)


class IdleStrategy(TownStrategy):
    def __init__(self, base_name="balanced", seed=0, skill="optimizer", playthrough=1, params=None):
        super().__init__(base_name, skill=skill, seed=seed, playthrough=playthrough, params=params)

    def choose(self, sim):
        return None

    def _one_action(self, sim):
        return False


class OnlyNeedsStrategy(D.NeedSolverStrategy):
    def __init__(self, base_name, system, seed=0, skill="optimizer", params=None, quota=4):
        super().__init__(base_name, system=system, seed=seed, skill=skill, params=params, quota=quota)

    def _one_action(self, sim):
        self.last_need_id = None
        if sim.day != self._quota_day:
            self._quota_day = sim.day
            self._quota_left = self.quota
        if self.system is not None and self.system.open and self._quota_left > 0:
            cand = sorted(self.system.open,
                          key=lambda r: (r.deadline_day if r.deadline_day is not None else 99,
                                         -r.severity, r.created_day))
            for rec in cand:
                plan = self.system._solution_plan(sim, rec)
                if plan is None:
                    continue
                if self._solver_try(sim, plan):
                    rec.targeted = True
                    self.last_need_id = rec.id
                    self._quota_left -= 1
                    return True
        return False


class Day9ModStrategy(TownStrategy):
    def __init__(self, base_name, mode, seed=0, skill="optimizer", playthrough=1, params=None):
        self.mod_mode = mode
        super().__init__(base_name, skill=skill, seed=seed, playthrough=playthrough, params=params)

    def reset(self):
        super().reset()
        self._d9_done = False
        self._d9_actions = 0

    def _apply_day9(self, sim):
        n = 0
        if self.mod_mode.startswith("demolish"):
            frac = 0.5 if "50" in self.mod_mode else 0.9
            res = sorted([b for b in sim.buildings if b.state == 1 and b.d.get("cat") == "residence"],
                         key=lambda b: -(math.hypot(b.x + b.w * 0.5 - 31, b.y + b.h * 0.5 - 56)))
            k = max(1, int(round(len(res) * frac)))
            for b in res[:k]:
                try:
                    if sim.demolish(b.uid, quiet=True):
                        n += 1
                except Exception:
                    pass
        elif self.mod_mode == "road_change":
            roads = [b for b in sim.buildings if b.is_road]
            for i, b in enumerate(roads):
                if i % 3 == 0:
                    try:
                        if sim.demolish(b.uid, quiet=True):
                            n += 1
                    except Exception:
                        pass
        return n

    def _one_action(self, sim):
        if sim.day >= 9:
            if not self._d9_done and self.mod_mode != "defense_build":
                self._d9_done = True
                self._apply_day9(sim)
                sim.dirty_routes = True
            if self.mod_mode == "defense_build" and self._d9_actions < 15:
                data = get_data()["by_id"]
                defs = [b for b in self.unlocked_nonroad(sim)
                        if b not in ("fountain", "heart_of_sea") and data[b].get("defense_range", 0) > 0
                        and data[b]["cat"] in ("public", "scenery")]
                defs.sort(key=lambda b: (-float(data[b].get("defense_range", 0)), float(data[b].get("cost", 0))))
                placed = False
                for bid in defs:
                    if sim.funds < float(data[bid].get("cost", 0)):
                        continue
                    if self.try_place(sim, bid, "compact"):
                        self._d9_actions += 1
                        placed = True
                        break
                if placed:
                    return True
                self._d9_done = True
        return super()._one_action(sim)


class MoveLoopStrategy(TownStrategy):
    def __init__(self, base_name, seed=0, skill="optimizer", playthrough=1, params=None):
        super().__init__(base_name, skill=skill, seed=seed, playthrough=playthrough, params=params)

    def reset(self):
        super().reset()
        self._mv_n = 0

    def _try_move(self, sim):
        rng = random.Random((self.seed * 7919 + self._mv_n) % 1000003)
        bs = [b for b in sim.buildings if b.state == 1 and not b.is_road and not b.is_gift
              and b.bid != "fountain" and not b.bid.startswith("r61_")]
        if not bs:
            return False
        b = bs[self._mv_n % len(bs)]
        sl = _slots().get(b.bid) or []
        if not sl:
            return False
        for _ in range(10):
            s = sl[rng.randrange(len(sl))]
            if s["x"] == b.x and s["y"] == b.y:
                continue
            ok = True
            for yy in range(s["y"], s["y"] + b.h):
                for xx in range(s["x"], s["x"] + b.w):
                    if xx < 0 or yy < 0 or xx >= sim.w or yy >= sim.h or sim.occ[yy * sim.w + xx] >= 0:
                        ok = False
                        break
                if not ok:
                    break
            if not ok:
                continue
            try:
                if sim.move(b.uid, s["x"], s["y"], quiet=True):
                    self.stats["moves"] = self.stats.get("moves", 0) + 1
                    return True
            except Exception:
                pass
        return False

    def _one_action(self, sim):
        self._mv_n += 1
        if sim.day >= 3 and self._mv_n % 2 == 0 and sim.funds > 80:
            if self._try_move(sim):
                return True
        return super()._one_action(sim)


def make_strategy(spec, system=None):
    base = spec.get("base") or spec.get("name") or "balanced"
    skill = spec.get("skill", "optimizer")
    seed = int(spec.get("seed", 0))
    pt = int(spec.get("playthrough", 1))
    params = spec.get("params")
    mode = spec.get("mode")
    if mode == "idle":
        return IdleStrategy(base, seed=seed, skill=skill, playthrough=pt, params=params)
    if mode == "only_needs":
        return OnlyNeedsStrategy(base, system=system, seed=seed, skill=skill, params=params,
                                 quota=int(spec.get("quota", 4)))
    if mode in ("demolish50", "demolish90", "road_change", "defense_build"):
        return Day9ModStrategy(base, mode, seed=seed, skill=skill, playthrough=pt, params=params)
    if mode == "move_loop":
        return MoveLoopStrategy(base, seed=seed, skill=skill, playthrough=pt, params=params)
    if mode == "restricted":
        return RestrictedStrategy(base, seed=seed, skill=skill, playthrough=pt, params=params, opts=spec.get("opts") or {})
    if system is not None:
        return D.NeedSolverStrategy(base, system=system, seed=seed, skill=skill, params=params,
                                    quota=int(spec.get("quota", 2)))
    return TownStrategy(base, skill=skill, seed=seed, playthrough=pt, params=params)


def run_econ_job(job):
    """Run one nine-day economy simulation described by job; returns a metrics row."""
    t0 = time.time()
    try:
        base_config = job.get("base_config", "B1")
        cf, cp, _cd = C.config_spec(base_config)
        flags = copy.deepcopy(cf)
        params = copy.deepcopy(cp)
        data = C.data_with_overrides(C.CONFIGS[base_config]["data_overrides"])
        mods = job.get("mods") or {}
        for bid, patch in (mods.get("data_overrides") or {}).items():
            if bid in data["by_id"]:
                data["by_id"][bid].update(copy.deepcopy(patch))
        if mods.get("combos_rule"):
            m1 = params.setdefault("m1", {})
            m1.update({"rule": mods["combos_rule"], "c_dist": int(mods.get("c_dist", 12)),
                       "stack_mode": "independent_cap", "reward_profile": "current16", "strength": 1.0,
                       "extra_combos": bool(mods.get("extra_combos")), "participant_cap": 2, "c2_partial": 0.4})
        if job.get("params"):
            params = C.merge_params(params, job["params"])
        pt = int(job.get("playthrough", 1))
        sim = make_r1201_sim(data=data, flags=flags, params=params, playthrough=pt, tutorial=True)
        need = None
        if mods.get("needs"):
            kw = dict(DEFAULT_NEED_KW)
            kw.update(mods.get("need_kw") or {})
            need = D.NeedSystem(**kw)
        spec = dict(job.get("strategy") or {"name": "balanced"})
        spec.setdefault("seed", job.get("seed", 0))
        spec["seed"] = int(spec["seed"])
        strat = make_strategy(spec, system=need)
        strat.bind(sim)
        mem = MEM.MemorySystem(k="K8") if (mods.get("memory") or job.get("measure_memory")) else None
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        day_seconds = int(sim.rules["day_seconds"])
        while sim.t < total:
            if sim.t % day_seconds == 0:
                if sim.day > 1:
                    if mem is not None:
                        mem.on_day(sim, sim.day - 1)
                if need is not None:
                    need.on_day_start(sim)
            if need is not None:
                strat.last_need_id = None
                before_a = sim.actions
                before_n = len(sim.buildings)
                sim._tick(strat)
                if strat.last_need_id is not None and sim.actions > before_a:
                    need.mark_solver_action(sim, strat.last_need_id, sim.buildings[before_n:])
            else:
                sim._tick(strat)
        if mem is not None:
            mem.on_day(sim, 9)
        need_done = 0
        if need is not None:
            need.finalize(sim)
            need_done = sum(1 for r in need.needs if r.status == "completed")
            if mem is not None:
                mem.add_need_events(sim, need.needs)
        sim._finalize_game()
        row = C.summarize(sim, strat, t0, full=False)
        row.pop("counts", None)
        row.pop("first_build_day", None)
        sd = sim.summary_data
        row["waiting_ticks"] = int(sd.get("wait_broke", 0) + sd.get("wait_can_buy", 0))
        row["idle_ticks"] = int(sd.get("idle_ticks", 0))
        row["saving_ticks"] = int(sd.get("saving_ticks", 0))
        row.update({"wall_s": round(time.time() - t0, 2), "valid": True, "error": None,
                    "config": job.get("config_name", job.get("base_config", "B1")),
                    "base_config": base_config, "strategy_name": spec.get("name") or spec.get("base"),
                    "skill": spec.get("skill", "optimizer"), "seed": job.get("seed"),
                    "strategy_mode": spec.get("mode") or "builtin",
                    "playthrough": pt, "needs_completed": need_done,
                    "needs_created": len(need.needs) if need is not None else 0})
        if mem is not None:
            evs = mem.events
            row["memory_events"] = len(evs)
            row["memory_types"] = len(set(e.get("type") for e in evs))
            row["memory_diversity"] = len(set((e.get("type"), e.get("bid")) for e in evs))
            row["memory_buildings"] = len(set(e.get("uid") for e in evs if e.get("uid") is not None))
        else:
            row["memory_events"] = None
            row["memory_types"] = None
            row["memory_diversity"] = None
            row["memory_buildings"] = None
        for k in ("job_id", "tag", "split", "cand_id", "group"):
            if k in job:
                row[k] = job[k]
        return row
    except Exception as e:
        import traceback
        row = {"valid": False, "error": str(e), "trace": traceback.format_exc()[-500:], "wall_s": round(time.time() - t0, 2)}
        for k in ("job_id", "tag", "split", "cand_id", "group", "config_name", "seed"):
            if k in job:
                row[k] = job[k]
        row["config"] = job.get("config_name", job.get("base_config", "B1"))
        row["strategy_name"] = (job.get("strategy") or {}).get("name")
        return row
