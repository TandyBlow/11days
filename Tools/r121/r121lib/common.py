# -*- coding: utf-8 -*-
"""R12.1 formal reference: R120Sim + B1 flags/params + 4 data overrides + anti-farm rebate fix.

Differences vs the R12.0.1 B1 simulator (documented in the parity CSV):
- build_rebate (country_market) is paid at most once per combo type per town (R12.1 anti-farm fix);
  the simulator paid per building uid, so a demolish/rebuild cycle could farm rebate again.
- state export/restore carries R12.1 fields (claimed combo types, moves_today, move fee, r12 flow)
  so save/load and checkpoint parity work.
"""
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R121 = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(R121))
R120 = os.path.join(ROOT, "Tools", "r120")
for _p in (R120, ROOT, os.path.join(ROOT, "Tools", "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline  # noqa: E402
from r120lib.combos import COMBO_BY_ID, detect_combos  # noqa: E402
from r120lib.features import R120Sim  # noqa: E402
from econlab.engine import Sim  # noqa: E402

RULES_PATH = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json")

B1_FLAGS = {"m1": True, "m2": "C", "m3": False, "m4": True}
B1_PARAMS = {
    "m1": {"trigger": "C", "c_dist": 12, "stack_mode": "independent_cap"},
    "m2": {"range": 20.0, "halflife": 10.0, "decay": "exp"},
    "m4": {"move_scheme": "C", "fee_after_quota": 0.05},
}
DATA_OVERRIDES_R12 = {
    "stilt_house": {"cost": 330, "coast_pop": 5},
    "villa": {"income": 300},
    "pottery_shop": {"price": 46},
    "coastal_restaurant": {"sales": 24},
}


def load_r12_rules():
    with open(RULES_PATH, encoding="utf-8-sig") as f:
        return json.load(f)


def formal_data_r12(r61=True):
    """Same 4 overrides as Assets/Resources/EconomyR3/r12_rules.json applied to the formal data."""
    rules = load_r12_rules()
    ov = {"buildings": rules["overrides"]}
    return baseline.load_data(overrides=ov, r61=r61)


def load_formal_map():
    return baseline.load_map()


class R121Sim(R120Sim):
    _pending_rebate = None

    def __init__(self, game_map, data, playthrough=1, flags=None, params=None, ledger=False,
                 init_fountain=True):
        self._combo_rebated_types = set()
        self.combo_rebate_total = 0.0
        if flags is None:
            flags = copy.deepcopy(B1_FLAGS)
        if params is None:
            params = copy.deepcopy(B1_PARAMS)
        super().__init__(game_map, data, playthrough=playthrough, flags=flags, params=params,
                         ledger=ledger, init_fountain=init_fountain)
        if R121Sim._pending_rebate is not None:
            uids, types, moves_t, moves_tot, first_used, rebate_total = R121Sim._pending_rebate
            self._combo_rebated = set(uids)
            self._combo_rebated_types = set(types)
            self._moves_today = moves_t
            self._moves_total = moves_tot
            self._first_move_used = first_used
            self.combo_rebate_total = rebate_total
            R121Sim._pending_rebate = None

    def _combo_prepass(self):
        combo = detect_combos(self, self.p["m1"])
        self._combo_instances = combo["instances"]
        self._combo_per_uid = combo["per_uid"]
        self._combo_range = combo["range_bonus"]
        self._combo_flags = combo["flags"]
        self._combo_cap_bonus = combo["cap_bonus"]
        for inst in combo["instances"]:
            for u in inst["uids"]:
                self._combo_since.setdefault(u, self.t)
        # R12.1 anti-farm: pay build rebate at most once per combo type per town.
        rebate = combo.get("rebate", {})
        for inst in combo["instances"]:
            cid = inst["combo"]
            if cid in self._combo_rebated_types:
                continue
            rew = COMBO_BY_ID[cid]["rewards"]
            if float(rew.get("build_rebate", 0.0)) <= 0.0:
                continue
            paid_any = False
            for u in inst["uids"]:
                b = self.by_uid.get(u)
                if b is None or b.is_road or b.is_gift or b.paid <= 0 or b.state != 1:
                    continue
                pct = float(rebate.get(u, 0.0))
                if pct <= 0.0:
                    continue
                amt = b.paid * min(0.5, pct)
                self.funds += amt
                self.flow["refund"] += amt
                if self.day_stats is not None:
                    self.day_stats["refund"] += amt
                self.ledger_add("combo_rebate", cash=amt, note=b.bid)
                self.r120_flow["combo_rebate"] += amt
                self.combo_rebate_total += amt
                self._combo_rebated.add(u)
                paid_any = True
            if paid_any:
                self._combo_rebated_types.add(cid)
        return combo

    def _recompute(self):
        # R12.1 real fix: road adjacency feeds combos/auras for all categories, so force road recompute.
        self.dirty_routes = True
        return super()._recompute()

    def _finalize_game(self):
        res = super()._finalize_game()
        self.r120_final = res.pop("r120", None)
        return res

    def export_state(self):
        st = super().export_state()
        st["r121"] = {
            "combo_rebated_types": sorted(self._combo_rebated_types),
            "combo_rebate_total": self.combo_rebate_total,
        }
        return st

    @classmethod
    def from_state(cls, state, data):
        r120 = state.get("r120", {}) or {}
        r121 = state.get("r121", {}) or {}
        cls._pending_rebate = (
            list(r120.get("combo_rebated", [])),
            list(r121.get("combo_rebated_types", [])),
            int(r120.get("moves_today", 0)),
            int(r120.get("moves_total", 0)),
            bool(r120.get("first_move_used", False)),
            float(r121.get("combo_rebate_total", 0.0)),
        )
        try:
            sim = Sim.from_state.__func__(cls, state, data)
        finally:
            cls._pending_rebate = None
        if r120:
            sim.r120_flow.update(r120.get("r120_flow", {}) or {})
            sim.r120_daily = list(r120.get("r120_daily", []) or [])
            sim._b_sales = {int(k): float(v) for k, v in (r120.get("_b_sales", {}) or {}).items()}
            if r120.get("_combo_since"):
                sim._combo_since = {int(k): float(v) for k, v in r120["_combo_since"].items()}
            sim._r120_flow_mark = dict(sim.r120_flow)
        return sim


def make_r121_sim(data=None, playthrough=1, ledger=False, flags=None, params=None):
    if data is None:
        data = formal_data_r12()
    return R121Sim(load_formal_map(), data, playthrough=playthrough, flags=flags, params=params,
                   ledger=ledger)
