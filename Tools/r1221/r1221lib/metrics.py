# -*- coding: utf-8 -*-
"""Metrics for R12.2.1: R12.2.0 coverage parity plus public aura/decor/road/visual diagnostics."""
import os
import sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r1201"),
           os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline, metrics as rmetrics  # noqa: E402

DECOR_IDS = ["big_tree", "flowerbed", "bench", "lamp"]
PUBLIC_IDS = ["well", "clinic", "market", "clock_tower", "lookout"]
FOUNTAIN = (27, 52, 8, 8)


def coverage_detail(sim):
    return rmetrics.coverage(sim)


def public_aura_metrics(sim):
    """Actual B1 road-reach aura coverage per public facility type."""
    from r120lib.baseline import rect_dist

    active = [b for b in sim.buildings if b.state == 1]
    res = [b for b in active if b.d["cat"] == "residence" and b.accessible]
    com = [b for b in active if b.d["cat"] == "commerce" and b.accessible]
    prod = [b for b in active if b.d["cat"] == "production"]
    consumers = {
        "well": [b for b in prod if b.bid in ("farm", "orchard")],
        "clinic": [b for b in res if not b.d.get("no_life")],
        "market": list(res),
        "clock_tower": list(res) + list(prod),
        "lookout": list(com),
    }
    road_mode = sim.flag.get("m2") in ("B", "C", "D", "E")
    cache = {}
    out = {}
    for pid in PUBLIC_IDS:
        facs = [b for b in active if b.bid == pid]
        elig = consumers[pid]
        covered = set()
        zero_fac = 0
        for f in facs:
            r_eff = float(f.d.get("radius", 0.0))
            if sim.flag.get("m1"):
                r_eff += float(sim._combo_range.get(f.uid, 0.0))
            hit = 0
            for c in elig:
                if hasattr(sim, "_reach_ok"):
                    ok = sim._reach_ok(c, f, r_eff, road_mode, cache)
                else:
                    ok = rect_dist(c.x, c.y, c.w, c.h, f.x, f.y, f.w, f.h) <= r_eff + 1e-9
                if ok:
                    hit += 1
                    covered.add(c.uid)
            if hit == 0:
                zero_fac += 1
        out[pid] = {
            "facilities": len(facs),
            "eligible": len(elig),
            "covered": len(covered),
            "coverage_rate": round(len(covered) / len(elig), 4) if elig else None,
            "facilities_with_consumers": len(facs) - zero_fac,
            "facilities_zero_consumers": zero_fac,
            "aura_value": round(float(facs[0].d.get(
                {"well": "well_bonus", "clinic": "clinic_life_discount", "market": "market_demand_bonus",
                 "clock_tower": "clock_bonus", "lookout": "lookout_dist_bonus"}[pid], 0.0)), 4) if facs else None,
        }
    out["any_public_zero"] = sum(v["facilities_zero_consumers"] for v in out.values())
    return out


def decor_metrics(sim):
    active = [b for b in sim.buildings if b.state == 1]
    counts = Counter(b.bid for b in active if b.bid in DECOR_IDS)
    res = [b for b in active if b.d["cat"] == "residence" and b.accessible]
    com = [b for b in active if b.d["cat"] == "commerce" and b.accessible]
    tree_res = sum(1 for b in res if "tree_adj" in b.effects)
    bench_res = sum(1 for b in res if "bench_demand" in b.effects)
    flower_shop = sum(1 for b in com if float(b.b.get("breakdown", {}).get("flowerbed_pct", 0.0) or 0.0) > 0)
    lamp_shop = sum(1 for b in com if "lamp_night_aura" in b.effects)
    out = {k: int(counts.get(k, 0)) for k in DECOR_IDS}
    out.update({
        "total": int(sum(counts.values())),
        "non_tree_total": int(sum(counts.get(k, 0) for k in DECOR_IDS if k != "big_tree")),
        "residences_with_tree_adj": tree_res,
        "residences_with_bench": bench_res,
        "shops_with_flowerbed": flower_shop,
        "shops_with_lamp": lamp_shop,
    })
    return out


def road_metrics(sim, cov=None):
    cov = cov or coverage_detail(sim)
    W, H = sim.w, sim.h
    occ = sim.occ
    roads = [b for b in sim.buildings if b.is_road]
    no_adj = 0
    for b in roads:
        found = False
        cells = set()
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                cells.add((xx, yy))
        for (x, y) in cells:
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if 0 <= nx < W and 0 <= ny < H and (nx, ny) not in cells:
                    u = occ[ny * W + nx]
                    if u >= 0:
                        nb = sim.by_uid.get(u)
                        if nb is not None and not nb.is_road and nb.bid != "fountain":
                            found = True
                            break
            if found:
                break
        if not found:
            no_adj += 1
    nonroad_n = sum(1 for b in sim.buildings if b.state == 1 and not b.is_road and b.bid != "fountain")
    return {
        "road_blocks": len(roads),
        "road_blocks_no_adjacent_building": no_adj,
        "road_cells": int(cov["counts"].get("road", 0)),
        "road_share_of_legal": round(cov["counts"].get("road", 0) / max(1, cov["legal_buildable"]), 4),
        "road_share_of_occupied": round(cov["counts"].get("road", 0) / max(1, cov["occupied"]), 4),
        "road_cells_per_nonroad_building": round(cov["counts"].get("road", 0) / max(1, nonroad_n), 2),
    }


def visual_metrics(sim, cov=None):
    cov = cov or coverage_detail(sim)
    core = [0, 0, 0, 0, 0, 0]  # res, com, prod, public, decor, other
    cat_idx = {"residence": 0, "commerce": 1, "production": 2, "public": 3, "scenery": 4}
    for b in sim.buildings:
        if b.is_road or b.bid == "fountain":
            continue
        d = baseline.rect_dist(b.x, b.y, b.w, b.h, *FOUNTAIN)
        if d <= 12.0 + 1e-9:
            core[cat_idx.get(b.d["cat"], 5)] += b.w * b.h
    total_cat = cov["counts"]["residence"] + cov["counts"]["commerce"] + cov["counts"]["production"]
    out = {
        "core12_residence_cells": core[0],
        "core12_commerce_cells": core[1],
        "core12_production_cells": core[2],
        "core12_public_cells": core[3],
        "core12_decor_cells": core[4],
        "production_share_of_functional": round(cov["counts"]["production"] / max(1, total_cat), 4),
        "residence_share_of_functional": round(cov["counts"]["residence"] / max(1, total_cat), 4),
        "commerce_share_of_functional": round(cov["counts"]["commerce"] / max(1, total_cat), 4),
        "nonroad_buildings": sum(1 for b in sim.buildings if b.state == 1 and not b.is_road and b.bid != "fountain"),
    }
    return out


def arm_metrics(sim, cov=None):
    cov = cov or coverage_detail(sim)
    out = {
        "coverage_detail": cov,
        "public": public_aura_metrics(sim),
        "decor": decor_metrics(sim),
        "road": road_metrics(sim, cov),
        "visual": visual_metrics(sim, cov),
    }
    return out


def daily_compact(sim):
    keys = ("day", "funds", "gross_income", "spend", "pop", "sold", "unsold", "life_short",
            "actions", "building_count", "wait_broke", "wait_can_buy")
    return [{k: r.get(k) for k in keys} for r in sim.daily]


def daily_metrics(sim):
    keys = ("day", "funds", "gross_income", "spend", "pop", "sold", "unsold", "life_short",
            "actions", "building_count", "wait_broke", "wait_can_buy")
    return [{k: r.get(k) for k in keys} for r in sim.daily]
