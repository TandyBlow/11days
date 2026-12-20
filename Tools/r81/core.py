# -*- coding: utf-8 -*-
"""R8.1: replay fixed 9-day build plans on the econlab reference engine."""
import json
import math
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
from sim_core import make_sim, EPS, INTERIOR  # noqa: E402  (imports apply fountain parity patch)
from layout import load_grid  # noqa: E402

REF = os.path.join(ROOT, "docs", "r81", "ref")
PLANS = os.path.join(ROOT, "docs", "r81", "plans")
R7_BASE = r"G:/我的云端硬盘/11days-review/R7_三座真实经营城镇_20261218_1352/原始数据"
TUT = (("road", 26, 50), ("stall", 28, 51), ("harbor_hut", 28, 47))
DAY_SEC = 120
DAYS = 9
STOP_SAVE_T = 1079
R7_STOP_T = 1065
EFFECTIVE_BUILDABLE = 5052
CATS = ("residence", "commerce", "production", "public", "scenery", "road")


def jload(p):
    with open(p, encoding="utf-8-sig") as f:
        return json.load(f)


def load_data(which="r8", cfg_path=None, r61_path=None, overrides=None):
    """which: 'old' (R7 baseline ecdd4a55) or 'r8' (fada2228); optional overrides like explore.make_overrides."""
    if cfg_path is None:
        cfg_path = os.path.join(REF, "r2_rec_config.%s.json" % ("old" if which == "old" else "r8"))
    if r61_path is None:
        r61_path = os.path.join(REF, "r61_decoration_economy.%s.json" % ("old" if which == "old" else "r8"))
    cfg = jload(cfg_path)
    rules = dict(cfg["rules"])
    if overrides:
        rules.update(overrides.get("rules", {}))
    crops = {c["id"]: {"name": c["name"], "cycle": float(c["cycle"]), "yield": float(c["yield"])} for c in cfg["crops"]}
    if overrides:
        for cid, ov in overrides.get("crops", {}).items():
            crops[cid].update(ov)
    buildings = []
    by_id = {}
    for b in cfg["buildings"]:
        d = dict(b)
        d.pop("tower_dur", None); d.pop("tower_dmg", None); d.pop("tower_interval", None)
        d.pop("tower_range", None); d.pop("tower_text", None)
        d["tower"] = {}
        if overrides and b["id"] in overrides.get("buildings", {}):
            ov = overrides["buildings"][b["id"]]
            d.update(ov)
            if "cost" in ov and d.get("true_eligible"):
                d["cost_ng"] = int(d["cost"] * rules["ng_mult"] + 0.5)
        buildings.append(d)
        by_id[d["id"]] = d
    r = jload(r61_path)
    r61_mult = float(overrides.get("r61_price_mult", 1.0)) if overrides else 1.0
    for e in r["entries"]:
        price = round(float(e["price"]) * r61_mult)
        d = {
            "id": e["id"], "name": e["name"], "cat": "scenery", "day": int(e.get("unlock_day", 1)),
            "w": int(e["w"]), "h": int(e["h"]), "cost": price, "cost_ng": price,
            "true_eligible": False, "defense_range": 0, "ng_only": False, "gift": False,
            "no_tower": True, "tower": {}, "swap_footprint": bool(e.get("swap_footprint")),
            "no_life": False, "shallow_ok": False, "fast_build": False, "limit": 0, "pop": 0,
        }
        buildings.append(d)
        by_id[d["id"]] = d
    return {"rules": rules, "crops": crops, "buildings": buildings, "by_id": by_id}


def tutorial_setup(sim):
    for bid, x, y in TUT:
        b = sim.place(bid, x, y)
        if b is None:
            raise RuntimeError("tutorial place failed: %s @ %s,%s" % (bid, x, y))
    return sim


def deny_reason(sim, bid, x, y, ignore_uid=None):
    d = sim.by_id.get(bid)
    if d is None:
        return "未知建筑 %s" % bid
    if not sim.unlocked(bid) and bid not in ("road",):
        return "未解锁（第%d日）" % int(d.get("day", 1))
    w, h = d["w"], d["h"]
    if x < 0 or y < 0 or x + w > sim.w or y + h > sim.h:
        return "超出地图范围"
    if d.get("limit"):
        n = sum(1 for b in sim.buildings if b.bid == bid and b.uid != ignore_uid)
        if n >= d["limit"]:
            return "超过限建数量"
    W = sim.w
    cells = sim.cells
    occ = sim.occ
    if bid != "fountain":
        for dx in range(w):
            for dy in range(h):
                if (x + dx, y + dy) in INTERIOR:
                    return "喷泉内圈禁建"
    land = shallow = sea = 0
    for yy in range(y, y + h):
        for xx in range(x, x + w):
            i = yy * W + xx
            if occ[i] >= 0 and occ[i] != ignore_uid:
                return "位置被占用"
            c = cells[i]
            if c == 3:
                return "岩石地形"
            if c == 0:
                land += 1
            elif c == 1:
                shallow += 1
            else:
                sea += 1
    if bid == "road":
        if land != w * h:
            return "道路必须在陆地"
        return ""
    if bid == "fishery":
        if sea + shallow == 0:
            return "渔场需要水域"
        if land + shallow == 0:
            return "渔场需要岸边"
        return ""
    if d.get("shallow_ok"):
        if sea > 0:
            return "深水不可建"
        return ""
    if land != w * h:
        return "地形不可建（需全陆地）"
    return ""


def coverage_of_state(sim_or_state, grid, defs):
    seen = {}
    cats = Counter()
    counts = Counter()
    if isinstance(sim_or_state, dict):
        buildings = sim_or_state["buildings"]
    else:
        buildings = [{"bid": b.bid, "x": b.x, "y": b.y} for b in sim_or_state.buildings]
    for b in buildings:
        bid = b["bid"]
        if bid == "fountain":
            continue
        d = defs.get(bid, {})
        cat = d.get("cat", "?")
        if cat == "road" or bid == "road":
            cat = "road"
        elif bid == "fishery":
            cat = "production_water"
        elif cat == "production":
            cat = "farmland"
        counts[bid] += 1
        ww, hh = int(d.get("w", 1)), int(d.get("h", 1))
        for yy in range(int(b["y"]), int(b["y"]) + hh):
            for xx in range(int(b["x"]), int(b["x"]) + ww):
                if not (0 <= xx < len(grid[0]) and 0 <= yy < len(grid)):
                    continue
                if grid[yy][xx] != 0 or (xx, yy) in INTERIOR or (xx, yy) in seen:
                    continue
                seen[(xx, yy)] = cat
                cats[cat] += 1
    covered = len(seen)
    return {"covered_land": covered, "effective_buildable": EFFECTIVE_BUILDABLE,
            "coverage_pct": round(100.0 * covered / EFFECTIVE_BUILDABLE, 1),
            "by_cat": dict(sorted(cats.items())), "counts_bid": dict(sorted(counts.items()))}


def norm_plan_from_r7(town):
    """Rebuild the executed original plan from R7 plan files + report action_log timings."""
    out = {"town": {"name": {"A": "普通玩家", "B": "海边风景", "C": "规划者"}[town], "id": town},
           "source": "R7 segmented run plan + action_log", "days": []}
    import glob
    plans = sorted(glob.glob(os.path.join(R7_BASE, town, "plan_seg*.json")))
    if not plans:
        plans = sorted(glob.glob(os.path.join(R7_BASE, town, "plan", "*.json")))
    reps = sorted(glob.glob(os.path.join(R7_BASE, town, "report_seg*.json")),
                  key=lambda p: int("".join(c for c in os.path.basename(p) if c.isdigit())))
    by_day = {}
    for pf, rf in zip(plans, reps):
        p = jload(pf)
        r = jload(rf)
        pa = [(d["day"], a) for d in p["days"] for a in d["actions"]]
        la = r["action_log"]
        if len(pa) != len(la):
            raise RuntimeError("%s %s plan/log count %d != %d" % (town, os.path.basename(pf), len(pa), len(la)))
        for (day, a), l in zip(pa, la):
            if day != l["day"] or a["op"] != l["op"]:
                raise RuntimeError("%s mismatch %s %s" % (town, day, a["op"]))
            a = dict(a)
            a["at_remaining"] = float(l["day_remaining"])
            a["orig_ok"] = bool(l.get("ok"))
            a["orig_detail"] = l.get("detail", "")
            by_day.setdefault(day, []).append(a)
    for day in range(1, DAYS + 1):
        out["days"].append({"day": day, "actions": by_day.get(day, [])})
    return out


def save_orig_plans():
    os.makedirs(PLANS, exist_ok=True)
    for town in "ABC":
        p = norm_plan_from_r7(town)
        with open(os.path.join(PLANS, "orig_%s.json" % town), "w", encoding="utf-8") as f:
            json.dump(p, f, ensure_ascii=False, indent=1)
    return [os.path.join(PLANS, "orig_%s.json" % t) for t in "ABC"]


def load_plan(kind, town):
    if kind == "orig":
        return jload(os.path.join(PLANS, "orig_%s.json" % town))
    if kind == "r8":
        return jload(os.path.join(ROOT, "docs", "r8", "plans", "plan_%s.json" % town))
    raise KeyError(kind)


def _due_times(plan):
    """Per day list of (local_tick, seq, action). local = floor(120 - at_remaining), clipped 0..119."""
    dues = {}
    for d in plan["days"]:
        day = int(d["day"])
        lst = []
        for seq, a in enumerate(d.get("actions", [])):
            at = float(a.get("at_remaining", 999.0))
            local = int(math.floor(DAY_SEC - at))
            local = max(0, min(DAY_SEC - 1, local))
            lst.append((local, seq, a))
        lst.sort(key=lambda x: (x[0], x[1]))
        dues[day] = lst
    return dues


def _do_action(sim, a, true_mode=False):
    """Execute one plan action; returns (ok, reason, detail, cost)."""
    op = a["op"]
    if op == "road":
        cells = [tuple(c) for c in a["cells"]]
        uniq = []
        seen = set()
        for c in cells:
            if c not in seen:
                seen.add(c)
                uniq.append(c)
        total = 0.0
        placed = 0
        fail = None
        for i, (x, y) in enumerate(uniq):
            reason = deny_reason(sim, "road", x, y)
            if not reason and sim.funds + EPS < sim.unit_cost("road"):
                reason = "现金不足"
            if reason:
                fail = (i, reason)
                break
            sim.place("road", x, y)
            placed += 1
            total += sim.unit_cost("road")
        if fail is None:
            return True, "", "placed=%d/%d" % (placed, len(uniq)), total
        return False, fail[1], "placed=%d/%d fail@%d %s" % (placed, len(uniq), fail[0], fail[1]), total
    if op == "place":
        bid, x, y = a["bid"], int(a["x"]), int(a["y"])
        if bid not in sim.by_id:
            return False, "未知建筑", "unknown bid " + bid, 0.0
        is_true = bool(true_mode and sim.true_allowed(bid))
        reason = deny_reason(sim, bid, x, y)
        if not reason:
            cost = sim.unit_cost(bid, is_true=is_true)
            if sim.funds + EPS < cost:
                reason = "现金不足"
            else:
                b = sim.place(bid, x, y, is_true=is_true)
                if b is None:
                    reason = "放置失败"
                else:
                    return True, "", "uid=%d paid=%.2f%s" % (b.uid, b.paid, " true" if is_true else ""), cost
        return False, reason, "deny: " + reason, float(sim.by_id[bid]["cost"])
    if op == "move":
        bid = a["bid"]
        fx, fy = int(a["from"][0]), int(a["from"][1])
        tx, ty = int(a["to"][0]), int(a["to"][1])
        target = None
        for b in sim.buildings:
            if b.bid == bid and b.x == fx and b.y == fy:
                target = b
                break
        if target is None:
            return False, "建筑不存在", "not found %s@%d,%d" % (bid, fx, fy), 0.0
        if target.is_gift:
            return False, "赠品不可移动", "gift", 0.0
        reason = deny_reason(sim, bid, tx, ty, ignore_uid=target.uid)
        if reason:
            return False, reason, "move deny: " + reason, 0.0
        ok = sim.move(target.uid, tx, ty)
        return ok, ("" if ok else "移动失败"), ("moved uid=%d" % target.uid if ok else "move failed"), 0.0
    if op == "demolish":
        bid, x, y = a["bid"], int(a["x"]), int(a["y"])
        target = next((b for b in sim.buildings if b.bid == bid and b.x == x and b.y == y), None)
        if target is None:
            return False, "建筑不存在", "not found", 0.0
        if target.is_gift:
            return False, "赠品不可拆除", "gift", 0.0
        sim.demolish(target.uid)
        return True, "", "demolished uid=%d" % target.uid, 0.0
    if op == "crop":
        x, y, crop = int(a["x"]), int(a["y"]), a["crop"]
        target = next((b for b in sim.buildings if b.bid == "farm" and b.x == x and b.y == y), None)
        if target is None:
            return False, "农田不存在", "farm not found", 0.0
        ok = sim.set_crop(target.uid, crop)
        return ok, ("" if ok else "作物切换失败"), "crop " + crop, 0.0
    return False, "未知操作", op, 0.0


def _plan_cost(sim, a, true_mode=False):
    if a["op"] == "place":
        bid = a["bid"]
        return float(sim.unit_cost(bid, is_true=bool(true_mode and sim.true_allowed(bid))))
    if a["op"] == "road":
        return float(sim.unit_cost("road")) * len({tuple(c) for c in a["cells"]})
    return 0.0


def _counts_and_cov(sim, grid, defs):
    counts = Counter()
    for b in sim.buildings:
        if b.bid == "fountain":
            continue
        counts[b.bid] += 1
    cov = coverage_of_state(sim, grid, defs)
    cat_counts = {}
    for bid, n in counts.items():
        cat = defs.get(bid, {}).get("cat", "?")
        cat_counts[cat] = cat_counts.get(cat, 0) + n
    return {"counts_bid": dict(sorted(counts.items())), "counts_cat": cat_counts, "coverage": cov,
            "road_tiles": counts.get("road", 0)}


def replay(plan, data, mode="fixed", stop_t=STOP_SAVE_T, grid=None, defs=None, sim=None, playthrough=1, true_mode=False):
    """mode: fixed (fail at scheduled tick, no compensation) or delayed (wait for funds, keep plan order)."""
    if grid is None or defs is None:
        grid = load_grid()[2]
        defs = data["by_id"]
    if sim is None:
        sim = make_sim(data, playthrough=playthrough)
        tutorial_setup(sim)
    dues = _due_times(plan)
    actions_log = []
    failures = []
    waits = []
    daily_snaps = {}
    ticks_total = 0
    # delayed queue per day: actions not yet done carry over
    delayed_pending = []  # list of (day, seq, action)
    waiting_since = None
    first_insufficient = None
    min_slack = {"slack": 1e18}
    prev_action_t = 0
    next_due_window = None
    wait_fixed_ticks = 0
    first_low_funds = None
    di = 0
    day_cursor = None
    snap_1079 = None
    snap_1065 = None
    limit_t = min(stop_t, DAYS * DAY_SEC)
    while sim.t < DAYS * DAY_SEC:
        t = sim.t
        if t == STOP_SAVE_T:
            snap_1079 = _snapshot(sim, grid, defs, "t1079")
        if t == R7_STOP_T:
            snap_1065 = _snapshot(sim, grid, defs, "t1065")
        if t >= limit_t and stop_t < DAYS * DAY_SEC:
            break
        day = t // DAY_SEC + 1
        local = t % DAY_SEC
        if mode == "fixed":
            if day_cursor != day:
                day_cursor = day
                di = 0
            day_list = dues.get(day, [])
            if di < len(day_list):
                na = day_list[di][2]
                ncost = _plan_cost(sim, na, true_mode)
                if sim.funds + EPS < ncost:
                    wait_fixed_ticks += 1
                    if first_low_funds is None:
                        first_low_funds = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local,
                                           "op": na["op"], "bid": na.get("bid", ""), "cost": round(ncost, 2),
                                           "funds": round(sim.funds, 2)}
            while di < len(day_list) and day_list[di][0] == local:
                dl, seq, a = day_list[di]
                di += 1
                pre_funds = sim.funds
                pre_buildings = len(sim.buildings)
                cost = _plan_cost(sim, a, true_mode)
                slack = sim.funds - cost
                if slack < min_slack["slack"]:
                    min_slack = {"slack": round(slack, 2), "day": day, "t": t, "op": a["op"],
                                 "bid": a.get("bid", ""), "cost": round(cost, 2), "funds": round(sim.funds, 2)}
                if sim.funds + EPS < cost and first_insufficient is None:
                    first_insufficient = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local,
                                          "op": a["op"], "bid": a.get("bid", ""), "cost": round(cost, 2),
                                          "funds": round(sim.funds, 2), "shortfall": round(cost - sim.funds, 2)}
                ok, reason, detail, spent = _do_action(sim, a, true_mode)
                row = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local, "op": a["op"],
                       "bid": a.get("bid", ""), "x": a.get("x"), "y": a.get("y"), "rot": a.get("rot", 0),
                       "cells": len(a.get("cells", [])) if a["op"] == "road" else None,
                       "ok": bool(ok), "reason": reason, "detail": detail,
                       "funds_before": round(pre_funds, 2), "funds_after": round(sim.funds, 2),
                       "cost": round(spent, 2), "planned_cost": round(cost, 2),
                       "buildings_after": len(sim.buildings)}
                actions_log.append(row)
                if not ok:
                    failures.append(row)
                if a.get("orig_ok") is not None:
                    row["orig_ok"] = a["orig_ok"]
        else:
            # delayed modes: scheduled actions enter pending queue; execute when affordable, no extra resources
            for dl, seq, a in dues.get(day, []):
                if dl == local:
                    delayed_pending.append((day, seq, a))
            if mode == "delayed":
                progressed = True
                while progressed and delayed_pending:
                    progressed = False
                    for idx, (d0, seq, a) in enumerate(delayed_pending):
                        if d0 > day:
                            continue
                        cost = _plan_cost(sim, a, true_mode)
                        if sim.funds + EPS < cost:
                            # wait for funds (block later actions to keep plan order)
                            if first_insufficient is None and d0 == day:
                                first_insufficient = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local,
                                                      "op": a["op"], "bid": a.get("bid", ""), "cost": round(cost, 2),
                                                      "funds": round(sim.funds, 2), "shortfall": round(cost - sim.funds, 2)}
                            break
                        pre_funds = sim.funds
                        ok, reason, detail, spent = _do_action(sim, a, true_mode)
                        row = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local, "op": a["op"],
                               "bid": a.get("bid", ""), "x": a.get("x"), "y": a.get("y"), "rot": a.get("rot", 0),
                               "cells": len(a.get("cells", [])) if a["op"] == "road" else None,
                               "ok": bool(ok), "reason": reason, "detail": detail,
                               "funds_before": round(pre_funds, 2), "funds_after": round(sim.funds, 2),
                               "cost": round(spent, 2), "planned_cost": round(cost, 2),
                               "buildings_after": len(sim.buildings), "scheduled_day": d0, "scheduled_seq": seq,
                               "delayed_s": (day - d0) * DAY_SEC + local - int(math.floor(DAY_SEC - float(a.get("at_remaining", 999.0))))}
                        actions_log.append(row)
                        if not ok:
                            failures.append(row)
                        del delayed_pending[idx]
                        progressed = True
                        break
                if delayed_pending and delayed_pending[0][0] <= day:
                    if waiting_since is None:
                        waiting_since = t
                elif waiting_since is not None:
                    waits.append({"day": day, "t_start": waiting_since, "gap": t - waiting_since})
                    waiting_since = None
            else:
                # delayed_skip: try any due pending action affordable now, keep the rest for later
                did_any = False
                blocked = False
                i = 0
                while i < len(delayed_pending):
                    d0, seq, a = delayed_pending[i]
                    if d0 > day:
                        i += 1
                        continue
                    cost = _plan_cost(sim, a, true_mode)
                    if sim.funds + EPS < cost:
                        blocked = True
                        if first_insufficient is None and d0 == day and not did_any:
                            first_insufficient = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local,
                                                  "op": a["op"], "bid": a.get("bid", ""), "cost": round(cost, 2),
                                                  "funds": round(sim.funds, 2), "shortfall": round(cost - sim.funds, 2)}
                        i += 1
                        continue
                    pre_funds = sim.funds
                    ok, reason, detail, spent = _do_action(sim, a, true_mode)
                    row = {"day": day, "t": t, "local": local, "remaining": DAY_SEC - local, "op": a["op"],
                           "bid": a.get("bid", ""), "x": a.get("x"), "y": a.get("y"), "rot": a.get("rot", 0),
                           "cells": len(a.get("cells", [])) if a["op"] == "road" else None,
                           "ok": bool(ok), "reason": reason, "detail": detail,
                           "funds_before": round(pre_funds, 2), "funds_after": round(sim.funds, 2),
                           "cost": round(spent, 2), "planned_cost": round(cost, 2),
                           "buildings_after": len(sim.buildings), "scheduled_day": d0, "scheduled_seq": seq,
                           "delayed_s": (day - d0) * DAY_SEC + local - int(math.floor(DAY_SEC - float(a.get("at_remaining", 999.0))))}
                    actions_log.append(row)
                    if not ok:
                        failures.append(row)
                    del delayed_pending[i]
                    did_any = True
                if blocked and not did_any and any(x[0] <= day for x in delayed_pending):
                    if waiting_since is None:
                        waiting_since = t
                elif waiting_since is not None:
                    waits.append({"day": day, "t_start": waiting_since, "gap": t - waiting_since})
                    waiting_since = None
        sim._tick(None)
        ticks_total += 1
        if local == DAY_SEC - 1:
            daily_snaps[day] = _snapshot(sim, grid, defs, "day%d" % day)
    if mode in ("delayed", "delayed_skip") and waiting_since is not None:
        waits.append({"day": sim.day, "t_start": waiting_since, "gap": sim.t - waiting_since})
    if sim.t >= DAYS * DAY_SEC:
        sim.finish_game()
    if snap_1079 is None:
        snap_1079 = _snapshot(sim, grid, defs, "final")
    res = {"sim": sim, "mode": mode, "actions_log": actions_log, "failures": failures, "waits": waits,
           "daily_snaps": daily_snaps, "snap_1079": snap_1079, "snap_1065": snap_1065,
           "first_insufficient": first_insufficient, "min_slack": min_slack,
           "first_low_funds": first_low_funds, "wait_fixed_s": wait_fixed_ticks,
           "pending_left": delayed_pending if mode in ("delayed", "delayed_skip") else [],
           "total_wait": round(sum(w["gap"] for w in waits), 1),
           "summary": getattr(sim, "summary_data", None)}
    return res


def _snapshot(sim, grid, defs, tag):
    cc = _counts_and_cov(sim, grid, defs)
    return {"tag": tag, "t": sim.t, "day": sim.day, "day_local": sim.t - (sim.day - 1) * DAY_SEC,
            "funds": round(sim.funds, 2), "stock": round(sim.stock, 2), "pop": sim.total_pop(),
            "buildings": len(sim.buildings), "actions": sim.actions,
            **cc}


def daily_rows(res):
    """Daily metrics from sim.daily (settled days) + snapshots; day 9 uses t=1079 snapshot + partial stats."""
    sim = res["sim"]
    snaps = res["daily_snaps"]
    rows = []
    daily = {d["day"]: d for d in sim.daily}
    for day in range(1, DAYS + 1):
        d = daily.get(day)
        s = snaps.get(day) or (res["snap_1079"] if day == DAYS else None)
        if s is None:
            raise RuntimeError("no snapshot for day %d" % day)
        if d is None:
            # day 9 not settled (stop_t=1079) -> use partial sim.day_stats + snapshot
            ds = sim.day_stats if sim.day == day else {}
            rows.append({"day": day, "partial": True,
                         "funds": s["funds"], "stock": s["stock"], "pop": s["pop"],
                         "gross": round(ds.get("gross_res", 0) + ds.get("gross_shop", 0), 2),
                         "gross_res": round(ds.get("gross_res", 0), 2), "gross_shop": round(ds.get("gross_shop", 0), 2),
                         "spend": round(ds.get("spend", 0), 2),
                         "actions": ds.get("actions", 0),
                         "residence": s["counts_cat"].get("residence", 0),
                         "commerce": s["counts_cat"].get("commerce", 0),
                         "farmland": s["counts_bid"].get("farm", 0) + s["counts_bid"].get("orchard", 0)
                         + s["counts_bid"].get("ranch", 0),
                         "fishery": s["counts_bid"].get("fishery", 0),
                         "production": s["counts_cat"].get("production", 0),
                         "public": s["counts_cat"].get("public", 0),
                         "decor": s["counts_cat"].get("scenery", 0),
                         "road_tiles": s["road_tiles"],
                         "coverage_pct": s["coverage"]["coverage_pct"],
                         "coverage_cells": s["coverage"]["covered_land"],
                         "coverage_by_cat": s["coverage"]["by_cat"]})
            continue
        rows.append({"day": day, "partial": False,
                     "funds": round(d["funds"], 2), "stock": round(d["stock"], 2), "pop": d["pop"],
                     "gross": round(d["gross_income"], 2), "gross_res": round(d["gross_res"], 2),
                     "gross_shop": round(d["gross_shop"], 2), "spend": round(d["spend"], 2),
                     "actions": d["actions"],
                     "residence": s["counts_cat"].get("residence", 0),
                     "commerce": s["counts_cat"].get("commerce", 0),
                     "farmland": s["counts_bid"].get("farm", 0) + s["counts_bid"].get("orchard", 0)
                     + s["counts_bid"].get("ranch", 0),
                     "fishery": s["counts_bid"].get("fishery", 0),
                     "production": s["counts_cat"].get("production", 0),
                     "public": s["counts_cat"].get("public", 0),
                     "decor": s["counts_cat"].get("scenery", 0),
                     "road_tiles": s["road_tiles"],
                     "coverage_pct": s["coverage"]["coverage_pct"],
                     "coverage_cells": s["coverage"]["covered_land"],
                     "coverage_by_cat": s["coverage"]["by_cat"]})
    return rows
