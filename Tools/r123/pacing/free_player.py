# -*- coding: utf-8 -*-
"""R12.3.5 free-expansion manual-economy player model.

Differences from R12.3.4 player.py:
- Free road/lot search on the whole map (no fixed row/col lattice, no script reuse).
- Decision clock: next decision = max(action free tick, last decision + interval);
  action execution time is not charged again as decision waiting.
- New casual_planning behaviour: batch collects, build-first when funds allow,
  restock only when a shop is empty/needing goods.
- Stall reasons for every non-expansion segment, action logs and duplicate tracking.
"""
import heapq
import math
import zlib
import random

from econlab import fountain_zone as fz
from econlab.maps import LAND, SHALLOW, SEA, ROCK
from player import UI, CHAINS, STATUS_CHAIN

EPS = 1e-9
PLACE_COST = sum(s[1] for s in CHAINS["place"])
ROAD_COST = sum(s[1] for s in CHAINS["road"])
COLLECT_COST = sum(s[1] for s in CHAINS["collect"])
ADVANCE_COST = sum(s[1] for s in CHAINS["advance"])
RESTOCK_COST = sum(s[1] for s in CHAINS["restock"])
HARVEST_COST = sum(s[1] for s in CHAINS["harvest"])
PLANT_COST = sum(s[1] for s in CHAINS["plant"])
STATUS_COST = STATUS_CHAIN

ROAD_ANCHOR_X_MOD = 1
ROAD_ANCHOR_Y_MOD = 0


def _cell_mask(x, y, w, h, W):
    m = 0
    row = (1 << w) - 1
    for yy in range(y, y + h):
        m |= row << (yy * W + x)
    return m


class RoadNetwork:
    """Map-wide canonical 2x2 road-anchor graph and building lot cache."""

    def __init__(self, game_map):
        self.map = game_map
        self.W, self.H = game_map.w, game_map.h
        W, H, cells = self.W, self.H, game_map.cells
        self.anchor_xy = []
        self.anchor_idx = {}
        self.anchor_mask = []
        self.anchor_root = []
        self.anchor_cells = []
        for ay in range(ROAD_ANCHOR_Y_MOD, H - 1, 2):
            for ax in range(ROAD_ANCHOR_X_MOD, W - 1, 2):
                cs = (ay * W + ax, ay * W + ax + 1, (ay + 1) * W + ax, (ay + 1) * W + ax + 1)
                ok = True
                root = False
                for i in cs:
                    x, y = i % W, i // W
                    if cells[i] != LAND or fz.is_plaza_cell(x, y):
                        ok = False
                        break
                    if fz.is_adjacent_to_plaza(x, y):
                        root = True
                if not ok:
                    continue
                ai = len(self.anchor_xy)
                self.anchor_xy.append((ax, ay))
                self.anchor_idx[(ax, ay)] = ai
                self.anchor_mask.append(_cell_mask(ax, ay, 2, 2, W))
                self.anchor_root.append(root)
                self.anchor_cells.append(cs)
        self.root_seeds = [i for i, r in enumerate(self.anchor_root) if r]
        self.adj = [[] for _ in self.anchor_xy]
        for i, (ax, ay) in enumerate(self.anchor_xy):
            for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                j = self.anchor_idx.get((ax + dx, ay + dy))
                if j is not None:
                    self.adj[i].append(j)
        self.lots_cache = {}

    def lots(self, bid, d):
        w, h = d["w"], d["h"]
        shallow_ok = bool(d.get("shallow_ok"))
        fishery = bid == "fishery"
        key = (w, h, shallow_ok, fishery)
        if key in self.lots_cache:
            return self.lots_cache[key]
        W, H, cells = self.W, self.H, self.map.cells
        anchor_idx = self.anchor_idx
        anchor_mask = self.anchor_mask
        out = []
        for y in range(0, H - h + 1):
            for x in range(0, W - w + 1):
                ok = True
                for yy in range(y, y + h):
                    base = yy * W
                    for xx in range(x, x + w):
                        c = cells[base + xx]
                        if c == ROCK or fz.is_plaza_cell(xx, yy):
                            ok = False
                            break
                        if fishery:
                            pass
                        elif shallow_ok:
                            if c == SEA:
                                ok = False
                                break
                        elif c != LAND:
                            ok = False
                            break
                    if not ok:
                        break
                if not ok:
                    continue
                mask = _cell_mask(x, y, w, h, W)
                adj = set()
                for ax in range(x - 1, x + w):
                    if (ax & 1) == ROAD_ANCHOR_X_MOD:
                        for ay in (y - 2, y + h):
                            ai = anchor_idx.get((ax, ay))
                            if ai is not None and not (anchor_mask[ai] & mask):
                                adj.add(ai)
                for ay in range(y - 1, y + h):
                    if (ay & 1) == ROAD_ANCHOR_Y_MOD:
                        for ax in (x - 2, x + w):
                            ai = anchor_idx.get((ax, ay))
                            if ai is not None and not (anchor_mask[ai] & mask):
                                adj.add(ai)
                if not adj:
                    continue
                dc = abs(x + w / 2.0 - 31.0) + abs(y + h / 2.0 - 56.0)
                out.append((dc, x, y, mask, tuple(sorted(adj))))
        out.sort(key=lambda r: (r[0], r[2], r[1]))
        self.lots_cache[key] = out
        return out

    def snapshot(self, sim):
        W = self.W
        blocked = 0
        built_root = set()
        for b in sim.buildings:
            if b.is_road:
                ai = self.anchor_idx.get((b.x, b.y))
                if ai is not None:
                    # road cells block lots even when accessible
                    blocked |= self.anchor_mask[ai]
                    if b.accessible:
                        built_root.add(ai)
                else:
                    blocked |= _cell_mask(b.x, b.y, b.w, b.h, W)
            else:
                blocked |= _cell_mask(b.x, b.y, b.w, b.h, W)
        free = [False] * len(self.anchor_xy)
        for i, m in enumerate(self.anchor_mask):
            if i not in built_root and not (m & blocked):
                free[i] = True
        return blocked, built_root, free

    def distances(self, sim):
        blocked, built_root, free = self.snapshot(sim)
        dist = {}
        parent = {}
        heap = []
        for i in built_root:
            dist[i] = 0
            parent[i] = None
            heapq.heappush(heap, (0, i))
        for i in self.root_seeds:
            if free[i] and i not in dist:
                dist[i] = 1
                parent[i] = None
                heapq.heappush(heap, (1, i))
        adj = self.adj
        while heap:
            dcur, i = heapq.heappop(heap)
            if dcur != dist.get(i):
                continue
            for j in adj[i]:
                if not free[j] or j in dist:
                    continue
                nd = dcur + 1
                dist[j] = nd
                parent[j] = i
                heapq.heappush(heap, (nd, j))
        return dist, parent, built_root, blocked

    def path_for(self, target, parent, dist):
        path = []
        cur = target
        guard = 0
        while cur is not None and guard < 500:
            guard += 1
            if dist.get(cur, 0) > 0:
                path.append(cur)
            cur = parent.get(cur)
        path.reverse()
        return path


class FreePlayer:
    def __init__(self, sim, game_map, strategy, interval, seed, config_key="A",
                 total_t=None, road=None):
        self.sim = sim
        self.map = game_map
        self.strategy = strategy
        self.interval = int(interval)
        self.seed = int(seed)
        self.config_key = config_key
        self.rng = random.Random(
            (zlib.crc32(strategy.encode("utf-8")) & 0xffff) ^ (self.seed * 7919) ^ (self.interval * 104729))
        self.road = road or RoadNetwork(game_map)
        self.run_id = "%s_%d_%s_%02d" % (config_key, self.interval, strategy, self.seed)
        self.ready_since = {}
        self._last_day = sim.day
        total_days = int(sim.rules["days"])
        day_sec = int(sim.rules["day_seconds"])
        self.total_t = int(total_t) if total_t is not None else total_days * day_sec
        self.next_decision = 0
        self.scheduled = None
        self.busy_until = 0.0
        self.pending_plan = None
        self.version = 0
        self.plan_cache = (0, None, None, None)
        self.decisions = 0
        self.waits = 0
        self.skipped = 0
        self.exceptions = 0
        self.attempts = {}
        self.success = {}
        self.rejects = {}
        self.chain_time = {}
        self.step_time = {}
        self.step_count = {}
        self.preview_retries = 0
        self.overlap_retries = 0
        self.pending_plan_builds = 0
        self.action_log = []
        self.action_seq = 0
        self.build_events = []
        self.complete_events = []
        self.busy_intervals = []
        self.skips_inattention = 0
        self.stall_segments = []
        self.seg_reason = None
        self.seg_start = None
        self.seg_funds = None
        self.seg_min_cost = None
        self.seg_meta = {}
        self.last_expansion_t = 0
        self.streak_reasons = {}
        self.day_snaps = []
        self._last_daily_len = 0
        self._last_blocked = None
        self._last_res_blocked_loss = 0.0
        self._last_res_blocked_sec = 0.0
        self._last_res_accum = 0
        self._stall_events = []
        self._build_cache_reason = None

    # ---------- helpers ----------
    def _invalidate(self):
        self.version += 1

    def _active_plan(self):
        return self.sim.manual_rules

    def _lot_adjacent_build_cell(self, plan):
        return plan

    def _manual_lists(self):
        sim = self.sim
        sim.ensure_computed()
        t = sim.t
        remaining = self.total_t - t
        out = {"collect_res": [], "collect_shop": [], "advance_res": [], "advance_shop": [],
               "harvest": [], "plant": [], "restock": []}
        ready_now = set()
        for b in sim.buildings:
            cat = b.d["cat"]
            if cat == "residence":
                stages = b.build_stages or sim.manual_stages_for(b.bid, b.w * b.h)
                if b.state == 1 and b.income_ready:
                    out["collect_res"].append(b)
                    ready_now.add(b.uid)
                    self.ready_since.setdefault(b.uid, t)
                elif b.state == 0 and b.build_stage < stages and t + EPS >= b.stage_until:
                    out["advance_res"].append(b)
            elif cat == "commerce" and not b.is_road:
                stages = b.build_stages or sim.manual_stages_for(b.bid, b.w * b.h)
                if b.state == 0 and b.build_stage < stages and t + EPS >= b.stage_until:
                    out["advance_shop"].append(b)
                elif b.state == 1:
                    if b.shop_phase == 2:
                        out["collect_shop"].append(b)
                    elif (b.shop_phase == 0 and remaining > 15.0 and t + EPS >= b.down_until
                          and sim.stock + EPS >= sim.manual_restock_for(b.bid)):
                        out["restock"].append(b)
            elif b.bid == "farm" and b.state == 1:
                if b.crop_phase == 2 and sim.stock + b.b["yield"] <= sim.cap + EPS:
                    out["harvest"].append(b)
                elif b.crop_phase == 0:
                    out["plant"].append(b)
        for uid in list(self.ready_since):
            if uid not in ready_now:
                self.ready_since.pop(uid, None)
        out["collect_res"].sort(key=lambda b: -b.pending_income)
        out["collect_shop"].sort(key=lambda b: -b.pending_income)
        out["restock"].sort(key=lambda b: (-b.b.get("sales_ps", 0.0), b.uid))
        for k in ("advance_res", "advance_shop", "harvest", "plant"):
            out[k].sort(key=lambda b: b.uid)
        return out

    def _chain_cost(self, act_type):
        steps = list(CHAINS[act_type])
        extra = []
        if act_type in ("advance", "collect", "restock", "harvest"):
            p = 0.10 if self.strategy == "casual_planning" else 0.06
            if self.rng.random() < p:
                d = UI["casual_overlap_retry"] if self.strategy == "casual_planning" else UI["overlap_retry"]
                extra.append(("overlap_retry", d))
                self.overlap_retries += 1
        if act_type in ("place", "road"):
            if self.rng.random() < UI["preview_fail_rate"]:
                extra.append(("preview_retry", UI["preview"]))
                self.preview_retries += 1
        allsteps = steps + extra
        return sum(s[1] for s in allsteps), allsteps

    def _start_action(self, act, t):
        code = act["type"]
        cost, steps = self._chain_cost(code)
        exec_tick = int(math.ceil(t + cost - 1e-9))
        self.busy_until = t + cost
        self.busy_intervals.append((t, min(t + cost, self.total_t)))
        self.attempts[code] = self.attempts.get(code, 0) + 1
        self.chain_time[code] = self.chain_time.get(code, 0.0) + cost
        for name, sec in steps:
            self.step_time[name] = self.step_time.get(name, 0.0) + sec
            self.step_count[name] = self.step_count.get(name, 0) + 1
        if len(steps) > len(CHAINS[code]):
            self.exceptions += 1
        self.scheduled = {"exec_tick": exec_tick, "act": act, "cost": cost, "start": t, "steps": steps}
        self.next_decision = max(exec_tick, t + self.interval)

    def _record_action(self, sch, ok, code, res=None, uid=None, bid=None, x=None, y=None):
        self.action_seq += 1
        sim = self.sim
        steps = sch.get("steps") or []
        step_names = [s[0] for s in steps]
        self.action_log.append({
            "action_id": "%s_%s_%s_%02d_%06d" % (self.config_key, self.interval, self.strategy_code(), self.seed, self.action_seq),
            "run_id": self.run_id, "config": self.config_key, "interval": self.interval,
            "strategy": self.strategy, "seed": self.seed,
            "seq": self.action_seq, "start_t": sch["start"], "exec_tick": sch["exec_tick"],
            "type": sch["act"]["type"], "uid": uid if uid is not None else "",
            "bid": bid or "", "x": x if x is not None else "", "y": y if y is not None else "",
            "ok": bool(ok), "code": code or "", "funds": round(sim.funds, 4), "stock": round(sim.stock, 4),
            "day": int(sch["exec_tick"] // int(sim.rules["day_seconds"])) + 1,
            "result_funds_gain": round((res or {}).get("funds_gain", 0.0), 4) if isinstance(res, dict) else "",
            "result_stock_delta": round((res or {}).get("stock_delta", 0.0), 4) if isinstance(res, dict) else "",
            "chain_seconds": round(sch["cost"], 4),
            "ui_steps": len(steps),
            "ui_drags": 1 if "road_path_drag" in step_names else 0,
            "retries": sum(1 for n in step_names if n.endswith("_retry")),
        })

    def strategy_code(self):
        return {"balanced": "bal", "residence_first": "res", "commerce_first": "com",
                "casual_planning": "cas"}.get(self.strategy, "x")

    def _execute_scheduled(self):
        sch = self.scheduled
        self.scheduled = None
        act = sch["act"]
        sim = self.sim
        typ = act["type"]
        res = None
        ok = False
        code = ""
        uid = act.get("uid")
        bid = act.get("bid")
        x, y = act.get("x"), act.get("y")
        if typ == "place":
            b = sim.place(bid, x, y, crop=act.get("crop"))
            if b is not None:
                ok = True
                uid = b.uid
                self.build_events.append({"t": sch["exec_tick"], "kind": "place", "bid": bid, "x": x, "y": y, "uid": b.uid})
                if self.pending_plan is not None:
                    self.pending_plan = None
                self.pending_plan_builds += 1
                self._invalidate()
                self._note_build_started(sch["exec_tick"])
            else:
                code = "place_fail"
                if self.pending_plan is not None:
                    self.pending_plan = None
                self._note_no_build(sch["exec_tick"], "build_action_failed")
            res = {"ok": ok, "code": code}
        elif typ == "road":
            b = sim.place("road", x, y, quiet=True)
            if b is not None:
                ok = True
                uid = b.uid
                self.build_events.append({"t": sch["exec_tick"], "kind": "road", "x": x, "y": y, "uid": b.uid})
                if self.pending_plan is not None and self.pending_plan.get("path"):
                    if self.pending_plan["path"][0] == (x, y):
                        self.pending_plan["path"].pop(0)
                self._invalidate()
                self._note_build_started(sch["exec_tick"])
            else:
                code = "road_fail"
                if self.pending_plan is not None and self.pending_plan.get("path") and self.pending_plan["path"][0] == (x, y):
                    self.pending_plan = None
                self._note_no_build(sch["exec_tick"], "build_action_failed")
            res = {"ok": ok, "code": code}
        elif typ == "advance":
            res = sim.advance_stage(uid)
            ok = bool(res and res.get("ok"))
            code = (res or {}).get("code", "")
            if ok and (res or {}).get("finished"):
                b = sim.by_uid.get(uid)
                if b is not None:
                    self.complete_events.append({"t": sch["exec_tick"], "uid": uid, "bid": b.bid, "cat": b.d["cat"]})
        elif typ == "collect":
            res = sim.collect(uid)
            ok = bool(res and res.get("ok"))
            code = (res or {}).get("code", "")
            if ok:
                self._invalidate()
        elif typ == "restock":
            res = sim.restock(uid)
            ok = bool(res and res.get("ok"))
            code = (res or {}).get("code", "")
        elif typ == "harvest":
            res = sim.harvest(uid)
            ok = bool(res and res.get("ok"))
            code = (res or {}).get("code", "")
        elif typ == "plant":
            res = sim.plant(uid, act.get("crop"))
            ok = bool(res and res.get("ok"))
            code = (res or {}).get("code", "")
        if ok:
            self.success[typ] = self.success.get(typ, 0) + 1
        else:
            key = typ + ":" + str(code or "fail")
            self.rejects[key] = self.rejects.get(key, 0) + 1
        self._record_action(sch, ok, code, res if isinstance(res, dict) else None, uid=uid, bid=bid, x=x, y=y)
        return ok

    # ---------- planning ----------
    def _build_priority(self):
        sim = self.sim
        blds = sim.buildings
        res = [b for b in blds if b.d["cat"] == "residence"]
        shops = [b for b in blds if b.d["cat"] == "commerce" and not b.is_road]
        farms = [b for b in blds if b.bid == "farm"]
        pop = sum(b.b.get("pop", 0) for b in sim.active_res)

        def unlocked(bid):
            return sim.unlocked(bid)

        res_candidates = ["garden_cabin", "harbor_hut", "stone_house", "courtyard_house",
                          "stilt_house", "villa", "row_house", "apartment"]
        shop_candidates = ["stall", "bakery", "grocery", "fish_shop", "flower_shop",
                           "cafe", "pottery_shop", "coastal_restaurant"]
        st = self.strategy
        if st == "residence_first":
            if len(farms) == 0 and len(res) >= 1 and sim.stock < 90:
                return ["farm"]
            if len(farms) < max(1, int(math.ceil(pop / 60.0))) and len(res) >= 1 and sim.stock < 120:
                return ["farm"]
            return [b for b in res_candidates if unlocked(b)] + ["farm"]
        if st == "commerce_first":
            if len(res) == 0:
                return ["garden_cabin", "harbor_hut"]
            if (len(farms) == 0 and sim.stock < 90) or (len(farms) < int(math.ceil(len(shops) / 2.0)) and sim.stock < 100):
                return ["farm"]
            if len(res) <= len(shops):
                return ["garden_cabin", "harbor_hut", "stone_house", "stilt_house", "courtyard_house",
                        "villa", "row_house", "apartment"]
            return [b for b in shop_candidates if unlocked(b)] + \
                   [b for b in res_candidates if unlocked(b)] + ["farm"]
        if st == "balanced":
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
        # casual_planning: supply-aware mixed expansion (residence > shops, farms for stock)
        if len(res) == 0:
            return ["harbor_hut", "garden_cabin"]
        target_farm = max(1, int(math.ceil(pop / 50.0)))
        target_shop = max(1, int(math.ceil(pop / 30.0)))
        if sim.stock < 70 and len(farms) < target_farm + 1:
            return ["farm"]
        if len(shops) == 0 and pop >= 6:
            return ["stall", "bakery"]
        if len(res) <= len(shops) * 2 + 1:
            return [b for b in res_candidates if unlocked(b)] + ["farm"]
        if len(shops) < target_shop:
            return [b for b in shop_candidates if unlocked(b)] + [b for b in res_candidates if unlocked(b)]
        if sim.stock < 120 and len(farms) < target_farm:
            return ["farm"]
        return [b for b in res_candidates if unlocked(b)] + [b for b in shop_candidates if unlocked(b)]

    def _time_horizon(self, bid, d):
        mr = self.sim.manual_rules
        if d["cat"] == "residence":
            return float(mr.get("residence_cycle_sec", 14.0)) + COLLECT_COST
        if bid == "farm":
            return 30.0 + HARVEST_COST
        if d["cat"] == "commerce":
            return min(float(mr.get("shop_open_max_sec", 30.0)), 30.0) + RESTOCK_COST + COLLECT_COST
        return 20.0

    def _plan_build(self, t):
        if self._plan_cache_version == self.version:
            return self._plan_cache_plan, self._plan_cache_reason, self._plan_cache_detail
        sim = self.sim
        sim.ensure_computed()
        bids = self._build_priority()
        dist, parent, built_root, blocked = self.road.distances(sim)
        funds = sim.funds
        saw_unlocked = False
        saw_affordable = False
        saw_lot = False
        saw_road_short = False
        saw_time_short = False
        best_plan = None
        for bid in bids:
            d = sim.by_id.get(bid)
            if d is None or d.get("gift") or not sim.unlocked(bid):
                continue
            cost = sim.unit_cost(bid)
            if cost is None:
                continue
            saw_unlocked = True
            if funds + EPS < cost:
                continue
            saw_affordable = True
            stages = sim.manual_stages_for(bid, d["w"] * d["h"])
            base_time = PLACE_COST + stages * ADVANCE_COST + self._time_horizon(bid, d)
            remaining = self.total_t - t
            best_for_bid = None
            for (dc, x, y, mask, adj) in self.road.lots(bid, d):
                if mask & blocked:
                    continue
                best_a = None
                best_path = None
                for ai in adj:
                    di = dist.get(ai)
                    if di is None:
                        continue
                    path = self.road.path_for(ai, parent, dist)
                    if any(self.road.anchor_mask[k] & mask for k in path):
                        continue
                    if best_path is None or len(path) < len(best_path):
                        best_path = path
                        best_a = ai
                if best_path is None:
                    continue
                saw_lot = True
                total = cost + 5.0 * len(best_path)
                if funds + EPS < total:
                    saw_road_short = True
                    continue
                need = base_time + ROAD_COST * len(best_path)
                if remaining + EPS < need:
                    saw_time_short = True
                    continue
                score = len(best_path) * 1.0 + dc / 80.0 + self.rng.random() * 0.9
                if best_for_bid is None or score < best_for_bid[0]:
                    best_for_bid = (score, {
                        "bid": bid, "x": x, "y": y,
                        "path": [self.road.anchor_xy[k] for k in best_path],
                        "total": total, "cost": cost, "blocks": len(best_path),
                    })
            if best_for_bid is not None:
                best_plan = best_for_bid[1]
                break
        reason = None
        if best_plan is None:
            if not saw_unlocked:
                reason = "all_locked"
            elif not saw_affordable:
                reason = "insufficient_funds"
            elif saw_time_short and not saw_road_short:
                reason = "time_insufficient"
            elif saw_road_short:
                reason = "road_unaffordable"
            elif not saw_lot:
                reason = "no_legal_lot"
            else:
                reason = "no_plan"
        self._plan_cache_version = self.version
        self._plan_cache_plan = best_plan
        self._plan_cache_reason = reason
        self._plan_cache_detail = {"saw_lot": saw_lot, "saw_affordable": saw_affordable}
        return best_plan, reason, self._plan_cache_detail

    # cache fields
    _plan_cache_version = -1
    _plan_cache_plan = None
    _plan_cache_reason = None
    _plan_cache_detail = None

    def _choose_build(self, t):
        sim = self.sim
        while True:
            if self.pending_plan is not None:
                plan = self.pending_plan
                if plan["path"]:
                    ax, ay = plan["path"][0]
                    if sim.funds + EPS < 5.0 or not sim.can_place("road", ax, ay):
                        self.pending_plan = None
                        self._invalidate()
                        continue
                    return {"type": "road", "x": ax, "y": ay}, None
                bid = plan["bid"]
                if sim.can_place(bid, plan["x"], plan["y"]) and sim.funds + EPS >= sim.unit_cost(bid):
                    return {"type": "place", "bid": bid, "x": plan["x"], "y": plan["y"]}, None
                self.pending_plan = None
                self._invalidate()
            plan, reason, _detail = self._plan_build(t)
            if plan is None:
                return None, reason
            if not plan["path"]:
                bid = plan["bid"]
                if not sim.can_place(bid, plan["x"], plan["y"]) or sim.funds + EPS < sim.unit_cost(bid):
                    self._plan_cache_version = -1
                    self._invalidate()
                    continue
            self.pending_plan = plan
            if plan["path"]:
                ax, ay = plan["path"][0]
                return {"type": "road", "x": ax, "y": ay}, None
            return {"type": "place", "bid": plan["bid"], "x": plan["x"], "y": plan["y"]}, None

    # ---------- stall reasoning ----------
    def _min_entry(self):
        try:
            return self.sim.min_entry_cost()
        except Exception:
            return 1e9

    def _close_segment(self, t, reason):
        if self.seg_reason is not None and self.seg_start is not None and t > self.seg_start:
            self.stall_segments.append({
                "start": self.seg_start, "end": t, "reason": self.seg_reason,
                "voluntary": self.seg_reason in ("maintenance_first", "casual_inattention_skip", "hold_cash"),
                "funds": self.seg_meta.get("funds", self.sim.funds),
                "min_cost": self.seg_meta.get("min_cost", 0.0),
                "day": int(self.seg_start // int(self.sim.rules["day_seconds"])) + 1,
            })
        self.seg_reason = reason
        if reason is not None:
            self.seg_start = t
            self.seg_meta = {"funds": round(self.sim.funds, 2), "min_cost": round(self._min_entry(), 2)}
        else:
            self.seg_start = None
            self.seg_meta = {}

    def _note_no_build(self, t, reason):
        if self.seg_reason != reason:
            self._close_segment(t, reason)

    def _note_build_started(self, t):
        self._close_segment(t, None)
        self.last_expansion_t = t

    # ---------- policy ----------
    def _decide(self, t):
        self.decisions += 1
        sim = self.sim
        strat = self.strategy
        L = self._manual_lists()
        remaining = self.total_t - t

        if strat == "casual_planning":
            if self.rng.random() < 0.08:
                self.skipped += 1
                self.skips_inattention += 1
                self._note_no_build(t, "casual_inattention_skip")
                return None
            if remaining <= 15.0:
                act = self._flush_action(L)
                if act is not None:
                    self._note_no_build(t, "maintenance_first")
                    return act
            plan, reason, _detail = self._plan_build(t)
            if plan is not None:
                act, err = self._choose_build(t)
                if act is not None:
                        return act
                self._note_no_build(t, err or "no_plan")
            else:
                self._note_no_build(t, reason or "no_plan")
            # maintenance: supply first, then construction, shops, batched residence collect
            for key, typ in (("harvest", "harvest"), ("plant", "plant"),
                             ("advance_res", "advance"), ("advance_shop", "advance"),
                             ("collect_shop", "collect"), ("restock", "restock")):
                if L[key]:
                    a = self._first(L[key], typ)
                    if typ == "plant":
                        a["crop"] = "wheat"
                    self._note_no_build(t, self.seg_reason or "maintenance_first")
                    return a
            if L["collect_res"]:
                cyc = float(sim.manual_rules.get("residence_cycle_sec", 14.0))
                pending_sum = sum(b.pending_income for b in L["collect_res"])
                accumulated = any(
                    b.b.get("income_ps", 0.0) > 0 and b.pending_income >= 1.8 * b.b["income_ps"] * cyc
                    for b in L["collect_res"])
                waited = any(t - self.ready_since.get(b.uid, t) >= cyc for b in L["collect_res"])
                batch = (len(L["collect_res"]) >= 2 or pending_sum >= 30.0 or accumulated or waited
                         or remaining < 40.0
                         or (sim.funds + EPS < self._min_entry() + 5.0 and pending_sum > 0.0))
                if batch:
                    self._note_no_build(t, self.seg_reason or "maintenance_first")
                    return self._act("collect", uid=L["collect_res"][0].uid)
            self.waits += 1
            return None

        if strat == "residence_first":
            order = [("advance_res", "advance"), ("collect_res", "collect"), ("__build__", None),
                     ("advance_shop", "advance"), ("collect_shop", "collect"),
                     ("harvest", "harvest"), ("restock", "restock"), ("plant", "plant")]
        elif strat == "commerce_first":
            order = [("collect_shop", "collect"), ("restock", "restock"), ("advance_shop", "advance"),
                     ("harvest", "harvest"), ("plant", "plant"),
                     ("collect_res", "collect"), ("advance_res", "advance"), ("__build__", None)]
        else:
            order = [("collect_shop", "collect"), ("collect_res", "collect"),
                     ("advance_res", "advance"), ("advance_shop", "advance"),
                     ("harvest", "harvest"), ("restock", "restock"), ("plant", "plant"),
                     ("__build__", None)]
        for key, typ in order:
            if key == "__build__":
                act, reason = self._choose_build(t)
                if act is not None:
                        return act
                self._note_no_build(t, reason or "no_plan")
                continue
            if L[key]:
                # collect-first policy: build affordable but postponed
                if sim.funds + EPS >= self._min_entry() + 5.0:
                    self._note_no_build(t, "maintenance_first")
                else:
                    self._note_no_build(t, "insufficient_funds")
                a = self._first(L[key], typ)
                if typ == "plant":
                    a["crop"] = "wheat"
                return a
        self.waits += 1
        return None

    def _flush_action(self, L):
        for key, typ in (("collect_res", "collect"), ("collect_shop", "collect"),
                         ("harvest", "harvest"), ("advance_res", "advance"),
                         ("advance_shop", "advance"), ("plant", "plant"), ("restock", "restock")):
            if L[key]:
                a = self._act(typ, uid=L[key][0].uid)
                if typ == "plant":
                    a["crop"] = "wheat"
                return a
        return None

    def _act(self, act_type, **kw):
        d = {"type": act_type}
        d.update(kw)
        return d

    def _first(self, lst, typ):
        if lst:
            return self._act(typ, uid=lst[0].uid)
        return None

    # ---------- main loop ----------
    def run(self):
        sim = self.sim
        total_t = self.total_t
        day_sec = int(sim.rules["day_seconds"])
        while sim.t < total_t:
            t = sim.t
            if self.scheduled is not None and self.scheduled["exec_tick"] == t:
                self._execute_scheduled()
            if self.scheduled is None and t >= self.next_decision:
                act = self._decide(t)
                if act is not None:
                    self._start_action(act, t)
                else:
                    self.next_decision = t + self.interval
            sim._tick(None)
            if len(sim.daily) > self._last_daily_len:
                self._last_daily_len = len(sim.daily)
                self._capture_day(sim.daily[-1])
            if sim.day != getattr(self, "_last_day", sim.day):
                self._last_day = sim.day
                self._invalidate()
        self._close_segment(total_t, None)
        if self.last_expansion_t < total_t:
            pass
        summary = sim.finish_game()
        return summary

    def _capture_day(self, row):
        sim = self.sim
        nonroad = [b for b in sim.buildings if not b.is_road]
        res_shops = [b for b in nonroad if b.d["cat"] in ("residence", "commerce") and b.state == 1]
        acc = sum(1 for b in res_shops if b.accessible)
        self.day_snaps.append({
            "day": row["day"],
            "nonroad_placed": len(nonroad),
            "nonroad_completed": sum(1 for b in nonroad if b.state == 1),
            "road_blocks": sum(1 for b in sim.buildings if b.is_road),
            "res_completed": sum(1 for b in nonroad if b.d["cat"] == "residence" and b.state == 1),
            "shop_completed": sum(1 for b in nonroad if b.d["cat"] == "commerce" and b.state == 1),
            "farm_completed": sum(1 for b in nonroad if b.bid == "farm" and b.state == 1),
            "accessible_rate": (acc / len(res_shops)) if res_shops else 1.0,
            "land_coverage": sum(b.w * b.h for b in nonroad) / 5073.0,
            "res_blocked_loss": float(getattr(sim, "res_blocked_loss", 0.0)),
            "res_blocked_sec": float(getattr(sim, "res_blocked_seconds", 0.0)),
            "res_accum_cycles": int(getattr(sim, "res_accum_cycles", 0)),
            "pending_end": sum(b.pending_income for b in nonroad if b.d["cat"] in ("residence", "commerce")),
        })
