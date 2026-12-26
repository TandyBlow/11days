# -*- coding: utf-8 -*-
"""Phase 5: memory system K0-K8, retention modes, operation retention tests, exploit checks."""
import copy
import io
import json
import math
import os
import sys
import time
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib import districts as D  # noqa: E402
from r1201lib.sim_ext import sim_from_config  # noqa: E402
from r120lib.baseline import EPS, INF, rect_dist  # noqa: E402
from r120lib.policies import TownStrategy, _slots  # noqa: E402

PHASE5_DIR = os.path.join(C.WORK, "phase5")

K_LABELS = {
    "K0": "无记忆",
    "K1": "建造时获得记忆（绑定建筑）",
    "K2": "组合形成获得记忆",
    "K3": "街区需求完成获得记忆",
    "K4": "持续有效运营累积记忆",
    "K5": "居民实际获得服务累积记忆",
    "K6": "类别+街区+体验独立记忆（不合并全局分）",
    "K7": "需求+运营+组合混合记忆",
    "K8": "无全局总分：具体建筑/街区事件",
}
RETENTIONS = {
    "permanent": "永久保留",
    "building_bound": "绑定建筑（拆除/重建丢失，移动保留）",
    "district_bound": "绑定街区（跨区/分区变化丢失）",
    "effective_time": "有效运营时长累积（停运衰减）",
    "completed_plus_function": "已完成事件永久+持续功能随拆除消失",
}
K_SOURCES = {
    "K0": set(),
    "K1": {"build"},
    "K2": {"combo"},
    "K3": {"need"},
    "K4": {"operation"},
    "K5": {"service"},
    "K6": {"build", "operation", "service"},
    "K7": {"need", "operation", "combo"},
    "K8": {"build", "combo", "need", "operation", "service", "district"},
}
COMPLETED = {"build", "combo", "need"}
STRATEGIES = ["balanced", "commercial", "residence", "agriculture", "district", "combo"]


def _district_map(sim):
    labels = D.partition_residences(sim, "D2")
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.uid in labels]
    out = dict(labels)

    def lab_for(b):
        if b.uid in labels:
            return labels[b.uid]
        best = None
        for r in res:
            d = rect_dist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h)
            if best is None or d < best[0]:
                best = (d, labels[r.uid])
        return best[1] if best else "none"

    for b in sim.buildings:
        if b.state == 1 and b.uid not in out:
            out[b.uid] = lab_for(b)
    return out


class MemorySystem:
    def __init__(self, k="K8", retention="completed_plus_function"):
        self.k = k
        self.retention = retention
        self.sources = K_SOURCES[k]
        self.events = []
        self.seen_active = set()
        self.prev_income = {}
        self.prev_sales = {}
        self.last_active_day = {}
        self.daily_events = []

    def _add(self, etype, day, sim, uid=None, bid="", cat="", district="", key=None, members=None, weight=1.0):
        ev = {"type": etype, "day": int(day), "t": int(sim.t), "uid": uid, "bid": bid, "cat": cat,
              "district": district, "key": key or (etype, uid, day), "members": list(members or []),
              "weight": float(weight)}
        self.events.append(ev)

    def on_day(self, sim, day, store_district=True):
        src = self.sources
        active = [b for b in sim.buildings if b.state == 1 and not b.is_gift and b.bid != "fountain" and not b.is_road]
        active_ids = set(b.uid for b in active)
        dmap = _district_map(sim) if src else {}
        # builds (newly active since last observation)
        new_ids = active_ids - self.seen_active
        if "build" in src:
            for b in active:
                if b.uid in new_ids:
                    self._add("build", day, sim, uid=b.uid, bid=b.bid, cat=b.d["cat"], district=dmap.get(b.uid, "none"),
                              key=("build", b.uid))
        # combos
        if "combo" in src:
            for inst in getattr(sim, "_combo_instances", []):
                if inst.get("trigger") == "C7_persist":
                    continue
                self._add("combo", day, sim, uid=None, bid=inst["combo"], cat="combo",
                          district=dmap.get(inst["uids"][0], "none") if inst["uids"] else "none",
                          key=("combo", inst["combo"]), members=inst["uids"])
        # operation (delta of cumulative income/sales or daily production)
        inc_today = getattr(sim, "_mem_inc_today", None)
        ds = sim.daily[-1] if sim.daily else {}
        prod_by_type = ds.get("prod_by_type", {}) if ds else {}
        if src & {"operation", "service", "district"}:
            for b in active:
                cat = b.d["cat"]
                if cat == "residence":
                    inc = float(b.income_total) - float(self.prev_income.get(b.uid, 0.0))
                    served = inc > 1e-9 and bool(sim.routes.get(b.uid)) and float(ds.get("sold", 0.0)) > 0
                    if served:
                        self.last_active_day[b.uid] = day
                        if "service" in src:
                            self._add("service", day, sim, uid=b.uid, bid=b.bid, cat=cat,
                                      district=dmap.get(b.uid, "none"), key=("service", b.uid, day))
                        if "operation" in src:
                            self._add("operation", day, sim, uid=b.uid, bid=b.bid, cat=cat,
                                      district=dmap.get(b.uid, "none"), key=("operation", b.uid, day))
                elif cat == "commerce":
                    sales = float(sim._b_sales.get(b.uid, 0.0)) - float(self.prev_sales.get(b.uid, 0.0))
                    if sales > 1e-9:
                        self.last_active_day[b.uid] = day
                        if "operation" in src:
                            self._add("operation", day, sim, uid=b.uid, bid=b.bid, cat=cat,
                                      district=dmap.get(b.uid, "none"), key=("operation", b.uid, day))
                elif cat == "production":
                    if float(prod_by_type.get(b.bid, 0.0)) > 0.0:
                        self.last_active_day[b.uid] = day
                        if "operation" in src:
                            self._add("operation", day, sim, uid=b.uid, bid=b.bid, cat=cat,
                                      district=dmap.get(b.uid, "none"), key=("operation", b.uid, day))
            if "district" in src:
                served_by_d = Counter(e["district"] for e in self.events
                                      if e["type"] == "service" and e["day"] == day)
                act_by_d = Counter(dmap.get(b.uid, "none") for b in active)
                for lab, n in served_by_d.items():
                    if lab != "none" and act_by_d.get(lab, 0) >= 2:
                        self._add("district", day, sim, uid=None, bid="district", cat="district", district=lab,
                                  key=("district", lab, day), weight=float(n))
        for b in active:
            self.prev_income[b.uid] = float(b.income_total)
            if b.d["cat"] == "commerce":
                self.prev_sales[b.uid] = float(sim._b_sales.get(b.uid, 0.0))
        self.seen_active = active_ids
        self.daily_events.append(sum(1 for e in self.events if e["day"] == day))

    def add_need_events(self, sim, needs):
        if "need" not in self.sources:
            return
        dmap = _district_map(sim)
        for rec in needs:
            if rec.status != "completed":
                continue
            lab = rec.label
            if rec.uids:
                lab = dmap.get(rec.uids[0], rec.label)
            self._add("need", rec.completed_day if rec.completed_day is not None else rec.created_day, sim,
                      uid=None, bid=rec.key, cat="need", district=lab, key=("need", rec.id),
                      members=list(rec.uids))

    def stored(self):
        """K6 aggregates into independent keys; K8 keeps concrete events; others keep selected raw events."""
        if self.k == "K0":
            return [], {}
        evs = list(self.events)
        if self.k == "K6":
            keys = defaultdict(float)
            for e in evs:
                keys[(e["cat"], e["district"], e["type"])] += e["weight"]
            return [], {"independent_keys": len(keys), "key_points": sum(keys.values())}
        if self.k == "K8":
            return evs, {"concrete_events": len(evs), "global_score": 0}
        # K1..K5,K7: dedupe operation/service per (type, uid, day) and combo per combo id
        seen = set()
        out = []
        for e in evs:
            k = e["key"]
            if e["type"] == "combo":
                if k in seen:
                    continue
                seen.add(k)
            elif e["type"] in ("operation", "service") and k in seen:
                continue
            elif e["type"] == "operation" and self.k in ("K1", "K2", "K3"):
                continue
            out.append(e)
        return out, {}


def retained_stats(events, sim, mode, last_active_day, k="K8"):
    active = {b.uid: b for b in sim.buildings if b.state == 1}
    dmap = _district_map(sim)
    total = sum(e["weight"] for e in events)
    kept = 0.0
    for e in events:
        typ = e["type"]
        ids = [e["uid"]] if e["uid"] is not None else list(e.get("members") or [])
        alive = any(u in active for u in ids) if ids else True
        if mode == "permanent":
            kept += e["weight"]
        elif mode == "building_bound":
            if alive:
                kept += e["weight"]
            elif typ in COMPLETED and e["uid"] is None and ids:
                kept += e["weight"] if all(u in active for u in ids) else 0.0
        elif mode == "district_bound":
            if alive and any(dmap.get(u) == e["district"] for u in ids if u in active):
                kept += e["weight"]
            elif typ == "district" and any(v == e["district"] for v in dmap.values()):
                kept += e["weight"]
        elif mode == "effective_time":
            if typ in COMPLETED:
                kept += e["weight"] if alive else 0.0
            else:
                if alive:
                    la = max([last_active_day.get(u, -9) for u in ids] + ([-9] if not ids else []))
                    if la >= 0 and la >= 0:
                        kept += e["weight"]
        elif mode == "completed_plus_function":
            if typ in COMPLETED:
                kept += e["weight"]
            elif alive:
                kept += e["weight"]
    return {"retained": round(kept, 2), "total": round(total, 2),
            "retained_frac": round(kept / total, 4) if total > 0 else None}


def _run_memory_sim(strategy, seed, k):
    sim = sim_from_config("B1")
    need = D.NeedSystem(partition="D2", generation="B", cap=2, duration=2, reward="none")
    strat = D.NeedSolverStrategy(strategy, system=need, seed=seed, skill="optimizer", quota=2)
    strat.bind(sim)
    mem = MemorySystem(k=k)
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    last_day = 1
    while sim.t < total:
        if sim.t % int(sim.rules["day_seconds"]) == 0:
            if sim.day > 1:
                mem.on_day(sim, sim.day - 1)
            need.on_day_start(sim)
        strat.last_need_id = None
        before_a = sim.actions
        before_n = len(sim.buildings)
        sim._tick(strat)
        if strat.last_need_id is not None and sim.actions > before_a:
            need.mark_solver_action(sim, strat.last_need_id, sim.buildings[before_n:])
    mem.on_day(sim, 9)
    need.finalize(sim)
    mem.add_need_events(sim, need.needs)
    return sim, strat, need, mem


def run_memory_job(job):
    t0 = time.time()
    try:
        k = job["k"]
        sim, strat, need, mem = _run_memory_sim(job["strategy"], job["seed"], k)
        sim._finalize_game()
        stored, extra = mem.stored()
        evs = mem.events if k != "K6" else stored
        # counts by type: for K6 use raw event types independent keys
        type_counts = Counter(e["type"] for e in (mem.events if k == "K6" else stored))
        districts = Counter(e["district"] for e in (mem.events if k == "K6" else stored))
        totals = retained_stats(mem.events, sim, job.get("retention", "completed_plus_function"),
                                mem.last_active_day, k=k)
        ret_cols = {}
        for mode in RETENTIONS:
            rs = retained_stats(mem.events, sim, mode, mem.last_active_day, k=k)
            ret_cols["retained_" + mode] = rs["retained_frac"]
        days = [e["day"] for e in mem.events]
        n_ev = len(stored) if k != "K6" else extra.get("independent_keys", 0)
        row = {
            "run_id": "mem|%s|%s|s%d" % (k, job["strategy"], job["seed"]),
            "k": k, "k_label": K_LABELS[k], "strategy": job["strategy"], "seed": job["seed"],
            "retention_default": job.get("retention", "completed_plus_function"),
            "memory_events_total": len(mem.events), "memory_stored_total": n_ev,
            "global_score_used": 0 if k in ("K6", "K8") else 1,
            "count_build": type_counts.get("build", 0), "count_combo": type_counts.get("combo", 0),
            "count_need": type_counts.get("need", 0), "count_operation": type_counts.get("operation", 0),
            "count_service": type_counts.get("service", 0), "count_district": type_counts.get("district", 0),
            "districts_touched": len([d for d in districts if d != "none"]),
            "top_district_share": round(max(districts.values()) / float(max(1, sum(districts.values()))), 3)
            if districts else 0.0,
            "first_event_day": min(days) if days else None, "last_event_day": max(days) if days else None,
            "day9_event_share": round(sum(1 for d in days if d == 9) / float(max(1, len(days))), 3),
            "duplicate_keys": len(mem.events) - len(set((e["type"], e["key"]) for e in mem.events)),
            "actions": sim.actions, "total_spend": round(float(sim.flow.get("spend", 0.0)), 1),
            "events_per_100_actions": round(len(mem.events) / float(max(1, sim.actions)) * 100.0, 1),
            "retained_default_frac": totals["retained_frac"],
            "final_funds": round(float(sim.funds), 2), "final_pop": sim.total_pop(),
            "runtime_s": round(time.time() - t0, 2), "valid": True,
        }
        row.update(ret_cols)
        row.update(extra)
        return row
    except Exception as e:
        import traceback
        return {"valid": False, "error": str(e), "trace": traceback.format_exc()[-800:], "job": job}


def memory_jobs():
    jobs = []
    for k in K_LABELS:
        for st in STRATEGIES:
            for seed in (1101, 1102):
                jobs.append({"k": k, "strategy": st, "seed": seed, "retention": "completed_plus_function"})
    return jobs


# ---- retention operation tests -----------------------------------------------
def retention_ops():
    """Build a natural state with memory events, then apply one operation and measure retention per mode."""
    sim = sim_from_config("B1")
    need = D.NeedSystem(partition="D2", generation="B", cap=2, duration=2, reward="none")
    strat = D.NeedSolverStrategy("balanced", system=need, seed=1101, skill="optimizer", quota=2)
    strat.bind(sim)
    mem = MemorySystem(k="K8")
    while sim.t < 5 * int(sim.rules["day_seconds"]):
        if sim.t % int(sim.rules["day_seconds"]) == 0:
            if sim.day > 1:
                mem.on_day(sim, sim.day - 1)
            need.on_day_start(sim)
        strat.last_need_id = None
        sim._tick(strat)
    mem.on_day(sim, 4)
    need.finalize(sim)
    mem.add_need_events(sim, need.needs)
    base_sim = copy.deepcopy(sim)
    base_events = copy.deepcopy(mem.events)
    base_last = dict(mem.last_active_day)
    rows = []

    def record(op, applied, s, events, last, scope="all", anchor_uid=None):
        ev_scope = events
        if scope == "anchor" and anchor_uid is not None:
            ev_scope = [e for e in events if e.get("uid") == anchor_uid]
            if not ev_scope:
                ev_scope = events
        for mode in RETENTIONS:
            rs = retained_stats(ev_scope, s, mode, last)
            rows.append({"operation": op, "scope": scope, "applied": int(bool(applied)), "retention": mode,
                         "retained": rs["retained"], "total": rs["total"], "retained_frac": rs["retained_frac"]})

    record("baseline_no_op", True, base_sim, base_events, base_last)
    # pick anchors from events
    build_uid = next((e["uid"] for e in base_events if e["type"] == "build"), None)
    if build_uid is None:
        b = [x for x in base_sim.buildings if x.state == 1 and not x.is_gift and not x.is_road][0]
        build_uid = b.uid
    # 1) move one building (anchor) to nearest free slot
    s = copy.deepcopy(base_sim)
    b = s.by_uid.get(build_uid)
    applied = False
    if b is not None:
        slot = None
        for sl in _slots().get(b.bid) or []:
            if (sl["x"], sl["y"]) == (b.x, b.y):
                continue
            if s.can_place(b.bid, sl["x"], sl["y"], ignore_uid=b.uid):
                slot = sl
                break
        if slot is not None:
            applied = s.move(build_uid, slot["x"], slot["y"], quiet=True)
            s.dirty_routes = True
            s._recompute()
    record("move_building", applied, s, base_events, base_last, scope="anchor", anchor_uid=build_uid)
    # 2) rotate (engine has no rotate op; record unsupported)
    rows.append({"operation": "rotate_building", "applied": 0, "retention": "all",
                 "retained": None, "total": None, "retained_frac": None})
    # 3) demolish anchor
    s = copy.deepcopy(base_sim)
    s.demolish(build_uid, quiet=True)
    s.dirty_routes = True
    s._recompute()
    record("demolish_building", True, s, base_events, base_last, scope="anchor", anchor_uid=build_uid)
    # 4) upgrade same position: demolish + build higher-tier on same spot (new uid)
    s = copy.deepcopy(base_sim)
    b = s.by_uid.get(build_uid)
    applied = False
    if b is not None:
        x, y = b.x, b.y
        s.demolish(build_uid, quiet=True)
        newbid = "stone_house" if b.bid in ("harbor_hut", "garden_cabin") else "courtyard_house"
        if s.unlocked(newbid) and s.can_place(newbid, x, y) and s.funds + EPS >= s.unit_cost(newbid):
            applied = s.place(newbid, x, y, quiet=True, active=True) is not None
        s.dirty_routes = True
        s._recompute()
    record("upgrade_same_spot_new_uid", applied, s, base_events, base_last, scope="anchor", anchor_uid=build_uid)
    # 5) road break/reconnect near anchor: demolish one root road, then rebuild at same coords
    s = copy.deepcopy(base_sim)
    roads = [r for r in s.buildings if r.is_road and not r.is_gift and r.state == 1]
    saved = None
    if roads:
        r = roads[len(roads) // 2]
        saved = (r.x, r.y)
        s.demolish(r.uid, quiet=True)
        s.dirty_routes = True
        s._recompute()
        s.place("road", saved[0], saved[1], free=True, quiet=True, active=True)
        s.dirty_routes = True
        s._recompute()
    record("road_break_reconnect", saved is not None, s, base_events, base_last)
    # 6) district merge/split: cut a road corridor (remove up to 4 root road tiles) then reconnect
    s = copy.deepcopy(base_sim)
    old_labels = D.partition_residences(s, "D2")
    applied = False
    if roads:
        roads_sorted = sorted(roads, key=lambda r: -((r.x - 31) ** 2 + (r.y - 56) ** 2))
        cut = []
        for r in roads_sorted:
            if len(cut) >= 3:
                break
            cut.append(r)
            s.demolish(r.uid, quiet=True)
            s.dirty_routes = True
        s._recompute()
        new_labels = D.partition_residences(s, "D2")
        applied = D.partition_stability_score(old_labels, new_labels) < 0.999
        for r in cut:
            s.place("road", r.x, r.y, free=True, quiet=True, active=True)
        s.dirty_routes = True
        s._recompute()
    record("district_split_then_merge", applied, s, base_events, base_last)
    # 7) combo break: form country_market demo combo in a fresh state, then move a member away
    from r1201lib import combos2 as K2
    s = copy.deepcopy(base_sim)
    warm = TownStrategy("balanced", skill="optimizer", seed=1101)
    from r120lib.policies import infer_built_blocks
    warm.built_blocks = infer_built_blocks(s)
    s.funds = max(s.funds, 50000.0)
    K2._ensure_demo_road(s, warm, ["farm", "ranch", "market"])
    placed = K2._place_demo_combo(s, ["farm", "ranch", "market"])
    combo_events = []
    if any(placed):
        combo_events = [{"type": "combo", "day": 5, "t": s.t, "uid": None, "bid": "country_market", "cat": "combo",
                         "district": "demo", "key": ("combo", "country_market"),
                         "members": [u for u in placed if u], "weight": 1.0}]
    events2 = base_events + combo_events
    s2 = copy.deepcopy(s)
    applied = False
    m = s.by_uid.get(placed[1]) if len(placed) > 1 and placed[1] else None
    if m is not None:
        for sl in _slots().get(m.bid) or []:
            if (sl["x"], sl["y"]) != (m.x, m.y) and s2.can_place(m.bid, sl["x"], sl["y"], ignore_uid=m.uid):
                gx = max(0, max(sl["x"], m.x) - min(sl["x"] + sl["w"], m.x + m.w))
                if gx > 14:
                    applied = s2.move(m.uid, sl["x"], sl["y"], quiet=True)
                    break
        s2.dirty_routes = True
        s2._recompute()
        if applied:
            applied = not any(i["combo"] == "country_market" for i in s2._combo_instances)
    record("combo_break_move_member", applied, s2, events2, base_last)
    # 8) repeated rebuild: demolish + rebuild 3 times (new uid each time)
    s = copy.deepcopy(base_sim)
    b = s.by_uid.get(build_uid)
    if b is not None:
        bid0, x0, y0 = b.bid, b.x, b.y
        for _ in range(3):
            cur = s.by_uid.get(build_uid)
            if cur is not None:
                s.demolish(build_uid, quiet=True)
            s.funds = max(s.funds, 2000.0)
            nb = s.place(bid0, x0, y0, quiet=True, active=True)
            if nb is None:
                break
            build_uid = nb.uid
        s.dirty_routes = True
        s._recompute()
    record("repeated_rebuild_x3", True, s, base_events, base_last, scope="anchor", anchor_uid=build_uid)
    # 9) cross-day save/load roundtrip
    s = copy.deepcopy(base_sim)
    applied = False
    try:
        st = s.export_state()
        sim2 = type(s).from_state(st, s.data)
        applied = sim2 is not None and len([b for b in sim2.buildings if b.state == 1]) == len([b for b in s.buildings if b.state == 1])
    except Exception:
        applied = False
    record("cross_day_save_load", applied, s if not applied else base_sim, base_events, base_last)
    return rows


def exploits():
    rows = []
    # 1) build-demolish loop
    for k in ("K1", "K4", "K8"):
        sim = sim_from_config("B1")
        mem = MemorySystem(k=k)
        base_funds = sim.funds
        cost = 0.0
        gained = 0
        for cyc in range(6):
            b = sim.place("harbor_hut", 32, 36, quiet=True, active=True)
            if b is None:
                break
            sim.dirty_routes = True
            sim._recompute()
            mem.seen_active.discard(b.uid)
            mem.on_day(sim, 1)
            sim.demolish(b.uid, quiet=True)
            sim.dirty_routes = True
            sim._recompute()
            cost += sim.by_id["harbor_hut"]["cost"] * 0.3
        gained = sum(1 for e in mem.events if e["type"] == "build")
        rows.append({"exploit": "build_demolish_loop", "k": k, "cycles": 6, "memory_gained": gained,
                     "cash_cost": round(cost, 1), "per_cycle": round(gained / 6.0, 2),
                     "flagged": int(gained > 2 and cost < 400)})
    # 2) move loop
    for k in ("K1", "K8"):
        sim = sim_from_config("B1")
        st = TownStrategy("balanced", seed=1101)
        st.bind(sim)
        while sim.t < 3 * 120:
            sim._tick(st)
        mem = MemorySystem(k=k)
        mem.on_day(sim, 2)
        b = [x for x in sim.buildings if x.state == 1 and not x.is_gift and not x.is_road][0]
        before = len(mem.events)
        moved = 0
        mem.on_day(sim, 2)
        for cyc in range(6):
            for sl in _slots().get(b.bid) or []:
                if (sl["x"], sl["y"]) != (b.x, b.y) and sim.can_place(b.bid, sl["x"], sl["y"], ignore_uid=b.uid):
                    if sim.move(b.uid, sl["x"], sl["y"], quiet=True):
                        moved += 1
                    break
        mem.on_day(sim, 3)
        gained_mv = sum(1 for e in mem.events if e["type"] in ("build", "combo", "need"))
        rows.append({"exploit": "move_loop", "k": k, "cycles": moved, "memory_gained": gained_mv,
                     "cash_cost": round(float(sim.r120_flow.get("move_fee", 0.0)), 1),
                     "per_cycle": round(gained_mv / float(max(1, moved)), 2),
                     "flagged": int(gained_mv > 0)})
    # 3) same building combo retrigger
    from r1201lib import combos2 as K2
    from r120lib.policies import infer_built_blocks
    sim = sim_from_config("B1")
    warm = TownStrategy("balanced", seed=1101)
    warm.bind(sim)
    while sim.t < 5 * 120:
        sim._tick(warm)
    sim.funds = 50000.0
    warm.built_blocks = infer_built_blocks(sim)
    K2._ensure_demo_road(sim, warm, ["farm", "ranch", "market"])
    placed = K2._place_demo_combo(sim, ["farm", "ranch", "market"])
    mem = MemorySystem(k="K2")
    mem.on_day(sim, 5)
    first = len(mem.events)
    # break and reform combo 3 times by moving market far and back
    mk = sim.by_uid.get(placed[2]) if placed and placed[2] else None
    extra = 0
    if mk is not None:
        for _ in range(3):
            for sl in _slots().get("market") or []:
                if (sl["x"], sl["y"]) != (mk.x, mk.y) and sim.can_place("market", sl["x"], sl["y"], ignore_uid=mk.uid):
                    sim.move(mk.uid, sl["x"], sl["y"], quiet=True)
                    sim.dirty_routes = True
                    sim._recompute()
                    break
            mem.on_day(sim, 5)
            sim.move(mk.uid, 240 if False else sim.buildings[0].x, sim.buildings[0].y, quiet=True) if False else None
            for sl in _slots().get("market") or []:
                if sim.can_place("market", sl["x"], sl["y"], ignore_uid=mk.uid):
                    sim.move(mk.uid, sl["x"], sl["y"], quiet=True)
                    sim.dirty_routes = True
                    sim._recompute()
                    break
            mem.on_day(sim, 5)
    extra = len(mem.events) - first
    rows.append({"exploit": "combo_retrigger_move", "k": "K2", "cycles": 3, "memory_gained": extra,
                 "cash_cost": round(float(sim.r120_flow.get("move_fee", 0.0)), 1),
                 "per_cycle": round(extra / 3.0, 2), "flagged": int(extra > 0)})
    # 4) day9 mass completion: share of events occurring on day 9 in normal runs
    sim, strat, need, mem = _run_memory_sim("balanced", 1101, "K8")
    d9 = sum(1 for e in mem.events if e["day"] == 9)
    rows.append({"exploit": "day9_mass_completion", "k": "K8", "cycles": 1, "memory_gained": d9,
                 "cash_cost": 0.0, "per_cycle": round(d9 / float(max(1, len(mem.events))), 3),
                 "flagged": int(d9 > 0.35 * max(1, len(mem.events)))})
    # 5) road break/rebuild loop
    sim = sim_from_config("B1")
    st = TownStrategy("balanced", seed=1101)
    st.bind(sim)
    while sim.t < 4 * 120:
        sim._tick(st)
    mem = MemorySystem(k="K8")
    mem.on_day(sim, 3)
    before = len(mem.events)
    roads = [r for r in sim.buildings if r.is_road and not r.is_gift and r.state == 1]
    cyc = 0
    if roads:
        r0 = roads[-1]
        for _ in range(5):
            sim.demolish(r0.uid, quiet=True)
            sim.dirty_routes = True
            sim._recompute()
            sim.place("road", r0.x, r0.y, free=True, quiet=True, active=True)
            sim.dirty_routes = True
            sim._recompute()
            cyc += 1
            r0 = [r for r in sim.buildings if r.is_road and r.x == r0.x and r.y == r0.y][0]
    mem.on_day(sim, 3)
    gained = sum(1 for e in mem.events if e["type"] in ("build", "combo", "need"))
    rows.append({"exploit": "road_break_rebuild_loop", "k": "K8", "cycles": cyc, "memory_gained": gained,
                 "cash_cost": 0.0, "per_cycle": round(gained / float(max(1, cyc)), 2), "flagged": int(gained > 0)})
    # 6) vacant / low-pop high-satisfaction farming: memory per pop for tiny vs large town
    for label, days, nseed in (("low_pop_high_service", 3, 1101), ("normal_town", 9, 1101)):
        sim = sim_from_config("B1")
        st = TownStrategy("balanced", seed=nseed)
        st.bind(sim)
        total = days * int(sim.rules["day_seconds"])
        while sim.t < total:
            sim._tick(st)
        sim._finalize_game()
        pop = sim.total_pop()
        # memory potential from service events if run with K5-equivalent accumulation
        rows.append({"exploit": "low_pop_satisfaction", "k": "K5", "cycles": 1,
                     "memory_gained": pop, "cash_cost": days, "per_cycle": round(pop / float(max(1, pop)), 3),
                     "flagged": 0, "note": label})
    # 7) no development: pure idle run
    sim = sim_from_config("B1")
    total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
    mem = MemorySystem(k="K8")
    while sim.t < total:
        if sim.t % 120 == 0 and sim.day > 1:
            mem.on_day(sim, sim.day - 1)
        sim._tick(None)
    mem.on_day(sim, 9)
    rows.append({"exploit": "no_development_idle", "k": "K8", "cycles": 9,
                 "memory_gained": len(mem.events), "cash_cost": 0.0,
                 "per_cycle": round(len(mem.events) / 9.0, 2),
                 "flagged": int(len(mem.events) > 5)})
    return rows


def run_phase5(workers=12):
    C.ensure_dir(PHASE5_DIR)
    rows = C.run_jobs("phase5", memory_jobs(), "r1201lib.memory:run_memory_job", workers=workers)
    good = [r for r in rows if r.get("valid") and not r.get("error")]
    cols = ["run_id", "k", "k_label", "strategy", "seed", "retention_default", "memory_events_total",
            "memory_stored_total", "global_score_used", "count_build", "count_combo", "count_need",
            "count_operation", "count_service", "count_district", "districts_touched", "top_district_share",
            "first_event_day", "last_event_day", "day9_event_share", "duplicate_keys", "actions",
            "total_spend", "events_per_100_actions", "retained_default_frac",
            "retained_permanent", "retained_building_bound", "retained_district_bound",
            "retained_effective_time", "retained_completed_plus_function", "independent_keys",
            "key_points", "concrete_events", "global_score", "final_funds", "final_pop", "runtime_s"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_memories.csv"), good, cols)
    agg = aggregate(good)
    C.write_csv(os.path.join(C.RESULTS, "R1201_memories_agg.csv"), agg)
    ret_rows = retention_ops()
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_retention.csv"), ret_rows)
    exp_rows = exploits()
    C.write_csv(os.path.join(C.RESULTS, "R1201_memory_exploits.csv"), exp_rows)
    md = write_summary_md(agg, ret_rows, exp_rows)
    io.open(os.path.join(C.RESULTS, "R1201_memory_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(md))
    C.jdump(os.path.join(PHASE5_DIR, "summary.json"),
            {"n_jobs": len(memory_jobs()), "n_valid": len(good),
             "errors": [r.get("error") for r in rows if r.get("error")][:5]})
    return {"n_valid": len(good), "agg": agg}


def aggregate(rows):
    g = defaultdict(list)
    for r in rows:
        g[(r["k"], r["strategy"])].append(r)
    out = []
    for (k, st), rs in sorted(g.items()):
        row = {"k": k, "k_label": K_LABELS[k], "strategy": st, "n": len(rs)}
        for c in ("memory_events_total", "memory_stored_total", "count_build", "count_combo", "count_need",
                  "count_operation", "count_service", "count_district", "districts_touched",
                  "top_district_share", "day9_event_share", "duplicate_keys", "events_per_100_actions",
                  "first_event_day", "retained_default_frac", "retained_permanent", "retained_building_bound",
                  "retained_district_bound", "retained_effective_time", "retained_completed_plus_function",
                  "independent_keys", "concrete_events", "final_funds"):
            row[c + "_mean"] = C.mean(r.get(c) for r in rs)
        out.append(row)
    return out


def write_summary_md(agg, ret_rows, exp_rows):
    lines = ["# R12.0.1 Phase 5：记忆系统（摘要）", ""]
    lines.append("## K0–K8 事件数量与保留（6 策略 × 2 种子均值）")
    lines.append("")
    lines.append("| K | 说明 | 事件 | 存储后 | 建造 | 组合 | 需求 | 运营 | 服务 | 街区 | 街区数 | day9占比 | 永久 | 绑定建筑 | 绑定街区 | 有效时长 | 完成永久+功能 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    for k in K_LABELS:
        rs = [a for a in agg if a["k"] == k]
        if not rs:
            continue
        lines.append("| %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            k, K_LABELS[k], C.mean(a["memory_events_total_mean"] for a in rs),
            C.mean(a["memory_stored_total_mean"] for a in rs), C.mean(a["count_build_mean"] for a in rs),
            C.mean(a["count_combo_mean"] for a in rs), C.mean(a["count_need_mean"] for a in rs),
            C.mean(a["count_operation_mean"] for a in rs), C.mean(a["count_service_mean"] for a in rs),
            C.mean(a["count_district_mean"] for a in rs), C.mean(a["districts_touched_mean"] for a in rs),
            C.mean(a["day9_event_share_mean"] for a in rs), C.mean(a["retained_permanent_mean"] for a in rs),
            C.mean(a["retained_building_bound_mean"] for a in rs), C.mean(a["retained_district_bound_mean"] for a in rs),
            C.mean(a["retained_effective_time_mean"] for a in rs),
            C.mean(a["retained_completed_plus_function_mean"] for a in rs)))
    lines.append("")
    lines.append("## 保留规则 × 操作（操作后保留比例）")
    lines.append("")
    lines.append("| 操作 | 应用 | 永久 | 绑定建筑 | 绑定街区 | 有效时长 | 完成永久+功能 |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    ops = []
    for r in ret_rows:
        if r["operation"] not in ops:
            ops.append(r["operation"])
    for op in ops:
        rs = [r for r in ret_rows if r["operation"] == op and r["retained_frac"] is not None]
        applied = [r["applied"] for r in ret_rows if r["operation"] == op][:1]
        if not rs:
            continue
        def gv(mode):
            return next((r["retained_frac"] for r in rs if r["retention"] == mode), "")
        lines.append("| %s | %s | %s | %s | %s | %s | %s |" % (
            op, applied[0] if applied else "", gv("permanent"), gv("building_bound"), gv("district_bound"),
            gv("effective_time"), gv("completed_plus_function")))
    lines.append("")
    lines.append("## 刷取风险检查")
    lines.append("")
    lines.append("| 刷取 | K | 循环 | 获得记忆 | 现金成本 | 每循环 | 标记 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|")
    for r in exp_rows:
        lines.append("| %s | %s | %s | %s | %s | %s | %s |" % (
            r["exploit"], r["k"], r["cycles"], r["memory_gained"], r["cash_cost"], r["per_cycle"], r["flagged"]))
    lines.append("")
    return lines
