# -*- coding: utf-8 -*-
"""R12.0.1 battle plumbing: run strategies with history, prepare snapshots, drive C# runner."""
import copy
import json
import math
import os
import subprocess
import time
from collections import deque

from r1201lib import common as C
from r1201lib.sim_ext import sim_from_config
from r120lib import policies
from r120lib.battle import snapshot_from_sim, python_precheck, FOUNTAIN_INTERIOR, decoration_family

ROOT = C.ROOT
DLL = os.path.join(ROOT, "_r1201", "cs_build", "bin", "BattleR1201.dll")
CFG = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "day10_r7_config.json")
BATTLE_DIR = os.path.join(C.WORK, "battle")
SNAP_DIR = os.path.join(BATTLE_DIR, "snaps")


def _ensure(p):
    os.makedirs(p, exist_ok=True)
    return p


def run_sim_history(config="B1", strategy="balanced", seed=1101, params=None, playthrough=1,
                    skill="optimizer", hooks=None):
    """Run a 9-day economy simulation and capture per-day history for battle scaling."""
    sim = sim_from_config(config, playthrough=playthrough, params=params)
    if hooks is not None:
        st = hooks(sim)
    else:
        st = policies.TownStrategy(strategy, skill=skill, seed=seed, playthrough=playthrough, params=params)
    if hooks is None:
        st.bind(sim)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    hist = []
    prev_day = sim.day
    day_seconds = int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(st)
        if sim.day != prev_day:
            hist.append(_day_snapshot(sim, prev_day))
            prev_day = sim.day
    if not hist or hist[-1]["day"] != prev_day:
        hist.append(_day_snapshot(sim, prev_day))
    n_days = int(sim.rules["days"])
    hist = [h for h in hist if h["day"] <= n_days]
    sim._finalize_game()
    meta = history_meta(sim, hist)
    return sim, hist, meta


def _day_snapshot(sim, day):
    return {"day": int(day), "pop": int(sim.total_pop()),
            "funds": round(float(sim.funds), 2),
            "income_res": round(float(getattr(sim, "income_res", 0.0) or 0.0), 1),
            "income_shop": round(float(getattr(sim, "income_shop", 0.0) or 0.0), 1)}


def history_meta(sim, hist):
    s = sim.summary_data or {}
    pops = [h["pop"] for h in hist]
    peak = max(pops) if pops else int(sim.total_pop())
    day9 = pops[-1] if pops else int(sim.total_pop())
    cum = sum(pops)  # resident-days (end-of-day pop summed)
    served_rate = float(s.get("served_rate", 0.0)) if "served_rate" in s else 0.0
    if served_rate <= 0:
        sold = float(s.get("total_sold", 0.0))
        unsold = float(s.get("total_unsold", 0.0))
        served_rate = sold / (sold + unsold) if (sold + unsold) > 1e-9 else 0.0
    defense = s.get("defense", {}) or {}
    defense_cover = float(defense.get("defense_cover_pct", 0.0) or 0.0)
    evac = float(defense.get("evac_coverage", 0.0) or 0.0)
    return {"peak_pop": int(peak), "day9_pop": int(day9), "cum_pop": int(cum),
            "cum_pop_avg": round(cum / max(1, len(pops)), 2),
            "served_rate": round(served_rate, 4), "defense_cover": round(defense_cover, 2),
            "evac": round(evac, 3),
            "final_funds": round(float(s.get("final_funds", sim.funds)), 2),
            "n_days": len(pops)}


def make_snapshot(sim, sid, title="", note=""):
    snap = snapshot_from_sim(sim, sid, title=title, note=note, source="r1201_offline_sim")
    # formal validator rejects fishery on shallow/sea cells; R12.0 convention drops it from battle snapshots
    snap["buildings"] = [b for b in snap["buildings"] if b.get("defId") != "fishery" and b.get("baseId") != "fishery"]
    return snap


def write_snap(snap, path):
    _ensure(os.path.dirname(path))
    with open(path, "w", encoding="utf-8") as f:
        json.dump(snap, f, ensure_ascii=False)


def _terrain(snap):
    W, H = snap["width"], snap["height"]
    cells = [0] * (W * H)
    p = 0
    for code, n in snap["terrain"]["rle"]:
        for _ in range(n):
            if p < W * H:
                cells[p] = int(code)
            p += 1
    return cells


def _occupied(snap):
    occ = {}
    f = snap["fountain"]
    for y in range(f["y"], f["y"] + f["h"]):
        for x in range(f["x"], f["x"] + f["w"]):
            occ[(x, y)] = "_fountain"
    for b in snap["buildings"]:
        for y in range(b["y"], b["y"] + b["h"]):
            for x in range(b["x"], b["x"] + b["w"]):
                occ[(x, y)] = b["id"]
    return occ


def _plaza_center(snap):
    f = snap["fountain"]
    return f["x"] + f["w"] * 0.5, f["y"] + f["h"] * 0.5


def is_legal_footprint(snap, terrain, occ, x, y, w, h):
    W, H = snap["width"], snap["height"]
    cx, cy = _plaza_center(snap)
    for yy in range(y, y + h):
        for xx in range(x, x + w):
            if xx < 0 or yy < 0 or xx >= W or yy >= H:
                return False
            if occ.get((xx, yy)) is not None:
                return False
            if terrain[yy * W + xx] != 0:
                return False
            dx, dy = xx + 0.5 - cx, yy + 0.5 - cy
            if dx * dx + dy * dy <= 9.45 * 9.45:
                return False
    return True


def _plaza_mask(snap):
    cells = set()
    pl = snap.get("plaza") or {}
    for c in (pl.get("cells") or []):
        cells.add((int(c[0]), int(c[1])))
    return cells


def _plaza_walk_cells(snap):
    """Plaza mask cells plus 4-neighbours: road cells here (or adjacent) are entrances (mirrors LayoutInfo)."""
    mask = _plaza_mask(snap)
    out = set(mask)
    for (x, y) in mask:
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            out.add((nx, ny))
    return out


def root_road_cells(snap):
    """Road cells connected (4-neighbour over road cells) to road cells on/adjacent to the plaza mask."""
    W, H = snap["width"], snap["height"]
    road = set()
    for b in snap["buildings"]:
        if b.get("kind") == "road":
            for yy in range(b["y"], b["y"] + b["h"]):
                for xx in range(b["x"], b["x"] + b["w"]):
                    road.add((xx, yy))
    walk = _plaza_walk_cells(snap)
    starts = set()
    for (x, y) in road:
        if (x, y) in walk:
            starts.add((x, y))
    seen = set(starts)
    dq = deque(starts)
    while dq:
        x, y = dq.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if (nx, ny) in road and (nx, ny) not in seen:
                seen.add((nx, ny))
                dq.append((nx, ny))
    return road, seen


def reachable_residences(snap):
    """Residence records with pop>0 adjacent to a root road cell."""
    road, root = root_road_cells(snap)
    out = []
    for b in snap["buildings"]:
        if b.get("kind") != "residence":
            continue
        adj = False
        for yy in range(b["y"] - 1, b["y"] + b["h"] + 1):
            for xx in range(b["x"] - 1, b["x"] + b["w"] + 1):
                if (xx, yy) in root:
                    adj = True
        if adj and int(b.get("pop", 0)) > 0:
            out.append(b)
    return out


def distribute_pop(snap, total, only=None):
    """Set residence pops to sum to total, proportional to capacity, and update populationTotal."""
    res = [b for b in snap["buildings"] if b.get("kind") == "residence" and (only is None or b.get("uid") in only)]
    if not res:
        snap["populationTotal"] = 0
        return snap
    total = max(0, int(total))
    caps = [max(1.0, float(b.get("capacity") or b.get("pop") or 4)) for b in res]
    s = sum(caps)
    raw = [total * c / s for c in caps]
    alloc = [int(math.floor(r)) for r in raw]
    rem = total - sum(alloc)
    order = sorted(range(len(res)), key=lambda i: raw[i] - alloc[i], reverse=True)
    for k in range(rem):
        alloc[order[k % len(order)]] += 1
    for b, a in zip(res, alloc):
        b["pop"] = int(a)
    snap["populationTotal"] = total
    return snap


DEFAULT_RES_DEF = {"defId": "row_house", "baseId": "row_house", "styleId": "row_house", "name": "联排屋", "w": 3, "h": 3}


def _pick_res_template(snap):
    for b in snap["buildings"]:
        if b.get("kind") == "residence":
            return {k: b[k] for k in ("defId", "baseId", "styleId", "name", "w", "h", "capacity") if k in b}
    return dict(DEFAULT_RES_DEF, capacity=4)


def _free_land_footprint(snap, terrain, occ, w, h, score_fn):
    W, H = snap["width"], snap["height"]
    best = None
    for y in range(2, H - h - 2):
        for x in range(2, W - w - 2):
            if not is_legal_footprint(snap, terrain, occ, x, y, w, h):
                continue
            sc = score_fn(x, y)
            if best is None or sc < best[0]:
                best = (sc, x, y)
    return None if best is None else (best[1], best[2])


def _road_path(snap, terrain, occ, start_cells, goal_adj_fn):
    W, H = snap["width"], snap["height"]
    prev = {}
    dq = deque()
    for s in start_cells:
        if s not in prev:
            prev[s] = None
            dq.append(s)
    end = None
    while dq:
        c = dq.popleft()
        if goal_adj_fn(c):
            end = c
            break
        x, y = c
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if nx < 0 or ny < 0 or nx >= W or ny >= H:
                continue
            if (nx, ny) in prev:
                continue
            o = occ.get((nx, ny))
            if o is not None and o != "_fountain" and not (o.startswith("road_") or o == "road"):
                continue
            if terrain[ny * W + nx] != 0:
                continue
            prev[(nx, ny)] = c
            dq.append((nx, ny))
    if end is None:
        return None
    path = []
    c = end
    while c is not None:
        path.append(c)
        c = prev[c]
    path.reverse()
    return path


def add_phantom_fallback(snap, attackers, placement="entrance"):
    """Add a phantom residence (and road stub if the road network is missing) hosting `attackers` monsters.

    Returns (snap_copy, info). placement: entrance | edge.
    """
    snap = copy.deepcopy(snap)
    attackers = max(1, int(attackers))
    terrain = _terrain(snap)
    occ = _occupied(snap)
    tmpl = _pick_res_template(snap)
    w, h = int(tmpl.get("w", 3)), int(tmpl.get("h", 3))
    W, H = snap["width"], snap["height"]
    cx, cy = _plaza_center(snap)
    road, root = root_road_cells(snap)
    road_stub = []

    def adj_root(x, y):
        for yy in range(y - 1, y + h + 1):
            for xx in range(x - 1, x + w + 1):
                if (xx, yy) in root:
                    return True
        return False

    if placement == "edge":
        def score(x, y):
            return -(abs(x - cx) + abs(y - cy))
    else:
        def score(x, y):
            return abs(x - cx) + abs(y - cy)
    pos = None
    if root:
        pos = _free_land_footprint(snap, terrain, occ, w, h,
                                   lambda x, y: (0 if adj_root(x, y) else 1) * 100000 + score(x, y))
    if pos is None:
        # no connected road: pick nearest legal footprint and build a road stub from the plaza rim
        pos = _free_land_footprint(snap, terrain, occ, w, h, score)
        if pos is None:
            return snap, {"fallback": False, "reason": "no_free_land"}
        px, py = pos
        starts = []
        walk = _plaza_walk_cells(snap)
        for (x, y) in walk:
            if x < 0 or y < 0 or x >= W or y >= H:
                continue
            if occ.get((x, y)) is not None:
                continue
            if terrain[y * W + x] != 0:
                continue
            starts.append((x, y))

        def goal(c):
            gx, gy = c
            orth = ((px - 1 <= gx <= px + w and (gy == py - 1 or gy == py + h)) or
                    (py - 1 <= gy <= py + h and (gx == px - 1 or gx == px + w)))
            return orth

        path = _road_path(snap, terrain, occ, starts, goal)
        if path is None:
            return snap, {"fallback": False, "reason": "no_road_path"}
        road_stub = [c for c in path if occ.get(c) is None]
    px, py = pos
    max_uid = max([b.get("uid", 0) for b in snap["buildings"]] or [0])
    for (rx, ry) in road_stub:
        max_uid += 1
        ub = {"id": "road_%d" % max_uid, "uid": max_uid, "kind": "road", "defId": "road", "baseId": "road",
              "styleId": "road", "name": "道路", "x": rx, "y": ry, "w": 1, "h": 1, "rot": 0, "isTrue": False}
        snap["buildings"].append(ub)
    max_uid += 1
    fr = {"id": "phantom_residence", "uid": max_uid, "kind": "residence",
          "defId": tmpl.get("defId", "row_house"), "baseId": tmpl.get("baseId", "row_house"),
          "styleId": tmpl.get("styleId", "row_house"), "name": "备用住宅", "x": px, "y": py, "w": w, "h": h,
          "rot": 0, "isTrue": False, "capacity": max(attackers, int(tmpl.get("capacity", 4))), "pop": attackers}
    snap["buildings"].append(fr)
    snap["populationTotal"] = attackers
    snap["_fallback"] = {"pos": [px, py], "attackers": attackers, "road_stub": len(road_stub), "placement": placement}
    return snap, {"fallback": True, "pos": [px, py], "road_stub": len(road_stub), "placement": placement,
                  "attackers": attackers}


def normalize_for_phantom(snap):
    """After adding a phantom, zeros out other residences (phantom is the only populated house)."""
    for b in snap["buildings"]:
        if b.get("kind") == "residence" and b.get("id") != "phantom_residence":
            b["pop"] = 0
    return snap


def set_rule_snapshot(base_snap, rule, meta, pop_override=None):
    """Build the snapshot for a T/F rule.

    Returns (snap, requested_attackers, fallback_info, error).
    """
    snap = copy.deepcopy(base_snap)
    cur_pop = int(snap.get("populationTotal", 0) or 0)
    if pop_override is not None:
        distribute_pop(snap, int(pop_override))
        cur_pop = int(pop_override)
    reach = reachable_residences(snap)
    reach_pop = sum(int(b.get("pop", 0)) for b in reach)
    peak = int(meta.get("peak_pop", cur_pop))
    cum_avg = float(meta.get("cum_pop_avg", cur_pop))
    day9 = int(meta.get("day9_pop", cur_pop))
    prot = 0.5 * float(meta.get("served_rate", 0.0)) + 0.5 * min(1.0, float(meta.get("defense_cover", 0.0)) / 100.0)
    base = 6

    if rule == "T0_raw":
        target = cur_pop
        fallback_attackers = 0
    elif rule == "T0":
        target = cur_pop
        fallback_attackers = base
    elif rule == "T1":
        target = int(round(base + 0.35 * cur_pop))
        fallback_attackers = base
    elif rule == "T2":
        target = int(round(base + 3.2 * math.sqrt(max(0, cur_pop))))
        fallback_attackers = base
    elif rule == "T3":
        target = int(round(base + 9.0 * math.log(1.0 + max(0, cur_pop))))
        fallback_attackers = base
    elif rule == "T4":
        target = int(round(base + 0.35 * peak))
        fallback_attackers = base
    elif rule == "T5":
        target = int(round(base + 0.35 * cum_avg))
        fallback_attackers = base
    elif rule == "T6":
        target = int(round(base + 0.20 * peak + 0.15 * day9))
        fallback_attackers = base
    elif rule == "T7":
        target = 60
        fallback_attackers = 60
    elif rule == "T8":
        target = int(round(base + 0.35 * cur_pop * (1.0 - 0.5 * prot)))
        fallback_attackers = base
    else:
        raise ValueError("unknown rule " + rule)

    info = {"fallback": False}
    if rule == "T0_raw":
        return snap, cur_pop, info, None
    if rule == "T0" and pop_override is None and reach and reach_pop > 0:
        return snap, cur_pop, info, None
    if not reach or reach_pop <= 0:
        # zero reachable residences/pop: phantom fallback hosting the base attackers
        attackers = max(1, fallback_attackers or base)
        snap, info = add_phantom_fallback(snap, attackers, placement="entrance")
        if not info.get("fallback"):
            return snap, attackers, info, "fallback_failed:" + str(info.get("reason"))
        # phantom is the only populated residence
        for b in snap["buildings"]:
            if b.get("kind") == "residence" and b.get("id") != "phantom_residence":
                b["pop"] = 0
        snap["populationTotal"] = attackers
        return snap, attackers, info, None
    # distribute requested attackers over reachable houses (non-reachable houses keep current pop? zero them)
    only = set(b["uid"] for b in reach)
    for b in snap["buildings"]:
        if b.get("kind") == "residence" and b.get("uid") not in only:
            b["pop"] = 0
    distribute_pop(snap, target, only=only)
    return snap, target, info, None


def run_battle_jobs(jobs, tag, workers=10, snap_writer=True):
    """jobs: list of dicts {id, snap (dict or path), seed, scheme?, exp?, meta?}. Writes snapshots + runs runner."""
    root = _ensure(os.path.join(BATTLE_DIR, tag))
    snap_dir = _ensure(os.path.join(root, "snaps"))
    os.makedirs(snap_dir, exist_ok=True)
    jl = []
    for j in jobs:
        snap = j["snap"]
        if isinstance(snap, str):
            sp = snap
        else:
            sp = os.path.join(snap_dir, j["id"] + ".json")
            write_snap(snap, sp)
        rec = {"id": j["id"], "snap": sp, "seed": int(j.get("seed", 20261217)),
               "scheme": j.get("scheme", "a4_destroy"), "exp": j.get("exp", {})}
        jl.append(rec)
    # keep job metadata in sidecar
    meta_path = os.path.join(root, "job_meta.jsonl")
    with open(meta_path, "w", encoding="utf-8") as f:
        for j in jobs:
            m = {k: v for k, v in j.items() if k not in ("snap", "exp")}
            f.write(json.dumps(m, ensure_ascii=False, default=str) + "\n")
    out_path = os.path.join(root, "out.jsonl")
    if os.path.exists(out_path):
        os.remove(out_path)
    n = len(jl)
    if n == 0:
        return []
    workers = max(1, min(int(workers), n))
    chunks = [jl[i::workers] for i in range(workers)]
    procs = []
    part_paths = []
    for i, ch in enumerate(chunks):
        jp = os.path.join(root, "jobs_%02d.jsonl" % i)
        op = os.path.join(root, "out_%02d.jsonl" % i)
        with open(jp, "w", encoding="utf-8") as f:
            for r in ch:
                f.write(json.dumps(r, ensure_ascii=False) + "\n")
        log = open(os.path.join(root, "run_%02d.log" % i), "w")
        p = subprocess.Popen(["dotnet", DLL, "--jobs", jp, "--out", op, "--config", CFG],
                             stdout=log, stderr=subprocess.STDOUT)
        procs.append((p, log))
        part_paths.append(op)
    for p, log in procs:
        p.wait()
        log.close()
    res = []
    for op in part_paths:
        if not os.path.exists(op):
            continue
        with open(op, encoding="utf-8") as f:
            for line in f:
                line = line.strip()
                if line:
                    res.append(json.loads(line))
    return res


def summarize_outcomes(results):
    from collections import Counter
    c = Counter(r.get("outcome", "error") for r in results)
    return dict(c)


def load_runner_result_dict(results):
    return {r["id"]: r for r in results}
