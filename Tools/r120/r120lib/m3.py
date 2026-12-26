# -*- coding: utf-8 -*-
"""M3 building differentiation overlays (schemes A-E) and paired building value experiments."""
import copy

from . import baseline
from . import policies
from .policies import TownStrategy, get_data
from .features import make_r120_sim

FOCUS = ["stilt_house", "villa", "apartment", "pottery_shop", "coastal_restaurant",
         "clinic", "market", "clock_tower", "lookout"]

DEMAND_B = {"harbor_hut": 0.80, "garden_cabin": 0.80, "stone_house": 1.00, "stilt_house": 1.20,
            "courtyard_house": 1.10, "row_house": 1.00, "villa": 0.85, "apartment": 1.30}
TRAFFIC_MIN = {"bakery": 40, "grocery": 60, "fish_shop": 50, "flower_shop": 40, "cafe": 60,
               "pottery_shop": 60, "coastal_restaurant": 100}

SCHEMES = {
    "A": {"flags": {}, "params": {}, "overrides": {}},  # R11.7.1 baseline
    "B": {"flags": {"m3": True},
          "params": {"m3": {"scheme": "B", "demand_mult": DEMAND_B, "traffic": False,
                            "amenity_penalty": 0.0}}, "overrides": {}},
    "C": {"flags": {"m3": True},
          "params": {"m3": {"scheme": "C", "demand_mult": DEMAND_B, "traffic": True,
                            "min_traffic": TRAFFIC_MIN, "amenity_penalty": 0.0}}, "overrides": {}},
    "D": {"flags": {"m3": True},
          "params": {"m3": {"scheme": "D", "demand_mult": DEMAND_B, "traffic": True,
                            "min_traffic": TRAFFIC_MIN, "amenity_penalty": 0.35}}, "overrides": {}},
    "E": {"flags": {"m3": True},
          "params": {"m3": {"scheme": "E", "demand_mult": DEMAND_B, "traffic": True,
                            "min_traffic": TRAFFIC_MIN, "amenity_penalty": 0.35}},
          "overrides": {
              "stilt_house": {"cost": 330, "coast_pop": 5},
              "villa": {"income": 300},
              "apartment": {"cost": 1350},
              "pottery_shop": {"price": 46},
              "coastal_restaurant": {"sales": 24},
              "clinic": {"radius": 14},
              "market": {"radius": 18},
              "clock_tower": {"radius": 16},
              "lookout": {"radius": 20},
          }},
}


def scheme_data(scheme):
    data = copy.deepcopy(baseline.formal_data())
    for bid, patch in SCHEMES[scheme]["overrides"].items():
        if bid in data["by_id"]:
            data["by_id"][bid].update(copy.deepcopy(patch))
    return data


def scheme_config(scheme):
    s = SCHEMES[scheme]
    return copy.deepcopy(s["flags"]), copy.deepcopy(s["params"]), scheme_data(scheme)


class PairedStrategy(TownStrategy):
    """Balanced play with one paired intervention around a focus building."""
    def __init__(self, target, mode, scheme="A", seed=0):
        self.target = target
        self.mode = mode
        self.scheme = scheme
        super().__init__("balanced", skill="optimizer", seed=seed)

    def reset(self):
        super().reset()
        self._bought = False
        self._t_buy = -1
        self._redev_done = False
        self._uid = None

    def choose(self, sim):
        data = sim.by_id
        td = data[self.target]
        cost = float(td["cost"])
        unlocked = sim.unlocked(self.target)
        if self.mode in ("A", "D") and not self._bought and unlocked and sim.funds >= cost:
            self._bought = True
            self._t_buy = sim.t
            return (self.target, "compact", None, "pumpkin" if self.target == "farm" else None, False)
        if self.mode == "B" and not self._bought and unlocked:
            cands = [b for b in self.unlocked_nonroad(sim)
                     if data[b]["cat"] == td["cat"] and b != self.target
                     and 0.6 * cost <= float(data[b]["cost"]) <= 1.2 * cost]
            cands.sort(key=lambda b: (abs(float(data[b]["cost"]) - cost), b))
            if cands:
                sub = cands[0]
                sc = float(data[sub]["cost"])
                if sim.funds >= sc:
                    self._bought = True
                    self._t_buy = sim.t
                    return (sub, "compact", None, "pumpkin" if sub == "farm" else None, False)
                return None
            # no substitute in table: fall back to base balanced
            self._bought = True
        if self.mode == "C":
            # hold the equivalent budget from the unlock day onward
            if unlocked:
                base = super().choose(sim)
                if base is not None and base[0] not in (None, "__road__"):
                    c = float(data[base[0]]["cost"])
                    if sim.funds - c < cost:
                        return None
                return base
            return super().choose(sim)
        if self.mode == "D" and self._bought and not self._redev_done and sim.t >= self._t_buy + 240:
            bs = [b for b in sim.buildings if b.bid == self.target and b.state == 1]
            if bs:
                b = bs[0]
                slots = policies._slots().get(b.bid) or []
                for s in reversed(slots):
                    if any(bi in self.built_blocks for bi in s["adj"]) and sim.can_place(b.bid, s["x"], s["y"], ignore_uid=b.uid):
                        if s["x"] == b.x and s["y"] == b.y:
                            continue
                        if sim.move(b.uid, s["x"], s["y"]):
                            self._redev_done = True
                        break
            return None
        return super().choose(sim)


def paired_run(target, mode, scheme, seed, playthrough=1):
    flags, params, data = scheme_config(scheme)
    if mode == "D":
        flags = dict(flags)
        flags["m4"] = True
        params["m4"] = dict(params.get("m4", {}), move_scheme="A")
    sim = make_r120_sim(data=data, playthrough=playthrough, flags=flags, params=params)
    baseline.place_tutorial(sim)
    st = PairedStrategy(target, mode, scheme=scheme, seed=seed)
    st.bind(sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(st)
    sim._finalize_game()
    s = sim.summary_data
    fc = s.get("final_counts", {})
    return {
        "target": target, "mode": mode, "scheme": scheme, "seed": seed,
        "playthrough": playthrough,
        "final_funds": s["final_funds"], "final_pop": s["final_pop"],
        "total_income": s["total_income"], "income_res": s["income_res"],
        "income_shop": s["income_shop"], "total_spend": s["total_spend"],
        "total_refund": s["total_refund"], "final_buildings": s["final_buildings"],
        "final_area": s["final_area"], "target_count": fc.get(target, 0),
        "moves": sim._moves_total if hasattr(sim, "_moves_total") else 0,
        "unsold": s["total_unsold"], "life_short": s["total_life_short"],
        "defense_towers": s["defense"]["defense_tower_count"],
        "defense_cover": s["defense"]["defense_cover_pct"],
        "evac": s["defense"]["evac_coverage"],
        "actions": s["actions"], "failed_actions": s["failed_actions"],
        "combo_count": s["r120"]["combo_count"],
    }


def paired_table(schemes=("B", "C", "D", "E"), seeds=(1101, 1102, 1103), targets=None):
    rows = []
    for scheme in schemes:
        for target in (targets or FOCUS):
            for mode in ("A", "B", "C", "D"):
                for seed in seeds:
                    try:
                        rows.append(paired_run(target, mode, scheme, seed))
                    except Exception as e:
                        rows.append({"target": target, "mode": mode, "scheme": scheme, "seed": seed,
                                     "error": str(e)})
    return rows
