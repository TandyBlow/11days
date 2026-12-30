"""空间经营模拟核心：占地、道路、服务、生产消费与逐秒结算。"""
from . import fountain_zone as fz
import heapq
import math
from collections import deque

from .maps import LAND, SHALLOW, SEA, ROCK
from .data import normalize_manual

EPS = 1e-9
INF = 10 ** 9


def rect_gap(x1, y1, w1, h1, x2, y2, w2, h2):
    gx = max(0, max(x1, x2) - min(x1 + w1, x2 + w2))
    gy = max(0, max(y1, y2) - min(y1 + h1, y2 + h2))
    return gx, gy


def rect_dist(x1, y1, w1, h1, x2, y2, w2, h2):
    gx, gy = rect_gap(x1, y1, w1, h1, x2, y2, w2, h2)
    return math.hypot(gx, gy)


def shared_edge(x1, y1, w1, h1, x2, y2, w2, h2):
    gx, gy = rect_gap(x1, y1, w1, h1, x2, y2, w2, h2)
    if gx == 0 and gy == 0:
        ox = min(x1 + w1, x2 + w2) - max(x1, x2)
        oy = min(y1 + h1, y2 + h2) - max(y1, y2)
        return (ox > 0 and oy >= 0) or (oy > 0 and ox >= 0)
    return False


class Building:
    __slots__ = ("uid", "bid", "d", "x", "y", "w", "h", "state", "finish_at", "paid",
                 "down_until", "crop", "next_yield", "stocked_out", "restock_at",
                 "shortage_t", "shortage_active", "accessible", "b", "is_road",
                 "moved_at", "is_gift", "road_cells", "is_true", "effects",
                 "income_total", "day_income",
                 "build_stage", "build_stages", "stage_until",
                 "crop_phase", "ripe_at",
                 "shop_phase", "lot_goods", "open_at", "pending_income",
                 "next_income_at", "income_ready")

    def __init__(self, uid, bid, d, x, y, paid, state, finish_at, crop=None, is_gift=False,
                 is_true=False):
        self.uid = uid
        self.bid = bid
        self.d = d
        self.x = x
        self.y = y
        self.w = d["w"]
        self.h = d["h"]
        self.state = state  # 0 施工中 1 运营
        self.finish_at = finish_at
        self.paid = paid
        self.down_until = -1.0
        self.crop = crop
        self.next_yield = None
        self.stocked_out = False
        self.restock_at = -1.0
        self.shortage_t = 0.0
        self.shortage_active = False
        self.accessible = False
        self.b = {}
        self.is_road = d["cat"] == "road"
        self.moved_at = -1.0
        self.is_gift = is_gift
        self.road_cells = None
        self.is_true = bool(is_true)
        self.effects = set()
        self.income_total = 0.0
        self.day_income = 0.0
        self.build_stage = 0
        self.build_stages = 0
        self.stage_until = 0.0
        self.crop_phase = 0
        self.ripe_at = 0.0
        self.shop_phase = 0
        self.lot_goods = 0.0
        self.open_at = 0.0
        self.pending_income = 0.0
        self.next_income_at = 0.0
        self.income_ready = False


class Sim:
    def __init__(self, game_map, data, playthrough=1, rules=None, ledger=False,
                 init_fountain=True, manual=None):
        self.map = game_map
        self.w = game_map.w
        self.h = game_map.h
        self.cells = game_map.cells
        self.wdist = game_map.water_dist
        self.data = data
        self.by_id = data["by_id"]
        self.crops = data["crops"]
        self.rules = data["rules"]
        self.ng = playthrough == 2
        self.manual_rules = normalize_manual(data.get("manual"))
        self.manual = bool(manual) if manual is not None else bool(self.manual_rules.get("enabled", False))
        self.r12 = data.get("r12")
        self.stats_actions = {}
        self.combo_instances = []
        self.combo_per_uid = {}
        self.combo_range = {}
        self.combo_flags = set()
        self.combo_cap_bonus = 0.0
        self.combo_rebated_combos = set()
        self.combo_discovered = set()
        self.combo_last_rebate = {}
        self.moves_today = 0
        self.moves_total = 0
        self.move_fee_total = 0.0
        self.combo_rebate_total = 0.0
        self.r12_flow = {"potential_demand": 0.0, "reachable_demand": 0.0, "decay_loss": 0.0,
                         "fulfilled": 0.0, "unmet_capacity": 0.0, "unmet_stock": 0.0,
                         "unmet_no_route": 0.0, "combo_rebate": 0.0, "move_fee": 0.0}
        self.route_weights = {}
        self.route_norm = {}
        # pacing instrumentation (not part of engine parity state)
        self.shop_waste_total = 0.0
        self.shop_waste_events = 0
        self.shop_soldout_events = 0
        self.zero_income_collects = 0
        self.res_blocked_seconds = 0.0
        self.res_blocked_loss = 0.0
        self.res_accum_cycles = 0
        self.shop_leftover_at_collect = 0.0
        self.manual_manual_builds = 0
        self.free_mode = False
        self.ledger_on = ledger
        self.ledger = [] if ledger else None
        self.t = 0
        self.day = 1
        self.funds = float(self.rules["initial_funds"])
        self.stock = float(self.rules["initial_goods"])
        self.occ = [-1] * (self.w * self.h)
        self.road_at = [-1] * (self.w * self.h)
        self.buildings = []
        self.by_uid = {}
        self._next_uid = 1
        self._tile_cache = None
        self.fountain = None
        self.dirty = True
        self.dirty_routes = True
        self.routes = {}
        self.root_mask = None
        self.adj_road = {}
        self.active_res = []
        self.active_shop = []
        self.active_prod = []
        self.active_public = []
        self.active_scenery = []
        self.cap = self.rules["base_cap"]
        self.actions = 0
        self.failed_actions = 0
        self._acted_at = -1e9
        self._last_status = None
        self.wait_can_buy = 0.0
        self.wait_broke = 0.0
        self.saving_ticks = 0
        self.idle_ticks = 0
        self.cooldown_ticks = 0
        self.observing_ticks = 0
        self.softlock = False
        self.events = []
        self.day_stats = None
        self.daily = []
        self.tick_log = None  # 可选：失败回放逐秒记录
        self.pending = []
        self.next_order_at = 0.0
        self.built_days = set()
        self.first_build_day = {}
        self.true_built_days = set()
        self.true_first_day = {}
        self.bought_normal = {}
        self.bought_true = {}
        self.true_res_shop_bought = 0
        self.normal_res_shop_bought = 0
        self.true_spend = 0.0
        self.normal_spend = 0.0
        self.day_snapshots = {}
        self.snapshot_days = False
        self._min_entry = INF
        self.shortage_events = 0
        self.max_shortage_streak = 0.0
        self.stockout_events = 0
        self.restock_events = 0
        self.waste_events = 0
        self.triggers = {"effect_building_days": {}, "event_counts": {}}
        # 资金/商品流水累计（守恒核对）
        self.flow = self._new_flow()
        self._new_day_stats()
        if init_fountain:
            fx, fy = game_map.fountain_pos
            fb = self.place("fountain", fx, fy, free=True, quiet=True, active=True)
            if fb is None:
                raise RuntimeError(f"fountain cannot be placed on {game_map.kind}:{(fx, fy)}")
            self.fountain = fb
        self._min_entry = self._calc_min_entry()
        if init_fountain:
            self._recompute()

    # ---------- 账本与日统计 ----------
    def _new_flow(self):
        return {"spend": 0.0, "spend_true": 0.0, "spend_normal": 0.0, "refund": 0.0,
                "income_res": 0.0, "income_shop": 0.0,
                "goods_in": 0.0, "goods_harbor": 0.0, "goods_refund": 0.0,
                "goods_life": 0.0, "goods_sold": 0.0, "goods_waste": 0.0,
                "life_short": 0.0, "demand_unsold": 0.0}

    def _new_day_stats(self, start_stock_extra=0.0):
        self.day_stats = {
            "gross_res": 0.0, "gross_shop": 0.0, "spend": 0.0, "refund": 0.0,
            "prod": 0.0, "harbor_goods": 0.0, "bakery_refund": 0.0,
            "life": 0.0, "sold": 0.0, "waste": 0.0, "life_short": 0.0,
            "unsold": 0.0, "shortage_seconds": 0.0, "shortage_events": 0,
            "actions": 0, "failed_actions": 0,
            "wait_can_buy": 0.0, "wait_broke": 0.0,
            "saving_ticks": 0, "idle_ticks": 0, "cooldown_ticks": 0,
            "observing_ticks": 0,
            "start_funds": self.funds, "start_stock": self.stock + start_stock_extra,
            "start_pop": self.total_pop(), "start_buildings": len(self.buildings),
            "start_area": self.total_area(),
            "wait_ticks": 0, "active_ticks": 0, "prod_by_type": {}, "sold_by_type": {},
            "income_by_type": {}, "spend_by_type": {},
            "bought_normal": {}, "bought_true": {},
            "clicks_build": 0, "plants": 0, "harvests": 0, "restocks": 0, "collects": 0,
            "pending_buildings": 0,
        }
        for b in self.buildings:
            b.day_income = 0.0

    def log_event(self, kind, **kw):
        if len(self.events) < 5000:
            kw["t"] = self.t
            kw["day"] = self.day
            kw["kind"] = kind
            self.events.append(kw)

    def ledger_add(self, kind, cash=0.0, goods=0.0, note=""):
        self.flow["spend"] += max(0.0, -cash) if kind in ("build", "road", "move") else 0.0
        if self.ledger is not None:
            self.ledger.append({"t": self.t, "day": self.day, "kind": kind,
                                "cash": round(cash, 6), "goods": round(goods, 6), "note": note})

    # ---------- 查询辅助 ----------
    def true_allowed(self, bid):
        d = self.by_id.get(bid)
        return bool(self.ng and d is not None and d["cat"] in ("residence", "commerce")
                    and not d.get("gift"))

    def unit_cost(self, bid, is_true=False):
        d = self.by_id[bid]
        if is_true:
            if not self.true_allowed(bid):
                return None
            return float(int(d["cost"] * self.rules["ng_mult"] + 0.5))
        return float(d["cost"])

    def unlocked(self, bid):
        if self.free_mode:
            return True
        d = self.by_id[bid]
        if d.get("ng_only") and not self.ng:
            return False
        return d["day"] <= self.day

    def unlocked_types(self):
        return [bid for bid in self.by_id if self.unlocked(bid)]

    def note_failed(self):
        self.failed_actions += 1
        if self.day_stats is not None:
            self.day_stats["failed_actions"] += 1

    def building_at(self, x, y):
        if x < 0 or y < 0 or x >= self.w or y >= self.h:
            return None
        u = self.occ[y * self.w + x]
        return self.by_uid.get(u) if u >= 0 else None

    def total_pop(self):
        return sum(b.b.get("pop", 0) for b in self.active_res)

    def total_area(self):
        return sum(b.w * b.h for b in self.buildings)

    def inventory_cap(self):
        cap = self.rules["base_cap"]
        for b in self.buildings:
            if b.bid == "fountain" and b.state == 1:
                cap += self.rules["fountain_cap"]
            if b.bid == "market" and b.state == 1:
                cap += self.rules["market_cap"]
        if self.r12:
            cap += self.combo_cap_bonus
        return cap

    def _event(self, key, n=1):
        ev = self.triggers["event_counts"]
        ev[key] = ev.get(key, 0) + n

    def min_entry_cost(self):
        """当前已解锁可建的最便宜非道路/非赠品建筑造价，用于等待分类。"""
        return self._calc_min_entry()

    # ---------- 占地合法性 ----------
    def can_place(self, bid, x, y, ignore_uid=None):
        d = self.by_id[bid]
        w, h = d["w"], d["h"]
        if x < 0 or y < 0 or x + w > self.w or y + h > self.h:
            return False
        if d.get("limit"):
            n = sum(1 for b in self.buildings if b.bid == bid and b.uid != ignore_uid)
            if n >= d["limit"]:
                return False
        if bid != "fountain" and fz.hits_plaza(x, y, w, h):
            return False
        cat = d["cat"]
        occ = self.occ
        cells = self.cells
        W = self.w
        shallow_ok = d.get("shallow_ok", False)
        water_n = 0
        land_n = 0
        shallow_n = 0
        for yy in range(y, y + h):
            base = yy * W
            for xx in range(x, x + w):
                i = base + xx
                u = occ[i]
                if u >= 0 and u != ignore_uid:
                    return False
                c = cells[i]
                if c == ROCK:
                    return False
                if bid == "fishery":
                    if c == SEA:
                        water_n += 1
                    elif c == SHALLOW:
                        shallow_n += 1
                        water_n += 1
                    else:
                        land_n += 1
                elif bid == "road":
                    if c != LAND:
                        return False
                elif shallow_ok:
                    if c == SEA:
                        return False
                else:
                    if c != LAND:
                        return False
        if bid == "fishery":
            if water_n == 0 or (land_n == 0 and shallow_n == 0):
                return False
        return True

    # ---------- 建造 / 移动 / 拆除 / 作物 ----------
    def place(self, bid, x, y, free=False, crop=None, quiet=False, active=False, is_true=False):
        d = self.by_id[bid]
        if is_true and not self.true_allowed(bid):
            return None
        if d.get("gift") and not free:
            return None
        if not free and not self.unlocked(bid):
            return None
        if not self.can_place(bid, x, y):
            return None
        cost = 0.0 if free else self.unit_cost(bid, is_true=is_true)
        if not free and self.funds + EPS < cost:
            return None
        uid = self._next_uid
        self._next_uid += 1
        is_road = d["cat"] == "road"
        if is_road or active or free:
            state = 1
            if is_road:
                finish = self.t
            elif active:
                finish = self.t
            else:
                bt = self.rules["build_time"]
                if d.get("fast_build"):
                    bt = self.rules["stall_build_time"]
                finish = self.t + bt
        else:
            state = 0
            bt = self.rules["build_time"]
            if d.get("fast_build"):
                bt = self.rules["stall_build_time"]
            finish = self.t + bt
        if bid == "farm" and crop is None:
            crop = d.get("crop") or "wheat"
        b = Building(uid, bid, d, x, y, cost, state, finish, crop=crop,
                     is_gift=bool(free), is_true=bool(is_true))
        manual_staged = (self.manual and state == 0 and not is_road
                         and d["cat"] in ("residence", "commerce"))
        if manual_staged:
            b.build_stages = self.manual_stages_for(bid, b.w * b.h)
            b.build_stage = 0
            b.stage_until = self.t
        self.buildings.append(b)
        self.by_uid[uid] = b
        self._set_cells(b, uid)
        if is_road:
            self._register_road(b, uid)
        if not free:
            self.funds -= cost
            self.day_stats["spend"] += cost
            self.day_stats["spend_by_type"][bid] = self.day_stats["spend_by_type"].get(bid, 0.0) + cost
            key = "true" if is_true else "normal"
            self.flow["spend_true" if is_true else "spend_normal"] += cost
            if is_true:
                self.true_spend += cost
                self.bought_true[bid] = self.bought_true.get(bid, 0) + 1
                self.day_stats["bought_true"][bid] = self.day_stats["bought_true"].get(bid, 0) + 1
            else:
                self.normal_spend += cost
                self.bought_normal[bid] = self.bought_normal.get(bid, 0) + 1
                self.day_stats["bought_normal"][bid] = self.day_stats["bought_normal"].get(bid, 0) + 1
            if d["cat"] in ("residence", "commerce"):
                if is_true:
                    self.true_res_shop_bought += 1
                else:
                    self.normal_res_shop_bought += 1
            self.ledger_add("build" if not is_road else "road", cash=-cost,
                            note=bid + ("_true" if is_true else ""))
        if not quiet:
            self.actions += 1
            self.day_stats["actions"] += 1
        if not free:
            self.built_days.add(bid)
            if bid not in self.first_build_day:
                self.first_build_day[bid] = self.day
            if is_true:
                self.true_built_days.add(bid)
                if bid not in self.true_first_day:
                    self.true_first_day[bid] = self.day
        if state == 0 and not is_road and not manual_staged:
            heapq.heappush(self.pending, (finish, uid))
        self._tile_cache = None
        self.dirty = True
        if is_road or d["cat"] in ("residence", "commerce") or bid == "lookout":
            self.dirty_routes = True
        return b

    def _set_cells(self, b, uid):
        W = self.w
        occ = self.occ
        for yy in range(b.y, b.y + b.h):
            base = yy * W
            for xx in range(b.x, b.x + b.w):
                occ[base + xx] = uid

    def _clear_cells(self, b):
        W = self.w
        occ = self.occ
        for yy in range(b.y, b.y + b.h):
            base = yy * W
            for xx in range(b.x, b.x + b.w):
                occ[base + xx] = -1

    def _register_road(self, b, uid):
        W = self.w
        ra = self.road_at
        b.road_cells = []
        for yy in range(b.y, b.y + b.h):
            base = yy * W
            for xx in range(b.x, b.x + b.w):
                i = base + xx
                ra[i] = uid
                b.road_cells.append(i)

    def _unregister_road(self, b):
        ra = self.road_at
        for i in b.road_cells or ():
            ra[i] = -1
        b.road_cells = None

    def _schedule_first_yield(self, b):
        d = b.d
        if d["cat"] != "production" or b.next_yield is not None:
            return
        if b.state != 1:
            return
        if b.bid == "farm":
            cyc = self.crops[b.crop]["cycle"]
        else:
            cyc = d.get("first_cycle", d["cycle"])
        b.next_yield = b.finish_at + cyc

    def demolish(self, uid, quiet=False):
        b = self.by_uid.get(uid)
        if b is None or b.is_gift:
            return 0.0
        if b.is_road:
            refund = b.paid * self.rules["road_refund"]
            self._unregister_road(b)
        else:
            refund = b.paid * self.rules["refund"]
        self._clear_cells(b)
        self.buildings.remove(b)
        del self.by_uid[uid]
        if b is self.fountain:
            self.fountain = None
        self.funds += refund
        self.flow["refund"] += refund
        self.day_stats["refund"] += refund
        self._event("demolish")
        if b.paid > 0:
            self.ledger_add("refund", cash=refund, note=b.bid)
        if not quiet:
            self.actions += 1
            self.day_stats["actions"] += 1
        self._tile_cache = None
        self.dirty = True
        if b.is_road or b is self.fountain or b.d["cat"] in ("residence", "commerce") or b.bid == "lookout":
            self.dirty_routes = True
        return refund

    def move(self, uid, x, y, quiet=False):
        b = self.by_uid.get(uid)
        if b is None or b.is_gift or (b.x == x and b.y == y):
            return False
        if not self.can_place(b.bid, x, y, ignore_uid=uid):
            return False
        if b.is_road:
            self._unregister_road(b)
        self._clear_cells(b)
        b.x, b.y = x, y
        self._set_cells(b, uid)
        if b.is_road:
            self._register_road(b, uid)
        else:
            cat = b.d["cat"]
            if cat == "commerce":
                if b.d.get("move_no_downtime"):
                    b.down_until = -1.0
                else:
                    b.down_until = max(b.down_until, self.t + self.rules["move_downtime"])
        b.moved_at = self.t
        self._event("move")
        if not quiet:
            self.actions += 1
            self.day_stats["actions"] += 1
        self._tile_cache = None
        self.dirty = True
        if b.is_road or b.d["cat"] in ("residence", "commerce") or b.bid == "lookout":
            self.dirty_routes = True
        return True

    def set_crop(self, uid, crop, quiet=False):
        b = self.by_uid.get(uid)
        if b is None or b.bid != "farm" or crop not in self.crops:
            return False
        if b.crop == crop and b.next_yield is not None:
            return False
        clock_rate = 1.0
        if b.b.get("cycle") and b.crop in self.crops:
            clock_rate = self.crops[b.crop]["cycle"] / b.b["cycle"]
        b.crop = crop
        if b.state == 1:
            b.next_yield = self.t + self.crops[crop]["cycle"] / clock_rate
        else:
            b.next_yield = None
        self._event("crop_switch")
        self.dirty = True
        if not quiet:
            self.actions += 1
            self.day_stats["actions"] += 1
        return True

    def build_road_path(self, pts, quiet=False):
        """连续铺路作为一次指令；逐格扣费，遇不可放即停。"""
        n = 0
        for x, y in pts:
            if self.funds + EPS < self.unit_cost("road"):
                break
            if self.place("road", x, y, quiet=True) is not None:
                n += 1
            else:
                break
        if n and not quiet:
            self.actions += 1
            self.day_stats["actions"] += 1
        return n

    def _schedule_restock(self, now):
        """库存由 0 恢复时，已断货商铺进入补货等待。"""
        for b in self.active_shop:
            if b.stocked_out:
                if b.d.get("restock_no_wait"):
                    b.restock_at = -1.0
                else:
                    b.restock_at = now + self.rules["restock_wait"]
                b.stocked_out = False
                self.restock_events += 1
                self._event("restock")

    # ---------- 路网、增益与顾客路由 ----------
    def _is_adj(self, b, s):
        if self.rules["adjacent_shared_edge"]:
            return shared_edge(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h)
        return rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= s.d.get("radius", 0) + EPS

    def _compute_roads(self):
        W, H = self.w, self.h
        ra = self.road_at
        root = set()
        if not self.rules["require_fountain_root"]:
            for i, v in enumerate(ra):
                if v >= 0:
                    root.add(i)
        elif self.fountain is not None:
            seeds = self._root_seed_indices(self.fountain)
            dq = deque()
            for i in seeds:
                if i not in root:
                    root.add(i)
                    dq.append(i)
            while dq:
                i = dq.popleft()
                x = i % W
                y = i // W
                if x > 0 and ra[i - 1] >= 0 and (i - 1) not in root:
                    root.add(i - 1)
                    dq.append(i - 1)
                if x + 1 < W and ra[i + 1] >= 0 and (i + 1) not in root:
                    root.add(i + 1)
                    dq.append(i + 1)
                if y > 0 and ra[i - W] >= 0 and (i - W) not in root:
                    root.add(i - W)
                    dq.append(i - W)
                if y + 1 < H and ra[i + W] >= 0 and (i + W) not in root:
                    root.add(i + W)
                    dq.append(i + W)
        self.root_set = root
        adj_all = {}
        for b in self.buildings:
            if b.is_road:
                b.accessible = any(i in root for i in (b.road_cells or ()))
                continue
            adj = []
            x0, y0, x1, y1 = b.x, b.y, b.x + b.w - 1, b.y + b.h - 1
            if x0 - 1 >= 0:
                for yy in range(y0, y1 + 1):
                    i = yy * W + x0 - 1
                    if ra[i] >= 0 and i in root:
                        adj.append(i)
            if x1 + 1 < W:
                for yy in range(y0, y1 + 1):
                    i = yy * W + x1 + 1
                    if ra[i] >= 0 and i in root:
                        adj.append(i)
            if y0 - 1 >= 0:
                base = (y0 - 1) * W
                for xx in range(x0, x1 + 1):
                    i = base + xx
                    if ra[i] >= 0 and i in root:
                        adj.append(i)
            if y1 + 1 < H:
                base = (y1 + 1) * W
                for xx in range(x0, x1 + 1):
                    i = base + xx
                    if ra[i] >= 0 and i in root:
                        adj.append(i)
            adj_all[b.uid] = adj
            if b.d["cat"] in ("residence", "commerce"):
                b.accessible = bool(adj)
            else:
                b.accessible = True
        self.adj_road = adj_all

    def _root_seed_indices(self, f):
        W, H = self.w, self.h
        ra = self.road_at
        seeds = []
        for x in range(fz.CENTER_X - fz.RADIUS - 2, fz.CENTER_X + fz.RADIUS + 2):
            for y in range(fz.CENTER_Y - fz.RADIUS - 2, fz.CENTER_Y + fz.RADIUS + 2):
                if x < 0 or y < 0 or x >= W or y >= H:
                    continue
                i = y * W + x
                if ra[i] >= 0 and (fz.is_plaza_cell(x, y) or fz.is_adjacent_to_plaza(x, y)):
                    seeds.append(i)
        return seeds

    def _road_adj_live(self, b):
        """实时判断建筑是否与喷泉连通道路相邻（避免仅依赖缓存的 adj_road）。"""
        W = self.w
        ra = self.road_at
        root = self.root_set
        x0, y0 = b.x, b.y
        x1, y1 = b.x + b.w - 1, b.y + b.h - 1
        for xx in range(x0, x1 + 1):
            if y0 - 1 >= 0:
                i = (y0 - 1) * W + xx
                if ra[i] >= 0 and i in root:
                    return True
            if y1 + 1 < self.h:
                i = (y1 + 1) * W + xx
                if ra[i] >= 0 and i in root:
                    return True
        for yy in range(y0, y1 + 1):
            if x0 - 1 >= 0:
                i = yy * W + x0 - 1
                if ra[i] >= 0 and i in root:
                    return True
            if x1 + 1 < W:
                i = yy * W + x1 + 1
                if ra[i] >= 0 and i in root:
                    return True
        return False

    def _compute_buffs(self):
        active = [b for b in self.buildings if b.state == 1]
        res = [b for b in active if b.d["cat"] == "residence"]
        com = [b for b in active if b.d["cat"] == "commerce"]
        prod = [b for b in active if b.d["cat"] == "production"]
        pub = [b for b in active if b.d["cat"] == "public"]
        scn_b = [b for b in active if b.d["cat"] == "scenery"]
        self.active_res = res
        self.active_shop = com
        self.active_prod = prod
        self.active_public = pub
        self.active_scenery = scn_b
        near = float(self.rules["near_range"])
        crange = self.rules["coast_range"]
        rad_mult = float(self.rules.get("scenery_radius_mult", 1.0))
        curve = list(self.rules.get("scenery_curve", [1.0, 0.6, 0.3, 0.0]))
        diversity_bonus = float(self.rules.get("scenery_diversity_bonus", 0.0))
        diversity_cap = float(self.rules.get("scenery_diversity_cap", 0.0))
        diversity_range = float(self.rules.get("scenery_diversity_range", 8.0))
        pottery_acc = bool(self.rules.get("pottery_requires_accessible", True))
        wdist = self.wdist
        W = self.w

        def coast_of(b):
            d = 255
            for yy in range(b.y, b.y + b.h):
                base = yy * W
                for xx in range(b.x, b.x + b.w):
                    v = wdist[base + xx]
                    if v < d:
                        d = v
            return d <= crange

        coast = {b.uid: coast_of(b) for b in active}
        self.coast = coast
        scn_sources = []
        for b in active:
            if b.d["cat"] == "scenery" and b.bid != "fountain" and b.bid != "heart_of_sea":
                sv = b.d.get("scenery_value", 0)
                sr = b.d.get("radius", 0)
                if sv > 0 or sr > 0:
                    scn_sources.append((b, sv, sr * rad_mult))
            elif b.bid == "fountain":
                scn_sources.append((b, b.d["scenery_value"], b.d["radius"] * rad_mult))
            elif b.bid == "heart_of_sea":
                scn_sources.append((b, b.d["scenery_value"], b.d["radius"] * rad_mult))
            elif b.bid == "orchard":
                scn_sources.append((b, b.d.get("scenery_value", 2.0),
                                    b.d.get("scenery_radius", near) * rad_mult))
        wells = [b for b in pub if b.bid == "well"]
        clinics = [b for b in pub if b.bid == "clinic"]
        markets = [b for b in pub if b.bid == "market"]
        clocks = [b for b in pub if b.bid == "clock_tower"]
        lookouts = [b for b in pub if b.bid == "lookout"]
        farms = [b for b in prod if b.bid == "farm"]
        fisheries = [b for b in prod if b.bid == "fishery"]
        flower_shops = [b for b in com if b.bid == "flower_shop" and b.accessible]
        flowerbeds = [b for b in active if b.bid == "flowerbed"]
        trees = [b for b in active if b.bid == "big_tree"]
        benches = [b for b in active if b.bid == "bench"]
        lamps = [b for b in active if b.bid == "lamp"]
        row_houses = [b for b in res if b.bid == "row_house" and b.accessible]
        heart_bonus = max((h.d.get("island_income_bonus", 0.10)
                           for h in active if h.bid == "heart_of_sea"), default=0.0)

        for b in self.buildings:
            if b.state != 1:
                b.b = {}
                b.effects = set()
        self.cap = self.inventory_cap()

        def scenery_points(b):
            groups = {}
            for s, val, rad in scn_sources:
                if s.uid == b.uid:
                    continue
                d = rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h)
                if d <= rad + EPS:
                    g = groups.get(s.bid)
                    if g is None:
                        groups[s.bid] = [(d, s.uid, val)]
                    else:
                        g.append((d, s.uid, val))
            pts = 0.0
            for items in groups.values():
                items.sort()
                for k, it in enumerate(items[:len(curve)]):
                    pts += it[2] * curve[k]
            return pts

        def distinct_scenery_types(b, rng):
            types = set()
            for s, _v, _r in scn_sources:
                if s.uid != b.uid and rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= rng + EPS:
                    types.add(s.bid)
            return types

        # 住宅
        for b in res:
            d = b.d
            cst = coast[b.uid]
            acc = b.accessible
            sp = scenery_points(b)
            eff = set()
            if not acc:
                b.b = {"pop": 0, "income_ps": 0.0, "life_ps": 0.0, "demand_ps": 0.0,
                       "goods_ps": 0.0, "coast": cst, "scenery": sp, "mult": 1.0,
                       "breakdown": {}}
                b.effects = eff
                continue
            pop = float(d["pop"])
            bd_pop = {"base": d["pop"], "coast_pop": 0, "row_pct": 0.0, "apt_pop": 0}
            if d.get("coast_pop") and cst:
                pop += d["coast_pop"]
                bd_pop["coast_pop"] = d["coast_pop"]
                eff.add("stilt_coast_pop")
            if d.get("row_adj_bonus"):
                n = sum(1 for o in row_houses if o is not b and
                        shared_edge(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h))
                if n:
                    pct = min(d["row_adj_cap"], d["row_adj_bonus"] * n)
                    pop *= 1.0 + pct
                    bd_pop["row_pct"] = pct
                    eff.add("row_adj")
            if d.get("apt_bonus_pop"):
                r = d["apt_range"]
                has_c = any(rect_dist(b.x, b.y, b.w, b.h, c.x, c.y, c.w, c.h) <= r + EPS for c in clinics)
                has_m = any(rect_dist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= r + EPS for m in markets)
                if has_c and has_m:
                    pop += d["apt_bonus_pop"]
                    bd_pop["apt_pop"] = d["apt_bonus_pop"]
                    eff.add("apt_pop")
            pop = int(math.floor(pop + 1e-9))
            mult = 1.0
            bd = {"base_income_per_min": d["income"], "coast_pct": 0.0,
                  "villa_scenery_pct": 0.0, "courtyard_pct": 0.0, "flower_pct": 0.0,
                  "tree_pct": 0.0, "heart_pct": 0.0, "clock_pct": 0.0,
                  "diversity_pct": 0.0}
            if d.get("coast_income") and cst:
                mult += d["coast_income"]
                bd["coast_pct"] = d["coast_income"]
                eff.add("coast_income")
            if d.get("villa_scenery_bonus") and sp > 0:
                pct = min(d["villa_scenery_cap"], d["villa_scenery_bonus"] * sp)
                mult += pct
                bd["villa_scenery_pct"] = pct
                eff.add("villa_scenery")
            if d.get("scenery_type_bonus"):
                types = distinct_scenery_types(b, d["scenery_type_range"])
                if types:
                    pct = min(d["scenery_type_cap"], d["scenery_type_bonus"] * len(types))
                    mult += pct
                    bd["courtyard_pct"] = pct
                    eff.add("courtyard_types")
            if diversity_bonus > 0:
                types = distinct_scenery_types(b, diversity_range)
                if types:
                    pct = min(diversity_cap, diversity_bonus * len(types))
                    mult += pct
                    bd["diversity_pct"] = pct
                    eff.add("scenery_diversity")
            for fs in flower_shops:
                if rect_dist(b.x, b.y, b.w, b.h, fs.x, fs.y, fs.w, fs.h) <= fs.d["flower_range"] + EPS:
                    mult += fs.d["flower_income_bonus"]
                    bd["flower_pct"] = fs.d["flower_income_bonus"]
                    eff.add("flower_shop_bonus")
                    break
            tree_pct = max((tr.d.get("adj_res_income", 0.03) for tr in trees
                            if self._is_adj(b, tr)), default=0.0)
            if tree_pct:
                mult += tree_pct
                bd["tree_pct"] = tree_pct
                eff.add("tree_adj")
            if heart_bonus:
                mult += heart_bonus
                bd["heart_pct"] = heart_bonus
                eff.add("heart_income")
            for ck in clocks:
                if rect_dist(b.x, b.y, b.w, b.h, ck.x, ck.y, ck.w, ck.h) <= ck.d["radius"] + EPS:
                    mult += ck.d["clock_bonus"]
                    bd["clock_pct"] = ck.d["clock_bonus"]
                    eff.add("clock_tower_res")
                    break
            income_ps = d["income"] / 60.0 * mult
            if d.get("no_life"):
                life_ps = 0.0
                eff.add("garden_no_life")
            else:
                life_red = 0.0
                for cl in clinics:
                    if rect_dist(b.x, b.y, b.w, b.h, cl.x, cl.y, cl.w, cl.h) <= cl.d["radius"] + EPS:
                        life_red = cl.d["clinic_life_discount"]
                        eff.add("clinic_life")
                        break
                life_ps = pop / 60.0 * self.rules["life_per_min"] * (1.0 - life_red)
            dem_mult = 1.0
            for m in markets:
                if rect_dist(b.x, b.y, b.w, b.h, m.x, m.y, m.w, m.h) <= m.d["radius"] + EPS:
                    dem_mult += m.d["market_demand_bonus"]
                    eff.add("market_demand")
                    break
            for bn in benches:
                if rect_dist(b.x, b.y, b.w, b.h, bn.x, bn.y, bn.w, bn.h) <= bn.d["radius"] + EPS:
                    dem_mult += bn.d["bench_demand_bonus"]
                    eff.add("bench_demand")
                    break
            demand_ps = pop / 60.0 * self.rules["shop_per_min"] * dem_mult
            goods_ps = 0.0
            if d.get("coast_goods") and cst:
                goods_ps = d["coast_goods"] / 60.0
                eff.add("harbor_goods")
            b.b = {"pop": pop, "income_ps": income_ps, "life_ps": life_ps,
                   "demand_ps": demand_ps, "goods_ps": goods_ps, "coast": cst,
                   "scenery": sp, "mult": mult, "breakdown": bd,
                   "breakdown_pop": bd_pop}
            b.effects = eff

        # 商业
        for b in com:
            d = b.d
            cst = coast[b.uid]
            sp = scenery_points(b)
            eff = set()
            pm = 1.0
            bd = {"base_price": d["price"], "fish_pct": 0.0, "cafe_scenery_pct": 0.0,
                  "pottery_pct": 0.0, "flowerbed_pct": 0.0,
                  "restaurant_coast_pct": 0.0, "heart_pct": 0.0,
                  "diversity_pct": 0.0, "base_sales_per_min": d["sales"],
                  "restaurant_scenery_sales_pct": 0.0, "night_pct": 0.0,
                  "lookout_dist_bonus": 0.0}
            if b.bid == "fish_shop":
                if any(rect_dist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= d["fish_range"] + EPS
                       for o in fisheries):
                    pm += d["fish_price_bonus"]
                    bd["fish_pct"] = d["fish_price_bonus"]
                    eff.add("fish_shop_bonus")
            if b.bid == "cafe" and sp > 0:
                pct = min(d["cafe_scenery_cap"], d["cafe_scenery_bonus"] * sp)
                pm += pct
                bd["cafe_scenery_pct"] = pct
                eff.add("cafe_scenery")
            if b.bid == "pottery_shop":
                types = set()
                for o in com:
                    if o.uid == b.uid:
                        continue
                    if pottery_acc and not o.accessible:
                        continue
                    if rect_dist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= d["pottery_range"] + EPS:
                        types.add(o.bid)
                if types:
                    pct = min(d["pottery_cap"], d["pottery_bonus"] * len(types))
                    pm += pct
                    bd["pottery_pct"] = pct
                    eff.add("pottery_bonus")
            fb_pct = max((fb.d.get("adj_shop_price", 0.05) for fb in flowerbeds
                          if self._is_adj(b, fb)), default=0.0)
            if b.bid in ("cafe", "flower_shop") and fb_pct:
                pm += fb_pct
                bd["flowerbed_pct"] = fb_pct
                eff.add("flowerbed_shop_bonus")
            if b.bid == "coastal_restaurant" and cst:
                pm += d["rest_coast_price"]
                bd["restaurant_coast_pct"] = d["rest_coast_price"]
                eff.add("restaurant_coast_bonus")
            if heart_bonus:
                pm += heart_bonus
                bd["heart_pct"] = heart_bonus
                eff.add("heart_income")
            if diversity_bonus > 0 and (d.get("villa_scenery_bonus") or d.get("cafe_scenery_bonus")):
                types = distinct_scenery_types(b, diversity_range)
                if types:
                    pct = min(diversity_cap, diversity_bonus * len(types))
                    pm += pct
                    bd["diversity_pct"] = pct
                    eff.add("scenery_diversity")
            price = d["price"] * pm
            sales_mult = 1.0
            if b.bid == "coastal_restaurant" and sp >= d["rest_scenery_min"] - EPS:
                sales_mult = 1.0 + d["rest_sales_bonus"]
                bd["restaurant_scenery_sales_pct"] = d["rest_sales_bonus"]
                eff.add("restaurant_scenery_sales")
            sales_ps = d["sales"] / 60.0 * sales_mult
            night_mult = 1.0
            for lp in lamps:
                if rect_dist(b.x, b.y, b.w, b.h, lp.x, lp.y, lp.w, lp.h) <= lp.d["radius"] + EPS:
                    night_mult = 1.0 + lp.d["lamp_night_sales"]
                    bd["night_pct"] = lp.d["lamp_night_sales"]
                    eff.add("lamp_night_aura")
                    break
            dist_eff = float(d["dist"])
            for lk in lookouts:
                if rect_dist(b.x, b.y, b.w, b.h, lk.x, lk.y, lk.w, lk.h) <= lk.d["radius"] + EPS:
                    dist_eff += lk.d["lookout_dist_bonus"]
                    bd["lookout_dist_bonus"] = lk.d["lookout_dist_bonus"]
                    eff.add("lookout_dist")
                    break
            refund = False
            if b.bid == "bakery":
                refund = any(rect_dist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= d["bakery_range"] + EPS
                             for f in farms)
                if refund:
                    eff.add("bakery_refund")
            b.b = {"price": price, "sales_ps": sales_ps, "dist": dist_eff,
                   "night_mult": night_mult, "refund": refund, "coast": cst,
                   "scenery": sp, "accessible": b.accessible, "breakdown": bd}
            b.effects = eff

        # 生产
        for b in prod:
            d = b.d
            eff = set()
            clock_rate = 1.0
            for ck in clocks:
                if rect_dist(b.x, b.y, b.w, b.h, ck.x, ck.y, ck.w, ck.h) <= ck.d["radius"] + EPS:
                    clock_rate += ck.d["clock_bonus"]
                    eff.add("clock_tower_prod")
                    break
            well_ok = False
            if b.bid in ("farm", "orchard"):
                for wl in wells:
                    if rect_dist(b.x, b.y, b.w, b.h, wl.x, wl.y, wl.w, wl.h) <= wl.d["radius"] + EPS:
                        well_ok = True
                        eff.add("well_bonus")
                        break
            if b.bid == "farm":
                crop = self.crops[b.crop]
                yld = crop["yield"] * (1.25 if well_ok else 1.0)
                cyc = crop["cycle"] / clock_rate
                b.b = {"yield": yld, "cycle": cyc, "first": cyc, "crop": b.crop}
            elif b.bid == "orchard":
                yld = d["out"] * (1.25 if well_ok else 1.0)
                b.b = {"yield": yld, "cycle": d["cycle"] / clock_rate,
                       "first": d["first_cycle"] / clock_rate}
            elif b.bid == "fishery":
                b.b = {"yield": d["out"], "cycle": d["cycle"] / clock_rate,
                       "first": d["cycle"] / clock_rate}
            elif b.bid == "ranch":
                rr = d["ranch_range"]
                ranch_adj = self._road_adj_live(b) if self.rules["ranch_require_road"] else True
                n = 0
                for f in farms:
                    if rect_dist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= rr + EPS:
                        if self.rules["ranch_require_road"] and not self._road_adj_live(f):
                            continue
                        n += 1
                bonus = min(d["ranch_cap"], d["ranch_bonus"] * n) if ranch_adj else 0.0
                b.b = {"yield": d["out"] * (1.0 + bonus), "cycle": d["cycle"] / clock_rate,
                       "first": d["cycle"] / clock_rate, "farm_n": n}
                if bonus > 0:
                    eff.add("ranch_bonus")
            b.effects = eff
            if b.next_yield is None:
                b.next_yield = b.finish_at + b.b["first"]

        # 公共设施/景观来源标记（区分“已建但范围无目标”和“从未建造”）
        for b in pub + scn_b:
            eff = set()
            if b.bid == "fountain":
                eff.add("fountain_active")
            elif b.bid == "heart_of_sea":
                eff.add("heart_active")
            elif b.bid == "well":
                if any(rect_dist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= b.d["radius"] + EPS
                       for f in farms) or any(
                        rect_dist(b.x, b.y, b.w, b.h, o.x, o.y, o.w, o.h) <= b.d["radius"] + EPS
                        for o in prod if o.bid == "orchard"):
                    eff.add("well_source")
            elif b.bid == "clinic":
                if any(rect_dist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d["radius"] + EPS
                       and not r.d.get("no_life") for r in res):
                    eff.add("clinic_source")
            elif b.bid == "market":
                eff.add("market_cap_active")
                if any(rect_dist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d["radius"] + EPS
                       for r in res):
                    eff.add("market_source")
            elif b.bid == "clock_tower":
                if any(rect_dist(b.x, b.y, b.w, b.h, r.x, r.y, r.w, r.h) <= b.d["radius"] + EPS
                       for r in res) or any(
                        rect_dist(b.x, b.y, b.w, b.h, p.x, p.y, p.w, p.h) <= b.d["radius"] + EPS
                        for p in prod):
                    eff.add("clock_source")
            elif b.bid == "lookout":
                if any(rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= b.d["radius"] + EPS
                       for s in com):
                    eff.add("lookout_source")
            b.effects = eff

    def _compute_routes(self):
        routes = {}
        shops = [b for b in self.active_shop if b.accessible and self.adj_road.get(b.uid)]
        root = self.root_set
        if shops:
            W, H = self.w, self.h
            ra = self.road_at
            dget = dict.get
            shop_maps = []
            for s in shops:
                sdist = s.b["dist"]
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
                        if x > 0:
                            j = i - 1
                            if (j in root or fz.is_plaza_cell(x - 1, y)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if x + 1 < W:
                            j = i + 1
                            if (j in root or fz.is_plaza_cell(x + 1, y)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y > 0:
                            j = i - W
                            if (j in root or fz.is_plaza_cell(x, y - 1)) and nd < dget(dist, j, INF):
                                dist[j] = nd
                                buckets[nd].append(j)
                        if y + 1 < H:
                            j = i + W
                            if (j in root or fz.is_plaza_cell(x, y + 1)) and nd < dget(dist, j, INF):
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

    def _recompute(self):
        if self.r12:
            self._compute_roads()
            self._r12_prepass()
            self._compute_buffs()
            self._recompute_public_r12()
            self._apply_combo_rewards()
            self._compute_routes_r12()
            self.dirty_routes = False
        elif self.dirty_routes:
            self._compute_roads()
            self._compute_buffs()
            self._compute_routes()
            self.dirty_routes = False
        else:
            self._compute_buffs()
        self.dirty = False

    # ---------- 逐秒推进 ----------
    def _tick(self, strategy=None):
        t = self.t
        rules = self.rules
        day_sec = int(rules["day_seconds"])
        local = t - (self.day - 1) * day_sec
        dt = 1.0
        # 施工完工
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
        # 策略指令
        if strategy is not None and t >= self.next_order_at:
            strategy.act(self)
            if self.actions > actions_before:
                self._acted_at = t
            self.next_order_at = t + float(rules["order_interval"])
            if self.dirty:
                self._recompute()
        night = rules["night_seconds"] > 0 and local >= day_sec - rules["night_seconds"]
        funds = self.funds
        stock = self.stock
        cap = self.cap
        ds = self.day_stats
        flow = self.flow
        res_list = self.active_res
        shops = self.active_shop
        prod_list = self.active_prod

        # 1) 生产 + 渔屋靠海商品
        prev_stock = stock
        for b in prod_list:
            if self.manual and b.bid == "farm":
                continue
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
        if not self.manual and prev_stock <= EPS and stock > EPS:
            self._schedule_restock(t)

        # 2) 生活消耗（优先），按比例分配短缺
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

        # 3) 购物销售
        refund_goods = 0.0
        stockout_uids = set()
        sold_tick = 0.0
        shop_index = {}
        if self.r12:
            sold_tick, refund_goods, stockout_uids, funds, stock = self._tick_shopping_r12(
                res_list, shops, night, dt, ds, flow, funds, stock)
        elif not self.manual:
            rem = []
            for i, b in enumerate(shops):
                ok = b.accessible and t >= b.down_until and t >= b.restock_at
                if ok:
                    sps = b.b["sales_ps"]
                    if night:
                        sps *= b.b["night_mult"]
                    rem.append(sps * dt)
                else:
                    rem.append(0.0)
                shop_index[b.uid] = i
            routes = self.routes
            for r in res_list:
                dem = r.b["demand_ps"] * dt
                if dem <= 0.0:
                    continue
                rl = routes.get(r.uid)
                if rl:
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
                        flow["income_shop"] += rev
                        flow["goods_sold"] += amt
                        ds["gross_shop"] += rev
                        ds["sold"] += amt
                        ds["sold_by_type"][shop.bid] = ds["sold_by_type"].get(shop.bid, 0.0) + amt
                        ds["income_by_type"][shop.bid] = ds["income_by_type"].get(shop.bid, 0.0) + rev
                        sold_tick += amt
                        if shop.b["refund"]:
                            refund_goods += amt / shop.d.get("bakery_refund_per", 5)
                            self._event("bakery_refund_tick")
                if dem > 1e-12:
                    flow["demand_unsold"] += dem
                    ds["unsold"] += dem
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
            if not self.manual and prev2 <= EPS and stock > EPS:
                self._schedule_restock(t)
        if self.manual:
            max_open = float(self.manual_rules.get("shop_open_max_sec", 30.0))
            for b in shops:
                if b.shop_phase != 1:
                    continue
                empty = b.lot_goods <= EPS
                if (not empty) and not (max_open > 0 and t + EPS >= b.open_at + max_open):
                    continue
                if not empty:
                    flow["goods_waste"] += b.lot_goods
                    ds["waste"] += b.lot_goods
                    self.waste_events += 1
                    self.shop_waste_total += b.lot_goods
                    self.shop_waste_events += 1
                    self._event("waste_tick")
                    b.lot_goods = 0.0
                else:
                    self.shop_soldout_events += 1
                b.shop_phase = 2
        if sold_tick > 0.0 and self.ledger is not None:
            self.ledger_add("sales", cash=0.0, goods=-sold_tick, note="tick")

        # 4) 住宅收入
        if not self.manual:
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
        else:
            self._manual_tick_residence(res_list, t, dt)
            for b in prod_list:
                if b.bid == "farm" and b.crop_phase == 1 and t + EPS >= b.ripe_at:
                    b.crop_phase = 2

        self.funds = funds
        self.stock = stock
        if self.manual:
            self.refresh_pending_buildings()
        # 等待/操作统计：冷却单独计数，不伪装成有效操作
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

    # ---------- manual mode (mirror ER3Engine.cs manual methods) ----------
    def ensure_computed(self):
        if self.dirty:
            self._recompute()

    def manual_stages_for(self, bid, area):
        mr = self.manual_rules
        sb = mr.get("stages_by_bid") or {}
        if bid and sb.get(bid, 0) > 0:
            return int(sb[bid])
        for row in mr.get("stage_area_rules") or []:
            if area <= row[0] + 1e-9:
                return max(1, int(round(row[1])))
        return 5

    def manual_restock_for(self, bid):
        mr = self.manual_rules
        rb = mr.get("restock_by_bid") or {}
        if bid and rb.get(bid, 0) > 0:
            return float(rb[bid])
        return float(mr.get("shop_default_restock", 12.0))

    def _manual_result(self, ok, action, code, reason, label, funds_gain=0.0,
                       stock_delta=0.0, finished=False):
        return {"ok": bool(ok), "action": action or "", "code": code or "",
                "reason": reason or "", "label": label or "",
                "funds_gain": float(funds_gain), "stock_delta": float(stock_delta),
                "finished": bool(finished)}

    def _manual_action_count(self, action):
        act = action or ""
        self.stats_actions[act] = self.stats_actions.get(act, 0) + 1
        key = {"advance": "clicks_build", "plant": "plants", "harvest": "harvests",
               "restock": "restocks", "collect": "collects"}.get(act)
        if key and self.day_stats is not None:
            self.day_stats[key] = int(self.day_stats.get(key, 0)) + 1
        self.refresh_pending_buildings()

    def manual_can_act(self, b):
        if b is None:
            return False
        if b.d["cat"] in ("residence", "commerce"):
            if b.state != 1:
                stages = b.build_stages if b.build_stages > 0 else self.manual_stages_for(b.bid, b.w * b.h)
                return b.build_stage < stages and self.t + EPS >= b.stage_until
            if b.d["cat"] == "residence":
                return b.income_ready
            if b.shop_phase == 0:
                return self.t + EPS >= b.down_until and self.stock + EPS >= self.manual_restock_for(b.bid)
            return b.shop_phase == 2
        if b.bid == "farm" and b.state == 1:
            if b.crop_phase == 0:
                return True
            if b.crop_phase == 2:
                return self.stock + b.b["yield"] <= self.cap + EPS
        return False

    def refresh_pending_buildings(self):
        if not self.manual or self.day_stats is None:
            return
        n = 0
        for b in self.buildings:
            if self.manual_can_act(b):
                n += 1
        self.day_stats["pending_buildings"] = n

    def _manual_tick_residence(self, res_list, t0, dt):
        mr = self.manual_rules
        cyc = float(mr.get("residence_cycle_sec", 14.0))
        if cyc <= 0:
            cyc = 14.0
        acc = bool(mr.get("residence_accumulate", False))
        for b in res_list:
            if b.next_income_at <= 0.0:
                b.next_income_at = t0 + cyc
            if b.income_ready and not acc:
                if b.state == 1 and b.accessible:
                    self.res_blocked_seconds += dt
                    self.res_blocked_loss += b.b["income_ps"] * dt
                continue
            if not b.accessible:
                if b.next_income_at > t0:
                    b.next_income_at += dt
                continue
            if t0 + EPS < b.next_income_at:
                continue
            amt = b.b["income_ps"] * cyc
            if b.shortage_active and amt > 0.0:
                pen = b.d.get("shortage_penalty", 0)
                if not pen or pen <= 0:
                    pen = self.rules["shortage_income_mult"]
                amt *= 1.0 - pen
                self._event("shortage_penalty_tick")
            if acc and b.income_ready:
                b.pending_income += amt
                self.res_accum_cycles += 1
            else:
                b.pending_income = amt
            b.income_ready = True
            b.next_income_at = t0 + cyc

    def advance_stage(self, uid):
        act = "advance"
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        self.ensure_computed()
        b = self.by_uid.get(uid)
        if b is None:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if b.is_road or b.bid == "fountain" or b.state != 0 or b.d["cat"] not in ("residence", "commerce"):
            return self._manual_result(False, act, "phase", "phase", "当前不能施工")
        mr = self.manual_rules
        if b.build_stages <= 0:
            b.build_stages = self.manual_stages_for(b.bid, b.w * b.h)
        if b.build_stage < 0:
            b.build_stage = 0
        if b.build_stage >= b.build_stages:
            b.build_stage = b.build_stages - 1
        if self.t + EPS < b.stage_until:
            return self._manual_result(False, act, "busy", "施工中", "施工中")
        b.build_stage += 1
        b.stage_until = self.t + float(mr.get("stage_anim_sec", 0.45))
        finished = b.build_stage >= b.build_stages
        if finished:
            b.build_stage = b.build_stages
            b.state = 1
            b.finish_at = self.t
            if b.d["cat"] == "residence":
                b.pending_income = 0.0
                b.income_ready = False
                b.next_income_at = self.t + float(mr.get("residence_cycle_sec", 14.0))
            self.dirty = True
            self.dirty_routes = True
            self.log_event("built", bid=b.bid, uid=b.uid)
        self._manual_action_count(act)
        return self._manual_result(True, act, "ok", "", "施工 %d/%d" % (b.build_stage, b.build_stages), 0, 0, finished)

    def plant(self, uid, crop_id=None):
        act = "plant"
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        self.ensure_computed()
        b = self.by_uid.get(uid)
        if b is None:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if b.bid != "farm":
            return self._manual_result(False, act, "phase", "不是农田", "不是农田")
        if b.state != 1:
            return self._manual_result(False, act, "phase", "还在施工", "还在施工")
        if b.crop_phase != 0:
            return self._manual_result(False, act, "phase", "农田正忙", "农田正忙")
        cid = crop_id or b.crop
        if not cid:
            cid = next(iter(self.crops.keys()), "") if self.crops else ""
        if not cid or cid not in self.crops:
            return self._manual_result(False, act, "phase", "未知作物", "未知作物")
        b.crop = cid
        self.dirty = True
        self.ensure_computed()
        cyc = b.b.get("cycle", 0.0) if b.b else 0.0
        if cyc <= 0:
            cyc = self.crops[cid]["cycle"]
        b.crop_phase = 1
        b.ripe_at = self.t + cyc
        self._manual_action_count(act)
        return self._manual_result(True, act, "ok", "", "种植 " + self.crops[cid]["name"])

    def harvest(self, uid):
        act = "harvest"
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        self.ensure_computed()
        b = self.by_uid.get(uid)
        if b is None:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if b.bid != "farm":
            return self._manual_result(False, act, "phase", "不是农田", "不是农田")
        if b.state != 1:
            return self._manual_result(False, act, "phase", "还在施工", "还在施工")
        if b.crop_phase != 2:
            return self._manual_result(False, act, "phase", "作物未成熟", "作物未成熟")
        yld = b.b["yield"]
        if self.stock + yld > self.cap + EPS:
            return self._manual_result(False, act, "cap", "cap", "仓库已满")
        self.stock += yld
        self.flow["goods_in"] += yld
        self.day_stats["prod"] += yld
        self.day_stats["prod_by_type"][b.bid] = self.day_stats["prod_by_type"].get(b.bid, 0.0) + yld
        b.crop_phase = 0
        b.ripe_at = 0.0
        self._manual_action_count(act)
        lbl = "收获 +" + ("%.1f" % yld).rstrip("0").rstrip(".") + " 货物"
        return self._manual_result(True, act, "ok", "", lbl, 0, yld)

    def restock(self, uid):
        act = "restock"
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        self.ensure_computed()
        b = self.by_uid.get(uid)
        if b is None:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if b.is_road or b.d["cat"] != "commerce":
            return self._manual_result(False, act, "phase", "phase", "不是商铺")
        if b.state != 1 or b.shop_phase != 0:
            return self._manual_result(False, act, "phase", "phase", "当前不能补货")
        if self.t + EPS < b.down_until:
            return self._manual_result(False, act, "busy", "busy", "暂时无法营业")
        n = self.manual_restock_for(b.bid)
        if self.stock + EPS < n:
            return self._manual_result(False, act, "stock", "stock", "库存不足")
        self.stock -= n
        b.lot_goods = n
        b.open_at = self.t
        b.pending_income = 0.0
        b.shop_phase = 1
        if self.ledger is not None:
            self.ledger_add("restock", 0, -n, b.bid)
        self._manual_action_count(act)
        lbl = "-" + ("%.1f" % n).rstrip("0").rstrip(".") + " 库存"
        return self._manual_result(True, act, "ok", "", lbl, 0, -n)

    def collect(self, uid):
        act = "collect"
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        self.ensure_computed()
        b = self.by_uid.get(uid)
        if b is None:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if b.d["cat"] == "residence":
            if b.state != 1 or not b.income_ready:
                return self._manual_result(False, act, "phase", "phase", "没有可收取的收益")
            amt = b.pending_income
            b.pending_income = 0.0
            b.income_ready = False
            b.next_income_at = self.t + float(self.manual_rules.get("residence_cycle_sec", 14.0))
            self.funds += amt
            self.flow["income_res"] += amt
            self.day_stats["gross_res"] += amt
            self.day_stats["income_by_type"][b.bid] = self.day_stats["income_by_type"].get(b.bid, 0.0) + amt
            b.income_total += amt
            b.day_income += amt
            if self.ledger is not None:
                self.ledger_add("collect", amt, 0, b.bid)
            if amt <= EPS:
                self.zero_income_collects += 1
            self._manual_action_count(act)
            lbl = "收取 +¥" + ("%.2f" % amt).rstrip("0").rstrip(".")
            return self._manual_result(True, act, "ok", "", lbl, amt, 0)
        if b.d["cat"] == "commerce" and not b.is_road:
            if b.state != 1 or b.shop_phase != 2:
                return self._manual_result(False, act, "phase", "phase", "没有可收取的收入")
            amt = b.pending_income
            b.pending_income = 0.0
            b.shop_phase = 0
            b.lot_goods = 0.0
            self.funds += amt
            self.flow["income_shop"] += amt
            self.day_stats["gross_shop"] += amt
            self.day_stats["income_by_type"][b.bid] = self.day_stats["income_by_type"].get(b.bid, 0.0) + amt
            b.income_total += amt
            b.day_income += amt
            if self.ledger is not None:
                self.ledger_add("collect", amt, 0, b.bid)
            if amt <= EPS:
                self.zero_income_collects += 1
            self._manual_action_count(act)
            lbl = "收取 +¥" + ("%.2f" % amt).rstrip("0").rstrip(".")
            return self._manual_result(True, act, "ok", "", lbl, amt, 0)
        return self._manual_result(False, act, "phase", "phase", "没有可收取的收益")

    def manual_state_of(self, uid):
        self.ensure_computed()
        o = {"uid": uid, "bid": "", "cat": "", "mode": "other", "phase": 0,
             "can_act": False, "action": "none", "label": "", "reason": "",
             "progress": 0.0, "amount": 0.0}
        b = self.by_uid.get(uid)
        if b is None:
            o["reason"] = "建筑不存在"
            return o
        o["bid"] = b.bid
        o["cat"] = b.d["cat"]
        o["name"] = b.d["name"]
        if not self.manual:
            o["reason"] = "自动模式"
            return o
        mr = self.manual_rules
        if b.d["cat"] in ("residence", "commerce"):
            if b.state != 1:
                stages = b.build_stages if b.build_stages > 0 else self.manual_stages_for(b.bid, b.w * b.h)
                stage = max(0, min(stages, b.build_stage))
                locked = self.t + EPS < b.stage_until
                done = stage >= stages
                can = (not locked) and (not done)
                o.update({"mode": "construction", "phase": stage, "stages": stages, "stage": stage,
                          "phase_text": "%d/%d" % (stage, stages),
                          "progress": (stage / stages) if stages > 0 else 1.0,
                          "action": "advance", "can_act": can,
                          "label": "已完工" if done else ("可施工" if can else "施工中"),
                          "reason": "" if (can or done) else "施工中",
                          "amount": float(max(0, stages - stage))})
                return o
            if b.d["cat"] == "residence":
                o["mode"] = "residence"
                if b.income_ready:
                    o.update({"phase": 1, "can_act": True, "action": "collect",
                              "label": "可收取", "reason": "", "progress": 1.0,
                              "amount": b.pending_income, "pending_income": b.pending_income})
                else:
                    cyc = float(mr.get("residence_cycle_sec", 14.0))
                    prog = 0.0
                    if cyc > 0 and b.next_income_at > self.t:
                        prog = max(0.0, min(1.0, 1.0 - (b.next_income_at - self.t) / cyc))
                    o.update({"phase": 0, "can_act": False, "action": "none",
                              "label": "计时中" if b.accessible else "道路未连通",
                              "reason": "收益计时中" if b.accessible else "道路未接通",
                              "progress": prog, "amount": 0.0, "next_income_at": b.next_income_at})
                return o
            o["mode"] = "shop"
            n = self.manual_restock_for(b.bid)
            o["restock"] = n
            if b.shop_phase == 1:
                maxo = float(mr.get("shop_open_max_sec", 30.0))
                prog = max(0.0, min(1.0, (self.t - b.open_at) / maxo)) if maxo > 0 else 0.0
                o.update({"phase": 1, "can_act": False, "action": "none",
                          "label": "营业中", "reason": "营业中", "progress": prog,
                          "amount": b.pending_income, "pending_income": b.pending_income,
                          "lot_goods": b.lot_goods})
            elif b.shop_phase == 2:
                o.update({"phase": 2, "can_act": True, "action": "collect",
                          "label": "可收取", "reason": "", "progress": 1.0,
                          "amount": b.pending_income, "pending_income": b.pending_income})
            else:
                busy = self.t + EPS < b.down_until
                enough = self.stock + EPS >= n
                can = (not busy) and enough
                o.update({"phase": 0, "can_act": can, "action": "restock",
                          "label": "需补货",
                          "reason": "暂时无法营业" if busy else ("" if enough else "库存不足"),
                          "progress": 0.0, "amount": n})
            return o
        if b.bid == "farm":
            o["mode"] = "farm"
            o["crop"] = b.crop
            o["yield"] = b.b.get("yield", 0.0) if b.b else 0.0
            if b.state != 1:
                o.update({"phase": 0, "can_act": False, "action": "none",
                          "label": "施工中", "reason": "施工中"})
                return o
            if b.crop_phase == 1:
                cyc = b.b.get("cycle", 0.0) if b.b else 0.0
                if cyc <= 0 and b.crop in self.crops:
                    cyc = self.crops[b.crop]["cycle"]
                prog = max(0.0, min(1.0, 1.0 - (b.ripe_at - self.t) / cyc)) if cyc > 0 else 0.0
                o.update({"phase": 1, "can_act": False, "action": "none",
                          "label": "生长中", "reason": "生长中", "progress": prog,
                          "amount": b.b.get("yield", 0.0), "ripe_at": b.ripe_at})
            elif b.crop_phase == 2:
                yld = b.b.get("yield", 0.0)
                room = self.stock + yld <= self.cap + EPS
                o.update({"phase": 2, "can_act": room, "action": "harvest",
                          "label": "可收获", "reason": "" if room else "仓库已满",
                          "progress": 1.0, "amount": yld})
            else:
                o.update({"phase": 0, "can_act": True, "action": "plant",
                          "label": "可种植", "reason": "", "progress": 0.0,
                          "amount": b.b.get("yield", 0.0)})
            return o
        return o

    def do_action(self, uid, action=None):
        self.ensure_computed()
        act = action or ""
        if not self.manual:
            return self._manual_result(False, act, "manual_off", "自动模式", "自动模式")
        if uid not in self.by_uid:
            return self._manual_result(False, act, "missing", "建筑不存在", "建筑不存在")
        if not act:
            ms = self.manual_state_of(uid)
            act = ms.get("action") or "none"
        if act == "advance":
            return self.advance_stage(uid)
        if act == "plant":
            return self.plant(uid, None)
        if act == "harvest":
            return self.harvest(uid)
        if act == "restock":
            return self.restock(uid)
        if act == "collect":
            return self.collect(uid)
        if act == "none":
            return self._manual_result(False, "none", "none", "暂无可执行操作", "暂无可执行操作")
        return self._manual_result(False, act, "unknown", "未知操作", "未知操作")

    # ---------- R12 rules (mirror ER3EngineR12.cs) ----------
    def _r12_decay(self, dist):
        r = self.r12
        if dist <= 1:
            return 1.0
        if not r or r["m2_halflife"] <= 0:
            return 1.0
        return 0.5 ** ((dist - 1.0) / r["m2_halflife"])

    def _road_bfs_from_adj(self, adj, limit):
        dist = {}
        buckets = [[] for _ in range(limit + 2)]
        if not adj:
            return dist
        root = self.root_set
        W, H = self.w, self.h
        for i in adj:
            if i in root and i not in dist:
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
                x = i % W
                y = i // W
                if x > 0:
                    j = i - 1
                    if (j in root or fz.is_plaza_cell(x - 1, y)) and nd < dist.get(j, INF):
                        dist[j] = nd
                        buckets[nd].append(j)
                if x + 1 < W:
                    j = i + 1
                    if (j in root or fz.is_plaza_cell(x + 1, y)) and nd < dist.get(j, INF):
                        dist[j] = nd
                        buckets[nd].append(j)
                if y > 0:
                    j = i - W
                    if (j in root or fz.is_plaza_cell(x, y - 1)) and nd < dist.get(j, INF):
                        dist[j] = nd
                        buckets[nd].append(j)
                if y + 1 < H:
                    j = i + W
                    if (j in root or fz.is_plaza_cell(x, y + 1)) and nd < dist.get(j, INF):
                        dist[j] = nd
                        buckets[nd].append(j)
        return dist

    def _road_dist_to(self, cand, dm):
        best = INF
        for i in self.adj_road.get(cand.uid, ()) or ():
            v = dm.get(i, INF)
            if v < best:
                best = v
        return best + 1 if best < INF else INF

    def _r12_prepass(self):
        r12 = self.r12
        self.combo_last_rebate = {}
        if not r12:
            self.combo_instances = []
            self.combo_per_uid = {}
            self.combo_range = {}
            self.combo_flags = set()
            self.combo_cap_bonus = 0.0
            return
        pct_keys = {"income_res", "demand_res", "price_shop", "sales_shop", "prod_prod",
                    "pop_res", "night_shop", "shop_dist"}
        instances = []
        per_uid = {}
        range_bonus = {}
        flags = set()
        cap_bonus = 0.0
        active = []
        for b in self.buildings:
            if b.state != 1 or b.bid in ("fountain", "heart_of_sea") or b.is_road:
                continue
            if b.d["cat"] in ("residence", "commerce") and not b.accessible:
                continue
            active.append(b)
        if active:
            active.sort(key=lambda x: x.uid)
            by_id = {}
            for b in active:
                by_id.setdefault(b.bid, []).append(b)
            cdist = int(r12.get("m1_cdist", 12))
            accepted = []
            for combo in r12.get("combos") or []:
                members = combo.get("members") or []
                rare = None
                rare_count = 1 << 60
                for m in members:
                    cnt = len(by_id.get(m, ()))
                    if cnt < rare_count or (cnt == rare_count and rare is not None and m < rare):
                        rare_count = cnt
                        rare = m
                if rare_count == 0:
                    continue
                anchors = by_id.get(rare, [])
                seen_sets = set()
                buids = None
                bmetric = 0
                for a in anchors:
                    if a.bid not in members:
                        continue
                    dm = self._road_bfs_from_adj(self.adj_road.get(a.uid), cdist + 1)
                    uid_set = {a.uid}
                    ok = True
                    metric = 0
                    for m in members:
                        if m == a.bid:
                            continue
                        cands = by_id.get(m)
                        if not cands:
                            ok = False
                            break
                        best_d = INF
                        best_c = None
                        for c in cands:
                            if c.uid in uid_set:
                                continue
                            d = self._road_dist_to(c, dm)
                            if d > cdist:
                                continue
                            if d < best_d or (d == best_d and (best_c is None or c.uid < best_c.uid)):
                                best_d = d
                                best_c = c
                        if best_c is None:
                            ok = False
                            break
                        uid_set.add(best_c.uid)
                        if best_d > metric:
                            metric = best_d
                    if not ok:
                        continue
                    sorted_uids = sorted(uid_set)
                    key = ",".join(str(u) for u in sorted_uids)
                    if key in seen_sets:
                        continue
                    seen_sets.add(key)
                    better = False
                    if buids is None:
                        better = True
                    else:
                        n = min(len(sorted_uids), len(buids))
                        for i in range(n):
                            if sorted_uids[i] != buids[i]:
                                better = sorted_uids[i] < buids[i]
                                break
                        else:
                            better = len(sorted_uids) < len(buids)
                    if better:
                        buids = sorted_uids
                        bmetric = metric
                if buids is not None:
                    accepted.append((combo, buids, bmetric))
            for combo, uids, metric in accepted:
                rew = combo.get("rewards") or {}
                for u in uids:
                    pu = per_uid.setdefault(u, {})
                    for k, v in rew.items():
                        if k in pct_keys:
                            pu[k] = pu.get(k, 0.0) + v
                    rp = rew.get("range_public", 0.0)
                    if rp > 0:
                        range_bonus[u] = min(6.0, range_bonus.get(u, 0.0) + rp)
                cp = rew.get("cap", 0.0)
                if cp > 0:
                    cap_bonus += cp
                if rew.get("well_all_prod", 0.0) != 0:
                    flags.add("well_all_prod")
                if rew.get("flowerbed_all_shop", 0.0) != 0:
                    flags.add("flowerbed_all_shop")
                instances.append({"combo": combo["id"], "name": combo.get("name", ""),
                                  "uids": list(uids), "weight": 1.0, "metric": metric, "trigger": "C"})
        self.combo_instances = instances
        self.combo_per_uid = per_uid
        self.combo_range = range_bonus
        self.combo_flags = flags
        self.combo_cap_bonus = cap_bonus
        for inst in instances:
            cid = inst["combo"]
            combo = next((c for c in r12.get("combos") or [] if c["id"] == cid), None)
            if combo is None:
                continue
            pct = (combo.get("rewards") or {}).get("build_rebate", 0.0)
            if pct <= 0:
                continue
            if r12.get("rebate_once_per_combo", True) and cid in self.combo_rebated_combos:
                continue
            total = 0.0
            for u in inst["uids"]:
                b = self.by_uid.get(u)
                if b is None or b.is_road or b.is_gift or b.paid <= 0 or b.state != 1:
                    continue
                amt = b.paid * min(0.5, pct)
                if amt <= 0:
                    continue
                self.funds += amt
                self.flow["refund"] += amt
                if self.day_stats is not None:
                    self.day_stats["refund"] += amt
                self.ledger_add("combo_rebate", cash=amt, note=b.bid)
                self.r12_flow["combo_rebate"] += amt
                self.combo_rebate_total += amt
                total += amt
            if total > 0:
                self.combo_rebated_combos.add(cid)
                self.combo_last_rebate[cid] = total

    def _recompute_public_r12(self):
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
        cache = {}

        def range_eff(f):
            return f.d.get("radius", 0.0) + self.combo_range.get(f.uid, 0.0)

        def reach_dist(fac, r_eff):
            key = (fac.uid, int(round(r_eff * 100.0)))
            d = cache.get(key)
            if d is None:
                d = self._road_bfs_from_adj(self.adj_road.get(fac.uid), int(math.ceil(r_eff)) + 1)
                cache[key] = d
            return d

        def reach_ok(consumer, fac, r_eff):
            dist = reach_dist(fac, r_eff)
            car = self.adj_road.get(consumer.uid)
            if not car:
                return False
            for i in car:
                v = dist.get(i, INF)
                if v < INF and v + 1 <= r_eff + EPS:
                    return True
            return False

        def any_road(consumer, facs):
            for f in facs:
                if reach_ok(consumer, f, range_eff(f)):
                    return f
            return None

        def euclid_ok(consumer, facs):
            for f in facs:
                if rect_dist(consumer.x, consumer.y, consumer.w, consumer.h,
                             f.x, f.y, f.w, f.h) <= range_eff(f) + EPS:
                    return f
            return None

        for b in res:
            d = b.d
            bb = b.b
            eff = b.effects
            old_clock = bb["breakdown"].get("clock_pct", 0.0)
            if d.get("no_life"):
                bb["life_ps"] = 0.0
                eff.discard("clinic_life")
            else:
                cl = any_road(b, clinics)
                life_red = cl.d.get("clinic_life_discount", 0.0) if cl is not None else 0.0
                bb["life_ps"] = bb["pop"] / 60.0 * self.rules["life_per_min"] * (1.0 - life_red)
                if cl is not None:
                    eff.add("clinic_life")
                else:
                    eff.discard("clinic_life")
            mk = any_road(b, markets)
            dem_mult = 1.0
            if mk is not None:
                dem_mult += mk.d["market_demand_bonus"]
                eff.add("market_demand")
            else:
                eff.discard("market_demand")
            bn = euclid_ok(b, benches)
            if bn is not None:
                dem_mult += bn.d["bench_demand_bonus"]
                eff.add("bench_demand")
            else:
                eff.discard("bench_demand")
            bb["demand_ps"] = bb["pop"] / 60.0 * self.rules["shop_per_min"] * dem_mult
            ck = any_road(b, clocks)
            new_clock = ck.d["clock_bonus"] if ck is not None else 0.0
            mult = bb["mult"] - old_clock + new_clock
            bb["mult"] = mult
            bb["breakdown"]["clock_pct"] = new_clock
            bb["income_ps"] = d["income"] / 60.0 * mult
            if ck is not None:
                eff.add("clock_tower_res")
            else:
                eff.discard("clock_tower_res")
        for b in prod:
            d = b.d
            bb = b.b
            eff = b.effects
            if b.bid == "farm":
                well_ok = any_road(b, wells) is not None
                crop = self.crops.get(b.crop or "")
                bb["yield"] = (crop["yield"] if crop else 0.0) * (1.25 if well_ok else 1.0)
                base_cyc = crop["cycle"] if crop else 0.0
                if well_ok:
                    eff.add("well_bonus")
                else:
                    eff.discard("well_bonus")
            elif b.bid == "orchard":
                well_ok = any_road(b, wells) is not None
                bb["yield"] = d["out"] * (1.25 if well_ok else 1.0)
                base_cyc = d["cycle"]
                if well_ok:
                    eff.add("well_bonus")
                else:
                    eff.discard("well_bonus")
            else:
                base_cyc = d["cycle"]
            ck = any_road(b, clocks)
            clock_rate = 1.0 + (ck.d["clock_bonus"] if ck is not None else 0.0)
            bb["cycle"] = base_cyc / clock_rate
            if b.bid == "orchard":
                bb["first"] = (d["first_cycle"] if d.get("first_cycle", 0) > 0 else d["cycle"]) / clock_rate
            else:
                bb["first"] = base_cyc / clock_rate
            if ck is not None:
                eff.add("clock_tower_prod")
            else:
                eff.discard("clock_tower_prod")
        for b in com:
            d = b.d
            bb = b.b
            eff = b.effects
            lk = any_road(b, lookouts)
            bonus = lk.d["lookout_dist_bonus"] if lk is not None else 0.0
            bb["dist"] = d["dist"] + bonus
            bb["breakdown"]["lookout_dist_bonus"] = bonus
            if lk is not None:
                eff.add("lookout_dist")
            else:
                eff.discard("lookout_dist")
            lp = any_road(b, lamps)
            nm = 1.0 + (lp.d["lamp_night_sales"] if lp is not None else 0.0)
            bb["night_mult"] = nm
            bb["breakdown"]["night_pct"] = lp.d["lamp_night_sales"] if lp is not None else 0.0
            if lp is not None:
                eff.add("lamp_night_aura")
            else:
                eff.discard("lamp_night_aura")

    def _apply_combo_rewards(self):
        if not self.r12:
            return
        per = self.combo_per_uid
        for b in self.active_res:
            pu = per.get(b.uid)
            if not pu:
                continue
            inc = pu.get("income_res", 0.0)
            dem = pu.get("demand_res", 0.0)
            popb = pu.get("pop_res", 0.0)
            if inc != 0.0:
                b.b["income_ps"] *= 1.0 + inc
                b.b["mult"] += inc
                b.b["breakdown"]["combo_income_pct"] = inc
                b.effects.add("combo_bonus")
            if dem != 0.0:
                b.b["demand_ps"] *= 1.0 + dem
                b.b["breakdown"]["combo_demand_pct"] = dem
                b.effects.add("combo_bonus")
            if popb != 0.0:
                old_pop = b.b["pop"]
                new_pop = math.floor(old_pop * (1.0 + popb) + 1e-9)
                ratio = new_pop / old_pop if old_pop > 0 else 1.0
                b.b["pop"] = new_pop
                b.b["life_ps"] *= ratio
                b.b["demand_ps"] *= ratio
                b.b["breakdown_pop"]["combo_pop_pct"] = popb
                b.effects.add("combo_bonus")
        fbs = None
        if "flowerbed_all_shop" in self.combo_flags:
            fbs = [x for x in self.active_scenery if x.bid == "flowerbed"]
        for b in self.active_shop:
            pu = per.get(b.uid)
            if not pu:
                continue
            price = pu.get("price_shop", 0.0)
            sales = pu.get("sales_shop", 0.0)
            night = pu.get("night_shop", 0.0)
            sdist = pu.get("shop_dist", 0.0)
            if price != 0.0:
                b.b["price"] *= 1.0 + price
                b.b["breakdown"]["combo_price_pct"] = price
                b.effects.add("combo_bonus")
            if sales != 0.0:
                b.b["sales_ps"] *= 1.0 + sales
                b.b["breakdown"]["combo_sales_pct"] = sales
                b.effects.add("combo_bonus")
            if night != 0.0:
                b.b["night_mult"] *= 1.0 + night
                b.b["breakdown"]["combo_night_pct"] = night
                b.effects.add("combo_bonus")
            if sdist != 0.0:
                b.b["dist"] += sdist
                b.effects.add("combo_bonus")
            if fbs and b.bid not in ("cafe", "flower_shop"):
                for fb in fbs:
                    if not self._is_adj(b, fb):
                        continue
                    fb_pct = fb.d.get("adj_shop_price", 0.05)
                    b.b["price"] *= 1.0 + fb_pct
                    b.b["breakdown"]["flowerbed_pct"] = fb_pct
                    b.effects.add("flowerbed_shop_bonus")
                    b.effects.add("combo_capability")
                    break
        wells = None
        if "well_all_prod" in self.combo_flags:
            wells = [x for x in self.active_public if x.bid == "well"]
        for b in self.active_prod:
            pu = per.get(b.uid)
            if not pu:
                continue
            prod = pu.get("prod_prod", 0.0)
            if prod != 0.0:
                b.b["yield"] *= 1.0 + prod
                b.effects.add("combo_bonus")
            if wells and b.bid in ("fishery", "ranch"):
                for wl in wells:
                    if rect_dist(b.x, b.y, b.w, b.h, wl.x, wl.y, wl.w, wl.h) <= wl.d["radius"] + EPS:
                        b.b["yield"] *= 1.25
                        b.effects.add("well_bonus")
                        b.effects.add("combo_capability")
                        break

    def _compute_routes_r12(self):
        new_routes = {}
        self.route_weights = {}
        self.route_norm = {}
        shops = [b for b in self.active_shop if b.accessible and self.adj_road.get(b.uid)]
        if not shops:
            self.routes = new_routes
            return
        R = float(self.r12.get("m2_range", 20.0))
        shop_maps = []
        for s in shops:
            sdist = R + (s.b["dist"] - s.d["dist"])
            limit = int(math.ceil(sdist)) + 1
            dist = self._road_bfs_from_adj(self.adj_road[s.uid], limit)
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
                    v = dist.get(i, INF)
                    if v < INF and v + 1 <= sdist + EPS and (best < 0 or v < best):
                        best = v
                if best >= 0:
                    lst.append((best + 1, suid))
            lst.sort()
            if lst:
                new_routes[r.uid] = lst
                wts = [self._r12_decay(d) for d, _ in lst]
                tw = sum(wts)
                self.route_weights[r.uid] = wts
                self.route_norm[r.uid] = max(1.0, tw)
        self.routes = new_routes

    def _tick_shopping_r12(self, res_list, shop_list, night, dt, ds, flow, funds, stock):
        rem = [0.0] * len(shop_list)
        shop_index = {}
        for i, b in enumerate(shop_list):
            ok = (b.accessible and self.t >= b.down_until and self.t >= b.restock_at
                  and (not self.manual or b.shop_phase == 1))
            if ok:
                sps = b.b["sales_ps"]
                if night:
                    sps *= b.b["night_mult"]
                rem[i] = sps * dt
            shop_index[b.uid] = i
        refund_goods = 0.0
        stockout_set = set()
        sold_tick = 0.0
        for r in res_list:
            base_dem = r.b["demand_ps"] * dt
            if base_dem <= 0.0:
                continue
            self.r12_flow["potential_demand"] += base_dem
            rl = self.routes.get(r.uid)
            if not rl:
                self.r12_flow["unmet_no_route"] += base_dem
                flow["demand_unsold"] += base_dem
                ds["unsold"] += base_dem
                continue
            wts = self.route_weights.get(r.uid)
            norm = self.route_norm.get(r.uid, 0.0)
            if wts is None:
                wts = [self._r12_decay(d) for d, _ in rl]
                tw = sum(wts)
                norm = max(1.0, tw)
            tw_sum = sum(wts)
            reach = base_dem * tw_sum / norm
            self.r12_flow["reachable_demand"] += reach
            self.r12_flow["decay_loss"] += base_dem - reach
            spill = 0.0
            spill_reason = "cap"
            for k, (_dist, suid) in enumerate(rl):
                share = base_dem * wts[k] / norm + spill
                spill = 0.0
                if share <= 1e-12:
                    continue
                idx = shop_index.get(suid)
                if idx is None:
                    spill = share
                    spill_reason = "cap"
                    continue
                mshop = shop_list[idx]
                if self.manual and mshop.shop_phase != 1:
                    spill = share
                    spill_reason = "stock"
                    continue
                c = rem[idx]
                if c <= 1e-12:
                    spill = share
                    spill_reason = "cap"
                    continue
                if self.manual:
                    if mshop.lot_goods <= EPS:
                        spill = share
                        spill_reason = "stock"
                        continue
                    mamt = share
                    if c < mamt:
                        mamt = c
                    if mshop.lot_goods < mamt:
                        mamt = mshop.lot_goods
                    if mamt <= 1e-12:
                        spill = share
                        spill_reason = "stock"
                        continue
                    mshop.lot_goods -= mamt
                    rem[idx] = c - mamt
                    mrev = mamt * mshop.b["price"]
                    mshop.pending_income += mrev
                    flow["goods_sold"] += mamt
                    ds["sold"] += mamt
                    ds["sold_by_type"][mshop.bid] = ds["sold_by_type"].get(mshop.bid, 0.0) + mamt
                    sold_tick += mamt
                    self.r12_flow["fulfilled"] += mamt
                    mleft = share - mamt
                    if mleft > 1e-12:
                        spill = mleft
                        spill_reason = "cap" if c < share else "stock"
                    if mshop.b.get("refund"):
                        per = mshop.d.get("bakery_refund_per", 5) or 5.0
                        refund_goods += mamt / per
                        self._event("bakery_refund_tick")
                    continue
                if stock <= EPS:
                    stockout_set.add(suid)
                    spill = share
                    spill_reason = "stock"
                    continue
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
                rev = amt * mshop.b["price"]
                funds += rev
                mshop.income_total += rev
                mshop.day_income += rev
                flow["income_shop"] += rev
                flow["goods_sold"] += amt
                ds["gross_shop"] += rev
                ds["sold"] += amt
                ds["sold_by_type"][mshop.bid] = ds["sold_by_type"].get(mshop.bid, 0.0) + amt
                ds["income_by_type"][mshop.bid] = ds["income_by_type"].get(mshop.bid, 0.0) + rev
                sold_tick += amt
                self.r12_flow["fulfilled"] += amt
                leftover = share - amt
                if leftover > 1e-12:
                    spill = leftover
                    spill_reason = "cap" if c < share else "stock"
                if mshop.b.get("refund"):
                    per = mshop.d.get("bakery_refund_per", 5) or 5.0
                    refund_goods += amt / per
                    self._event("bakery_refund_tick")
            if spill > 1e-12:
                flow["demand_unsold"] += spill
                ds["unsold"] += spill
                if spill_reason == "stock":
                    self.r12_flow["unmet_stock"] += spill
                else:
                    self.r12_flow["unmet_capacity"] += spill
        return sold_tick, refund_goods, stockout_set, funds, stock

    def _finalize_day(self):
        ds = self.day_stats
        pop = self.total_pop()
        built = len(self.buildings)
        area = self.total_area()
        available_types = self.unlocked_types()
        if self.ledger is not None:
            self.ledger_add("day_close", cash=0.0, goods=0.0, note=f"day{self.day}")
        # 现金与商品守恒（按日增量）
        cash_ok = abs((ds["start_funds"] + ds["gross_res"] + ds["gross_shop"] + ds["refund"]
                       - ds["spend"]) - self.funds) < 1e-5
        shop_lots = 0.0
        if self.manual:
            for b in self.buildings:
                if b.d["cat"] == "commerce" and b.shop_phase == 1:
                    shop_lots += b.lot_goods
        goods_ok = abs((ds["start_stock"] + ds["prod"] + ds["harbor_goods"] + ds["bakery_refund"]
                        - ds["life"] - ds["sold"] - ds["waste"]) - (self.stock + shop_lots)) < 1e-5
        if not (cash_ok and goods_ok):
            raise AssertionError(
                f"conservation fail day {self.day}: cash={cash_ok} goods={goods_ok} "
                f"funds={self.funds} stock={self.stock} ds={ds}")
        # 效果触发统计：按“建筑·日”累计；未触发与“未建/无目标”分开看
        eff_days = self.triggers["effect_building_days"]
        for b in self.buildings:
            if b.state != 1:
                continue
            for ef in b.effects:
                eff_days[ef] = eff_days.get(ef, 0) + 1
            if b.shortage_active:
                eff_days["shortage_penalty_active"] = eff_days.get("shortage_penalty_active", 0) + 1
            if b.is_true:
                eff_days["true_building_active"] = eff_days.get("true_building_active", 0) + 1
        counts = {}
        for b in self.buildings:
            counts[b.bid] = counts.get(b.bid, 0) + 1
        count_true = sum(1 for b in self.buildings if b.is_true)
        built_types_now = set(self.first_build_day) | {"fountain"}
        row = {
            "day": self.day,
            "funds": round(self.funds, 4),
            "gross_income": round(ds["gross_res"] + ds["gross_shop"], 4),
            "gross_res": round(ds["gross_res"], 4),
            "gross_shop": round(ds["gross_shop"], 4),
            "spend": round(ds["spend"], 4),
            "refund": round(ds["refund"], 4),
            "net_cash": round(self.funds - ds["start_funds"], 4),
            "pop": pop,
            "stock": round(self.stock, 4),
            "cap": round(self.cap, 2),
            "prod": round(ds["prod"], 4),
            "harbor_goods": round(ds["harbor_goods"], 4),
            "bakery_refund": round(ds["bakery_refund"], 4),
            "life": round(ds["life"], 4),
            "sold": round(ds["sold"], 4),
            "waste": round(ds["waste"], 4),
            "life_short": round(ds["life_short"], 4),
            "unsold": round(ds["unsold"], 4),
            "shortage_seconds": round(ds["shortage_seconds"], 3),
            "shortage_events": ds["shortage_events"],
            "building_count": built,
            "true_building_count": count_true,
            "area": area,
            "actions": ds["actions"],
            "failed_actions": ds["failed_actions"],
            "wait_can_buy": round(ds["wait_can_buy"], 3),
            "wait_broke": round(ds["wait_broke"], 3),
            "saving_ticks": ds["saving_ticks"],
            "idle_ticks": ds["idle_ticks"],
            "cooldown_ticks": ds["cooldown_ticks"],
            "observing_ticks": ds["observing_ticks"],
            "available_types_count": len(available_types),
            "available_types": available_types,
            "built_types_count": len(built_types_now),
            "bought_normal": dict(ds["bought_normal"]),
            "bought_true": dict(ds["bought_true"]),
            "counts": counts,
            "income_by_type": {k: round(v, 3) for k, v in ds["income_by_type"].items()},
            "sold_by_type": {k: round(v, 3) for k, v in ds["sold_by_type"].items()},
            "prod_by_type": {k: round(v, 3) for k, v in ds["prod_by_type"].items()},
            "spend_by_type": {k: round(v, 3) for k, v in ds["spend_by_type"].items()},
            "softlock": self.diagnose_softlock(),
            "income_per_min": round((ds["gross_res"] + ds["gross_shop"]) / (self.rules["day_seconds"] / 60.0), 3),
        }
        if self.snapshot_days:
            row["snapshot"] = self._snapshot()
        self.daily.append(row)
        for b in self.buildings:
            if b.state == 1 and not b.is_gift:
                self.built_days.add(b.bid)
                if b.bid not in self.first_build_day:
                    self.first_build_day[b.bid] = self.day
        self.day += 1
        if self.day <= self.rules["days"]:
            self._new_day_stats(shop_lots)
            self._min_entry = self._calc_min_entry()
        if self.r12:
            self.moves_today = 0

    def _snapshot(self):
        return {
            "t": self.t,
            "day": self.day,
            "funds": round(self.funds, 2),
            "stock": round(self.stock, 2),
            "pop": self.total_pop(),
            "buildings": [[b.bid, b.x, b.y, b.state] for b in self.buildings],
        }

    def _calc_min_entry(self):
        best = INF
        for bid, d in self.by_id.items():
            if d.get("gift") or d["cat"] == "road":
                continue
            if self.unlocked(bid):
                c = self.unit_cost(bid)
                if c < best:
                    best = c
        return best

    def run(self, strategy=None, snapshot_days=False, tick_log=False, stop_day=None):
        self.snapshot_days = snapshot_days
        if tick_log:
            self.tick_log = []
        if strategy is not None and getattr(strategy, "bind", None):
            strategy.bind(self)
        limit = int(self.rules["days"]) if stop_day is None else int(stop_day)
        limit_t = limit * int(self.rules["day_seconds"])
        while self.t < limit_t:
            self._tick(strategy)
        self._finalize_game()
        return self

    def finish_game(self):
        """在 run 完所有天数后生成终局摘要。"""
        return self._finalize_game()

    def _finalize_game(self):
        if self.daily and self.daily[-1]["day"] == self.rules["days"]:
            pass
        last = self.daily[-1] if self.daily else {}
        built_types = sorted(set(self.first_build_day) | {"fountain"})
        built_types_player = sorted(self.first_build_day)
        built_nonroad = sorted(k for k in self.first_build_day
                               if self.by_id[k]["cat"] != "road")
        unlocked_final = self.unlocked_types()
        soft = self.diagnose_softlock()
        self.softlock = soft
        total_norm = sum(self.bought_normal.values())
        total_true = sum(self.bought_true.values())
        self.summary_data = {
            "final_funds": round(self.funds, 2),
            "final_stock": round(self.stock, 2),
            "final_pop": self.total_pop(),
            "total_income": round(self.flow["income_res"] + self.flow["income_shop"], 2),
            "income_res": round(self.flow["income_res"], 2),
            "income_shop": round(self.flow["income_shop"], 2),
            "total_spend": round(self.flow["spend"], 2),
            "total_spend_true": round(self.flow["spend_true"], 2),
            "total_spend_normal": round(self.flow["spend_normal"], 2),
            "total_refund": round(self.flow["refund"], 2),
            "total_prod": round(self.flow["goods_in"], 2),
            "total_sold": round(self.flow["goods_sold"], 2),
            "total_waste": round(self.flow["goods_waste"], 2),
            "total_life_short": round(self.flow["life_short"], 2),
            "total_unsold": round(self.flow["demand_unsold"], 2),
            "shortage_events": self.shortage_events,
            "max_shortage_streak": round(self.max_shortage_streak, 2),
            "stockout_events": self.stockout_events,
            "restock_events": self.restock_events,
            "waste_events": self.waste_events,
            "actions": self.actions,
            "failed_actions": self.failed_actions,
            "wait_can_buy": round(self.wait_can_buy, 2),
            "wait_broke": round(self.wait_broke, 2),
            "saving_ticks": self.saving_ticks,
            "idle_ticks": self.idle_ticks,
            "observing_ticks": self.observing_ticks,
            "cooldown_ticks": self.cooldown_ticks,
            "softlock": soft,
            "softlock_day": next((r["day"] for r in self.daily if r["softlock"]), 0),
            "built_types": built_types,
            "built_types_player": built_types_player,
            "built_nonroad_types": built_nonroad,
            "built_types_incl_gift": built_types,
            "unlocked_types_final": unlocked_final,
            "unlocked_types_final_count": len(unlocked_final),
            "available_types_by_day": [{"day": r["day"], "count": r["available_types_count"]}
                                       for r in self.daily],
            "built_types_count_by_day": [{"day": r["day"], "count": r["built_types_count"]}
                                         for r in self.daily],
            "first_build_day": dict(self.first_build_day),
            "true_first_day": dict(self.true_first_day),
            "built_true_types": sorted(self.true_built_days),
            "bought_normal": dict(self.bought_normal),
            "bought_true": dict(self.bought_true),
            "normal_purchases": total_norm,
            "true_purchases": total_true,
            "normal_res_shop_bought": self.normal_res_shop_bought,
            "true_res_shop_bought": self.true_res_shop_bought,
            "heart_built": "heart_of_sea" in self.first_build_day,
            "heart_build_day": self.first_build_day.get("heart_of_sea", 0),
            "final_counts": last.get("counts", {}),
            "final_buildings": len(self.buildings),
            "final_true_buildings": sum(1 for b in self.buildings if b.is_true),
            "final_area": self.total_area(),
            "evac_coverage": self.evacuation_coverage(),
            "defense": self.defense_summary(),
            "triggers": {
                "effect_building_days": dict(self.triggers["effect_building_days"]),
                "event_counts": dict(self.triggers["event_counts"]),
            },
        }
        return self.summary_data

    def evacuation_coverage(self):
        act = [b for b in self.buildings
               if b.state == 1 and b.d["cat"] == "residence"]
        total = len(act)
        conn = sum(1 for b in act if b.accessible)
        self._evac_counts = (conn, total)
        return round(conn / total, 4) if total > 0 else 0.0

    def _defense_towers(self):
        """第十日有效防御源：喷泉（两周目）+ 二周目真住宅/真商铺 + 二周目非住宅商业的场地效果。"""
        towers = []
        for b in self.buildings:
            if b.state != 1 or b.d["cat"] == "road":
                continue
            if b.bid == "fountain":
                towers.append(b)
            elif self.ng:
                if b.is_true:
                    towers.append(b)
                elif b.d["cat"] not in ("residence", "commerce"):
                    towers.append(b)
        return towers

    def defense_summary(self):
        """第十日防御/撤离输出：不预测胜负。"""
        land = 0
        land_cells = []
        for i, c in enumerate(self.cells):
            if c == LAND:
                land += 1
                land_cells.append(i)
        towers = self._defense_towers()
        cov_mask = bytearray(self.w * self.h)
        W = self.w
        for b in towers:
            rng = b.d.get("defense_range", 0)
            if rng <= 0:
                continue
            x0 = max(0, int(b.x - rng - 1))
            x1 = min(self.w - 1, int(b.x + b.w + rng + 1))
            y0 = max(0, int(b.y - rng - 1))
            y1 = min(self.h - 1, int(b.y + b.h + rng + 1))
            for yy in range(y0, y1 + 1):
                base = yy * W
                for xx in range(x0, x1 + 1):
                    if cov_mask[base + xx]:
                        continue
                    if rect_dist(xx, yy, 1, 1, b.x, b.y, b.w, b.h) <= rng + EPS:
                        cov_mask[base + xx] = 1
        covered = sum(1 for i in land_cells if cov_mask[i])
        facilities = {}
        for b in self.buildings:
            if b.state == 1 and b.d["cat"] != "road":
                facilities[b.bid] = facilities.get(b.bid, 0) + 1
        true_count = sum(1 for b in self.buildings if b.state == 1 and b.is_true)
        normal_rs = sum(1 for b in self.buildings if b.state == 1 and not b.is_true
                        and b.d["cat"] in ("residence", "commerce"))
        evac = self.evacuation_coverage()
        ec = getattr(self, "_evac_counts", (0, 0))
        return {
            "true_building_count": true_count,
            "normal_res_shop_count": normal_rs,
            "defense_tower_count": len(towers),
            "defense_cover_pct": round(covered / land, 4) if land else 0.0,
            "facilities": facilities,
            "evac_coverage": evac,
            "evac_residences_connected": ec[0],
            "evac_residences_total": ec[1],
            "fountain_water_dps": self.rules["fountain_water_dmg"] * self.rules["fountain_water_rate"],
            "note": "仅统计射程覆盖与设施清单，不预测胜率或结局",
        }

    def defense_mask(self):
        W, H = self.w, self.h
        mask = bytearray(W * H)
        for b in self._defense_towers():
            rng = b.d.get("defense_range", 0)
            if rng <= 0:
                continue
            x0 = max(0, int(b.x - rng - 1))
            x1 = min(W - 1, int(b.x + b.w + rng + 1))
            y0 = max(0, int(b.y - rng - 1))
            y1 = min(H - 1, int(b.y + b.h + rng + 1))
            for yy in range(y0, y1 + 1):
                base = yy * W
                for xx in range(x0, x1 + 1):
                    if not mask[base + xx] and rect_dist(xx, yy, 1, 1, b.x, b.y, b.w, b.h) <= rng + EPS:
                        mask[base + xx] = 1
        return mask

    def diagnose_softlock(self):
        active = [b for b in self.buildings if b.state == 1]
        res_ok = any(b.d["cat"] == "residence" and b.accessible and b.b.get("pop", 0) > 0 for b in active)
        shop_ok = any(b.d["cat"] == "commerce" and b.accessible for b in active)
        prod_ok = any(b.d["cat"] == "production" for b in active)
        goods_src = prod_ok or self.stock > 0.5
        if res_ok and shop_ok and goods_src:
            return False
        def min_cost(cat):
            cands = [self.unit_cost(bid) for bid, d in self.by_id.items()
                     if d["cat"] == cat and self.unlocked(bid)]
            return min(cands) if cands else INF
        c_res, c_shop, c_prod = min_cost("residence"), min_cost("commerce"), min_cost("production")
        has_root_road = any(b.is_road and b.accessible for b in self.buildings)
        road_cost = 0.0 if has_root_road else self.unit_cost("road")
        need_keep = (0.0 if res_ok else c_res) + (0.0 if shop_ok else c_shop)
        if not goods_src:
            need_keep += c_prod
        if (not res_ok or not shop_ok) and not has_root_road:
            need_keep += road_cost
        if self.funds + EPS >= need_keep:
            return False
        # 另一条恢复路径：拆掉全部非赠品建筑回收 70%，重建最小经营组合
        liq = 0.0
        for b in self.buildings:
            if b.is_gift:
                continue
            if b.is_road:
                liq += b.paid * self.rules["road_refund"]
            else:
                liq += b.paid * self.rules["refund"]
        need_full = c_res + c_shop + c_prod + road_cost
        return self.funds + liq + EPS < need_full

    # ---------- 状态导出 / 恢复 / 参数重载（沙盒与回放共用） ----------
    def export_state(self):
        buildings = []
        for b in self.buildings:
            buildings.append({
                "uid": b.uid, "bid": b.bid, "x": b.x, "y": b.y,
                "state": b.state, "finish_at": b.finish_at, "paid": b.paid,
                "down_until": b.down_until, "crop": b.crop, "next_yield": b.next_yield,
                "stocked_out": b.stocked_out, "restock_at": b.restock_at,
                "shortage_t": b.shortage_t, "shortage_active": b.shortage_active,
                "moved_at": b.moved_at, "is_gift": b.is_gift, "is_true": b.is_true,
                "income_total": b.income_total, "day_income": b.day_income,
            })
        return {
            "schema": "econlab-state-2",
            "map": {"kind": self.map.kind, "seed": self.map.seed,
                    "terrain_hash": self.map.terrain_hash},
            "playthrough": 2 if self.ng else 1,
            "free_mode": self.free_mode,
            "t": self.t, "day": self.day, "funds": self.funds, "stock": self.stock,
            "next_uid": self._next_uid, "cap": self.cap,
            "buildings": buildings,
            "actions": self.actions, "failed_actions": self.failed_actions,
            "_acted_at": self._acted_at, "_last_status": self._last_status,
            "wait_can_buy": self.wait_can_buy, "wait_broke": self.wait_broke,
            "saving_ticks": self.saving_ticks, "idle_ticks": self.idle_ticks,
            "cooldown_ticks": self.cooldown_ticks,
            "observing_ticks": self.observing_ticks,
            "flow": dict(self.flow), "day_stats": self.day_stats, "daily": self.daily,
            "built_days": sorted(self.built_days),
            "first_build_day": dict(self.first_build_day),
            "true_built_days": sorted(self.true_built_days),
            "true_first_day": dict(self.true_first_day),
            "bought_normal": dict(self.bought_normal),
            "bought_true": dict(self.bought_true),
            "true_res_shop_bought": self.true_res_shop_bought,
            "normal_res_shop_bought": self.normal_res_shop_bought,
            "true_spend": self.true_spend, "normal_spend": self.normal_spend,
            "shortage_events": self.shortage_events,
            "max_shortage_streak": self.max_shortage_streak,
            "stockout_events": self.stockout_events,
            "restock_events": self.restock_events,
            "waste_events": self.waste_events,
            "triggers": {
                "effect_building_days": dict(self.triggers["effect_building_days"]),
                "event_counts": dict(self.triggers["event_counts"]),
            },
            "events": list(self.events),
        }

    @classmethod
    def from_state(cls, state, data):
        from .maps import make_map
        mstate = state["map"]
        game_map = make_map(mstate["kind"], mstate["seed"])
        if mstate.get("terrain_hash") and game_map.terrain_hash != mstate["terrain_hash"]:
            raise ValueError("terrain hash mismatch")
        sim = cls(game_map, data, playthrough=state.get("playthrough", 1),
                  init_fountain=False)
        sim.free_mode = bool(state.get("free_mode", False))
        sim.t = int(state["t"])
        sim.day = int(state["day"])
        sim.funds = float(state["funds"])
        sim.stock = float(state["stock"])
        sim._next_uid = int(state.get("next_uid", 1))
        sim.actions = int(state.get("actions", 0))
        sim.failed_actions = int(state.get("failed_actions", 0))
        sim._acted_at = float(state.get("_acted_at", -1e9))
        sim._last_status = state.get("_last_status")
        sim.wait_can_buy = float(state.get("wait_can_buy", 0.0))
        sim.wait_broke = float(state.get("wait_broke", 0.0))
        sim.saving_ticks = int(state.get("saving_ticks", 0))
        sim.idle_ticks = int(state.get("idle_ticks", 0))
        sim.cooldown_ticks = int(state.get("cooldown_ticks", 0))
        sim.observing_ticks = int(state.get("observing_ticks", 0))
        sim.flow.update(state.get("flow", {}))
        sim.built_days = set(state.get("built_days", []))
        sim.first_build_day = {k: int(v) for k, v in state.get("first_build_day", {}).items()}
        sim.true_built_days = set(state.get("true_built_days", []))
        sim.true_first_day = {k: int(v) for k, v in state.get("true_first_day", {}).items()}
        sim.bought_normal = dict(state.get("bought_normal", {}))
        sim.bought_true = dict(state.get("bought_true", {}))
        sim.true_res_shop_bought = int(state.get("true_res_shop_bought", 0))
        sim.normal_res_shop_bought = int(state.get("normal_res_shop_bought", 0))
        sim.true_spend = float(state.get("true_spend", 0.0))
        sim.normal_spend = float(state.get("normal_spend", 0.0))
        sim.shortage_events = int(state.get("shortage_events", 0))
        sim.max_shortage_streak = float(state.get("max_shortage_streak", 0.0))
        sim.stockout_events = int(state.get("stockout_events", 0))
        sim.restock_events = int(state.get("restock_events", 0))
        sim.waste_events = int(state.get("waste_events", 0))
        trig = state.get("triggers", {})
        sim.triggers = {"effect_building_days": dict(trig.get("effect_building_days", {})),
                        "event_counts": dict(trig.get("event_counts", {}))}
        sim.events = list(state.get("events", []))[:5000]
        ds = state.get("day_stats")
        if ds is not None:
            base = {
                "gross_res": 0.0, "gross_shop": 0.0, "spend": 0.0, "refund": 0.0,
                "prod": 0.0, "harbor_goods": 0.0, "bakery_refund": 0.0,
                "life": 0.0, "sold": 0.0, "waste": 0.0, "life_short": 0.0,
                "unsold": 0.0, "shortage_seconds": 0.0, "shortage_events": 0,
                "actions": 0, "failed_actions": 0, "wait_can_buy": 0.0,
                "wait_broke": 0.0, "saving_ticks": 0, "idle_ticks": 0,
                "cooldown_ticks": 0, "observing_ticks": 0, "start_funds": sim.funds,
                "start_stock": sim.stock, "start_pop": 0, "start_buildings": 0,
                "start_area": 0, "wait_ticks": 0, "active_ticks": 0,
                "prod_by_type": {}, "sold_by_type": {}, "income_by_type": {},
                "spend_by_type": {}, "bought_normal": {}, "bought_true": {},
            }
            base.update(ds)
            sim.day_stats = base
        sim.daily = list(state.get("daily", []))
        # 重建建筑与占位
        sim.occ = [-1] * (sim.w * sim.h)
        sim.road_at = [-1] * (sim.w * sim.h)
        sim.buildings = []
        sim.by_uid = {}
        sim.pending = []
        sim.fountain = None
        for bd in state.get("buildings", []):
            bid = bd["bid"]
            d = sim.by_id[bid]
            b = Building(bd["uid"], bid, d, int(bd["x"]), int(bd["y"]),
                         float(bd.get("paid", 0.0)), int(bd.get("state", 1)),
                         float(bd.get("finish_at", sim.t)), crop=bd.get("crop"),
                         is_gift=bool(bd.get("is_gift", False)),
                         is_true=bool(bd.get("is_true", False)))
            b.down_until = float(bd.get("down_until", -1.0))
            b.next_yield = bd.get("next_yield")
            b.stocked_out = bool(bd.get("stocked_out", False))
            b.restock_at = float(bd.get("restock_at", -1.0))
            b.shortage_t = float(bd.get("shortage_t", 0.0))
            b.shortage_active = bool(bd.get("shortage_active", False))
            b.moved_at = float(bd.get("moved_at", -1.0))
            b.income_total = float(bd.get("income_total", 0.0))
            b.day_income = float(bd.get("day_income", 0.0))
            sim.buildings.append(b)
            sim.by_uid[b.uid] = b
            sim._set_cells(b, b.uid)
            if b.is_road:
                sim._register_road(b, b.uid)
            if b.bid == "fountain":
                sim.fountain = b
            if b.state == 0 and not b.is_road:
                sim.pending.append((b.finish_at, b.uid))
        heapq.heapify(sim.pending)
        sim._tile_cache = None
        sim.dirty = True
        sim.dirty_routes = True
        sim._min_entry = sim._calc_min_entry()
        sim._recompute()
        if sim.fountain is not None:
            sim._min_entry = sim._calc_min_entry()
        return sim

    def _layout_conflicts(self, new_data):
        by_id = new_data["by_id"]
        W, H = self.w, self.h
        cells = self.cells
        occ_map = {}
        conflicts = []
        limit_counts = {}
        for b in self.buildings:
            d = by_id.get(b.bid)
            if d is None:
                conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "新配置缺少该建筑"})
                continue
            w, h = d["w"], d["h"]
            if b.x < 0 or b.y < 0 or b.x + w > W or b.y + h > H:
                conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "尺寸变化后超出地图边界"})
                continue
            if d.get("limit"):
                limit_counts[b.bid] = limit_counts.get(b.bid, 0) + 1
            if b.bid == "fishery":
                water_n = land_n = shallow_n = 0
                bad = False
                for yy in range(b.y, b.y + h):
                    base = yy * W
                    for xx in range(b.x, b.x + w):
                        i = base + xx
                        c = cells[i]
                        if c == ROCK:
                            bad = True
                        if c == SEA:
                            water_n += 1
                        elif c == SHALLOW:
                            shallow_n += 1
                            water_n += 1
                        else:
                            land_n += 1
                if bad or water_n == 0 or (land_n == 0 and shallow_n == 0):
                    conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "渔场地形不合法"})
            elif b.bid == "road":
                if any(cells[yy * W + xx] != LAND for yy in range(b.y, b.y + h)
                       for xx in range(b.x, b.x + w)):
                    conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "道路必须全在陆地"})
            elif d.get("shallow_ok"):
                if any(cells[yy * W + xx] in (SEA, ROCK) for yy in range(b.y, b.y + h)
                       for xx in range(b.x, b.x + w)):
                    conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "浅滩建筑地形不合法"})
            else:
                if any(cells[yy * W + xx] != LAND for yy in range(b.y, b.y + h)
                       for xx in range(b.x, b.x + w)):
                    conflicts.append({"uid": b.uid, "bid": b.bid, "reason": "建筑必须全在陆地"})
            for yy in range(b.y, b.y + h):
                base = yy * W
                for xx in range(b.x, b.x + w):
                    i = base + xx
                    if i in occ_map and occ_map[i] != b.uid:
                        conflicts.append({"uid": b.uid, "bid": b.bid,
                                          "reason": "尺寸变化后与其他建筑重叠"})
                    else:
                        occ_map[i] = b.uid
            if not d.get("true_eligible", True) and b.is_true:
                conflicts.append({"uid": b.uid, "bid": b.bid,
                                  "reason": "该类别不支持真建筑"})
        for bid, n in limit_counts.items():
            lim = by_id[bid].get("limit")
            if lim and n > lim:
                conflicts.append({"uid": -1, "bid": bid, "reason": f"超过限建数量 {lim}"})
        return conflicts

    def apply_data(self, new_data):
        conflicts = self._layout_conflicts(new_data)
        if conflicts:
            return {"ok": False, "conflicts": conflicts}
        old_day_sec = int(self.rules["day_seconds"])
        new_day_sec = int(new_data["rules"]["day_seconds"])
        if old_day_sec != new_day_sec and old_day_sec > 0:
            local = self.t - (self.day - 1) * old_day_sec
            local = max(0, min(local, new_day_sec - 1))
            self.t = (self.day - 1) * new_day_sec + local
        self.data = new_data
        self.by_id = new_data["by_id"]
        self.crops = new_data["crops"]
        self.rules = new_data["rules"]
        W = self.w
        self.occ = [-1] * (W * self.h)
        self.road_at = [-1] * (W * self.h)
        self.fountain = None
        self.pending = []
        for b in self.buildings:
            d = self.by_id[b.bid]
            b.d = d
            b.w = d["w"]
            b.h = d["h"]
            b.is_road = d["cat"] == "road"
            b.road_cells = None
            self._set_cells(b, b.uid)
            if b.is_road:
                self._register_road(b, b.uid)
            if b.bid == "fountain":
                self.fountain = b
            if b.state == 0 and not b.is_road:
                self.pending.append((b.finish_at, b.uid))
        heapq.heapify(self.pending)
        self.cap = self.inventory_cap()
        self._tile_cache = None
        self.dirty = True
        self.dirty_routes = True
        self._min_entry = self._calc_min_entry()
        self._recompute()
        return {"ok": True, "conflicts": []}

    def explain_building(self, uid):
        b = self.by_uid.get(uid)
        if b is None:
            return None
        d = b.d
        base = {
            "uid": b.uid, "bid": b.bid, "name": d["name"], "cat": d["cat"],
            "x": b.x, "y": b.y, "w": b.w, "h": b.h, "state": b.state,
            "is_true": b.is_true, "is_gift": b.is_gift, "paid": b.paid,
            "area": b.w * b.h, "accessible": b.accessible,
            "day_income": round(b.day_income, 3),
            "income_total": round(b.income_total, 3),
        }
        if b.state != 1:
            base["note"] = "施工中"
            base["finish_at"] = b.finish_at
            return base
        bb = b.b
        if d["cat"] == "residence":
            bd = dict(bb.get("breakdown", {}))
            base.update({
                "pop": bb.get("pop", 0),
                "income_per_min": round(bb.get("income_ps", 0.0) * 60.0, 3),
                "base_income_per_min": d["income"],
                "mult": round(bb.get("mult", 1.0), 6),
                "breakdown": bd,
                "terms": [
                    {"key": "base", "label": "基础收入", "per_min": d["income"]},
                    {"key": "coast", "label": "靠海加成", "pct": bd.get("coast_pct", 0.0),
                     "per_min": d["income"] * bd.get("coast_pct", 0.0)},
                    {"key": "villa_scenery", "label": "景观加成（别墅）",
                     "pct": bd.get("villa_scenery_pct", 0.0),
                     "per_min": d["income"] * bd.get("villa_scenery_pct", 0.0)},
                    {"key": "courtyard", "label": "庭院景观种类加成",
                     "pct": bd.get("courtyard_pct", 0.0),
                     "per_min": d["income"] * bd.get("courtyard_pct", 0.0)},
                    {"key": "diversity", "label": "景观多样性奖励",
                     "pct": bd.get("diversity_pct", 0.0),
                     "per_min": d["income"] * bd.get("diversity_pct", 0.0)},
                    {"key": "flower", "label": "花店加成", "pct": bd.get("flower_pct", 0.0),
                     "per_min": d["income"] * bd.get("flower_pct", 0.0)},
                    {"key": "tree", "label": "相邻大树加成", "pct": bd.get("tree_pct", 0.0),
                     "per_min": d["income"] * bd.get("tree_pct", 0.0)},
                    {"key": "heart", "label": "海洋之心加成", "pct": bd.get("heart_pct", 0.0),
                     "per_min": d["income"] * bd.get("heart_pct", 0.0)},
                    {"key": "clock", "label": "钟楼加成", "pct": bd.get("clock_pct", 0.0),
                     "per_min": d["income"] * bd.get("clock_pct", 0.0)},
                ],
                "pop_breakdown": bb.get("breakdown_pop", {}),
                "life_per_min": round(bb.get("life_ps", 0.0) * 60.0, 4),
                "demand_per_min": round(bb.get("demand_ps", 0.0) * 60.0, 4),
                "coast": bb.get("coast", False),
                "scenery": round(bb.get("scenery", 0.0), 3),
                "shortage_active": b.shortage_active,
            })
        elif d["cat"] == "commerce":
            bd = dict(bb.get("breakdown", {}))
            base.update({
                "price": round(bb.get("price", d["price"]), 4),
                "base_price": d["price"],
                "sales_per_min": round(bb.get("sales_ps", 0.0) * 60.0, 3),
                "dist": bb.get("dist", d["dist"]),
                "night_mult": bb.get("night_mult", 1.0),
                "coast": bb.get("coast", False),
                "scenery": round(bb.get("scenery", 0.0), 3),
                "breakdown": bd,
                "terms": [
                    {"key": "base_price", "label": "基础售价", "price": d["price"]},
                    {"key": "fish", "label": "渔场加成", "pct": bd.get("fish_pct", 0.0)},
                    {"key": "cafe_scenery", "label": "景观加成（咖啡）",
                     "pct": bd.get("cafe_scenery_pct", 0.0)},
                    {"key": "pottery", "label": "邻近商铺加成", "pct": bd.get("pottery_pct", 0.0)},
                    {"key": "flowerbed", "label": "相邻花坛加成",
                     "pct": bd.get("flowerbed_pct", 0.0)},
                    {"key": "restaurant_coast", "label": "靠海加价",
                     "pct": bd.get("restaurant_coast_pct", 0.0)},
                    {"key": "heart", "label": "海洋之心加成", "pct": bd.get("heart_pct", 0.0)},
                    {"key": "diversity", "label": "景观多样性奖励",
                     "pct": bd.get("diversity_pct", 0.0)},
                ],
                "sales_terms": [
                    {"key": "base_sales", "label": "基础销量", "per_min": d["sales"]},
                    {"key": "restaurant_scenery", "label": "景观销量加成",
                     "pct": bd.get("restaurant_scenery_sales_pct", 0.0)},
                    {"key": "lamp_night", "label": "夜间销量加成（路灯）",
                     "pct": bd.get("night_pct", 0.0)},
                    {"key": "lookout", "label": "瞭望塔服务距离加成",
                     "bonus": bd.get("lookout_dist_bonus", 0.0)},
                ],
            })
        elif d["cat"] == "production":
            cyc = bb.get("cycle", 0.0)
            base.update({
                "yield": bb.get("yield", 0.0),
                "cycle": cyc,
                "output_per_min": round(bb.get("yield", 0.0) / cyc * 60.0, 3) if cyc else 0.0,
                "first_cycle": bb.get("first", 0.0),
                "crop": b.crop,
                "next_yield": b.next_yield,
                "ranch_farms": bb.get("farm_n", 0),
            })
        else:
            base["note"] = d["name"]
        base["effects"] = sorted(b.effects)
        return base

    # 兼容别名
    def finalize(self):
        return self.summary_data
