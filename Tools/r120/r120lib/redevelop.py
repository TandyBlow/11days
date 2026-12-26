# -*- coding: utf-8 -*-
"""M4 street redevelopment: atomic batch planner (move/swap/rotate/road/temp storage/preview/undo),
move-fee schemes A-H, redevelopment strategy variants and exploit checks."""
import copy
import math

from . import baseline
from . import policies
from .features import make_r120_sim
from .policies import TownStrategy, get_data, _slots, _dist_fountain


class TempStorage:
    """Holds detached buildings only inside one planning batch; no income, no cross-day hoarding."""
    def __init__(self, sim):
        self.sim = sim
        self.day = sim.day
        self.t = sim.t
        self.items = {}

    def put(self, b):
        if self.sim.day != self.day or self.t != self.sim.t:
            raise RuntimeError("temp storage cannot cross day/tick boundary")
        self.items[b.uid] = b

    def take(self, uid):
        return self.items.pop(uid, None)

    def assert_empty_for_day_end(self):
        if self.items:
            raise RuntimeError("temp storage must be empty before day end / Day10 export")

    def remaining(self):
        return len(self.items)


def _detach(sim, b):
    sim._clear_cells(b)
    if b.is_road:
        sim._unregister_road(b)
    if b in sim.buildings:
        sim.buildings.remove(b)
    if sim.by_id is not None and b.is_gift:
        return
    sim.by_uid.pop(b.uid, None)


def _attach(sim, b, x, y):
    b.x, b.y = x, y
    sim.buildings.append(b)
    sim.by_uid[b.uid] = b
    sim._set_cells(b, b.uid)
    if b.is_road:
        sim._register_road(b, b.uid)


def apply_batch(sim, moves=None, demolish=None, builds=None, rotate=None, storage=False, count_action=True):
    """Atomically validate and apply a batch of moves/demolitions/builds.
    moves: [{"uid":uid,"x":x,"y":y}]; demolish: [uid]; builds: [{"bid","x","y","crop"}]; rotate: {uid:1}.
    All-or-nothing: operates on a deep clone, commits by swapping __dict__.
    Returns {"ok":bool,"errors":[...],"fee":...,"moved":n,"storage":n}.
    """
    moves = moves or []
    demolish = demolish or []
    builds = builds or []
    rotate = rotate or {}
    clone = copy.deepcopy(sim)
    errors = []
    fee_total = 0.0
    moved = 0
    ts = TempStorage(clone)
    # 1) detach moved/demolished buildings into temp storage
    sel = {}
    for m in moves:
        b = clone.by_uid.get(m["uid"])
        if b is None or b.is_gift:
            errors.append("missing_or_gift:%s" % m["uid"])
            continue
        if m["uid"] in sel:
            continue
        sel[m["uid"]] = (b, m)
    for uid in demolish:
        b = clone.by_uid.get(uid)
        if b is None or b.is_gift:
            errors.append("demolish_missing:%s" % uid)
            continue
        sel[uid] = (b, None)
    for uid, (b, m) in sel.items():
        if m is not None and rotate.get(uid):
            if not b.d.get("swap_footprint"):
                errors.append("rotate_unsupported:%s" % b.bid)
                continue
        _detach(clone, b)
        if storage:
            ts.put(b)
        # fee rules
        if m is not None:
            scheme = clone.p["m4"].get("move_scheme", "A") if clone.flag.get("m4") else "A"
            fee = clone._move_fee(b) if clone.flag.get("m4") else 0.0
            fee_total += fee
    if errors:
        return {"ok": False, "errors": errors, "fee": 0.0, "moved": 0, "storage": 0}
    # 2) validate & place moved buildings at targets
    for uid, (b, m) in sel.items():
        if m is None:
            continue
        x, y = int(m["x"]), int(m["y"])
        d = b.d
        if rotate.get(uid) and d.get("swap_footprint"):
            nd = dict(d)
            nd["w"], nd["h"] = d["h"], d["w"]
            old = clone.by_id.get(b.bid)
            clone.by_id[b.bid] = nd
            ok = clone.can_place(b.bid, x, y)
            clone.by_id[b.bid] = old
            if ok:
                b.d = nd
                b.w, b.h = nd["w"], nd["h"]
        else:
            ok = clone.can_place(b.bid, x, y)
        if not ok:
            errors.append("move_invalid:%s->%d,%d" % (b.bid, x, y))
            continue
        _attach(clone, b, x, y)
        b.moved_at = clone.t
        if not b.is_road and b.d["cat"] == "commerce":
            scheme = clone.p["m4"].get("move_scheme", "A") if clone.flag.get("m4") else "A"
            if scheme == "B" or b.d.get("move_no_downtime"):
                b.down_until = -1.0
            else:
                b.down_until = max(b.down_until, clone.t + float(clone.rules["move_downtime"]))
        moved += 1
    if errors:
        return {"ok": False, "errors": errors, "fee": 0.0, "moved": 0, "storage": 0}
    # 3) builds (normal affordability/unlock checks)
    for bd in builds:
        bid = bd["bid"]
        if clone.place(bid, int(bd["x"]), int(bd["y"]), crop=bd.get("crop"), quiet=True) is None:
            errors.append("build_invalid:%s@%s,%s" % (bid, bd["x"], bd["y"]))
    if errors:
        return {"ok": False, "errors": errors, "fee": 0.0, "moved": 0, "storage": 0}
    # 4) fees & action accounting
    if fee_total > 0:
        clone.funds -= fee_total
        if clone.day_stats is not None:
            clone.day_stats["spend"] += fee_total
            clone.day_stats["spend_by_type"]["move"] = clone.day_stats["spend_by_type"].get("move", 0.0) + fee_total
        clone.ledger_add("move", cash=-fee_total, note="batch")
        clone.r120_flow["move_fee"] += fee_total
    if count_action:
        clone.actions += 1
        if clone.day_stats is not None:
            clone.day_stats["actions"] += 1
    clone._moves_total += len(sel)
    clone._tile_cache = None
    clone.dirty = True
    clone.dirty_routes = True
    clone._recompute()
    sim.__dict__.clear()
    sim.__dict__.update(clone.__dict__)
    return {"ok": True, "errors": [], "fee": round(fee_total, 2), "moved": moved,
            "storage": ts.remaining() if storage else 0}


class BatchSession:
    """Interactive-style session: preview, batch confirm, undo."""
    def __init__(self, sim):
        self.sim = sim
        self.history = []

    def preview(self, **kw):
        before = self._layout(self.sim)
        trial = copy.deepcopy(self.sim)
        res = apply_batch(trial, **kw)
        after = self._layout(trial) if res["ok"] else before
        return {"ok": res["ok"], "errors": res["errors"], "fee": res["fee"],
                "before": before, "after": after,
                "income_before": self._income(self.sim),
                "income_after": self._income(trial) if res["ok"] else self._income(self.sim)}

    def confirm(self, **kw):
        snap = copy.deepcopy(self.sim.__dict__)
        res = apply_batch(self.sim, **kw)
        if res["ok"]:
            self.history.append(snap)
        return res

    def undo(self):
        if not self.history:
            return False
        st = self.history.pop()
        self.sim.__dict__.clear()
        self.sim.__dict__.update(st)
        return True

    @staticmethod
    def _layout(sim):
        return sorted([[b.uid, b.bid, b.x, b.y, b.w, b.h] for b in sim.buildings if b.bid != "fountain"])

    @staticmethod
    def _income(sim):
        return round(sum(b.b.get("income_ps", 0.0) for b in sim.active_res) * 60.0 +
                     sum(b.b.get("sales_ps", 0.0) for b in sim.active_shop) * 60.0, 3)


def make_scheme_sim(scheme="A", flags_extra=None, params_extra=None, playthrough=1, seed=0):
    flags = {"m4": True}
    flags.update(flags_extra or {})
    params = {"m4": {"move_scheme": scheme, "fee_after_quota": 0.05}}
    for k, v in (params_extra or {}).items():
        params[k] = v
    sim = make_r120_sim(playthrough=playthrough, flags=flags, params=params)
    baseline.place_tutorial(sim)
    return sim


def run_redev_scheme(scheme, seed=1201, strategy="redevelopment", flags_extra=None, params_extra=None):
    sim = make_scheme_sim(scheme, flags_extra=flags_extra, params_extra=params_extra)
    sim, st = policies.run_strategy(sim, strategy, skill="optimizer", seed=seed)
    s = sim.summary_data
    ml = getattr(sim, "_move_log", [])
    uids = [m[1] for m in ml]
    repeat = sum(1 for u in set(uids) if uids.count(u) > 1)
    days = sorted(set(int((m[0]) // 120) + 1 for m in ml))
    return {
        "scheme": scheme, "strategy": strategy, "seed": seed,
        "final_funds": s["final_funds"], "final_pop": s["final_pop"],
        "total_income": s["total_income"], "total_spend": s["total_spend"],
        "move_count": len(ml), "move_fee": round(s["r120"]["flow"].get("move_fee", 0.0), 2),
        "repeat_moves": repeat, "first_need_day": days[0] if days else 0,
        "move_days": days, "buildings_touched": len(set(uids)),
        "ops": s["actions"], "fails": st.stats["fails"],
        "redev_ops": st.stats["redevelop_ops"],
    }


class PlannedMoveStrategy(TownStrategy):
    """daily_tidy / mid_replan / day9_replan: balanced play plus scheduled relocation bursts."""
    def __init__(self, variant, seed=0, flags=None, params=None):
        self.variant = variant
        self._flags = flags
        self._params = params
        super().__init__("redevelopment", skill="optimizer", seed=seed)

    def reset(self):
        super().reset()
        self._moves_done_today = 0
        self._last_day = 0

    def _do_moves(self, sim, k):
        n = 0
        for _ in range(k):
            if self._redevelop_once(sim, policies._summary(sim)):
                n += 1
        return n

    def choose(self, sim):
        if sim.day != self._last_day:
            self._last_day = sim.day
            self._moves_done_today = 0
        v = self.variant
        want = 0
        if v == "daily_tidy":
            want = 2 if sim.day >= 2 else 0
        elif v == "mid_replan":
            want = 6 if sim.day == 5 else 0
        elif v == "day9_replan":
            want = 6 if sim.day == 9 else (3 if sim.day == 8 else 0)
        if self._moves_done_today < want and sim.actions % 4 == 0:
            did = self._do_moves(sim, min(2, want - self._moves_done_today))
            self._moves_done_today += did
            if did:
                return None
        return super().choose(sim)


def run_variant(variant, scheme="A", seed=1201, flags_extra=None, params_extra=None):
    sim = make_scheme_sim(scheme, flags_extra=flags_extra, params_extra=params_extra)
    if variant == "never_move":
        sim, st = policies.run_strategy(sim, "balanced", skill="optimizer", seed=seed)
    else:
        st = PlannedMoveStrategy(variant, seed=seed)
        st.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        while sim.t < total:
            sim._tick(st)
        sim._finalize_game()
    s = sim.summary_data
    ml = getattr(sim, "_move_log", [])
    return {
        "variant": variant, "scheme": scheme, "seed": seed,
        "final_funds": s["final_funds"], "final_pop": s["final_pop"],
        "total_income": s["total_income"], "total_spend": s["total_spend"],
        "move_count": len(ml), "move_fee": round(s["r120"]["flow"].get("move_fee", 0.0), 2),
        "repeat_moves": sum(1 for u in set(m[1] for m in ml) if [x[1] for x in ml].count(u) > 1),
        "first_need_day": (sorted(set(int(m[0] // 120) + 1 for m in ml)) or [0])[0],
        "buildings_touched": len(set(m[1] for m in ml)),
        "ops": s["actions"], "fails": st.stats["fails"],
    }


def exploit_checks():
    """Counterexamples: refund arbitrage, free-move fidgeting, rebate double-claim, storage hoarding."""
    out = {}
    # 1) clean refund cycles: road buy->demolish x10 (expect 0 net), harbor_hut buy->demolish x10 (70% refund)
    sim = make_scheme_sim("A")
    f0 = sim.funds
    for _ in range(10):
        b = sim.place("road", 30, 44, quiet=True)
        if b:
            sim.demolish(b.uid, quiet=True)
    out["road_refund_cycle_net"] = round(sim.funds - f0, 4)
    sim2 = make_scheme_sim("A")
    f0 = sim2.funds
    for _ in range(10):
        b = sim2.place("harbor_hut", 32, 36, quiet=True)
        if b:
            sim2.demolish(b.uid, quiet=True)
    out["building_cycle_net"] = round(sim2.funds - f0, 4)
    out["building_cycle_expected"] = round(-10 * 83.0 * 0.3, 4)
    # 2) free-move fidgeting: move one hut back and forth under A (free) vs G (20%)
    res = {}
    for scheme in ("A", "G"):
        s = make_scheme_sim(scheme)
        s.place("garden_cabin", 32, 36)
        for _ in range(10):
            s._tick(None)
        b = [x for x in s.buildings if x.bid == "garden_cabin"][0]
        f0 = s.funds
        inc0 = b.income_total
        okn = 0
        for k in range(10):
            tx, ty = (36, 34) if k % 2 == 0 else (32, 36)
            if s.move(b.uid, tx, ty):
                okn += 1
        for _ in range(30):
            s._tick(None)
        res[scheme] = {"moves": okn, "income_delta": round(b.income_total - inc0, 3),
                       "funds_delta": round(s.funds - f0, 3),
                       "move_fee": round(s.r120_flow["move_fee"], 2)}
    out["fidget_A_vs_G"] = res
    # 3) combo rebate: country_market = farm + ranch + market with 10% build rebate (paid buildings)
    flags = {"m1": True}
    params = {"m1": {"trigger": "A"}}
    from .features import make_r120_sim
    from .policies import _slots, get_skeleton
    blocks, parents = get_skeleton()
    s = make_r120_sim(flags=flags, params=params)
    s.day = 7
    s.funds = 20000.0
    s.day_stats["start_funds"] = s.funds
    chain = []
    cur = 12
    while cur >= 0:
        chain.append(cur)
        cur = parents[cur]
    for i in reversed(chain):
        bx, by = blocks[i]
        s.place("road", bx, by, quiet=True)
    def _find_bid_slot(bid):
        for sl in (_slots().get(bid) or []):
            if 12 in sl["adj"] and s.can_place(bid, sl["x"], sl["y"]):
                return sl
        return None
    def _place_adj(bid, rect):
        d = s.data["by_id"][bid]
        w, h = d["w"], d["h"]
        ax, ay, aw, ah = rect
        for y in range(max(0, ay - h - 1), min(s.h - h, ay + ah + 2)):
            for x in range(max(0, ax - w - 1), min(s.w - w, ax + aw + 2)):
                gx = max(0, max(x, ax) - min(x + w, ax + aw))
                gy = max(0, max(y, ay) - min(y + h, ay + ah))
                if max(gx, gy) > 1:
                    continue
                if s.can_place(bid, x, y):
                    return s.place(bid, x, y, active=True, quiet=True)
        return None
    mslot = _find_bid_slot("market")
    mk = s.place("market", mslot["x"], mslot["y"], active=True, quiet=True) if mslot else None
    fm = _place_adj("farm", (mk.x, mk.y, mk.w, mk.h)) if mk else None
    rn = _place_adj("ranch", (mk.x, mk.y, mk.w, mk.h)) if mk else None
    s._recompute()
    rb1 = s.r120_flow["combo_rebate"]
    inst = [c["combo"] for c in s._combo_instances]
    # move market away and back: rebate must not be re-claimed for the same buildings
    moved = False
    if mk is not None:
        for sl in (_slots().get("market") or []):
            if 12 in sl["adj"] and s.can_place("market", sl["x"], sl["y"], ignore_uid=mk.uid):
                moved = s.move(mk.uid, sl["x"], sl["y"])
                break
        s._recompute()
    rb2 = s.r120_flow["combo_rebate"]
    out["combo_rebate_once"] = {"members_placed": [bool(mk), bool(fm), bool(rn)],
                                "combos": inst, "rebate_first": round(rb1, 2),
                                "rebate_after_move": round(rb2, 2), "move_ok": moved}
    # 4) temp storage cannot cross tick/day
    s3 = make_scheme_sim("A")
    ts = TempStorage(s3)
    b = [x for x in s3.buildings if x.bid == "harbor_hut"][0]
    ts.put(b)
    s3.t += 1
    try:
        ts.put(b)
        out["storage_boundary"] = {"cross_tick_blocked": False}
    except RuntimeError:
        out["storage_boundary"] = {"cross_tick_blocked": True}
    try:
        ts.assert_empty_for_day_end()
        out["storage_boundary"]["nonempty_blocked"] = False
    except RuntimeError:
        out["storage_boundary"]["nonempty_blocked"] = True
    return out
