# -*- coding: utf-8 -*-
"""In-memory experiment contexts for R12.2.1: data/rule overrides, skeleton/slot rebuilds."""
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline, policies  # noqa: E402
from r1201lib import common as C  # noqa: E402

SKEL_BASE = os.path.join(TOOLS, "r120", "config", "road_skeleton.json")
SKEL_450 = os.path.join(R1221, "config", "road_skeleton_450.json")
PUBLIC_IDS = ["well", "clinic", "market", "clock_tower", "lookout"]
DECOR_IDS = ["big_tree", "flowerbed", "bench", "lamp"]
PUBLIC_AURA_FIELDS = {
    "well": "well_bonus",
    "clinic": "clinic_life_discount",
    "market": "market_demand_bonus",
    "clock_tower": "clock_bonus",
    "lookout": "lookout_dist_bonus",
}
DECOR_ADJ_FIELDS = {
    "big_tree": "adj_res_income",
    "flowerbed": "adj_shop_price",
    "bench": "bench_demand_bonus",
    "lamp": "lamp_night_sales",
}


def base_sim_data():
    """B1 formal data copy used by the simulator."""
    return copy.deepcopy(C.config_spec("B1")[2])


def formal_policy_data():
    """Policy-facing data: matches R12.2.0, which used formal data for slots/costs."""
    return copy.deepcopy(baseline.formal_data())


def load_skeleton(mode="base"):
    path = SKEL_450 if str(mode) == "450" else SKEL_BASE
    with open(path, encoding="utf-8") as f:
        data = json.load(f)
    blocks = [(int(b["x"]), int(b["y"])) for b in data["blocks"]]
    parents = [int(b["parent"]) for b in data["blocks"]]
    return blocks, parents


def _set_building(data, bid, field, value):
    d = data["by_id"].get(bid)
    if d is None:
        return
    d[field] = value
    for b in data.get("buildings", []):
        if b.get("id") == bid:
            b[field] = value


def _mult_building(data, bid, field, mult):
    d = data["by_id"].get(bid)
    if d is None:
        return
    if field in d:
        _set_building(data, bid, field, float(d[field]) * float(mult))


def add_rotated_variants(data):
    """Add 90-degree twin definitions for non-square placeable buildings (B4 experiment only)."""
    if any(k.endswith("__r90") for k in data["by_id"]):
        return
    twins = []
    for d in list(data.get("buildings", [])):
        bid = d.get("id")
        if not bid or bid in ("road", "fountain", "heart_of_sea", "fishery"):
            continue
        if d.get("cat") not in ("residence", "commerce", "production", "public"):
            continue
        if d.get("w") == d.get("h"):
            continue
        td = copy.deepcopy(d)
        td["id"] = bid + "__r90"
        td["w"] = d["h"]
        td["h"] = d["w"]
        td["rot_base"] = bid
        twins.append(td)
    for td in twins:
        data["buildings"].append(td)
        data["by_id"][td["id"]] = td


def apply_overrides(sim_data, policy_data, ov):
    """Apply one arm's in-memory overrides to both the simulator and policy data copies."""
    ov = ov or {}
    if "order_interval" in ov:
        sim_data["rules"]["order_interval"] = float(ov["order_interval"])
        policy_data["rules"]["order_interval"] = float(ov["order_interval"])
    if "build_time" in ov:
        sim_data["rules"]["build_time"] = float(ov["build_time"])
        policy_data["rules"]["build_time"] = float(ov["build_time"])
    if "road_cost" in ov:
        for data in (sim_data, policy_data):
            _set_building(data, "road", "cost", float(ov["road_cost"]))
            _set_building(data, "road", "cost_ng", float(ov["road_cost"]))
    if ov.get("rotated_slots"):
        add_rotated_variants(sim_data)
        add_rotated_variants(policy_data)
    if ov.get("public_unlock"):
        for bid, day in ov["public_unlock"].items():
            for data in (sim_data, policy_data):
                _set_building(data, bid, "day", int(day))
    if "public_cost_mult" in ov:
        for bid in PUBLIC_IDS:
            for data in (sim_data, policy_data):
                _mult_building(data, bid, "cost", ov["public_cost_mult"])
                _mult_building(data, bid, "cost_ng", ov["public_cost_mult"])
    if "public_aura_mult" in ov:
        for bid in PUBLIC_IDS:
            for data in (sim_data, policy_data):
                _mult_building(data, bid, PUBLIC_AURA_FIELDS[bid], ov["public_aura_mult"])
    if ov.get("public_footprint"):
        for bid, wh in ov["public_footprint"].items():
            w, h = int(wh[0]), int(wh[1])
            for data in (sim_data, policy_data):
                _set_building(data, bid, "w", w)
                _set_building(data, bid, "h", h)
    if "decor_cost_mult" in ov:
        for bid in DECOR_IDS:
            for data in (sim_data, policy_data):
                _mult_building(data, bid, "cost", ov["decor_cost_mult"])
                _mult_building(data, bid, "cost_ng", ov["decor_cost_mult"])
    if "decor_adjacency_mult" in ov:
        for bid in DECOR_IDS:
            for data in (sim_data, policy_data):
                _mult_building(data, bid, DECOR_ADJ_FIELDS[bid], ov["decor_adjacency_mult"])
    return sim_data, policy_data


def build_slots(data, blocks):
    """Exact copy of r120lib.policies._slots candidate generation, but for supplied data/blocks."""
    from r120lib.baseline import fz
    m = baseline.load_map()
    W, H, cells = m.w, m.h, m.cells
    reserved = set()
    for rx, ry in blocks:
        for dx in (0, 1):
            for dy in (0, 1):
                reserved.add((rx + dx, ry + dy))
    slots = {}
    for bid, d in data["by_id"].items():
        if d["cat"] == "road" or d.get("gift"):
            continue
        w, h = d["w"], d["h"]
        cand = {}
        if bid == "fishery":
            for y in range(0, H - h + 1, 1):
                for x in range(0, W - w + 1, 1):
                    if fz.hits_plaza(x, y, w, h):
                        continue
                    if any((xx, yy) in reserved for yy in range(y, y + h) for xx in range(x, x + w)):
                        continue
                    wn = ln = sn = 0
                    ok = True
                    for yy in range(y, y + h):
                        base = yy * W
                        for xx in range(x, x + w):
                            c = cells[base + xx]
                            if c == 3:
                                ok = False
                                break
                            if c == 2:
                                wn += 1
                            elif c == 1:
                                sn += 1
                                wn += 1
                            else:
                                ln += 1
                        if not ok:
                            break
                    if ok and wn > 0 and (ln > 0 or sn > 0):
                        adj = []
                        for bi, (rx, ry) in enumerate(blocks):
                            gx = max(0, max(x, rx) - min(x + w, rx + 2))
                            gy = max(0, max(y, ry) - min(y + h, ry + 2))
                            if gx <= 4 and gy <= 4:
                                adj.append(bi)
                                if len(adj) >= 4:
                                    break
                        cand[(x, y)] = tuple(adj)
        else:
            for bi, (rx, ry) in enumerate(blocks):
                for yy in range(ry - h + 1, ry + 2):
                    for xx in (rx - w, rx + 2):
                        s = cand.get((xx, yy))
                        if s is None:
                            cand[(xx, yy)] = {bi}
                        else:
                            s.add(bi)
                for xx in range(rx - w + 1, rx + 2):
                    for yy in (ry - h, ry + 2):
                        s = cand.get((xx, yy))
                        if s is None:
                            cand[(xx, yy)] = {bi}
                        else:
                            s.add(bi)
            good = {}
            for (x, y), s in cand.items():
                if x < 0 or y < 0 or x + w > W or y + h > H:
                    continue
                if fz.hits_plaza(x, y, w, h):
                    continue
                if any((xx, yy) in reserved for yy in range(y, y + h) for xx in range(x, x + w)):
                    continue
                ok = True
                for yy in range(y, y + h):
                    base = yy * W
                    for xx in range(x, x + w):
                        if cells[base + xx] != 0:
                            ok = False
                            break
                    if not ok:
                        break
                if ok:
                    good[(x, y)] = tuple(sorted(s))
            cand = good
        lst = [{"x": x, "y": y, "adj": adj, "d": round(policies._dist_fountain(x, y, w, h), 2), "w": w, "h": h}
               for (x, y), adj in cand.items()]
        lst.sort(key=lambda s: (s["d"], s["x"], s["y"]))
        slots[bid] = lst
    return slots


def install_context(policy_data, skeleton="base"):
    blocks, parents = load_skeleton(skeleton)
    slots = build_slots(policy_data, blocks)
    policies._CACHE["skel"] = (blocks, parents)
    policies._CACHE["slots"] = slots
    policies._CACHE["data"] = policy_data
    return {"skeleton_blocks": len(blocks), "slots": len(slots)}


def build_context(ov=None, skeleton=None):
    ov = ov or {}
    sim_data = base_sim_data()
    policy_data = formal_policy_data()
    apply_overrides(sim_data, policy_data, ov)
    skel_mode = skeleton if skeleton is not None else ov.get("skeleton", "base")
    info = install_context(policy_data, skeleton=skel_mode)
    return sim_data, policy_data, info
