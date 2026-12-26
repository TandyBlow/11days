# -*- coding: utf-8 -*-
"""Spatial coverage, time-scale/operation cost, decision-point Pareto analysis and redevelopment value."""
import copy
import json
import math
import os
from collections import deque

import numpy as np

from . import baseline
from . import policies
from .features import make_r120_sim, R120Sim
from .policies import TownStrategy, get_data, _slots, _dist_fountain, bind_synced, infer_built_blocks
from . import redevelop as rd

CATS = ["road", "residence", "commerce", "production", "public", "scenery"]
LAND, SHALLOW, SEA, ROCK = 0, 1, 2, 3


def coverage(sim):
    m = baseline.load_map()
    W, H = m.w, m.h
    cells = m.cells
    plaza = set(baseline.PLAZA_CELLS)
    legal = [i for i in range(W * H) if cells[i] == LAND and (i % W, i // W) not in plaza]
    legal_set = set(legal)
    owner = sim.occ
    counts = {k: 0 for k in CATS}
    cat_of_cell = {}
    for b in sim.buildings:
        cat = b.d["cat"]
        if cat not in counts:
            cat = "public" if cat == "public" else ("scenery" if cat == "scenery" else "public")
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                i = yy * W + xx
                if i in legal_set:
                    cat_of_cell[i] = cat
                    counts[cat] += 1
    empty = [i for i in legal if i not in cat_of_cell]
    total = len(legal)
    occ_n = total - len(empty)
    # contiguous empty components
    empty_set = set(empty)
    seen = set()
    comps = []
    for s in empty:
        if s in seen:
            continue
        q = deque([s])
        seen.add(s)
        size = 0
        while q:
            i = q.popleft()
            size += 1
            x, y = i % W, i // W
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if 0 <= nx < W and 0 <= ny < H:
                    j = ny * W + nx
                    if j in empty_set and j not in seen:
                        seen.add(j)
                        q.append(j)
        comps.append(size)
    comps.sort(reverse=True)
    # districts per category (8-neighbour connected clusters of building footprints)
    districts = {}
    for cat in CATS:
        if cat == "road":
            continue
        bs = [b for b in sim.buildings if b.d["cat"] == cat]
        rect_of = {}
        for k, b in enumerate(bs):
            for yy in range(b.y, b.y + b.h):
                for xx in range(b.x, b.x + b.w):
                    rect_of[(xx, yy)] = k
        seen_k = set()
        sizes = []
        for k in range(len(bs)):
            if k in seen_k:
                continue
            q = deque([k])
            seen_k.add(k)
            n = 0
            area = 0
            while q:
                u = q.popleft()
                n += 1
                b = bs[u]
                area += b.w * b.h
                for yy in range(b.y - 1, b.y + b.h + 1):
                    for xx in range(b.x - 1, b.x + b.w + 1):
                        v = rect_of.get((xx, yy))
                        if v is not None and v not in seen_k:
                            seen_k.add(v)
                            q.append(v)
            sizes.append((n, area))
        sizes.sort(key=lambda z: -z[1])
        districts[cat] = {"clusters": len(sizes), "largest_area": sizes[0][1] if sizes else 0,
                          "top3_area": sum(a for _n, a in sizes[:3]), "clusters_ge3": sum(1 for n, _a in sizes if n >= 3)}
    return {
        "legal_buildable": total,
        "occupied": occ_n, "coverage_total": round(occ_n / total, 4),
        "empty": len(empty), "empty_coverage": round(len(empty) / total, 4),
        "counts": counts,
        "coverage_by_cat": {k: round(v / total, 4) for k, v in counts.items()},
        "functional": counts["residence"] + counts["commerce"] + counts["production"] + counts["public"],
        "coverage_functional": round((counts["residence"] + counts["commerce"] + counts["production"] + counts["public"]) / total, 4),
        "residence": counts["residence"], "commerce": counts["commerce"], "agriculture": counts["production"],
        "public": counts["public"], "road": counts["road"], "decor": counts["scenery"],
        "empty_components": len(comps), "largest_empty_component": comps[0] if comps else 0,
        "isolated_dead_corners": sum(1 for c in comps if c <= 4),
        "dead_corner_cells": sum(c for c in comps if c <= 4),
        "districts": districts,
        "road_tiles": sum(1 for b in sim.buildings if b.is_road),
        "building_count": sum(1 for b in sim.buildings if not b.is_road and b.bid != "fountain"),
    }


def category_grid(sim, map_obj=None):
    m = map_obj or baseline.load_map()
    W, H = m.w, m.h
    g = np.zeros((H, W), dtype=np.int32)
    cells = m.cells
    for i in range(W * H):
        c = cells[i]
        g[i // W, i % W] = {LAND: 4, SHALLOW: 2, SEA: 1, ROCK: 3}.get(c, 4)
    for (x, y) in baseline.PLAZA_CELLS:
        if 0 <= x < W and 0 <= y < H and cells[y * W + x] == LAND:
            g[y, x] = 5
    code = {"road": 6, "residence": 7, "commerce": 8, "production": 9, "public": 10, "scenery": 11}
    for b in sim.buildings:
        cat = b.d["cat"]
        if cat == "scenery" and b.bid == "fountain":
            cat = "public"
        c = code.get(cat, 10)
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                if 0 <= xx < W and 0 <= yy < H:
                    g[yy, xx] = c
    return g


def render_category_map(sim, path, title="R12.0 offline simulation"):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.colors import ListedColormap
    from matplotlib.patches import Patch
    g = category_grid(sim)
    pal = ["#000000", "#4f9bd1", "#9cc6e8", "#8a8a8a", "#e8e2d0", "#d9c9a3",
           "#6b6b6b", "#f2c14e", "#e4572e", "#76b041", "#3f88c5", "#a44a3f"]
    cmap = ListedColormap(pal)
    fig, ax = plt.subplots(figsize=(7.2, 8.2), dpi=110)
    ax.imshow(g, origin="upper", interpolation="nearest", cmap=cmap, vmin=0, vmax=11)
    ax.set_title(title, fontsize=10)
    ax.set_xlabel("x (cells)")
    ax.set_ylabel("y (cells)")
    legend = [Patch(facecolor=pal[1], label="water"), Patch(facecolor=pal[2], label="shallow"),
              Patch(facecolor=pal[3], label="rock"), Patch(facecolor=pal[4], label="buildable"),
              Patch(facecolor=pal[5], label="plaza"), Patch(facecolor=pal[6], label="road"),
              Patch(facecolor=pal[7], label="residence"), Patch(facecolor=pal[8], label="commerce"),
              Patch(facecolor=pal[9], label="agriculture"), Patch(facecolor=pal[10], label="public"),
              Patch(facecolor=pal[11], label="decor")]
    ax.legend(handles=legend, loc="upper right", fontsize=6, framealpha=0.85)
    fig.tight_layout()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    fig.savefig(path)
    plt.close(fig)
    return path


def save_layout(sim, path):
    rows = [[b.uid, b.bid, int(b.x), int(b.y), int(b.w), int(b.h), int(b.state)] for b in sim.buildings]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"w": sim.w, "h": sim.h, "t": sim.t, "day": sim.day, "funds": round(sim.funds, 2),
                   "pop": int(sim.total_pop()), "buildings": rows}, f)
    return path


# ---------------- time scale / operation cost ----------------
def time_scale_run(strategy, freq_s, seed=1101, flags=None, params=None, playthrough=1):
    flags = dict(flags or {})
    params = copy.deepcopy(params or {})
    cadence = max(1, int(round(float(freq_s) / 5.0)))
    params["cadence"] = cadence
    sim = policies.make_strategy_sim(flags=flags, params=params, playthrough=playthrough)
    sim, st = policies.run_strategy(sim, strategy, skill="optimizer", seed=seed)
    s = sim.summary_data
    day_sec = float(sim.rules["day_seconds"])
    days = float(sim.rules["days"])
    ops = max(0, s["actions"] - 3)  # exclude tutorial pre-placement
    total_t = day_sec * days
    cov = coverage(sim)
    return {
        "strategy": strategy, "freq_s": freq_s, "cadence_calls": cadence, "seed": seed,
        "ops": ops, "decisions_per_min": round(ops / (total_t / 60.0), 3),
        "ops_per_day": round(ops / days, 2),
        "touches_estimate": ops + 1,  # each action = tap + confirm approximated as 2 touches/op below
        "touches_low": ops, "touches_high": ops * 3,
        "active_frac": round(sum(r["actions"] for r in sim.daily) / total_t, 3),
        "wait_broke_s": round(s["wait_broke"], 1), "wait_can_buy_s": round(s["wait_can_buy"], 1),
        "saving_s": round(s["saving_ticks"], 1), "idle_s": round(s["idle_ticks"], 1),
        "observing_s": round(s["observing_ticks"], 1), "cooldown_s": round(s["cooldown_ticks"], 1),
        "avg_wait_between_ops_s": round((total_t - sum(r["active_ticks"] for r in sim.daily)) / max(1, ops), 2),
        "repeat_ops": max(0, ops - sum(1 for b in sim.buildings if not b.is_road and b.bid != "fountain")),
        "redevelopment_ops": st.stats["moves"] + st.stats["demolishes"],
        "daily_build_scale": round(sum(1 for b in sim.buildings if not b.is_road and b.bid != "fountain") / days, 2),
        "coverage_total": cov["coverage_total"], "final_funds": s["final_funds"], "final_pop": s["final_pop"],
        "unlock_wait_proxy_s": round(max(0.0, s["wait_can_buy"]), 1),
    }


# ---------------- decisions / redevelopment helper ----------------
def _objectives(sim, summary=None):
    ds = sim.daily[-1] if sim.daily else None
    flow = sim.flow
    life = flow.get("goods_life", 0.0)
    short = flow.get("life_short", 0.0)
    cons = 1.0 - short / (life + short) if (life + short) > 1e-9 else 1.0
    sold = flow.get("goods_sold", 0.0)
    unsold = flow.get("demand_unsold", 0.0)
    supply = sold / (sold + unsold) if (sold + unsold) > 1e-9 else 1.0
    cov = coverage(sim)
    rich = len(set(b.bid for b in sim.buildings if not b.is_road and b.bid != "fountain"))
    data = get_data()["by_id"]
    def_area = sum(math.pi * (data[b.bid].get("defense_range", 0) ** 2)
                   for b in sim.buildings if b.state == 1 and not b.is_gift and not b.is_road
                   and data[b.bid].get("defense_range", 0) > 0)
    towers = sum(1 for b in sim.buildings if b.state == 1 and not b.is_gift and not b.is_road
                 and data[b.bid].get("defense_range", 0) >= 10)
    return {
        "funds": round(sim.funds, 2), "pop": int(sim.total_pop()),
        "consumption": round(cons, 4), "supply": round(supply, 4),
        "land_use": cov["coverage_total"], "richness": rich,
        "day10": round(min(1.0, def_area / 5073.0), 4), "day10_towers": towers,
        "build_spend": round(sim.flow.get("spend", 0.0), 2),
        "ops": sim.actions,
    }


def _pareto(options, eps=0.02):
    """options: list of dicts with 'label' and 'obj'. Maximize all objectives except ops (minimized)."""
    keys_max = ["funds", "pop", "consumption", "supply", "land_use", "richness", "day10"]

    def vec(o):
        v = [float(o["obj"][k]) for k in keys_max] + [-float(o["obj"]["ops"])]
        return v
    n = len(options)
    vecs = [vec(o) for o in options]
    # scale eps per objective
    scales = []
    for j in range(len(vecs[0])):
        vals = [abs(v[j]) for v in vecs]
        scales.append(max(1e-9, eps * (max(vals) if max(vals) > 1e-6 else 1.0)))
    dominated = [False] * n
    dominated_by = [[] for _ in range(n)]
    for i in range(n):
        for j in range(n):
            if i == j:
                continue
            vi, vj = vecs[i], vecs[j]
            ge = all(vj[k] >= vi[k] - scales[k] for k in range(len(vi)))
            gt = any(vj[k] > vi[k] + scales[k] for k in range(len(vi)))
            if ge and gt:
                dominated[i] = True
                dominated_by[i].append(options[j]["label"])
    for i, o in enumerate(options):
        o["dominated"] = dominated[i]
        o["dominated_by"] = sorted(set(dominated_by[i]))
    return options


def _free_slot(sim, bid, near=True, skip_uids=()):
    sl = _slots().get(bid) or []
    order = sl if near else reversed(sl)
    for s in order:
        if not any(bi in policies.infer_built_blocks(sim) for bi in s["adj"]):
            continue
        if sim.can_place(bid, s["x"], s["y"]):
            return s
    return None


def _candidate_ops(sim, strategy_seed=0):
    """Build legal candidate actions on the current state; each returns (label, apply_fn, info)."""
    data = get_data()["by_id"]
    st = TownStrategy("balanced", skill="optimizer", seed=strategy_seed)
    bind_synced(st, sim)
    ops = []

    def add_build(label, cat):
        def apply(s):
            st2 = TownStrategy("balanced", skill="optimizer", seed=strategy_seed)
            bind_synced(st2, s)
            S = policies._summary(s)
            res_ids = st2.bids_of(s, "residence")
            shop_ids = st2.bids_of(s, "commerce")
            prod_ids = st2.bids_of(s, "production")
            scen_ids = [b for b in st2.bids_of(s, "scenery") if b in ("bench", "big_tree", "flowerbed", "lamp")]
            pub_ids = st2.bids_of(s, "public")
            ids = {"res": res_ids, "shop": shop_ids, "agri": prod_ids, "decor": scen_ids, "public": pub_ids}.get(cat, [])
            if cat == "res":
                bid = st2.best_res(s, ids)
            elif cat == "shop":
                bid = st2.best_shop(s, ids)
            elif cat == "agri":
                bid = st2.best_prod(s, ids)
            else:
                aff = st2.affordable(s, ids)
                bid = min(aff, key=lambda z: z[1])[0] if aff else None
            if not bid:
                return False, 0.0
            c = float(data[bid]["cost"])
            before = s.actions
            ok = st2.try_place(s, bid, "compact", crop="pumpkin" if bid == "farm" else None)
            return ok, (float(data[bid]["cost"]) if ok else 0.0)
        ops.append((label, apply, {"cat": cat}))
    for cat, lab in (("res", "build_res"), ("shop", "build_shop"), ("agri", "build_agri"),
                     ("public", "build_public"), ("decor", "build_decor")):
        add_build(lab, cat)

    def apply_road(s):
        st2 = TownStrategy("balanced", skill="optimizer", seed=strategy_seed)
        bind_synced(st2, s)
        nb = 0
        while nb in st2.built_blocks:
            nb += 1
        if nb >= 300 or s.funds < 5:
            return False, 0.0
        b = s.actions
        ok = st2.ensure_block(s, nb, max_new=4)
        return ok and s.actions != b, float(max(0, s.actions - b)) * 5.0
    ops.append(("build_road", apply_road, {}))

    def apply_move(s):
        cands = [b for b in s.buildings if b.state == 1 and not b.is_gift and not b.is_road
                 and b.bid not in ("fountain",) and b.bid != "fishery"
                 and b.d["cat"] in ("residence", "commerce", "production")]
        cands.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
        for b in cands:
            if _dist_fountain(b.x, b.y, b.w, b.h) <= 6:
                break
            for sl in (_slots().get(b.bid) or []):
                if sl["x"] == b.x and sl["y"] == b.y:
                    continue
                if s.can_place(b.bid, sl["x"], sl["y"], ignore_uid=b.uid):
                    r = rd.apply_batch(s, moves=[{"uid": b.uid, "x": sl["x"], "y": sl["y"]}])
                    return r["ok"], 0.0
        return False, 0.0
    ops.append(("move_1", apply_move, {}))

    def apply_redev(s):
        lows = [b for b in s.buildings if b.state == 1 and not b.is_gift and b.bid in
                ("stall", "harbor_hut", "garden_cabin", "farm", "big_tree")]
        if not lows:
            return False, 0.0
        low = min(lows, key=lambda b: b.d["cost"])
        ups = {"residence": ["stone_house", "courtyard_house", "row_house", "villa", "apartment"],
               "commerce": ["grocery", "bakery", "fish_shop", "cafe", "pottery_shop"],
               "production": ["orchard", "ranch", "fishery"],
               "scenery": ["bench", "lamp"]}.get(low.d["cat"], [])
        for up in ups:
            if up in data and s.unlocked(up):
                r = rd.apply_batch(s, demolish=[low.uid],
                                   builds=[{"bid": up, "x": low.x, "y": low.y,
                                            "crop": "pumpkin" if up == "farm" else None}])
                if r["ok"]:
                    return True, float(data[up]["cost"])
        return False, 0.0
    ops.append(("redevelop", apply_redev, {}))

    def apply_road_rebuild(s):
        roads = [b for b in s.buildings if b.is_road and not b.is_gift]
        roads.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
        for rb in roads[:8]:
            # target: free valid road block adjacent to a production building lacking road
            for b in s.buildings:
                if b.is_road or b.d["cat"] not in ("production",):
                    continue
                if s.adj_road.get(b.uid):
                    continue
                for tx, ty in ((b.x - 2, b.y), (b.x + b.w, b.y), (b.x, b.y - 2), (b.x, b.y + b.h)):
                    r = rd.apply_batch(s, moves=[{"uid": rb.uid, "x": tx, "y": ty}])
                    if r["ok"]:
                        return True, 0.0
        return False, 0.0
    ops.append(("rebuild_road", apply_road_rebuild, {}))
    ops.append(("save", lambda s: (True, 0.0), {}))
    return ops


def decision_case(sim_state, case_id, strategy_seed=0, short_s=60):
    """Evaluate all candidate next actions from one state with equal continuation budget."""
    base_ops = _candidate_ops(sim_state, strategy_seed=strategy_seed)
    rows = []
    for label, fn, info in base_ops:
        s = copy.deepcopy(sim_state)
        before_actions = s.actions
        before_spend = s.flow.get("spend", 0.0)
        try:
            ok, cost = fn(s)
        except Exception as e:
            ok, cost = False, 0.0
        if not ok:
            continue
        s._recompute()
        short = copy.deepcopy(s)
        policies.continue_sim(short, "balanced", seed=strategy_seed, until_t=min(1080, short.t + short_s))
        long = copy.deepcopy(s)
        policies.continue_sim(long, "balanced", seed=strategy_seed, until_t=1080)
        so = _objectives(short)
        lo = _objectives(long)
        rows.append({"label": label, "short": so, "obj": so, "long": lo,
                     "action_spend": round(s.flow.get("spend", 0.0) - before_spend, 2),
                     "action_ops": s.actions - before_actions})
    if not rows:
        return None
    _pareto(rows)
    nd = [r["label"] for r in rows if not r["dominated"]]
    dom = {r["label"]: r["dominated_by"] for r in rows if r["dominated"]}
    return {
        "case_id": case_id, "t": sim_state.t, "day": sim_state.day,
        "funds": round(sim_state.funds, 2), "pop": int(sim_state.total_pop()),
        "n_buildings": sum(1 for b in sim_state.buildings if not b.is_road and b.bid != "fountain"),
        "options": [{"label": r["label"], "action_spend": r["action_spend"], "action_ops": r["action_ops"],
                     "short": r["short"], "long": r["long"], "dominated": r["dominated"],
                     "dominated_by": r["dominated_by"]} for r in rows],
        "n_options": len(rows), "n_nondominated": len(nd), "nondominated": sorted(nd),
        "dominated": dom,
    }


def run_decision_cases(out_dir, cases_config=None, flags=None, params=None):
    os.makedirs(out_dir, exist_ok=True)
    cases = []
    cfg = cases_config or [("balanced", 1101, 2), ("balanced", 1101, 4), ("balanced", 1101, 6),
                           ("balanced", 1101, 8), ("residence", 1102, 3), ("commercial", 1102, 5),
                           ("commercial", 1103, 7), ("agriculture", 1102, 7), ("compact", 1103, 4),
                           ("beautify", 1103, 6), ("defense", 1101, 5), ("district", 1102, 6),
                           ("expansion", 1103, 5), ("premium", 1101, 7), ("redevelopment", 1102, 7),
                           ("combo", 1103, 8)]
    idx = 0
    for strat, seed, day in cfg:
        sim = policies.make_strategy_sim(flags=flags, params=params)
        st = TownStrategy(strat, skill="optimizer", seed=seed)
        st.bind(sim)
        target_t = max(20, day * 120 - 20)
        while sim.t < target_t:
            sim._tick(st)
        idx += 1
        cid = "case_%02d_%s_d%d_s%d" % (idx, strat, day, seed)
        save_layout(sim, os.path.join(out_dir, cid + "_before.json"))
        render_category_map(sim, os.path.join(out_dir, cid + "_before.png"),
                            "R12.0 offline sim decision state %s" % cid)
        res = decision_case(sim, cid, strategy_seed=seed)
        if res is None:
            continue
        res["base_strategy"] = strat
        cases.append(res)
    with open(os.path.join(out_dir, "decision_cases.json"), "w", encoding="utf-8") as f:
        json.dump(cases, f, ensure_ascii=False, indent=1)
    return cases


# ---------------- redevelopment value experiments ----------------
def _variant_expand(s, budget=600.0):
    st = TownStrategy("balanced", skill="optimizer", seed=77)
    bind_synced(st, s)
    spent0 = s.flow.get("spend", 0.0)
    n = 0
    for _ in range(3):
        if s.flow.get("spend", 0.0) - spent0 > budget:
            break
        plan = st.choose(s)
        if not plan or plan[0] in (None, "__road__"):
            break
        if st.try_place(s, plan[0], plan[2] or "compact", crop=plan[3]):
            n += 1
            s._recompute()
            st.built_blocks = infer_built_blocks(s)
    return n, round(s.flow.get("spend", 0.0) - spent0, 2)


def _variant_replace(s):
    data = get_data()["by_id"]
    lows = [b for b in s.buildings if b.state == 1 and not b.is_gift and b.bid in
            ("stall", "harbor_hut", "garden_cabin", "farm")]
    if not lows:
        return False, 0.0
    low = min(lows, key=lambda b: b.d["cost"])
    ups = {"residence": ["stone_house", "courtyard_house", "row_house", "villa", "apartment"],
           "commerce": ["grocery", "bakery", "fish_shop", "cafe", "pottery_shop"],
           "production": ["orchard", "ranch", "fishery"]}.get(low.d["cat"], [])
    for up in ups:
        if up in data and s.unlocked(up):
            r = rd.apply_batch(s, demolish=[low.uid],
                               builds=[{"bid": up, "x": low.x, "y": low.y,
                                        "crop": "pumpkin" if up == "farm" else None}])
            if r["ok"]:
                return True, float(data[up]["cost"])
    return False, 0.0


def _variant_move_some(s, k):
    moved = 0
    for _ in range(k):
        cands = [b for b in s.buildings if b.state == 1 and not b.is_gift and not b.is_road
                 and b.bid != "fishery" and b.d["cat"] in ("residence", "commerce", "production")]
        cands.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
        done = False
        for b in cands:
            if _dist_fountain(b.x, b.y, b.w, b.h) <= 6:
                break
            for sl in (_slots().get(b.bid) or []):
                if sl["x"] == b.x and sl["y"] == b.y:
                    continue
                if s.can_place(b.bid, sl["x"], sl["y"], ignore_uid=b.uid):
                    r = rd.apply_batch(s, moves=[{"uid": b.uid, "x": sl["x"], "y": sl["y"]}], count_action=False)
                    if r["ok"]:
                        moved += 1
                        done = True
                        break
            if done:
                break
        if not done:
            break
    return moved


def _variant_swap2(s):
    cands = [b for b in s.buildings if b.state == 1 and not b.is_gift and not b.is_road
             and b.bid != "fishery" and b.d["cat"] in ("residence", "commerce")]
    if len(cands) < 2:
        return 0
    cands.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
    far = cands[0]
    near = None
    for b in cands[1:]:
        if b.w == far.w and b.h == far.h and b.uid != far.uid and _dist_fountain(b.x, b.y, b.w, b.h) < _dist_fountain(far.x, far.y, far.w, far.h):
            near = b
            break
    if near is None:
        return 0
    r = rd.apply_batch(s, moves=[{"uid": far.uid, "x": near.x, "y": near.y},
                                 {"uid": near.uid, "x": far.x, "y": far.y}], count_action=False)
    return 2 if r["ok"] else 0


def _variant_road_rebuild(s):
    roads = [b for b in s.buildings if b.is_road and not b.is_gift]
    roads.sort(key=lambda b: -_dist_fountain(b.x, b.y, b.w, b.h))
    for rb in roads[:10]:
        for b in s.buildings:
            if b.is_road or b.d["cat"] not in ("production",):
                continue
            if s.adj_road.get(b.uid):
                continue
            for tx, ty in ((b.x - 2, b.y), (b.x + b.w, b.y), (b.x, b.y - 2), (b.x, b.y + b.h)):
                r = rd.apply_batch(s, moves=[{"uid": rb.uid, "x": tx, "y": ty}], count_action=False)
                if r["ok"]:
                    return 1
    return 0


def redevelopment_state_experiments(out_dir, seeds=(1201, 1202), days=(2, 3, 4, 5, 6, 7, 8), flags=None, params=None):
    os.makedirs(out_dir, exist_ok=True)
    rows = []
    maps = []
    idx = 0
    for seed in seeds:
        for day in days:
            sim = policies.make_strategy_sim(flags=flags, params=params)
            st = TownStrategy("balanced", skill="optimizer", seed=seed)
            st.bind(sim)
            target_t = day * 120
            while sim.t < target_t:
                sim._tick(st)
            sim._recompute()
            idx += 1
            sid = "redev_s%d_d%d" % (seed, day)
            variants = ["maintain", "expand", "move1", "swap2", "rebuild_road", "replace_low_high",
                        "local_replan", "major_replan"]
            results = {}
            before_layout = None
            after_layouts = {}
            for v in variants:
                s = copy.deepcopy(sim)
                extra_spend = 0.0
                added = removed = moves = 0
                if v == "expand":
                    added, extra_spend = _variant_expand(s)
                elif v == "replace_low_high":
                    ok, c = _variant_replace(s)
                    added = 1 if ok else 0
                    removed = 1 if ok else 0
                    extra_spend = c
                elif v == "move1":
                    moves = _variant_move_some(s, 1)
                elif v == "swap2":
                    moves = _variant_swap2(s)
                elif v == "rebuild_road":
                    moves = _variant_road_rebuild(s)
                elif v == "local_replan":
                    moves = _variant_move_some(s, 3)
                elif v == "major_replan":
                    moves = _variant_move_some(s, 8)
                s._recompute()
                # 1-day outcome
                s1 = copy.deepcopy(s)
                policies.continue_sim(s1, "balanced", seed=seed, until_t=min(1080, s1.t + 120))
                o1 = _objectives(s1)
                # end outcome
                s2 = copy.deepcopy(s)
                policies.continue_sim(s2, "balanced", seed=seed, until_t=1080)
                o2 = _objectives(s2)
                results[v] = {"variant": v, "state_id": sid, "seed": seed, "day": day,
                              "move_ops": moves, "buildings_added": added, "buildings_removed": removed,
                              "extra_spend": round(extra_spend, 2),
                              "pure_layout": v in ("move1", "swap2", "rebuild_road", "local_replan", "major_replan"),
                              "funds_end": o2["funds"], "pop_end": o2["pop"],
                              "income_1d_funds": o1["funds"], "funds_1d": o1["funds"],
                              "coverage_end": o2["land_use"], "day10_end": o2["day10"],
                              "build_spend_end": o2["build_spend"]}
                if v in ("maintain", "move1", "swap2", "local_replan", "major_replan", "replace_low_high"):
                    after_layouts[v] = [[b.uid, b.bid, b.x, b.y] for b in s.buildings]
            base = results["maintain"]
            if before_layout is None:
                before_layout = [[b.uid, b.bid, b.x, b.y] for b in sim.buildings]
            for v, r in results.items():
                r["gain_funds_end_vs_maintain"] = round(r["funds_end"] - base["funds_end"], 2)
                r["gain_income_1d_vs_maintain"] = round(r["funds_1d"] - base["funds_1d"], 2)
            best_v = max(results.values(), key=lambda r: r["funds_end"])
            oracle_gain = round(best_v["funds_end"] - base["funds_end"], 2)
            for r in results.values():
                r["oracle_gain"] = oracle_gain
                r["best_variant"] = best_v["variant"]
                rows.append(r)
            # save map pair for key layout variants on selected states
            if day in (3, 5, 7) or seed == seeds[0]:
                maps.append({"state_id": sid, "seed": seed, "day": day, "before": before_layout,
                             "after_move1": after_layouts.get("move1"),
                             "after_local_replan": after_layouts.get("local_replan")})
                # render before/after for pure layout and replace
                save_layout(sim, os.path.join(out_dir, sid + "_before.json"))
                for v in ("move1", "local_replan", "replace_low_high"):
                    s_after = copy.deepcopy(sim)
                    if v == "move1":
                        _variant_move_some(s_after, 1)
                    elif v == "local_replan":
                        _variant_move_some(s_after, 3)
                    else:
                        _variant_replace(s_after)
                    s_after._recompute()
                    save_layout(s_after, os.path.join(out_dir, "%s_%s.json" % (sid, v)))
                    if v in ("move1", "local_replan"):
                        render_category_map(s_after, os.path.join(out_dir, "%s_%s.png" % (sid, v)),
                                            "R12.0 offline sim %s after %s" % (sid, v))
                render_category_map(sim, os.path.join(out_dir, sid + "_before.png"),
                                    "R12.0 offline sim %s before" % sid)
    with open(os.path.join(out_dir, "redev_value_maps.json"), "w", encoding="utf-8") as f:
        json.dump(maps, f, ensure_ascii=False)
    return rows
