# -*- coding: utf-8 -*-
"""Automated plan search: beam search and local search / simulated annealing over legal 9-day build sequences."""
import copy
import math
import random

from . import baseline
from . import policies
from .policies import get_skeleton, get_data
from .battle import ScriptedStrategy, path_waypoints

CANDIDATES = ["farm", "harbor_hut", "garden_cabin", "stall", "bakery", "stone_house", "grocery",
              "orchard", "stilt_house", "well", "clinic", "courtyard_house", "row_house",
              "market", "big_tree", "bench", "cafe", "flower_shop", "pottery_shop", "villa",
              "apartment", "clock_tower", "lookout", "ranch", "fishery"]
ROAD_TEMPLATE = None


def _roads():
    global ROAD_TEMPLATE
    if ROAD_TEMPLATE is None:
        ROAD_TEMPLATE = path_waypoints([(30, 44), (44, 44), (44, 56), (30, 56), (30, 44), (44, 44), (44, 70)])
    return ROAD_TEMPLATE


def plan_from_seq(seq):
    """"seq: list of (day, bid). Buildings are attempted from their day onward in order."""
    plan = []
    for day, bid in seq:
        cat = get_data()["by_id"].get(bid, {}).get("cat", "")
        if cat == "road":
            continue
        plan.append((bid, "pumpkin" if bid == "farm" else None, "compact", None))
    return plan


class DayGatedStrategy(ScriptedStrategy):
    """ScriptedStrategy that only starts each building from its target day."""
    def __init__(self, seq, roads, seed=0):
        self.seq = [(int(d), b) for d, b in seq]
        spec = {"name": "search", "roads": roads, "buildings": plan_from_seq(seq), "tutorial": True,
                "road_batch": 16}
        super().__init__("search", spec, seed=seed)
        self._day_of = [int(d) for d, _b in seq if get_data()["by_id"].get(_b, {}).get("cat", "") != "road"]
        self._blocked = 0
        self._head_sig = None

    def _one_action(self, sim):
        if self.roads_left:
            if self._place_road(sim):
                return True
        if not self.plan_left:
            return False
        dday = self._day_of[0] if self._day_of else 1
        if sim.day < dday:
            return False
        bid, crop, mode, anchor_spec = self.plan_left[0]
        sig = (bid, self._day_of[0] if self._day_of else 1)
        if sig != self._head_sig:
            self._head_sig = sig
            self._blocked = 0
        if not sim.unlocked(bid):
            return False
        cost = sim.unit_cost(bid)
        if cost is None or sim.funds + 1e-9 < cost:
            self._blocked += 1
            if self._blocked > 40:
                self.plan_left.pop(0)
                if self._day_of:
                    self._day_of.pop(0)
                self._blocked = 0
            return False
        ok = self.try_place(sim, bid, mode, crop=crop, max_new=1)
        if ok:
            self.plan_left.pop(0)
            if self._day_of:
                self._day_of.pop(0)
            self._blocked = 0
        else:
            self._blocked += 1
            if self._blocked > 40 and self.plan_left:
                self.plan_left.pop(0)
                if self._day_of:
                    self._day_of.pop(0)
                self._blocked = 0
        return ok


def eval_seq(seq, flags=None, params=None, seed=0, score_mode="funds", data=None):
    sim = policies.make_r120_sim(data=data, flags=flags, params=params)
    baseline.place_tutorial(sim)
    st = DayGatedStrategy(seq, _roads(), seed=seed)
    st.bind(sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(st)
    sim._finalize_game()
    s = sim.summary_data
    if score_mode == "composite":
        score = s["final_funds"] + 12.0 * s["final_pop"] + 2000.0 * s["defense"]["evac_coverage"]
    else:
        score = s["final_funds"]
    return score, {"funds": s["final_funds"], "pop": s["final_pop"], "income": s["total_income"],
                   "spend": s["total_spend"], "buildings": s["final_buildings"],
                   "actions": s["actions"], "seq_len": len(seq), "score": round(score, 2),
                   "counts": s["final_counts"]}


def _cands_for_day(day):
    data = get_data()["by_id"]
    out = [b for b in CANDIDATES if b in data and data[b]["day"] <= day and b not in ("fishery",)]
    return out


def beam_search(flags=None, params=None, seed=0, beam=3, branches=4, max_len=45, score_mode="funds", data=None):
    """Grow a day-gated build sequence; at each day extend with K legal candidates and keep top-B."""
    rng = random.Random(seed * 7919 + 13)
    beam_states = [((), None)]
    evals = 0
    best = None
    for day in range(1, 10):
        cands = _cands_for_day(day)
        if not cands:
            continue
        for _round in range(3):
            next_states = []
            for seq, _sc in beam_states:
                # branch: append one of several candidates (rotating cheapest/valuable + random)
                picks = []
                cheap = sorted(cands, key=lambda b: get_data()["by_id"][b]["cost"])[:branches]
                expensive = sorted(cands, key=lambda b: -get_data()["by_id"][b]["cost"])[:2]
                picks.extend(cheap)
                picks.extend(expensive)
                while len(picks) < branches * 2 and cands:
                    picks.append(rng.choice(cands))
                seen = set()
                used = 0
                for b in picks:
                    if b in seen or used >= branches:
                        continue
                    seen.add(b)
                    nseq = seq + ((day, b),)
                    if len(nseq) > max_len:
                        continue
                    sc, info = eval_seq(nseq, flags=flags, params=params, seed=seed, score_mode=score_mode, data=data)
                    evals += 1
                    rec = (sc, nseq, info)
                    next_states.append(rec)
                    if best is None or sc > best[0]:
                        best = rec
                    used += 1
            if not next_states:
                break
            next_states.sort(key=lambda z: -z[0])
            beam_states = [(r[1], r[0]) for r in next_states[:beam]]
    return {"method": "beam_search", "seed": seed, "evals": evals, "best_score": best[0] if best else None,
            "best_info": best[2] if best else None, "best_seq": [list(x) for x in best[1]] if best else []}


def local_search(flags=None, params=None, seed=0, iters=120, score_mode="funds", start_seq=None, data=None):
    """Hill-climb / simulated annealing over day-gated sequences (add/remove/replace/day-shift moves)."""
    rng = random.Random(seed * 104729 + 7)
    if start_seq is None:
        start_seq = ((1, "farm"), (1, "harbor_hut"), (1, "stall"), (2, "farm"), (2, "garden_cabin"),
                     (2, "stall"), (3, "grocery"), (3, "stone_house"), (4, "well"), (5, "cafe"))
    cur = tuple(start_seq)
    cur_sc, cur_info = eval_seq(cur, flags=flags, params=params, seed=seed, score_mode=score_mode, data=data)
    evals = 1
    best = (cur_sc, cur, cur_info)
    for it in range(iters):
        seq = list(cur)
        move = rng.random()
        cands_all = [b for b in CANDIDATES if b in get_data()["by_id"] and b != "fishery"]
        if move < 0.2 and len(seq) < 90:
            seq.insert(rng.randint(0, len(seq)), rng.choice(seq))
        elif move < 0.45 and len(seq) < 90:
            d = rng.randint(1, 9)
            b = rng.choice(_cands_for_day(d))
            seq.insert(rng.randint(0, len(seq)), (d, b))
        elif move < 0.65 and len(seq) > 3:
            seq.pop(rng.randrange(len(seq)))
        elif move < 0.85 and seq:
            i = rng.randrange(len(seq))
            d = seq[i][0]
            seq[i] = (d, rng.choice(_cands_for_day(d)))
        elif seq:
            i = rng.randrange(len(seq))
            b = seq[i][1]
            d = rng.randint(max(1, get_data()["by_id"][b]["day"]), 9)
            seq[i] = (d, b)
        else:
            continue
        cand = tuple(seq)
        sc, info = eval_seq(cand, flags=flags, params=params, seed=seed, score_mode=score_mode, data=data)
        evals += 1
        temp = max(0.01, 0.15 * (1.0 - it / max(1, iters)))
        if sc >= cur_sc or rng.random() < math.exp((sc - cur_sc) / max(1.0, abs(cur_sc) * temp)):
            cur, cur_sc, cur_info = cand, sc, info
        if sc > best[0]:
            best = (sc, cand, info)
    return {"method": "local_search", "seed": seed, "evals": evals, "best_score": best[0],
            "best_info": best[2], "best_seq": [list(x) for x in best[1] if x[0] >= 1]}
