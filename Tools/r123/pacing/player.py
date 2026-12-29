# -*- coding: utf-8 -*-
"""Manual-economy player model with real UI step-chain costs on the pacing simulator.

Time model: 1 real second == 1 game second (speed 1x). UI chains consume real seconds;
the engine keeps ticking while the player is busy. Decisions happen on a real-time grid
of `interval` seconds if the player is free.
"""
import heapq
import math
import random

from econlab import fountain_zone as fz
from econlab.maps import LAND, SHALLOW, SEA, ROCK

EPS = 1e-9

# ---- UI timing (measured CSVs: R12.2.2-B1 06/06b; assumed human constants marked) ----
UI = {
    # measured means from 06_UI操作耗时分析.csv (large n) / 06b probe CSV corroborates
    "catalog_open": 0.5192,
    "nav_tab": 0.3611,
    "card_select": 0.5197,
    "preview": 0.3642,
    "confirm": 0.5695,
    "camera_pan": 0.3420,
    "road_drag": 0.7223,
    "crop_switch": 0.6663,
    "move": 1.5129,       # 06b
    "demolish": 1.4927,   # 06b
    # assumed human constants not present in telemetry (documented in README)
    "icon_scan": 0.35,
    "icon_tap": 0.20,
    "overlap_retry": 1.20,
    "casual_overlap_retry": 1.50,
    "preview_fail_rate": 21.0 / 443.0,  # measured ui_preview fail_rate 4.74%
}
STATUS_CHAIN = UI["camera_pan"] + UI["icon_scan"] + UI["icon_tap"]  # 0.892
CHAINS = {
    "place": [("ui_catalog_open", UI["catalog_open"]), ("ui_navigation_tab", UI["nav_tab"]),
              ("ui_card_select", UI["card_select"]), ("ui_camera_pan", UI["camera_pan"]),
              ("ui_preview", UI["preview"]), ("ui_confirm", UI["confirm"])],
    "road": [("ui_camera_pan", UI["camera_pan"]), ("ui_preview", UI["preview"]),
             ("road_path_drag", UI["road_drag"]), ("ui_confirm", UI["confirm"])],
    "advance": [("status_find", STATUS_CHAIN)],
    "collect": [("status_find", STATUS_CHAIN)],
    "restock": [("status_find", STATUS_CHAIN)],
    "harvest": [("status_find", STATUS_CHAIN)],
    "plant": [("status_find", STATUS_CHAIN), ("crop_switch", UI["crop_switch"])],
    "move": [("move", UI["move"])],
    "demolish": [("demolish", UI["demolish"])],
}

ROWS = [24, 34, 44, 64, 74]
COLS = [17, 33, 47, 63]
XBANDS = [(19, 32), (35, 46), (49, 66)]


def _rect_cells(x, y, w, h):
    for yy in range(y, y + h):
        for xx in range(x, x + w):
            yield xx, yy


class RoadGrid:
    """Planned 2x2 road-anchor lattice around the fountain plaza."""

    def __init__(self, game_map):
        self.w = game_map.w
        self.h = game_map.h
        self.cells = game_map.cells
        axs = list(range(17, 67, 2))
        anchors = set()
        for ry in ROWS:
            for ax in axs:
                anchors.add((ax, ry))
        for cx in COLS:
            for ay in range(0, 78, 2):
                anchors.add((cx, ay))
        self.anchors = sorted(anchors)
        self.valid = set()
        self.root_seed = set()
        for a in self.anchors:
            if self._terrain_ok(a[0], a[1]):
                self.valid.add(a)
            if any(fz.is_plaza_cell(x, y) or fz.is_adjacent_to_plaza(x, y)
                   for x, y in _rect_cells(a[0], a[1], 2, 2)):
                self.root_seed.add(a)
        self.adj = {}
        for a in self.valid:
            nbs = []
            for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                b = (a[0] + dx, a[1] + dy)
                if b in self.valid:
                    nbs.append(b)
            self.adj[a] = nbs
        self.candidates = {}
        self.anchor_cells = set()
        for a in self.valid:
            for x, y in _rect_cells(a[0], a[1], 2, 2):
                self.anchor_cells.add(y * self.w + x)

    def _terrain_ok(self, ax, ay):
        W, H = self.w, self.h
        if ax < 0 or ay < 0 or ax + 2 > W or ay + 2 > H:
            return False
        for xx, yy in _rect_cells(ax, ay, 2, 2):
            if self.cells[yy * W + xx] != LAND:
                return False
            if fz.is_plaza_cell(xx, yy):
                return False
        return True

    def candidate_lots(self, bid, d):
        key = (d["w"], d["h"], bid == "stilt_house")
        if key in self.candidates:
            return self.candidates[key]
        w, h = d["w"], d["h"]
        shallow_ok = bool(d.get("shallow_ok"))
        out = []
        W, H = self.w, self.h
        bands = XBANDS[-1:] if h <= 4 else XBANDS
        for ry in ROWS:
            y = ry - h
            if y < 0:
                continue
            for x0, x1 in bands:
                for x in range(x0, x1 - w + 2):
                    ok = True
                    for xx, yy in _rect_cells(x, y, w, h):
                        if xx < 0 or yy < 0 or xx >= W or yy >= H:
                            ok = False
                            break
                        if yy * W + xx in self.anchor_cells:
                            ok = False
                            break
                        c = self.cells[yy * W + xx]
                        if c == ROCK or fz.is_plaza_cell(xx, yy):
                            ok = False
                            break
                        if shallow_ok:
                            if c == SEA:
                                ok = False
                                break
                        elif c != LAND:
                            ok = False
                            break
                    if ok:
                        out.append((x, y, ry))
        self.candidates[key] = out
        return out

    def built_state(self, sim):
        W = sim.w
        ra = sim.road_at
        root = sim.root_set
        built = set()
        accessible = set()
        for a in self.valid:
            ax, ay = a
            i0 = ay * W + ax
            if ra[i0] >= 0:
                built.add(a)
                cells = [i0, i0 + 1, i0 + W, i0 + W + 1]
                if any(ra[i] >= 0 and i in root for i in cells):
                    accessible.add(a)
        return built, accessible

    def distances(self, sim):
        built, accessible = self.built_state(sim)
        dist = {}
        parent = {}
        heap = []
        for a in self.valid:
            if a in built and a in accessible:
                dist[a] = 0
                parent[a] = None
                heapq.heappush(heap, (0, a))
            elif a not in built and a in self.root_seed and sim.can_place("road", a[0], a[1]):
                dist[a] = 1
                parent[a] = None
                heapq.heappush(heap, (1, a))
        while heap:
            dcur, a = heapq.heappop(heap)
            if dcur != dist.get(a):
                continue
            for b in self.adj.get(a, ()):
                if b not in built and not sim.can_place("road", b[0], b[1]):
                    continue
                wgt = 0 if b in built else 1
                nd = dcur + wgt
                if nd < dist.get(b, 10 ** 9):
                    dist[b] = nd
                    parent[b] = a
                    heapq.heappush(heap, (nd, b))
        return dist, parent, built

    def path_for(self, target, parent, built):
        path = []
        cur = target
        guard = 0
        while cur is not None and guard < 400:
            guard += 1
            if cur not in built:
                path.append(cur)
            cur = parent.get(cur)
        path.reverse()
        return path


class Player:
    def __init__(self, sim, game_map, strategy, interval, seed, config=None, script=None):
        self.sim = sim
        self.map = game_map
        self.strategy = strategy
        self.interval = int(interval)
        self.seed = int(seed)
        self.rng = random.Random((hash(strategy) & 0xffff) ^ (seed * 7919) ^ (self.interval * 104729))
        self.road = RoadGrid(game_map)
        self.pending_plan = None
        self.scheduled = None
        self.busy_until = 0.0
        self.decisions = 0
        self.skipped = 0
        self.skips_inattention = 0
        self.waits = 0
        self.busy_seconds = 0.0
        self.real_seconds = 0.0
        self.attempts = {}
        self.success = {}
        self.rejects = {}
        self.chain_time = {}
        self.step_time = {}
        self.step_count = {}
        self.exceptions = 0
        self.preview_retries = 0
        self.overlap_retries = 0
        self.pending_plan_builds = 0
        self.daily_player = []
        self._day_acc = self._new_day_acc()
        self._cfg = config or {}
        self.build_events = []
        self.script = list(script) if script is not None else None
        self.script_idx = 0
        self.script_mismatch = 0
        self.income_thresholds = {k: None for k in (1, 100, 500, 1000, 3000, 5000)}

    def _new_day_acc(self):
        return {"actions": 0, "busy_s": 0.0, "skipped": 0, "decisions": 0, "exceptions": 0}

    # ---------- action chains ----------
    def _chain_cost(self, act_type, t):
        steps = list(CHAINS[act_type])
        extra = []
        casual = self.strategy == "casual_low_frequency"
        if act_type in ("advance", "collect", "restock", "harvest"):
            p = 0.10 if casual else 0.06
            if self.rng.random() < p:
                d = UI["casual_overlap_retry"] if casual else UI["overlap_retry"]
                extra.append(("overlap_retry", d))
                self.overlap_retries += 1
        if act_type in ("place", "road"):
            if self.rng.random() < UI["preview_fail_rate"]:
                extra.append(("preview_retry", UI["preview"]))
                self.preview_retries += 1
        allsteps = steps + extra
        cost = sum(s[1] for s in allsteps)
        return cost, allsteps

    def _start_action(self, act, t):
        act_type = act["type"]
        cost, steps = self._chain_cost(act_type, t)
        exec_tick = int(math.ceil(t + cost - 1e-9))
        self.busy_until = t + cost
        self.busy_seconds += cost
        self._day_acc["busy_s"] += cost
        self.attempts[act_type] = self.attempts.get(act_type, 0) + 1
        self._day_acc["actions"] += 1
        self.chain_time[act_type] = self.chain_time.get(act_type, 0.0) + cost
        for name, sec in steps:
            self.step_time[name] = self.step_time.get(name, 0.0) + sec
            self.step_count[name] = self.step_count.get(name, 0) + 1
        if len(steps) > len(CHAINS[act_type]):
            self.exceptions += 1
            self._day_acc["exceptions"] += 1
        self.scheduled = {"exec_tick": exec_tick, "act": act, "cost": cost, "start": t}

    def _execute_scheduled(self):
        sch = self.scheduled
        self.scheduled = None
        act = sch["act"]
        sim = self.sim
        typ = act["type"]
        res = None
        if typ == "place":
            b = sim.place(act["bid"], act["x"], act["y"], crop=act.get("crop"))
            res = {"ok": b is not None, "uid": b.uid if b else None}
            if b is None:
                if self.pending_plan is not None:
                    self.pending_plan = None
            else:
                if self.pending_plan is not None:
                    self.pending_plan = None
                self.pending_plan_builds += 1
                self.build_events.append({"kind": "place", "bid": act["bid"], "x": act["x"], "y": act["y"]})
                if self.script is not None and self.script_idx < len(self.script):
                    ev = self.script[self.script_idx]
                    if ev["kind"] == "place" and ev["bid"] == act["bid"] and ev["x"] == act["x"] and ev["y"] == act["y"]:
                        self.script_idx += 1
        elif typ == "road":
            b = sim.place("road", act["x"], act["y"], quiet=True)
            res = {"ok": b is not None}
            if b is None:
                self.pending_plan = None
            else:
                self.build_events.append({"kind": "road", "x": act["x"], "y": act["y"]})
                if self.script is not None and self.script_idx < len(self.script):
                    ev = self.script[self.script_idx]
                    if ev["kind"] == "road" and ev["x"] == act["x"] and ev["y"] == act["y"]:
                        self.script_idx += 1
                if self.pending_plan is not None and self.pending_plan["path"]:
                    if self.pending_plan["path"][0] == (act["x"], act["y"]):
                        self.pending_plan["path"].pop(0)
        elif typ == "advance":
            res = sim.advance_stage(act["uid"])
        elif typ == "collect":
            res = sim.collect(act["uid"])
        elif typ == "restock":
            res = sim.restock(act["uid"])
        elif typ == "harvest":
            res = sim.harvest(act["uid"])
        elif typ == "plant":
            res = sim.plant(act["uid"], act.get("crop"))
        elif typ == "move":
            ok = sim.move(act["uid"], act["x"], act["y"])
            res = {"ok": ok}
        elif typ == "demolish":
            refund = sim.demolish(act["uid"])
            res = {"ok": True, "refund": refund}
        else:
            raise ValueError("unknown action " + typ)
        if res and res.get("ok"):
            self.success[typ] = self.success.get(typ, 0) + 1
        else:
            code = (res or {}).get("code") or "fail"
            key = typ + ":" + str(code)
            self.rejects[key] = self.rejects.get(key, 0) + 1
        return res

    # ---------- action selection helpers ----------
    def _manual_lists(self):
        sim = self.sim
        sim.ensure_computed()
        t = sim.t
        day_sec = float(sim.rules["day_seconds"])
        rem_day = day_sec - (t % day_sec)
        open_max = float(sim.manual_rules.get("shop_open_max_sec", 30.0))
        can_restock_now = rem_day > open_max + 3.0  # max chain incl. overlap retry (<=3s) avoids day-crossing lot
        out = {"collect_res": [], "collect_shop": [], "advance_res": [], "advance_shop": [],
               "harvest": [], "plant": [], "restock": []}
        for b in sim.buildings:
            cat = b.d["cat"]
            if cat == "residence":
                if b.state == 1 and b.income_ready:
                    out["collect_res"].append(b)
                elif b.state == 0 and b.build_stage < (b.build_stages or sim.manual_stages_for(b.bid, b.w * b.h)) and t + EPS >= b.stage_until:
                    out["advance_res"].append(b)
            elif cat == "commerce" and not b.is_road:
                if b.state == 0 and b.build_stage < (b.build_stages or sim.manual_stages_for(b.bid, b.w * b.h)) and t + EPS >= b.stage_until:
                    out["advance_shop"].append(b)
                elif b.state == 1:
                    if b.shop_phase == 2:
                        out["collect_shop"].append(b)
                    elif (b.shop_phase == 0 and can_restock_now and t + EPS >= b.down_until
                          and sim.stock + EPS >= sim.manual_restock_for(b.bid)):
                        out["restock"].append(b)
            elif b.bid == "farm" and b.state == 1:
                if b.crop_phase == 2 and sim.stock + b.b["yield"] <= sim.cap + EPS:
                    out["harvest"].append(b)
                elif b.crop_phase == 0:
                    out["plant"].append(b)
        out["collect_res"].sort(key=lambda b: -b.pending_income)
        out["collect_shop"].sort(key=lambda b: -b.pending_income)
        out["restock"].sort(key=lambda b: -b.b.get("sales_ps", 0.0))
        for k in ("advance_res", "advance_shop", "harvest", "plant"):
            out[k].sort(key=lambda b: b.uid)
        return out

    def _act(self, act_type, **kw):
        d = {"type": act_type}
        d.update(kw)
        return d

    def _first(self, lst, typ):
        if lst:
            return self._act(typ, uid=lst[0].uid)
        return None

    def _plan_build(self, bid_list, t, max_new_roads=None):
        sim = self.sim
        sim.ensure_computed()
        dist, parent, built = self.road.distances(sim)
        by_row = {}
        for a in self.road.valid:
            by_row.setdefault(a[1], []).append(a)
        for bid in bid_list:
            d = sim.by_id.get(bid)
            if d is None or d.get("gift") or not sim.unlocked(bid):
                continue
            cost = sim.unit_cost(bid)
            if cost is None:
                continue
            w, h = d["w"], d["h"]
            lot_cands = self.road.candidate_lots(bid, d)
            best = None
            for (x, y, ry) in lot_cands:
                if not sim.can_place(bid, x, y):
                    continue
                cand_anchors = [a for a in by_row.get(ry, ())
                                if a[0] + 1 >= x and a[0] <= x + w - 1]
                if not cand_anchors:
                    continue
                best_a = None
                best_cost = 10 ** 9
                for a in cand_anchors:
                    c = dist.get(a)
                    if c is None:
                        continue
                    if c < best_cost or (c == best_cost and best_a is not None and self.rng.random() < 0.5):
                        best_cost = c
                        best_a = a
                if best_a is None or (max_new_roads is not None and best_cost > max_new_roads):
                    continue
                total = cost + 5.0 * best_cost
                if sim.funds + EPS < total:
                    continue
                cx, cy = x + w / 2.0, y + h / 2.0
                d_f = math.hypot(cx - 31.0, cy - 56.0)
                score = best_cost * 1.0 + (d_f / 80.0) + self.rng.random() * 0.9
                if best is None or score < best[0]:
                    path = self.road.path_for(best_a, parent, built)
                    best = (score, {"bid": bid, "x": x, "y": y, "path": path,
                                    "total": total, "cost": cost, "anchor": best_a})
            if best is not None:
                return best[1]
        return None

    def _choose_build(self, t):
        sim = self.sim
        if self.script is not None:
            while self.script_idx < len(self.script):
                ev = self.script[self.script_idx]
                if ev["kind"] == "road":
                    ax, ay = ev["x"], ev["y"]
                    if sim.can_place("road", ax, ay):
                        if sim.funds + EPS < 5.0:
                            return None
                        return self._act("road", x=ax, y=ay)
                    self.script_mismatch += 1
                    self.script_idx += 1
                    continue
                bid = ev["bid"]
                if not sim.unlocked(bid):
                    return None
                cost = sim.unit_cost(bid)
                if cost is None:
                    return None
                if sim.funds + EPS < cost:
                    return None
                if sim.can_place(bid, ev["x"], ev["y"]):
                    return self._act("place", bid=bid, x=ev["x"], y=ev["y"])
                self.script_mismatch += 1
                self.script_idx += 1
            return None
        if self.pending_plan is not None:
            plan = self.pending_plan
            if plan["path"]:
                ax, ay = plan["path"][0]
                if sim.funds + EPS < 5.0 or not sim.can_place("road", ax, ay):
                    if not sim.can_place("road", ax, ay):
                        self.pending_plan = None
                    return None
                return self._act("road", x=ax, y=ay)
            bid = plan["bid"]
            if sim.can_place(bid, plan["x"], plan["y"]) and sim.funds + EPS >= sim.unit_cost(bid):
                return self._act("place", bid=bid, x=plan["x"], y=plan["y"])
            self.pending_plan = None
            return None
        bids = self._build_priority()
        if not bids:
            return None
        max_new = 2 if self.strategy == "casual_low_frequency" else None
        plan = self._plan_build(bids, t, max_new_roads=max_new)
        if plan is None:
            return None
        self.pending_plan = plan
        if plan["path"]:
            ax, ay = plan["path"][0]
            return self._act("road", x=ax, y=ay)
        return self._act("place", bid=plan["bid"], x=plan["x"], y=plan["y"])

    def _build_priority(self):
        sim = self.sim
        blds = sim.buildings
        res = [b for b in blds if b.d["cat"] == "residence"]
        shops = [b for b in blds if b.d["cat"] == "commerce" and not b.is_road]
        farms = [b for b in blds if b.bid == "farm"]
        pop = sum(b.b.get("pop", 0) for b in sim.active_res)
        # unlocked order helpers
        def unlocked(bid):
            return sim.unlocked(bid)

        res_candidates = ["garden_cabin", "harbor_hut", "stone_house", "courtyard_house",
                          "stilt_house", "villa", "row_house", "apartment"]
        shop_candidates = ["stall", "bakery", "grocery", "fish_shop", "flower_shop",
                           "cafe", "pottery_shop", "coastal_restaurant"]
        if self.strategy == "residence_first":
            if len(farms) == 0 and len(res) >= 1 and sim.stock < 90:
                return ["farm"]
            if len(farms) < max(1, int(math.ceil(pop / 60.0))) and len(res) >= 1 and sim.stock < 120:
                return ["farm"]
            return [b for b in res_candidates if unlocked(b)] + ["farm"]
        if self.strategy == "commerce_first":
            if len(res) == 0:
                return ["garden_cabin", "harbor_hut"]
            if (len(farms) == 0 and sim.stock < 90) or (len(farms) < int(math.ceil(len(shops) / 2.0)) and sim.stock < 100):
                return ["farm"]
            if len(res) <= len(shops):
                return ["garden_cabin", "harbor_hut", "stone_house", "stilt_house", "courtyard_house",
                        "villa", "row_house", "apartment"]
            return [b for b in shop_candidates if unlocked(b)] + \
                   [b for b in res_candidates if unlocked(b)] + ["farm"]
        if self.strategy == "balanced":
            if len(res) == 0:
                return ["garden_cabin", "harbor_hut"]
            if len(shops) == 0:
                return ["stall", "bakery", "grocery"]
            if len(farms) == 0:
                return ["farm"]
            ratios = {"res": len(res) / 2.0, "shop": float(len(shops)), "farm": float(len(farms))}
            cat = min(ratios, key=lambda k: ratios[k])
            if cat == "res":
                return [b for b in res_candidates if unlocked(b)]
            if cat == "shop":
                return [b for b in shop_candidates if unlocked(b)] + ["farm"]
            return ["farm"]
        # casual_low_frequency: cheap simple expansion
        if len(res) == 0:
            return ["harbor_hut", "garden_cabin"]
        if len(farms) == 0 and len(res) >= 2 and sim.stock < 100:
            return ["farm"]
        cheapest = ["harbor_hut", "farm", "stall", "garden_cabin", "stone_house",
                    "bakery", "grocery", "stilt_house", "courtyard_house",
                    "fish_shop", "flower_shop", "cafe", "villa", "row_house",
                    "pottery_shop", "coastal_restaurant", "apartment"]
        return [b for b in cheapest if unlocked(b)]

    # ---------- policy ----------
    def _decide(self, t):
        self.decisions += 1
        self._day_acc["decisions"] += 1
        L = self._manual_lists()
        strat = self.strategy
        if strat == "casual_low_frequency":
            if self.rng.random() < 0.35:
                self.skipped += 1
                self.skips_inattention += 1
                self._day_acc["skipped"] += 1
                return None
        if self.script is not None:
            act = self._choose_build(t)
            if act is not None:
                return act
        order = []
        if strat == "residence_first":
            order = [("advance_res", "advance"), ("collect_res", "collect"), ("__build__", None),
                     ("advance_shop", "advance"), ("collect_shop", "collect"),
                     ("harvest", "harvest"), ("restock", "restock"), ("plant", "plant")]
        elif strat == "commerce_first":
            order = [("collect_shop", "collect"), ("restock", "restock"), ("advance_shop", "advance"),
                     ("harvest", "harvest"), ("plant", "plant"),
                     ("collect_res", "collect"), ("advance_res", "advance"), ("__build__", None)]
        elif strat == "balanced":
            order = [("collect_shop", "collect"), ("collect_res", "collect"),
                     ("advance_res", "advance"), ("advance_shop", "advance"),
                     ("harvest", "harvest"), ("restock", "restock"), ("plant", "plant"),
                     ("__build__", None)]
        else:  # casual
            order = [("collect_res", "collect"), ("collect_shop", "collect"), ("harvest", "harvest"),
                     ("advance_res", "advance"), ("advance_shop", "advance"),
                     ("restock", "restock"), ("plant", "plant"), ("__build__", None)]
        for key, typ in order:
            if key == "__build__":
                if self.script is None:
                    act = self._choose_build(t)
                    if act is not None:
                        return act
                continue
            if L[key]:
                act = self._first(L[key], typ)
                if typ == "plant":
                    act["crop"] = "wheat"
                return act
        self.waits += 1
        return None

    # ---------- main loop ----------
    def run(self):
        sim = self.sim
        total_t = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        self.real_seconds = 0.0
        while sim.t < total_t:
            t = sim.t
            if self.scheduled is not None and self.scheduled["exec_tick"] == t:
                self._execute_scheduled()
            if t % self.interval == 0 and self.scheduled is None:
                act = self._decide(t)
                if act is not None:
                    self._start_action(act, t)
            sim._tick(None)
            self.real_seconds += 1.0
            inc_now = sim.flow["income_res"] + sim.flow["income_shop"]
            for thr in self.income_thresholds:
                if self.income_thresholds[thr] is None and inc_now + 1e-9 >= thr:
                    self.income_thresholds[thr] = self.real_seconds
            if sim.daily and len(sim.daily) > len(self.daily_player):
                row = sim.daily[-1]
                self.daily_player.append({
                    "day": row["day"], "funds": row["funds"],
                    "gross_income": row["gross_income"], "gross_res": row["gross_res"],
                    "gross_shop": row["gross_shop"], "spend": row["spend"],
                    "pop": row["pop"], "stock": row["stock"],
                    "building_count": row["building_count"],
                    "actions": self._day_acc["actions"],
                    "busy_s": self._day_acc["busy_s"],
                    "skipped": self._day_acc["skipped"],
                    "decisions": self._day_acc["decisions"],
                    "exceptions": self._day_acc["exceptions"],
                    "pending_income": sum(b.pending_income for b in sim.buildings if b.state == 1),
                    "ready_count": sum(1 for b in sim.buildings if (b.d["cat"] == "residence" and b.income_ready) or (b.d["cat"] == "commerce" and b.shop_phase == 2)),
                    "shop_open": sum(1 for b in sim.buildings if b.d["cat"] == "commerce" and b.shop_phase == 1),
                    "construction": sum(1 for b in sim.buildings if b.state == 0 and not b.is_road),
                    "real_time_s": sim.t,
                })
                self._day_acc = self._new_day_acc()
        sim._finish_dummy = None
        summary = sim.finish_game()
        return summary
