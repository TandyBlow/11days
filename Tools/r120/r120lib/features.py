# -*- coding: utf-8 -*-
"""R12.0 experimental engine layer: subclasses the reference Sim with independent M1-M5 switches.

All switches off -> methods delegate to the unmodified R11.7.1 Sim (econlab.engine).
No formal runtime/data/asset files are modified; only in-memory overrides driven by config.
"""
import copy
import heapq
import math
from collections import deque

from .baseline import Sim, EPS, INF, load_map, formal_data, fz
from .combos import detect_combos, COMBO_BY_ID
from . import config as C

LAND, SHALLOW, SEA, ROCK = 0, 1, 2, 3


def merge_params(params):
    p = copy.deepcopy(C.DEFAULT_CONFIG)
    for k, v in (params or {}).items():
        if isinstance(v, dict) and isinstance(p.get(k), dict):
            p[k].update(copy.deepcopy(v))
        else:
            p[k] = copy.deepcopy(v)
    return p


def normalize_flags(flags):
    f = {"m1": False, "m2": "A", "m3": False, "m4": False, "m5": False, "revenue_boost": 0.0}
    for k, v in (flags or {}).items():
        f[k] = v
    if f.get("m2") is True:
        f["m2"] = "C"
    if f.get("m2") in (None, False):
        f["m2"] = "A"
    return f


def _in_tick_features(flag):
    return (flag.get("m2") in ("B", "C", "D", "E") or bool(flag.get("m3")) or
            (bool(flag.get("m5")) and True))


class R120Sim(Sim):
    def __init__(self, game_map, data, playthrough=1, flags=None, params=None, ledger=False,
                 init_fountain=True):
        self.flag = normalize_flags(flags)
        self.p = merge_params(params)
        self._combo_instances = []
        self._combo_per_uid = {}
        self._combo_range = {}
        self._combo_flags = set()
        self._combo_cap_bonus = 0.0
        self._combo_rebated = set()
        self._moves_today = 0
        self._moves_total = 0
        self._first_move_used = False
        self._m2_cov = {}
        self._traffic = {}
        self._b_sales = {}
        self._combo_since = {}
        self._move_log = []
        self.rock_dist = None
        self._intersection_cells = None
        self.r120_flow = self._new_r120_flow()
        self.r120_daily = []
        self._r120_flow_mark = dict(self.r120_flow)
        self.combo_log = []
        super().__init__(game_map, data, playthrough=playthrough, ledger=ledger,
                         init_fountain=init_fountain)

    @staticmethod
    def _new_r120_flow():
        return {"potential_demand": 0.0, "reachable_demand": 0.0, "decay_loss": 0.0,
                "fulfilled": 0.0, "unmet_capacity": 0.0, "unmet_stock": 0.0,
                "unmet_no_route": 0.0, "coverage_extra": 0.0, "combo_rebate": 0.0,
                "move_fee": 0.0, "ops_count": 0}

    # ---------- helpers ----------
    def inventory_cap(self):
        cap = super().inventory_cap()
        if self.flag.get("m1"):
            cap += getattr(self, "_combo_cap_bonus", 0.0)
        return cap

    def _ensure_terrain_data(self):
        if self.rock_dist is None:
            W, H, cells = self.w, self.h, self.cells
            INF8 = 255
            dist = bytearray([INF8]) * (W * H)
            dq = deque()
            for i, c in enumerate(cells):
                if c == ROCK:
                    dist[i] = 0
                    dq.append(i)
            while dq:
                i = dq.popleft()
                d = dist[i] + 1
                if d >= INF8:
                    continue
                x, y = i % W, i // W
                if x > 0 and dist[i - 1] > d:
                    dist[i - 1] = d
                    dq.append(i - 1)
                if x + 1 < W and dist[i + 1] > d:
                    dist[i + 1] = d
                    dq.append(i + 1)
                if y > 0 and dist[i - W] > d:
                    dist[i - W] = d
                    dq.append(i - W)
                if y + 1 < H and dist[i + W] > d:
                    dist[i + W] = d
                    dq.append(i + W)
            self.rock_dist = dist
        if self._intersection_cells is None:
            # macro road cells that connect horizontal and vertical road blocks (4-neighbour degree >= 3)
            ra = self.road_at
            W, H = self.w, self.h
            inter = []
            for y in range(H):
                for x in range(W):
                    i = y * W + x
                    if ra[i] < 0:
                        continue
                    deg = 0
                    if x > 0 and ra[i - 1] >= 0:
                        deg += 1
                    if x + 1 < W and ra[i + 1] >= 0:
                        deg += 1
                    if y > 0 and ra[i - W] >= 0:
                        deg += 1
                    if y + 1 < H and ra[i + W] >= 0:
                        deg += 1
                    if deg >= 3:
                        inter.append((x, y))
            self._intersection_cells = inter

    def _combo_prepass(self):
        combo = detect_combos(self, self.p["m1"])
        self._combo_instances = combo["instances"]
        self._combo_per_uid = combo["per_uid"]
        self._combo_range = combo["range_bonus"]
        self._combo_flags = combo["flags"]
        self._combo_cap_bonus = combo["cap_bonus"]
        # combo maintenance timer for M5 growth
        for inst in combo["instances"]:
            for u in inst["uids"]:
                self._combo_since.setdefault(u, self.t)
        # build rebate once per building (paid back at first active recompute)
        rebate = combo.get("rebate", {})
        for b in self.buildings:
            if b.uid in self._combo_rebated or b.is_road or b.is_gift or b.paid <= 0:
                continue
            pct = rebate.get(b.uid, 0.0)
            if pct > 0.0 and b.state == 1:
                amt = b.paid * min(0.5, pct)
                self.funds += amt
                self.flow["refund"] += amt
                if self.day_stats is not None:
                    self.day_stats["refund"] += amt
                self.ledger_add("combo_rebate", cash=amt, note=b.bid)
                self.r120_flow["combo_rebate"] += amt
                self._combo_rebated.add(b.uid)
        return combo

    # ---------- public facility service recompute (M1 range / M2 road service) ----------
    def _road_reach_dist(self, facility, r_eff, cache):
        key = (facility.uid, round(float(r_eff), 2))
        if key in cache:
            return cache[key]
        limit = int(math.ceil(r_eff)) + 1
        W, H = self.w, self.h
        ra = self.road_at
        root = self.root_set
        src = [i for i in (self.adj_road.get(facility.uid) or []) if i in root]
        dist = {}
        buckets = [[] for _ in range(limit + 2)]
        for i in src:
            if i not in dist:
                dist[i] = 0
                buckets[0].append(i)
        for di in range(limit + 1):
            bl = buckets[di]
            while bl:
                i = bl.pop()
                if dist.get(i) != di:
                    continue
                nd = di + 1
                if nd > limit:
                    continue
                x, y = i % W, i // W
                for jx, jy in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                    if jx < 0 or jy < 0 or jx >= W or jy >= H:
                        continue
                    j = jy * W + jx
                    if (j in root or fz.is_plaza_cell(jx, jy)) and nd < dist.get(j, INF):
                        dist[j] = nd
                        buckets[nd].append(j)
        cache[key] = dist
        return dist

    def _reach_ok(self, consumer, facility, r_eff, road_mode, cache):
        if not road_mode:
            from .baseline import rect_dist
            return rect_dist(consumer.x, consumer.y, consumer.w, consumer.h,
                             facility.x, facility.y, facility.w, facility.h) <= r_eff + EPS
        dist = self._road_reach_dist(facility, r_eff, cache)
        if not dist:
            return False
        for i in self.adj_road.get(consumer.uid) or ():
            v = dist.get(i)
            if v is not None and v + 1 <= r_eff + EPS:
                return True
        return False

    def _recompute_public(self):
        """Recompute public/scenery aura eligibility with M1 range bonus and/or M2 road distance."""
        from .baseline import rect_dist
        m2 = self.flag["m2"]
        road_mode = m2 in ("B", "C", "D", "E")
        active = [b for b in self.buildings if b.state == 1]
        res = [b for b in active if b.d["cat"] == "residence" and b.accessible]
        prod = [b for b in active if b.d["cat"] == "production"]
        com = [b for b in active if b.d["cat"] == "commerce"]
        clinics = [b for b in active if b.bid == "clinic"]
        markets = [b for b in active if b.bid == "market"]
        wells = [b for b in active if b.bid == "well"]
        clocks = [b for b in active if b.bid == "clock_tower"]
        lookouts = [b for b in active if b.bid == "lookout"]
        lamps = [b for b in active if b.bid == "lamp"]
        benches = [b for b in active if b.bid == "bench"]
        rb = self._combo_range if self.flag["m1"] else {}
        cache = {}
        rules = self.rules

        def r_eff(f):
            return float(f.d.get("radius", 0.0)) + float(rb.get(f.uid, 0.0))

        def any_ok(consumer, facs):
            for f in facs:
                if self._reach_ok(consumer, f, r_eff(f), road_mode, cache):
                    return f
            return None

        def euclid_ok(consumer, facs):
            for f in facs:
                if rect_dist(consumer.x, consumer.y, consumer.w, consumer.h,
                             f.x, f.y, f.w, f.h) <= r_eff(f) + EPS:
                    return f
            return None

        # residences
        for b in res:
            d = b.d
            bb = b.b
            old_clock = float(bb.get("breakdown", {}).get("clock_pct", 0.0))
            # life (clinic)
            if d.get("no_life"):
                bb["life_ps"] = 0.0
                b.effects.discard("clinic_life")
            else:
                cl = any_ok(b, clinics)
                life_red = cl.d["clinic_life_discount"] if cl else 0.0
                bb["life_ps"] = bb["pop"] / 60.0 * rules["life_per_min"] * (1.0 - life_red)
                if cl:
                    b.effects.add("clinic_life")
                else:
                    b.effects.discard("clinic_life")
            # demand (market + bench)
            mk = any_ok(b, markets)
            dem_mult = 1.0
            if mk:
                dem_mult += mk.d["market_demand_bonus"]
                b.effects.add("market_demand")
            else:
                b.effects.discard("market_demand")
            bn = euclid_ok(b, benches) if road_mode else any_ok(b, benches)
            if bn:
                dem_mult += bn.d["bench_demand_bonus"]
                b.effects.add("bench_demand")
            else:
                b.effects.discard("bench_demand")
            bb["demand_ps"] = bb["pop"] / 60.0 * rules["shop_per_min"] * dem_mult
            # income clock
            ck = any_ok(b, clocks)
            new_clock = ck.d["clock_bonus"] if ck else 0.0
            mult = float(bb.get("mult", 1.0)) - old_clock + new_clock
            bb["mult"] = mult
            if "breakdown" in bb:
                bb["breakdown"]["clock_pct"] = new_clock
            bb["income_ps"] = d["income"] / 60.0 * mult
            if ck:
                b.effects.add("clock_tower_res")
            else:
                b.effects.discard("clock_tower_res")

        # production
        for b in prod:
            d = b.d
            bb = b.b
            if b.bid == "farm":
                well_ok = any_ok(b, wells) is not None
                yld = self.crops[b.crop]["yield"] * (1.25 if well_ok else 1.0)
                base_cyc = self.crops[b.crop]["cycle"]
                bb["yield"] = yld
                if well_ok:
                    b.effects.add("well_bonus")
                else:
                    b.effects.discard("well_bonus")
            elif b.bid == "orchard":
                well_ok = any_ok(b, wells) is not None
                bb["yield"] = d["out"] * (1.25 if well_ok else 1.0)
                base_cyc = d["cycle"]
                if well_ok:
                    b.effects.add("well_bonus")
                else:
                    b.effects.discard("well_bonus")
            elif b.bid == "fishery":
                base_cyc = d["cycle"]
            else:
                base_cyc = d["cycle"]
            ck = any_ok(b, clocks)
            clock_rate = 1.0 + (ck.d["clock_bonus"] if ck else 0.0)
            bb["cycle"] = base_cyc / clock_rate
            if b.bid == "orchard":
                bb["first"] = d.get("first_cycle", d["cycle"]) / clock_rate
            else:
                bb["first"] = base_cyc / clock_rate
            if ck:
                b.effects.add("clock_tower_prod")
            else:
                b.effects.discard("clock_tower_prod")

        # commerce
        for b in com:
            d = b.d
            bb = b.b
            lk = any_ok(b, lookouts)
            bonus = lk.d["lookout_dist_bonus"] if lk else 0.0
            bb["dist"] = float(d["dist"]) + bonus
            if "breakdown" in bb:
                bb["breakdown"]["lookout_dist_bonus"] = bonus
            if lk:
                b.effects.add("lookout_dist")
            else:
                b.effects.discard("lookout_dist")
            lp = any_ok(b, lamps)
            nm = 1.0 + (lp.d["lamp_night_sales"] if lp else 0.0)
            bb["night_mult"] = nm
            if "breakdown" in bb:
                bb["breakdown"]["night_pct"] = lp.d["lamp_night_sales"] if lp else 0.0
            if lp:
                b.effects.add("lamp_night_aura")
            else:
                b.effects.discard("lamp_night_aura")

        # M2-E public coverage bonus for residence demand
        self._m2_cov = {}
        if m2 == "E":
            items = self.p["m2"].get("coverage_items", {})
            capb = float(self.p["m2"].get("coverage_bonus", 0.30))
            facs = [b for b in active if b.bid in items]
            for b in res:
                total = 0.0
                seen_types = set()
                for f in facs:
                    if f.bid in seen_types:
                        continue
                    if self._reach_ok(b, f, r_eff(f), True, cache):
                        seen_types.add(f.bid)
                        total += float(items[f.bid])
                self._m2_cov[b.uid] = min(capb, total)

    # ---------- buffs override ----------
    def _compute_buffs(self):
        f = self.flag
        m2 = f["m2"]
        needs = (f["m1"] or f["m3"] or f["m5"] or float(f.get("revenue_boost", 0.0)) != 0.0 or
                 m2 in ("B", "C", "D", "E"))
        if not needs:
            self._combo_instances = []
            return super()._compute_buffs()
        combo = self._combo_prepass() if f["m1"] else None
        super()._compute_buffs()
        if m2 in ("B", "C", "D", "E") or (f["m1"] and self._combo_range):
            self._recompute_public()

        # M3 demand differentiation + amenity penalty
        if f["m3"]:
            dm = self.p["m3"].get("demand_mult", {}) or {}
            pen = float(self.p["m3"].get("amenity_penalty", 0.0))
            clinics = [b for b in self.buildings if b.state == 1 and b.bid == "clinic"]
            markets = [b for b in self.buildings if b.state == 1 and b.bid == "market"]
            from .baseline import rect_dist
            for b in self.active_res:
                if b.d["cat"] != "residence" or not b.accessible:
                    continue
                mult = float(dm.get(b.bid, 1.0))
                if mult != 1.0:
                    b.b["demand_ps"] *= mult
                    if "breakdown" in b.b:
                        b.b["breakdown"]["m3_demand_mult"] = mult
                if pen > 0.0 and b.bid == "apartment":
                    r = b.d.get("apt_range", 8)
                    has_c = any(rect_dist(b.x, b.y, b.w, b.h, c.x, c.y, c.w, c.h) <= r + EPS for c in clinics)
                    has_m = any(rect_dist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= r + EPS for m in markets)
                    if not (has_c and has_m):
                        old_pop = b.b.get("pop", 0.0)
                        new_pop = int(math.floor(old_pop * (1.0 - pen) + 1e-9))
                        ratio = new_pop / old_pop if old_pop > 0 else 1.0
                        b.b["pop"] = new_pop
                        b.b["life_ps"] *= ratio
                        b.b["demand_ps"] *= ratio
                        b.b["breakdown_pop"]["m3_amenity_penalty"] = -pen

        # M1 rewards
        if f["m1"] and combo:
            per = self._combo_per_uid
            for b in self.active_res:
                pu = per.get(b.uid)
                if not pu:
                    continue
                inc = float(pu.get("income_res", 0.0))
                dem = float(pu.get("demand_res", 0.0))
                popb = float(pu.get("pop_res", 0.0))
                if inc:
                    b.b["income_ps"] *= (1.0 + inc)
                    b.b["mult"] = b.b.get("mult", 1.0) + inc
                    b.b["breakdown"]["combo_income_pct"] = inc
                    b.effects.add("combo_bonus")
                if dem:
                    b.b["demand_ps"] *= (1.0 + dem)
                    b.b["breakdown"]["combo_demand_pct"] = dem
                    b.effects.add("combo_bonus")
                if popb:
                    old_pop = b.b.get("pop", 0.0)
                    new_pop = int(math.floor(old_pop * (1.0 + popb) + 1e-9))
                    ratio = new_pop / old_pop if old_pop > 0 else 1.0
                    b.b["pop"] = new_pop
                    b.b["life_ps"] *= ratio
                    b.b["demand_ps"] *= ratio
                    b.b["breakdown_pop"]["combo_pop_pct"] = popb
                    b.effects.add("combo_bonus")
            fb_list = [x for x in self.active_scenery if x.bid == "flowerbed"] if "flowerbed_all_shop" in self._combo_flags else []
            for b in self.active_shop:
                pu = per.get(b.uid)
                if not pu:
                    continue
                price = float(pu.get("price_shop", 0.0))
                sales = float(pu.get("sales_shop", 0.0))
                night = float(pu.get("night_shop", 0.0))
                sdist = float(pu.get("shop_dist", 0.0))
                if price:
                    b.b["price"] *= (1.0 + price)
                    b.b["breakdown"]["combo_price_pct"] = price
                    b.effects.add("combo_bonus")
                if sales:
                    b.b["sales_ps"] *= (1.0 + sales)
                    b.b["breakdown"]["combo_sales_pct"] = sales
                    b.effects.add("combo_bonus")
                if night:
                    b.b["night_mult"] *= (1.0 + night)
                    b.b["breakdown"]["combo_night_pct"] = night
                    b.effects.add("combo_bonus")
                if sdist:
                    b.b["dist"] += sdist
                    b.effects.add("combo_bonus")
                if fb_list and b.bid not in ("cafe", "flower_shop"):
                    for fb in fb_list:
                        if self._is_adj(b, fb):
                            fb_pct = fb.d.get("adj_shop_price", 0.08)
                            b.b["price"] *= (1.0 + fb_pct)
                            b.b["breakdown"]["flowerbed_pct"] = fb_pct
                            b.effects.add("flowerbed_shop_bonus")
                            b.effects.add("combo_capability")
                            break
            wells = [x for x in self.active_public if x.bid == "well"]
            from .baseline import rect_dist
            for b in self.active_prod:
                pu = per.get(b.uid)
                if not pu:
                    continue
                prod = float(pu.get("prod_prod", 0.0))
                if prod:
                    b.b["yield"] *= (1.0 + prod)
                    b.effects.add("combo_bonus")
                if "well_all_prod" in self._combo_flags and b.bid in ("fishery", "ranch"):
                    for wl in wells:
                        if rect_dist(b.x, b.y, b.w, b.h, wl.x, wl.y, wl.w, wl.h) <= wl.d["radius"] + EPS:
                            b.b["yield"] *= 1.25
                            b.effects.add("well_bonus")
                            b.effects.add("combo_capability")
                            break

        # M5 terrain + growth
        if f["m5"]:
            self._apply_m5()

        # equal-revenue control
        rboost = float(f.get("revenue_boost", 0.0))
        if rboost:
            for b in self.active_res:
                if b.accessible:
                    b.b["income_ps"] *= (1.0 + rboost)
                    b.b["mult"] = b.b.get("mult", 1.0) + rboost
            for b in self.active_shop:
                b.b["price"] *= (1.0 + rboost)

    def _compute_traffic(self):
        min_tr = self.p["m3"].get("min_traffic", {}) or {}
        traffic = {}
        for r in self.active_res:
            if not r.accessible:
                continue
            for dist, suid in (self.routes.get(r.uid) or []):
                traffic[suid] = traffic.get(suid, 0.0) + float(r.b.get("pop", 0.0))
        self._traffic = traffic
        self._traffic_factor = {}
        for s in self.active_shop:
            need = float(min_tr.get(s.bid, 0.0))
            tr = float(traffic.get(s.uid, 0.0))
            self._traffic_factor[s.uid] = 1.0 if need <= 0 else min(1.0, tr / need)

    def _apply_m5(self):
        p = self.p["m5"]
        from .baseline import rect_dist
        if p.get("terrain"):
            self._ensure_terrain_data()
            rules = p.get("terrain_bonus", {}) or {}
            fb = self.fountain
            fx, fy, fw, fh = (fb.x, fb.y, fb.w, fb.h) if fb is not None else (27, 52, 8, 8)
            for rule_name, rule in rules.items():
                ids = set(rule.get("ids", []))
                rng = float(rule.get("range", 0.0))
                bonus = float(rule.get("bonus", 0.0))
                if not ids or bonus <= 0:
                    continue
                for b in self.buildings:
                    if b.state != 1 or b.bid not in ids or b.d["cat"] == "road":
                        continue
                    ok = False
                    if rule_name == "fountain":
                        ok = rect_dist(b.x, b.y, b.w, b.h, fx, fy, fw, fh) <= rng + EPS
                    elif rule_name == "coast":
                        d = 255
                        for yy in range(b.y, b.y + b.h):
                            base = yy * self.w
                            for xx in range(b.x, b.x + b.w):
                                v = self.wdist[base + xx]
                                if v < d:
                                    d = v
                        ok = d <= rng
                    elif rule_name == "rock":
                        d = 255
                        for yy in range(b.y, b.y + b.h):
                            base = yy * self.w
                            for xx in range(b.x, b.x + b.w):
                                v = self.rock_dist[base + xx]
                                if v < d:
                                    d = v
                        ok = d <= rng
                    elif rule_name == "intersection":
                        ok = any(rect_dist(b.x, b.y, b.w, b.h, ix, iy, 1, 1) <= rng + EPS
                                 for ix, iy in self._intersection_cells)
                    if not ok:
                        continue
                    if b.d["cat"] == "residence" and b.accessible:
                        b.b["income_ps"] *= (1.0 + bonus)
                        b.b["breakdown"]["m5_" + rule_name] = bonus
                        b.effects.add("m5_terrain")
                    elif b.d["cat"] == "commerce":
                        if rule_name == "intersection":
                            b.b["sales_ps"] *= (1.0 + bonus)
                        else:
                            b.b["price"] *= (1.0 + bonus)
                        b.b["breakdown"]["m5_" + rule_name] = bonus
                        b.effects.add("m5_terrain")
                    elif b.d["cat"] == "production":
                        b.b["yield"] *= (1.0 + bonus)
                        b.effects.add("m5_terrain")
        if p.get("growth"):
            per = float(p.get("growth_per_day", 0.02))
            cap = float(p.get("growth_cap", 0.20))
            mode = p.get("growth_mode", "days")
            for b in self.buildings:
                if b.state != 1 or b.is_road or b.bid in ("fountain", "heart_of_sea"):
                    continue
                if mode == "combo":
                    since = self._combo_since.get(b.uid)
                    if since is None:
                        continue
                    days = max(0.0, (self.t - since) / float(self.rules["day_seconds"]))
                elif mode == "sales":
                    units = self._b_sales.get(b.uid, 0.0)
                    days = units / 100.0
                else:
                    anchor = b.finish_at
                    if p.get("lose_growth_on_move") and b.moved_at >= 0:
                        anchor = b.moved_at
                    days = max(0.0, (self.t - anchor) / float(self.rules["day_seconds"]))
                g = min(cap, per * days)
                if g <= 0:
                    continue
                if b.d["cat"] == "residence" and b.accessible:
                    b.b["income_ps"] *= (1.0 + g)
                    b.b["breakdown"]["m5_growth"] = g
                    b.effects.add("m5_growth")
                elif b.d["cat"] == "commerce":
                    b.b["price"] *= (1.0 + g)
                    b.b["sales_ps"] *= (1.0 + g)
                    b.b["breakdown"]["m5_growth"] = g
                    b.effects.add("m5_growth")
                elif b.d["cat"] == "production":
                    b.b["yield"] *= (1.0 + g)
                    b.effects.add("m5_growth")

    # ---------- routes override for M2 fixed range ----------
    def _compute_routes(self):
        m2 = self.flag["m2"]
        if m2 not in ("B", "C", "D", "E"):
            return super()._compute_routes()
        R = self.p["m2"]["range"]
        if isinstance(R, str):
            all_range = True
            Rnum = float(self.w + self.h)
        else:
            all_range = False
            Rnum = float(R)
        routes = {}
        shops = [b for b in self.active_shop if b.accessible and self.adj_road.get(b.uid)]
        root = self.root_set
        if shops:
            W, H = self.w, self.h
            dget = dict.get
            shop_maps = []
            for s in shops:
                bonus = float(s.b.get("dist", 0.0)) - float(s.d["dist"])
                sdist = Rnum + bonus
                limit = int(math.ceil(sdist)) + 1
                dist = {}
                buckets = [[] for _ in range(limit + 2)]
                for i in self.adj_road[s.uid]:
                    if i not in dist:
                        dist[i] = 0
                        buckets[0].append(i)
                for di in range(limit + 1):
                    bl = buckets[di]
                    while bl:
                        i = bl.pop()
                        if dget(dist, i) != di:
                            continue
                        nd = di + 1
                        if nd > limit:
                            continue
                        x = i % W
                        y = i // W
                        for jx, jy in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                            if jx < 0 or jy < 0 or jx >= W or jy >= H:
                                continue
                            j = jy * W + jx
                            if (j in root or fz.is_plaza_cell(jx, jy)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                shop_maps.append((s.uid, sdist, dist))
            for r in self.active_res:
                if not r.accessible:
                    continue
                radj = self.adj_road.get(r.uid)
                if not radj:
                    continue
                lst = []
                for suid, sdist, dist in shop_maps:
                    best = -1
                    for i in radj:
                        v = dist.get(i)
                        if v is not None and v + 1 <= sdist + EPS and (best < 0 or v < best):
                            best = v
                    if best >= 0:
                        lst.append((best + 1, suid))
                lst.sort()
                if lst:
                    routes[r.uid] = lst
        self.routes = routes

    # ---------- move override for M4 ----------
    def _move_fee(self, b):
        scheme = self.p["m4"].get("move_scheme", "A") if self.flag["m4"] else "A"
        cost = float(b.d.get("cost", 0.0))
        if scheme in ("A", "B"):
            return 0.0
        if scheme == "C":
            return 0.0 if self._moves_today < 1 else float(self.p["m4"].get("fee_after_quota", 0.05)) * cost
        if scheme == "D":
            return 0.0 if self._moves_today < 3 else float(self.p["m4"].get("fee_after_quota", 0.05)) * cost
        if scheme == "E":
            return 0.05 * cost
        if scheme == "F":
            return 0.10 * cost
        if scheme == "G":
            return 0.20 * cost
        if scheme == "H":
            return 0.0 if not self._first_move_used else 0.10 * cost
        return 0.0

    def move(self, uid, x, y, quiet=False):
        if not self.flag["m4"]:
            return super().move(uid, x, y, quiet)
        b = self.by_uid.get(uid)
        if b is None or b.is_gift or (b.x == x and b.y == y):
            return False
        scheme = self.p["m4"].get("move_scheme", "A")
        fee = self._move_fee(b)
        if self.funds + EPS < fee:
            return False
        ok = super().move(uid, x, y, quiet)
        if not ok:
            return False
        if fee > 0.0:
            self.funds -= fee
            if self.day_stats is not None:
                self.day_stats["spend"] += fee
                self.day_stats["spend_by_type"]["move"] = self.day_stats["spend_by_type"].get("move", 0.0) + fee
            self.ledger_add("move", cash=-fee, note=b.bid)
            self.r120_flow["move_fee"] += fee
        if scheme == "B" and not b.is_road:
            b.down_until = -1.0
        self._moves_today += 1
        self._moves_total += 1
        self._first_move_used = True
        self._move_log.append((self.t, uid, b.bid, x, y))
        self.r120_flow["ops_count"] += 1
        return True

    # ---------- tick (feature copy of econlab Sim._tick) ----------
    def _decay(self, dist):
        if dist <= 1:
            return 1.0
        hl = float(self.p["m2"].get("halflife", 10.0))
        if hl <= 0:
            return 1.0
        return 0.5 ** ((dist - 1.0) / hl)

    def _tick(self, strategy=None):
        if not _in_tick_features(self.flag):
            return super()._tick(strategy)
        t = self.t
        rules = self.rules
        day_sec = int(rules["day_seconds"])
        local = t - (self.day - 1) * day_sec
        dt = 1.0
        while self.pending and self.pending[0][0] <= t + EPS:
            ft, uid = self.pending[0]
            b = self.by_uid.get(uid)
            if b is None or b.state != 0 or abs(b.finish_at - ft) > EPS:
                self.pending = self.pending[1:]
                continue
            if ft > t + EPS:
                break
            self.pending = self.pending[1:]
            b.state = 1
            if b.d["cat"] == "production":
                b.next_yield = None
            self.dirty = True
            if b.d["cat"] in ("residence", "commerce") or b.bid == "lookout":
                self.dirty_routes = True
            self.log_event("built", bid=b.bid, uid=uid)
        if self.dirty:
            self._recompute()
        actions_before = self.actions
        if strategy is not None and t >= self.next_order_at:
            strategy.act(self)
            if self.actions > actions_before:
                self._acted_at = t
            self.next_order_at = t + float(rules["order_interval"])
            if self.dirty:
                self._recompute()
        if self.flag["m3"] and self.p["m3"].get("traffic"):
            self._compute_traffic()
        night = rules["night_seconds"] > 0 and local >= day_sec - rules["night_seconds"]
        funds = self.funds
        stock = self.stock
        cap = self.cap
        ds = self.day_stats
        flow = self.flow
        res_list = self.active_res
        shops = self.active_shop
        prod_list = self.active_prod

        # 1) production + harbor goods
        prev_stock = stock
        for b in prod_list:
            bb = b.b
            ny = b.next_yield
            if ny is None:
                continue
            yld = bb["yield"]
            cyc = bb["cycle"]
            guard = 0
            while ny <= t + dt - 1e-9 and guard < 4:
                stock += yld
                flow["goods_in"] += yld
                ds["prod"] += yld
                ds["prod_by_type"][b.bid] = ds["prod_by_type"].get(b.bid, 0.0) + yld
                ny += cyc
                guard += 1
            b.next_yield = ny
        harbor = 0.0
        for b in res_list:
            g = b.b.get("goods_ps", 0.0)
            if g > 0.0:
                harbor += g * dt
        if harbor > 0.0:
            stock += harbor
            flow["goods_harbor"] += harbor
            ds["harbor_goods"] += harbor
        if stock > cap:
            wst = stock - cap
            stock = cap
            flow["goods_waste"] += wst
            ds["waste"] += wst
            self.waste_events += 1
            self._event("waste_tick")
        if prev_stock <= EPS and stock > EPS:
            self._schedule_restock(t)

        # 2) life consumption
        total_need = 0.0
        for b in res_list:
            lp = b.b["life_ps"]
            if lp > 0.0:
                total_need += lp * dt
        shortage_now = False
        if total_need > 0.0:
            avail = stock if stock < total_need else total_need
            frac = avail / total_need
            stock -= avail
            flow["goods_life"] += avail
            ds["life"] += avail
            short = total_need - avail
            if short > EPS:
                flow["life_short"] += short
                ds["life_short"] += short
                shortage_now = True
            for b in res_list:
                lp = b.b["life_ps"]
                if lp <= 0.0:
                    continue
                if frac >= 1.0 - 1e-9:
                    if b.shortage_active:
                        b.shortage_active = False
                        self.log_event("shortage_end", uid=b.uid, bid=b.bid)
                    b.shortage_t = 0.0
                else:
                    b.shortage_t += dt
                    if b.shortage_t > self.max_shortage_streak:
                        self.max_shortage_streak = b.shortage_t
                    if (not b.shortage_active) and b.shortage_t > rules["shortage_seconds"] + EPS:
                        b.shortage_active = True
                        self.shortage_events += 1
                        ds["shortage_events"] += 1
                        self.log_event("shortage_start", uid=b.uid, bid=b.bid)
        if shortage_now:
            ds["shortage_seconds"] += dt

        # 3) shopping
        mode = self.flag["m2"]
        decay_on = mode in ("C", "D", "E")
        slots_on = mode in ("D", "E")
        cov_on = mode == "E"
        r120 = self.r120_flow
        m3_traffic = bool(self.flag["m3"]) and bool(self.p["m3"].get("traffic"))
        tf = getattr(self, "_traffic_factor", {}) if m3_traffic else {}
        rem = []
        slot_rem = []
        shop_index = {}
        slots_cfg = self.p["m2"].get("service_slots", {})
        for i, b in enumerate(shops):
            ok = b.accessible and t >= b.down_until and t >= b.restock_at
            if ok:
                sps = b.b["sales_ps"]
                if night:
                    sps *= b.b["night_mult"]
                if m3_traffic:
                    sps *= float(tf.get(b.uid, 1.0))
                rem.append(sps * dt)
                if slots_on:
                    n_slots = float(slots_cfg.get(b.bid, max(2.0, float(b.d.get("sales", 6.0)) / 2.0)))
                    slot_rem.append(n_slots / 60.0 * dt)
                else:
                    slot_rem.append(0.0)
            else:
                rem.append(0.0)
                slot_rem.append(0.0)
            shop_index[b.uid] = i
        routes = self.routes
        refund_goods = 0.0
        stockout_uids = set()
        sold_tick = 0.0
        for r in res_list:
            base_dem = r.b["demand_ps"] * dt
            if base_dem <= 0.0:
                continue
            cov = float(self._m2_cov.get(r.uid, 0.0)) if (cov_on and self._m2_cov) else 0.0
            if cov:
                extra = base_dem * cov
                r120["coverage_extra"] += extra
                base_dem += extra
            r120["potential_demand"] += base_dem
            rl = routes.get(r.uid)
            if not rl:
                r120["unmet_no_route"] += base_dem
                flow["demand_unsold"] += base_dem
                ds["unsold"] += base_dem
                continue
            if decay_on:
                weights = [self._decay(d) for d, _suid in rl]
                tw = sum(weights)
                norm = max(1.0, tw)
                reach = base_dem * sum(weights) / norm
                r120["reachable_demand"] += reach
                r120["decay_loss"] += base_dem - reach
                spill = 0.0
                spill_reason = "cap"
                for (dist, suid), w in zip(rl, weights):
                    share = base_dem * w / norm + spill
                    spill = 0.0
                    if share <= 1e-12:
                        continue
                    idx = shop_index.get(suid)
                    if idx is None:
                        spill = share
                        spill_reason = "cap"
                        continue
                    if slots_on and slot_rem[idx] < 1.0 / 60.0 - 1e-12:
                        spill = share
                        spill_reason = "cap"
                        continue
                    c = rem[idx]
                    if c <= 1e-12:
                        spill = share
                        spill_reason = "cap"
                        continue
                    if stock <= EPS:
                        stockout_uids.add(suid)
                        spill = share
                        spill_reason = "stock"
                        continue
                    shop = shops[idx]
                    amt = share
                    if c < amt:
                        amt = c
                    if stock < amt:
                        amt = stock
                    if amt <= 1e-12:
                        spill = share
                        spill_reason = "stock"
                        continue
                    stock -= amt
                    rem[idx] = c - amt
                    if slots_on:
                        slot_rem[idx] -= 1.0 / 60.0
                    rev = amt * shop.b["price"]
                    funds += rev
                    shop.income_total += rev
                    shop.day_income += rev
                    self._b_sales[shop.uid] = self._b_sales.get(shop.uid, 0.0) + amt
                    flow["income_shop"] += rev
                    flow["goods_sold"] += amt
                    ds["gross_shop"] += rev
                    ds["sold"] += amt
                    ds["sold_by_type"][shop.bid] = ds["sold_by_type"].get(shop.bid, 0.0) + amt
                    ds["income_by_type"][shop.bid] = ds["income_by_type"].get(shop.bid, 0.0) + rev
                    sold_tick += amt
                    r120["fulfilled"] += amt
                    leftover = share - amt
                    if leftover > 1e-12:
                        spill = leftover
                        spill_reason = "cap" if c < share else "stock"
                    if shop.b["refund"]:
                        refund_goods += amt / shop.d.get("bakery_refund_per", 5)
                        self._event("bakery_refund_tick")
                if spill > 1e-12:
                    flow["demand_unsold"] += spill
                    ds["unsold"] += spill
                    r120["unmet_capacity" if spill_reason == "cap" else "unmet_stock"] += spill
            else:
                # M2-B: baseline nearest-first allocation, with metrics
                dem = base_dem
                r120["reachable_demand"] += base_dem
                for _dist, suid in rl:
                    if dem <= 1e-12:
                        break
                    idx = shop_index.get(suid)
                    if idx is None:
                        continue
                    c = rem[idx]
                    if c <= 1e-12:
                        continue
                    if stock <= EPS:
                        stockout_uids.add(suid)
                        continue
                    shop = shops[idx]
                    amt = dem
                    if c < amt:
                        amt = c
                    if stock < amt:
                        amt = stock
                    if amt <= 1e-12:
                        continue
                    stock -= amt
                    rem[idx] = c - amt
                    dem -= amt
                    rev = amt * shop.b["price"]
                    funds += rev
                    shop.income_total += rev
                    shop.day_income += rev
                    self._b_sales[shop.uid] = self._b_sales.get(shop.uid, 0.0) + amt
                    flow["income_shop"] += rev
                    flow["goods_sold"] += amt
                    ds["gross_shop"] += rev
                    ds["sold"] += amt
                    ds["sold_by_type"][shop.bid] = ds["sold_by_type"].get(shop.bid, 0.0) + amt
                    ds["income_by_type"][shop.bid] = ds["income_by_type"].get(shop.bid, 0.0) + rev
                    sold_tick += amt
                    r120["fulfilled"] += amt
                    if shop.b["refund"]:
                        refund_goods += amt / shop.d.get("bakery_refund_per", 5)
                        self._event("bakery_refund_tick")
                if dem > 1e-12:
                    flow["demand_unsold"] += dem
                    ds["unsold"] += dem
                    r120["unmet_capacity"] += dem
        for suid in stockout_uids:
            shop = shops[shop_index[suid]]
            if not shop.stocked_out:
                shop.stocked_out = True
                self.stockout_events += 1
                self._event("stockout")
        if refund_goods > 0.0:
            prev2 = stock
            stock += refund_goods
            flow["goods_refund"] += refund_goods
            ds["bakery_refund"] += refund_goods
            if stock > cap:
                wst = stock - cap
                stock = cap
                flow["goods_waste"] += wst
                ds["waste"] += wst
                self.waste_events += 1
                self._event("waste_tick")
            if prev2 <= EPS and stock > EPS:
                self._schedule_restock(t)
        if sold_tick > 0.0 and self.ledger is not None:
            self.ledger_add("sales", cash=0.0, goods=-sold_tick, note="tick")

        # 4) residential income
        for b in res_list:
            inc = b.b["income_ps"] * dt
            if inc <= 0.0:
                continue
            if b.shortage_active:
                inc *= 1.0 - b.d.get("shortage_penalty", rules["shortage_income_mult"])
                self._event("shortage_penalty_tick")
            funds += inc
            b.income_total += inc
            b.day_income += inc
            flow["income_res"] += inc
            ds["gross_res"] += inc
            ds["income_by_type"][b.bid] = ds["income_by_type"].get(b.bid, 0.0) + inc

        self.funds = funds
        self.stock = stock
        acted_now = self.actions != actions_before
        cd_left = t - self._acted_at < float(rules["order_interval"]) - EPS
        if acted_now:
            ds["active_ticks"] += 1
        elif cd_left:
            self.cooldown_ticks += 1
            ds["cooldown_ticks"] += 1
        else:
            status = self._last_status
            if status == "saving":
                self.saving_ticks += 1
                ds["saving_ticks"] += 1
            elif status == "observing":
                self.observing_ticks += 1
                ds["observing_ticks"] += 1
            elif status == "idle":
                self.idle_ticks += 1
                ds["idle_ticks"] += 1
            elif status == "broke" or funds + EPS < self._min_entry:
                self.wait_broke += dt
                ds["wait_broke"] += dt
                ds["wait_ticks"] += 1
            else:
                self.wait_can_buy += dt
                ds["wait_can_buy"] += dt
                ds["wait_ticks"] += 1
        if self.tick_log is not None:
            self.tick_log.append([t, round(funds, 3), round(stock, 3), self.total_pop(),
                                  round(ds["gross_res"], 3), round(ds["gross_shop"], 3),
                                  round(ds["life_short"], 3), round(ds["unsold"], 3),
                                  len(self.buildings)])
        self.t += 1
        if local == day_sec - 1:
            self._finalize_day()

    # ---------- day/game finalize hooks ----------
    def _finalize_day(self):
        self.r120_flow["ops_count"] = self.actions
        super()._finalize_day()
        if self.flag["m4"]:
            self._moves_today = 0
        if self.flag["m5"] and self.p["m5"].get("growth"):
            self.dirty = True
        self.r120_daily.append({k: round(v, 4) for k, v in self.r120_flow.items()})

    def _finalize_game(self):
        res = super()._finalize_game()
        self.r120_flow["ops_count"] = self.actions
        res["r120"] = {
            "flags": copy.deepcopy(self.flag),
            "combos_active": copy.deepcopy(self._combo_instances),
            "combo_count": len(self._combo_instances),
            "combo_types": sorted(set(i["combo"] for i in self._combo_instances)),
            "combo_cap_bonus": self._combo_cap_bonus,
            "flow": {k: round(v, 4) for k, v in self.r120_flow.items()},
            "moves_total": self._moves_total,
            "move_fee": round(self.r120_flow["move_fee"], 4),
            "traffic": {str(k): round(v, 1) for k, v in getattr(self, "_traffic", {}).items()},
        }
        return res

    def export_state(self):
        st = super().export_state()
        st["r120"] = {
            "flags": copy.deepcopy(self.flag), "params": copy.deepcopy(self.p),
            "r120_flow": copy.deepcopy(self.r120_flow), "r120_daily": copy.deepcopy(self.r120_daily),
            "combo_instances": copy.deepcopy(self._combo_instances),
            "combo_per_uid": copy.deepcopy(self._combo_per_uid),
            "combo_range": copy.deepcopy(self._combo_range),
            "combo_flags": sorted(self._combo_flags),
            "combo_rebated": sorted(self._combo_rebated),
            "moves_today": self._moves_today, "moves_total": self._moves_total,
            "first_move_used": self._first_move_used,
            "_b_sales": copy.deepcopy(self._b_sales),
            "_combo_since": copy.deepcopy(self._combo_since),
        }
        return st


def make_r120_sim(data=None, playthrough=1, flags=None, params=None, map_obj=None):
    if data is None:
        data = formal_data()
    if map_obj is None:
        map_obj = load_map()
    return R120Sim(map_obj, data, playthrough=playthrough, flags=flags, params=params)


def clone_sim(sim):
    """Deep copy for counterfactual decision/redevelopment analysis (state + feature caches)."""
    return copy.deepcopy(sim)
