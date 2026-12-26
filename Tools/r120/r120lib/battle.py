# -*- coding: utf-8 -*-
"""R12.0 Day-10 battle correlation: snapshot conversion, scripted legal layouts, C# headless battle runner."""
import json
import math
import os
import subprocess

from . import baseline
from . import config as C
from .features import make_r120_sim, R120Sim
from . import policies
from .policies import TownStrategy, get_skeleton, _slots, get_data

DLL = os.path.join(C.R120, "cs", "bin", "Release", "net10.0", "R120Battle.dll")
CFG = os.path.join(C.ROOT, "Assets", "Resources", "Day10R7", "day10_r7_config.json")
FOUNTAIN_INTERIOR = [(4, 0), (2, 1), (3, 1), (4, 1), (5, 1), (1, 2), (2, 2), (3, 2), (4, 2),
                     (5, 2), (0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (0, 4), (1, 4), (2, 4),
                     (3, 4), (1, 5), (2, 5)]
R61_FAMILY = {
    "r61_hydrangea_bush": "flowerbed", "r61_sunflower_bed": "flowerbed", "r61_lavender_field": "flowerbed",
    "r61_pot_plants": "flowerbed", "r61_lemon_pot": "flowerbed", "r61_waterlily_pond": "flowerbed",
    "r61_birdbath": "flowerbed", "r61_koi_pool": "flowerbed", "r61_street_lamp": "lamp",
    "r61_angel_statue": "angel",
}


def decoration_family(bid):
    if bid in R61_FAMILY:
        return R61_FAMILY[bid]
    d = (bid or "").lower()
    if "lamp" in d:
        return "lamp"
    if "flowerbed" in d:
        return "flowerbed"
    if "tree" in d:
        return "tree"
    if "statue" in d or "angel" in d:
        return "angel"
    if d == "bench" or "well" in d:
        return "shelter"
    if "fence" in d or "wall" in d or "sign" in d:
        return "barrier"
    return "passive"


def _map_raw():
    with open(baseline.REAL_MAP_PATH, encoding="utf-8-sig") as f:
        return json.load(f)


def snapshot_from_sim(sim, sid, title="", note="", source="r120_offline_sim"):
    m = _map_raw()
    plaza = [[int(x), int(y)] for (x, y) in sorted(baseline.PLAZA_CELLS)]
    f = sim.fountain
    fx, fy, fw, fh = (f.x, f.y, f.w, f.h) if f is not None else (27, 52, 8, 8)
    root = {
        "schema": "day10-snapshot-1", "id": sid, "title": title or sid,
        "note": note or "R12.0 离线模拟第九日合法状态导出（非游戏截图，非正式存档）",
        "source": source, "seed": 20261217, "width": sim.w, "height": sim.h,
        "grid": {"cellSize": 0.2, "originX": -4.1, "originY": -12.422, "rotationDeg": 45.0, "scaleY": 0.5},
        "terrain": {"rle": m["rle"]},
        "fountain": {"id": "fountain", "x": fx, "y": fy, "w": fw, "h": fh},
        "plaza": {"source": "fountain_zone_r11_3", "cells": plaza},
        "plazaKeepOut": {"cells": [[fx + dx, fy + dy] for dx, dy in FOUNTAIN_INTERIOR]},
        "hasHeartOfSea": False, "playthrough": 2 if sim.ng else 1,
        "populationTotal": int(sim.total_pop()), "buildings": [],
    }
    blds = []
    heart = False
    for b in sim.buildings:
        if b.bid == "fountain":
            continue
        cat = b.d["cat"]
        if b.is_road or cat == "road":
            kind = "road"
        elif cat == "residence":
            kind = "residence"
        elif cat in ("commerce", "shop"):
            kind = "shop"
        elif cat == "scenery":
            if b.bid == "heart_of_sea":
                kind = "ocean_heart" if b.state == 1 else "other"
                if b.state == 1:
                    heart = True
            else:
                kind = "decoration"
        else:
            kind = "other"
        bid = b.bid
        rid = ("road_" + str(b.uid)) if kind == "road" else bid
        rec = {"id": rid, "uid": int(b.uid), "kind": kind,
               "defId": "road" if kind == "road" else bid,
               "baseId": "road" if kind == "road" else bid,
               "styleId": "road" if kind == "road" else bid,
               "name": "道路" if kind == "road" else (b.d.get("name") or bid),
               "x": int(b.x), "y": int(b.y), "w": int(b.w), "h": int(b.h), "rot": 0,
               "isTrue": bool(b.is_true)}
        if kind == "residence":
            rec["capacity"] = int(b.d.get("pop", 0))
            rec["pop"] = int(round(b.b.get("pop", 0)))
        elif kind == "decoration":
            rec["family"] = decoration_family(bid)
        blds.append(rec)
    blds.sort(key=lambda r: r["uid"])
    root["buildings"] = blds
    root["hasHeartOfSea"] = heart
    return root


def python_precheck(snap):
    """Mirror key SnapshotValidator rules that depend on terrain/plaza/footprint."""
    errs = []
    m = _map_raw()
    W, H = snap["width"], snap["height"]
    cells = [0] * (W * H)
    p = 0
    for code, n in m["rle"]:
        for _ in range(n):
            if p < W * H:
                cells[p] = int(code)
            p += 1
    occ = {}
    f = snap["fountain"]
    fset = set()
    for y in range(f["y"], f["y"] + f["h"]):
        for x in range(f["x"], f["x"] + f["w"]):
            fset.add((x, y))
    cx, cy = f["x"] + f["w"] * 0.5, f["y"] + f["h"] * 0.5
    for b in snap["buildings"]:
        for y in range(b["y"], b["y"] + b["h"]):
            for x in range(b["x"], b["x"] + b["w"]):
                if x < 0 or y < 0 or x >= W or y >= H:
                    errs.append("oob:%s" % b["id"])
                    continue
                if (x, y) in fset:
                    errs.append("fountain:%s" % b["id"])
                if (x, y) in occ:
                    errs.append("overlap:%s" % b["id"])
                occ[(x, y)] = b["id"]
                if cells[y * W + x] != 0:
                    errs.append(("road_not_land:" if b["kind"] == "road" else "building_not_land:") + b["id"])
                elif b["kind"] != "road":
                    dx, dy = x + 0.5 - cx, y + 0.5 - cy
                    if dx * dx + dy * dy <= 9.4 * 9.4:
                        errs.append("in_plaza:%s" % b["id"])
    return sorted(set(errs))


# ---------------- scripted legal layouts ----------------
def _block_adj(a, b):
    return (abs(a[0] - b[0]) <= 2 and abs(a[1] - b[1]) <= 2 and
            any(abs((a[0] + dx) - (b[0] + ex)) + abs((a[1] + dy) - (b[1] + ey)) == 1
                for dx in (0, 1) for dy in (0, 1) for ex in (0, 1) for ey in (0, 1)))


def path_waypoints(waypoints):
    blocks, _ = get_skeleton()
    bset = set(blocks)
    wps = []
    for w in waypoints:
        if w in bset:
            wps.append(w)
        else:
            best = min(blocks, key=lambda b: abs(b[0] - w[0]) + abs(b[1] - w[1]))
            if best not in wps:
                wps.append(best)
    out = []
    for i in range(len(wps) - 1):
        a, b = wps[i], wps[i + 1]
        # BFS in skeleton adjacency
        from collections import deque
        prev = {a: None}
        dq = deque([a])
        while dq and b not in prev:
            c = dq.popleft()
            for nb in blocks:
                if nb not in prev and _block_adj(c, nb):
                    prev[nb] = c
                    dq.append(nb)
        if b not in prev:
            continue
        seg = []
        c = b
        while c is not None:
            seg.append(c)
            c = prev[c]
        seg.reverse()
        if out and seg and out[-1] == seg[0]:
            seg = seg[1:]
        out.extend(seg)
    if not out:
        out = [blocks[0]]
    return out


class ScriptedStrategy(TownStrategy):
    """Legal day-by-day script: batch-builds a road list, then places a building plan in order."""
    def __init__(self, name, spec, seed=0, playthrough=1, flags=None):
        self.spec = spec
        super().__init__(name, skill="optimizer", seed=seed, playthrough=playthrough)
        self.reset()

    def reset(self):
        super().reset()
        blocks, _ = get_skeleton()
        self._bindex = {c: i for i, c in enumerate(blocks)}
        self.roads_left = list(self.spec.get("roads") or [])
        data = get_data()["by_id"]
        self.plan_left = sorted(list(self.spec.get("buildings") or []),
                                key=lambda x: int(data.get(x[0], {}).get("day", 1)))
        self.road_batch = int(self.spec.get("road_batch", 16))
        self.done = 0

    def _place_road(self, sim):
        if not self.roads_left or sim.funds < 5.0:
            return False
        batch = self.roads_left[:self.road_batch]
        pts = []
        for c in batch:
            if c in self._bindex and self._bindex[c] in self.built_blocks:
                self.roads_left.pop(0)
                continue
            pts.append(c)
        if not pts:
            return True
        before = sim.actions
        n = sim.build_road_path(pts, quiet=False)
        for c in pts[:n]:
            self.roads_left.pop(0)
            if c in self._bindex:
                self.built_blocks.add(self._bindex[c])
        self.stats["roads_built"] += n
        return n > 0 and sim.actions != before

    def _one_action(self, sim):
        if self.roads_left:
            if self._place_road(sim):
                return True
        if not self.plan_left:
            return False
        bid, crop, mode, anchor_spec = self.plan_left[0]
        if not sim.unlocked(bid):
            day = get_data()["by_id"][bid].get("day", 1)
            if sim.day < day:
                return False
        cost = sim.unit_cost(bid)
        if cost is None or sim.funds + 1e-9 < cost:
            return False
        anchor = None
        if anchor_spec == "defense":
            towers = [b for b in sim.buildings if b.state == 1 and not b.is_gift and b.bid != "fountain"
                      and b.d.get("defense_range", 0) > 0]
            anchor = [(b.x, b.y, b.w, b.h) for b in towers]
        elif anchor_spec == "economy":
            bs = [b for b in sim.buildings if b.state == 1 and b.d["cat"] in ("residence", "commerce")]
            if bs:
                b = bs[-1]
                anchor = (b.x, b.y, b.w, b.h)
        ok = self.try_place(sim, bid, mode, anchor=anchor, crop=crop, max_new=1)
        if ok:
            self.plan_left.pop(0)
        return ok

    def choose(self, sim):
        return None

    def act(self, sim):
        self.call_n += 1
        for _ in range(self.per_call):
            before = sim.actions
            if not self._one_action(sim):
                break
            if sim.actions == before:
                break


def run_spec(spec, flags=None, params=None, playthrough=1, seed=0, stop_day=None):
    sim = make_r120_sim(playthrough=playthrough, flags=flags, params=params)
    if spec.get("tutorial", False):
        baseline.place_tutorial(sim)
    st = ScriptedStrategy(spec.get("name", "scripted"), spec, seed=seed, playthrough=playthrough)
    st.bind(sim)
    limit = int(sim.rules["days"]) if stop_day is None else int(stop_day)
    total = limit * int(sim.rules["day_seconds"])
    while sim.t < total:
        sim._tick(st)
    return sim, st


def plan_mix(n, mix, crop_default="pumpkin"):
    """Expand a (bid, count) mix into a scripted building plan list."""
    out = []
    for bid, count in mix:
        cat = get_data()["by_id"][bid]["cat"]
        for _ in range(count):
            mode = "compact"
            anchor = None
            out.append((bid, crop_default if bid == "farm" else None, mode, anchor))
    return out


def make_road_variants():
    data = get_data()
    straight = path_waypoints([(30, 44), (48, 44)])
    ring = path_waypoints([(30, 44), (30, 30), (44, 30), (44, 56), (18, 56), (18, 30), (30, 30)])
    snake = path_waypoints([(30, 44), (54, 44), (54, 30), (18, 30), (18, 56), (44, 56), (44, 70)])
    multi = path_waypoints([(30, 44), (44, 44), (44, 70), (60, 70)])
    surround = path_waypoints([(30, 44), (18, 44), (18, 68), (44, 68), (44, 44), (30, 44)])
    return {"straight": straight, "ring": ring, "snake": snake, "multi_center": multi, "plaza_surround": surround}


def effective_road_distance(snap):
    """BFS road distance from plaza to each non-road building's adjacent road cells."""
    from collections import deque
    W, H = snap["width"], snap["height"]
    road = set()
    for b in snap["buildings"]:
        if b.get("kind") == "road":
            for yy in range(b["y"], b["y"] + b["h"]):
                for xx in range(b["x"], b["x"] + b["w"]):
                    road.add((xx, yy))
    plaza = set((int(x), int(y)) for x, y in ((snap.get("plaza") or {}).get("cells") or []))
    dist = {}
    dq = deque()
    for (x, y) in plaza:
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if (nx, ny) in road and (nx, ny) not in dist:
                dist[(nx, ny)] = 0
                dq.append((nx, ny))
    while dq:
        x, y = dq.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if (nx, ny) in road and (nx, ny) not in dist:
                dist[(nx, ny)] = dist[(x, y)] + 1
                dq.append((nx, ny))
    res_d = []
    shop_d = []
    for b in snap["buildings"]:
        k = b.get("kind")
        if k == "road":
            continue
        per = []
        x0, y0, w, h = b["x"], b["y"], b["w"], b["h"]
        for xx in range(x0, x0 + w):
            per.append((xx, y0 - 1))
            per.append((xx, y0 + h))
        for yy in range(y0, y0 + h):
            per.append((x0 - 1, yy))
            per.append((x0 + w, yy))
        cand = [dist[c] + 1 for c in per if c in dist]
        if k == "residence":
            res_d.append(min(cand) if cand else None)
        elif k == "shop":
            shop_d.append(min(cand) if cand else None)
    def _stats(vals):
        ok = [v for v in vals if v is not None]
        ok.sort()
        if not ok:
            return {"connected_rate": 0.0, "mean": None, "median": None, "max": None}
        return {"connected_rate": round(len(ok) / len(vals), 3),
                "mean": round(sum(ok) / len(ok), 2), "median": ok[len(ok) // 2], "max": ok[-1]}
    return {"road_tiles": len(road), "residence": _stats(res_d), "shop": _stats(shop_d)}


def generate_battle_snapshots(snap_dir, flags=None, params=None):
    """Generate the full Day10 correlation snapshot suite from legal 9-day sim results."""
    os.makedirs(snap_dir, exist_ok=True)
    manifest = []

    def save(sim, sid, title, note, source, meta=None):
        snap = snapshot_from_sim(sim, sid, title, note, source)
        pre = python_precheck(snap)
        with open(os.path.join(snap_dir, sid + ".json"), "w", encoding="utf-8") as f:
            json.dump(snap, f, ensure_ascii=False, separators=(",", ":"))
        bcount = {}
        for b in sim.buildings:
            bcount[b.bid] = bcount.get(b.bid, 0) + 1
        row = {"id": sid, "title": title, "source": source, "n_buildings": len(sim.buildings),
               "n_nonroad": sum(1 for b in sim.buildings if not b.is_road),
               "pop": int(sim.total_pop()), "funds": round(sim.funds, 2),
               "counts": bcount, "python_precheck": pre[:10], "python_precheck_n": len(pre),
               "road_metrics": effective_road_distance(snap)}
        if meta:
            row.update(meta)
        manifest.append(row)
        return snap

    # 1) 16 named strategies (standard rule baseline, plus M1/M2/M4 if flags passed)
    # NOTE: formal SnapshotValidator rejects fishery cells on shallow/sea; for battle snapshots only,
    # strategies run with fishery removed from the building table (legal player choice, no cheats).
    import copy as _cp
    data_nf = _cp.deepcopy(baseline.formal_data())
    data_nf["by_id"].pop("fishery", None)
    for name in policies.STRATEGIES:
        sim = policies.make_strategy_sim(data=data_nf, flags=flags, params=params)
        sim, st = policies.run_strategy(sim, name, skill="optimizer", seed=3301)
        if not sim.daily:
            sim._finalize_game()
        save(sim, "r120_strategy_" + name, "R12 策略·" + name,
             "标准 R12 策略九日结束状态（离线模拟）", "r120_strategy:" + name,
             {"strategy": name, "final_funds": sim.summary_data.get("final_funds"),
              "final_pop": sim.summary_data.get("final_pop")})

    # 2) scripted structural layout variants
    variants = make_road_variants()
    mix_econ = [("farm", 3), ("harbor_hut", 4), ("stall", 6), ("garden_cabin", 2), ("stone_house", 2),
                ("big_tree", 2), ("bench", 1)]
    mix_dense = [("farm", 3), ("apartment", 2), ("stall", 6), ("bakery", 2), ("grove_shop", 0)]
    mix_dense = [(b, c) for b, c in mix_dense if c > 0 and b in get_data()["by_id"]]
    for vname, roads in variants.items():
        spec = {"name": vname, "roads": roads, "buildings": plan_mix(0, mix_econ), "tutorial": True,
                "road_batch": 16}
        sim, st = run_spec(spec, flags=flags, params=params, seed=1)
        save(sim, "r120_road_" + vname, "R12 路网结构·" + vname,
             "同一经济组合在不同路网结构下的九日状态（离线模拟）", "r120_road:" + vname,
             {"layout_variant": vname, "roads_planned": len(roads), "roads_built": st.stats["roads_built"]})

    # 3) same buildings / different roads (straight vs ring vs snake)
    same_mix = [("farm", 2), ("harbor_hut", 3), ("stone_house", 2), ("stall", 4), ("bakery", 1),
                ("grocery", 1), ("clinic", 1), ("well", 1), ("market", 1)]
    for vname in ("straight", "ring", "snake"):
        spec = {"name": "same_" + vname, "roads": variants[vname], "buildings": plan_mix(0, same_mix),
                "tutorial": True}
        sim, st = run_spec(spec, flags=flags, params=params, seed=2)
        save(sim, "r120_same_buildings_" + vname, "R12 同建筑不同路网·" + vname,
             "相同建筑清单配不同路网（离线模拟）", "r120_same_buildings:" + vname,
             {"layout_variant": vname, "roads_planned": len(variants[vname])})

    # 4) zero / few residences
    for sid, mix in (("r120_zero_residence", [("farm", 2), ("stall", 3), ("bakery", 1), ("big_tree", 1)]),
                     ("r120_few_residence", [("farm", 1), ("harbor_hut", 2), ("stall", 2), ("big_tree", 1)])):
        spec = {"name": sid, "roads": variants["straight"], "buildings": plan_mix(0, mix), "tutorial": False}
        sim, st = run_spec(spec, flags=flags, params=params, seed=3)
        save(sim, sid, "R12 边界·" + sid, "零/少住宅第九日状态（离线模拟）", "r120_edge:" + sid)

    # 5) apartment / low-density
    apt_mix = [("farm", 2), ("apartment", 3), ("stall", 5), ("clinic", 1), ("market", 1), ("well", 1),
               ("big_tree", 2)]
    low_mix = [("farm", 2), ("harbor_hut", 6), ("garden_cabin", 4), ("stall", 5), ("clinic", 1),
               ("market", 1), ("big_tree", 2)]
    for sid, mix, road in (("r120_apartment", apt_mix, variants["ring"]),
                           ("r120_low_density", low_mix, variants["straight"])):
        sim, st = run_spec({"name": sid, "roads": road, "buildings": plan_mix(0, mix), "tutorial": True},
                           flags=flags, params=params, seed=4)
        save(sim, sid, "R12 居住类型·" + sid, "公寓/低密度对照（离线模拟）", "r120_density:" + sid)

    # 6) equal-budget economy vs defense
    econ_mix = [("farm", 3), ("harbor_hut", 5), ("garden_cabin", 3), ("stall", 6)]
    def_mix = [("stilt_house", 2), ("fish_shop", 1), ("harbor_hut", 2), ("garden_cabin", 1),
               ("stall", 1)]
    for sid, mix in (("r120_equal_economy", econ_mix), ("r120_equal_defense", def_mix)):
        sim, st = run_spec({"name": sid, "roads": variants["ring"], "buildings": plan_mix(0, mix),
                            "tutorial": True}, flags=flags, params=params, seed=5)
        save(sim, sid, "R12 等预算·" + sid, "等预算经济/防御配置（离线模拟）", "r120_balance:" + sid,
             {"planned_spend": round(sum(get_data()["by_id"][b]["cost"] * c for b, c in mix), 1),
              "actual_spend": sim.summary_data.get("total_spend") if hasattr(sim, "summary_data") else None})

    # 7) Day-9 legal mutations on a finished layout: mass demolish, road break, relayout
    base_spec = {"name": "base_for_mutation", "roads": variants["ring"], "buildings": plan_mix(0, mix_econ),
                 "tutorial": True}
    sim0, _ = run_spec(base_spec, flags=flags, params=params, seed=6, stop_day=9)
    # stop_day=9 ends at t=1080; rebuild mutation variants from the same state
    import copy as _copy

    def mutate(sid, title, note, fn):
        s = _copy.deepcopy(sim0)
        fn(s)
        save(s, sid, title, note, "r120_mutation:" + sid)

    def mass_demolish(s):
        bs = [b for b in s.buildings if not b.is_gift and not b.is_road and b.bid != "fountain"]
        keep = set(("farm", "stall", "harbor_hut"))
        rm = [b for b in bs if b.bid not in keep]
        for b in rm[:len(rm) // 2 + 1]:
            s.demolish(b.uid, quiet=True)
        # re-run one tick so derived caches match legal post-action state
        s.dirty = True
        s.dirty_routes = True
        s._recompute()

    mutate("r120_day9_mass_demolish", "R12 第九日集中拆除", "第九日合法拆除一半非基础建筑后的状态", mass_demolish)

    def road_break_minor(s):
        roads = [b for b in s.buildings if b.is_road and not b.is_gift]
        if len(roads) >= 3:
            s.demolish(roads[-1].uid, quiet=True)
        s.dirty = True
        s.dirty_routes = True
        s._recompute()

    mutate("r120_road_break_minor", "R12 路网断裂·末梢", "第九日拆除路网末梢一段（合法操作）", road_break_minor)

    def road_break_critical(s):
        roads = [b for b in s.buildings if b.is_road and not b.is_gift]
        if roads:
            # remove the road block closest to fountain seed
            rd = min(roads, key=lambda r: abs(r.x - 30) + abs(r.y - 44))
            s.demolish(rd.uid, quiet=True)
        s.dirty = True
        s.dirty_routes = True
        s._recompute()

    mutate("r120_road_break_critical", "R12 路网断裂·节点", "第九日拆除喷泉附近关键路段（合法操作，可能造成孤立）",
           road_break_critical)

    # 8) cheap defense spam vs expensive towers (exploit check)
    cheap_def = [("harbor_hut", 12), ("farm", 2), ("stall", 3)]
    sim, st = run_spec({"name": "cheap_def", "roads": variants["straight"],
                        "buildings": plan_mix(0, cheap_def), "tutorial": True},
                       flags=flags, params=params, seed=7)
    save(sim, "r120_cheap_defense_spam", "R12 廉价防御刷量", "12 座海港小屋（射程10）等预算对照", "r120_exploit:cheap_def")

    with open(os.path.join(snap_dir, "manifest.json"), "w", encoding="utf-8") as f:
        json.dump({"schema": "r120-battle-snapshots-1", "snapshots": manifest}, f, ensure_ascii=False, indent=1)
    return manifest


def run_battle(snap_dir, out_dir, seeds, cfg=None):
    os.makedirs(out_dir, exist_ok=True)
    cmd = ["dotnet", DLL, "--snapshots", snap_dir, "--config", cfg or CFG, "--out", out_dir,
           "--seeds", ",".join(str(s) for s in seeds)]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        raise RuntimeError("battle runner failed: " + r.stderr[-800:] + r.stdout[-400:])
    return r.stdout


def load_battle_rows(out_dir):
    rows = []
    for fn in sorted(os.listdir(out_dir)):
        if not fn.endswith(".json"):
            continue
        with open(os.path.join(out_dir, fn), encoding="utf-8") as f:
            d = json.load(f)
        sm = d.get("summary") or {}
        rows.append({
            "snap": d.get("snap"), "seed": d.get("seed"), "scheme": d.get("scheme"),
            "validate_errors": len(d.get("validateErrors") or []),
            "validate_first": ";".join((d.get("validateErrors") or [])[:3]),
            "error": d.get("error", ""),
            "outcome": sm.get("outcome"), "ending": sm.get("ending"),
            "fountain_hp": sm.get("fountainHp"), "fountain_hp_max": sm.get("fountainHpMax"),
            "fountain_damage": sm.get("fountainDamageTaken"),
            "fountain_destroyed": sm.get("fountainDestroyed"),
            "duration": sm.get("durationSeconds"), "dawn": sm.get("dawnSeconds"),
            "buildings_total": sm.get("buildingsTotal"),
            "buildings_destroyed": sm.get("buildingsDestroyed"),
            "building_loss_rate": sm.get("buildingLossRate"),
            "residences_total": sm.get("residencesTotal"),
            "residences_destroyed": sm.get("residencesDestroyed"),
            "shops_total": sm.get("shopsTotal"), "shops_destroyed": sm.get("shopsDestroyed"),
            "residents_total": sm.get("residentsTotal"),
            "reachable_residents": sm.get("reachableResidents"),
            "stranded_residents": sm.get("strandedResidents"),
            "rescued": sm.get("rescued"), "rescue_ratio": sm.get("rescueRatio"),
            "dissipated": sm.get("dissipated"), "dissipation_ratio": sm.get("dissipationRatio"),
            "max_attackers_on_one": sm.get("maxAttackersOnOneBuilding"),
            "max_simultaneous": sm.get("maxSimultaneousAttackers"),
            "attacks_landed": sm.get("attacksLanded"), "damage_dealt": sm.get("damageDealt"),
            "blocked_houses": sm.get("blockedHouses"),
            "conservation_ok": sm.get("conservationOk"),
            "raw_outcome": sm.get("rawOutcome"),
            "first_hit_seconds": sm.get("firstHitSeconds"),
            "first_fountain_hit_seconds": sm.get("firstFountainHitSeconds"),
            "per_category": sm.get("perCategory"),
            "per_wave": sm.get("perWave"),
            "run_ms": d.get("runMs"),
            "has_heart": d.get("hasHeartOfSea"), "playthrough": d.get("playthrough"),
        })
    return rows
