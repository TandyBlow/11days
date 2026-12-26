# -*- coding: utf-8 -*-
"""R12.0.1 simulation layer: R1201Sim extends R120Sim with district-need / memory / agri reward hooks."""
import copy
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "r120"))

from r120lib import baseline, config as r120_config
from r120lib.features import R120Sim, make_r120_sim
from r120lib.policies import TownStrategy

from r1201lib import common as C


class R1201Sim(R120Sim):
    """Adds persistent per-building reward bonuses (district needs, memory, district buffs) applied after
    the stock buff recompute, plus optional agri dual-inventory hooks used by Phase 4."""

    def __init__(self, game_map, data, playthrough=1, flags=None, params=None, ledger=False,
                 init_fountain=True):
        self._need_per_uid = {}
        self._need_bonus_until = {}
        self._need_cap_bonus = 0.0
        self._need_instances = []
        self._agri = {}
        self._memory_events = []
        self._known_combos = set()
        super().__init__(game_map, data, playthrough=playthrough, flags=flags, params=params,
                         ledger=ledger, init_fountain=init_fountain)

    def _combo_prepass(self):
        if (self.p.get("m1") or {}).get("rule"):
            from r1201lib import combos2
            return combos2.prepass(self)
        return super()._combo_prepass()

    def inventory_cap(self):
        cap = super().inventory_cap()
        return cap + float(getattr(self, "_need_cap_bonus", 0.0))

    def add_need_reward(self, per_uid, until=None, cap_bonus=0.0, instance=None):
        if until is None:
            until = 1e18
        for uid, rew in (per_uid or {}).items():
            pu = self._need_per_uid.setdefault(uid, {})
            for k, v in rew.items():
                pu[k] = pu.get(k, 0.0) + float(v)
            self._need_bonus_until[uid] = max(self._need_bonus_until.get(uid, 0.0), float(until))
        if cap_bonus:
            self._need_cap_bonus += float(cap_bonus)
        if instance is not None:
            self._need_instances.append(instance)

    def clear_expired_rewards(self):
        now = self.t
        dead = [u for u, until in self._need_bonus_until.items() if now >= until]
        for u in dead:
            self._need_per_uid.pop(u, None)
            self._need_bonus_until.pop(u, None)
        return dead

    def _compute_buffs(self):
        self.clear_expired_rewards()
        super()._compute_buffs()
        self._apply_need_buffs()

    def _apply_need_buffs(self):
        per = self._need_per_uid
        if not per:
            return
        by_uid = {b.uid: b for b in self.buildings if b.state == 1}
        for uid, rew in per.items():
            b = by_uid.get(uid)
            if b is None or not b.b:
                continue
            cat = b.d["cat"]
            if cat == "residence" and b.accessible:
                inc = float(rew.get("income_res", 0.0))
                dem = float(rew.get("demand_res", 0.0))
                popb = float(rew.get("pop_res", 0.0))
                if inc:
                    b.b["income_ps"] *= (1.0 + inc)
                    b.b["mult"] = b.b.get("mult", 1.0) + inc
                    b.b["breakdown"]["need_income_pct"] = inc
                    b.effects.add("need_bonus")
                if dem:
                    b.b["demand_ps"] *= (1.0 + dem)
                    b.b["breakdown"]["need_demand_pct"] = dem
                    b.effects.add("need_bonus")
                if popb:
                    old_pop = b.b.get("pop", 0.0)
                    new_pop = int(math.floor(old_pop * (1.0 + popb) + 1e-9))
                    ratio = new_pop / old_pop if old_pop > 0 else 1.0
                    b.b["pop"] = new_pop
                    b.b["life_ps"] *= ratio
                    b.b["demand_ps"] *= ratio
                    b.b["breakdown_pop"]["need_pop_pct"] = popb
                    b.effects.add("need_bonus")
            elif cat == "commerce":
                price = float(rew.get("price_shop", 0.0))
                sales = float(rew.get("sales_shop", 0.0))
                night = float(rew.get("night_shop", 0.0))
                if price:
                    b.b["price"] *= (1.0 + price)
                    b.b["breakdown"]["need_price_pct"] = price
                    b.effects.add("need_bonus")
                if sales:
                    b.b["sales_ps"] *= (1.0 + sales)
                    b.b["breakdown"]["need_sales_pct"] = sales
                    b.effects.add("need_bonus")
                if night:
                    b.b["night_mult"] *= (1.0 + night)
                    b.effects.add("need_bonus")
            elif cat == "production":
                prod = float(rew.get("prod_prod", 0.0))
                if prod:
                    b.b["yield"] *= (1.0 + prod)
                    b.effects.add("need_bonus")

    def export_state(self):
        st = super().export_state()
        st["r1201"] = {
            "need_per_uid": copy.deepcopy(self._need_per_uid),
            "need_bonus_until": copy.deepcopy(self._need_bonus_until),
            "need_cap_bonus": self._need_cap_bonus,
            "need_instances": copy.deepcopy(self._need_instances),
            "memory_events": copy.deepcopy(self._memory_events),
            "agri": copy.deepcopy(self._agri),
        }
        return st


def make_r1201_sim(data=None, flags=None, params=None, playthrough=1, tutorial=True):
    if data is None:
        data = baseline.formal_data()
    flags = flags or {}
    params = params or {}
    game_map = baseline.load_map()
    sim = R1201Sim(game_map, data, playthrough=playthrough, flags=flags, params=params)
    if tutorial:
        baseline.place_tutorial(sim)
    return sim


def sim_from_config(config="B0", data=None, flags=None, params=None, playthrough=1, tutorial=True):
    cf, cp, cd = C.config_spec(config) if config in C.CONFIGS else ({}, {}, None)
    if data is None:
        data = cd
    f = copy.deepcopy(cf)
    f.update(flags or {})
    p = C.merge_params(cp, params or {})
    return make_r1201_sim(data=data, flags=f, params=p, playthrough=playthrough, tutorial=tutorial)


def run_sim(sim, strategy_obj, until_t=None):
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    limit = total if until_t is None else min(total, int(until_t))
    while sim.t < limit:
        sim._tick(strategy_obj)
    if sim.t >= total:
        sim._finalize_game()
    return sim
