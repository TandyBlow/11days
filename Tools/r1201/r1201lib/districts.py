# -*- coding: utf-8 -*-
"""Phase 1: dynamic district needs — partitions D0-D4, generators A-E, lifecycle, solver, rewards, stability."""
import copy
import io
import math
import os
import sys
import time
from collections import Counter, defaultdict, deque

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402
from r1201lib.common import baseline, policies, metrics, battle, redevelop  # noqa: E402
from r1201lib.sim_ext import make_r1201_sim, sim_from_config  # noqa: E402
from r120lib.baseline import EPS, INF, rect_dist, fz  # noqa: E402
from r120lib.policies import TownStrategy, get_data, _slots, get_skeleton  # noqa: E402

PHASE1_DIR = os.path.join(C.WORK, "phase1")

# ---- need type registry -------------------------------------------------------
# key, 中文名, category, solution bid lists (for solver / feasibility / solution-type accounting)
NEED_DEFS = [
    {"key": "commerce_capacity", "title": "商业供给不足", "cat": "commerce",
     "bids": ["grocery", "bakery", "cafe", "fish_shop", "pottery_shop", "coastal_restaurant", "stall"],
     "how": "新建商铺 / 升级更大商铺 / 搬迁商铺靠近 / 修路缩短绕行",
     "alt_how": ["new_build", "upgrade", "move", "road"]},
    {"key": "commerce_access", "title": "住宅区距商业过远", "cat": "commerce",
     "bids": ["grocery", "stall", "bakery", "fish_shop", "cafe"],
     "how": "新建商铺 / 修路 / 搬迁商铺", "alt_how": ["new_build", "road", "move"]},
    {"key": "public_clinic", "title": "住宅区缺少诊所", "cat": "public",
     "bids": ["clinic"], "how": "新建诊所 / 搬迁诊所", "alt_how": ["new_build", "move"]},
    {"key": "public_market", "title": "住宅区缺少市场", "cat": "public",
     "bids": ["market"], "how": "新建市场 / 搬迁市场", "alt_how": ["new_build", "move"]},
    {"key": "public_clock", "title": "高密度街区缺少钟楼", "cat": "public",
     "bids": ["clock_tower"], "how": "新建钟楼 / 搬迁钟楼", "alt_how": ["new_build", "move"]},
    {"key": "environment", "title": "街区缺少休闲环境", "cat": "scenery",
     "bids": ["big_tree", "bench", "flowerbed", "lamp"],
     "how": "新建长椅/树/花坛/路灯 / 搬迁现有装饰", "alt_how": ["new_build", "move", "combo"]},
    {"key": "agri_market", "title": "农业集中区缺少市场", "cat": "production",
     "bids": ["market"], "how": "新建市场 / 搬迁市场",
     "alt_how": ["new_build", "move"]},
    {"key": "coast_fishery", "title": "海岸住宅区缺少渔业服务", "cat": "production",
     "bids": ["fishery", "fish_shop"], "how": "新建渔场/鱼店 / 搬迁", "alt_how": ["new_build", "move"]},
    {"key": "road_link", "title": "街区道路绕行过长", "cat": "road",
     "bids": ["road"], "how": "修路捷径 / 搬迁建筑靠近道路", "alt_how": ["road", "move"]},
    {"key": "land_upgrade", "title": "低层高密度街区可升级", "cat": "residence",
     "bids": ["apartment", "villa", "row_house", "courtyard_house"],
     "how": "拆低层换高层 / 新建公寓", "alt_how": ["replace_high", "new_build"]},
    {"key": "supply_shortage", "title": "商业区货源不足", "cat": "production",
     "bids": ["farm", "orchard", "ranch", "fishery", "market"], "how": "新建生产建筑 / 市场 / 搬迁",
     "alt_how": ["new_build", "move"]},
]
NEED_BY_KEY = {d["key"]: d for d in NEED_DEFS}
ALL_KEYS = [d["key"] for d in NEED_DEFS]
DEFAULT_BIDS = {k: NEED_BY_KEY[k]["bids"] for k in ALL_KEYS}

# fixed schedule for generation A: day -> need type
GEN_A_SCHEDULE = {2: "environment", 3: "commerce_capacity", 4: "public_clinic", 5: "environment",
                  6: "agri_market", 7: "commerce_access", 8: "road_link", 9: "land_upgrade"}
GEN_E_OFFER_DAYS = (2, 4, 6, 8)


# ---- road / state helpers -----------------------------------------------------
def _active(sim):
    return {
        "res": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence"],
        "shops": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"],
        "prods": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "production"],
        "pubs": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "public"],
        "scn": [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "scenery" and b.bid != "fountain"],
    }


def _road_depth_map(sim):
    """BFS depth from plaza-adjacent root road cells over sim.root_set (plaza cells walkable)."""
    W, H = sim.w, sim.h
    root = sim.root_set
    ra = sim.road_at
    depth = {}
    dq = deque()
    for i in root:
        x, y = i % W, i // W
        if fz.is_plaza_cell(x, y) or fz.is_adjacent_to_plaza(x, y):
            depth[i] = 0
            dq.append(i)
    while dq:
        i = dq.popleft()
        d = depth[i] + 1
        x, y = i % W, i // W
        for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
            if nx < 0 or ny < 0 or nx >= W or ny >= H:
                continue
            j = ny * W + nx
            if j in root and j not in depth:
                depth[j] = d
                dq.append(j)
    return depth


def _res_road_distance(sim, b, depth_map):
    if not b.accessible:
        return INF
    best = INF
    for i in sim.adj_road.get(b.uid) or ():
        v = depth_map.get(i)
        if v is not None and v < best:
            best = v
    return best + 1 if best < INF else INF


def _bfs_road(sim, sources, limit):
    """BFS over root road cells + plaza cells (same traversal as route computation)."""
    W, H = sim.w, sim.h
    root = sim.root_set
    limit = int(limit)
    dist = {}
    buckets = [[] for _ in range(limit + 2)]
    for i in sources:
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
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if nx < 0 or ny < 0 or nx >= W or ny >= H:
                    continue
                j = ny * W + nx
                if (j in root or fz.is_plaza_cell(nx, ny)) and nd < dist.get(j, INF):
                    dist[j] = nd
                    buckets[nd].append(j)
    return dist


def _res_adj_roads(sim, b):
    return [i for i in (sim.adj_road.get(b.uid) or []) if i in sim.root_set]


def _res_bbox(sim, uids, pad=2):
    bs = [b for b in sim.buildings if b.uid in uids and b.state == 1]
    if not bs:
        return None
    x0 = min(b.x for b in bs) - pad
    y0 = min(b.y for b in bs) - pad
    x1 = max(b.x + b.w for b in bs) + pad
    y1 = max(b.y + b.h for b in bs) + pad
    return (max(0, x0), max(0, y0), min(sim.w, x1) - max(0, x0), min(sim.h, y1) - max(0, y0))


def _centroid(sim, uids):
    bs = [b for b in sim.buildings if b.uid in uids and b.state == 1]
    if not bs:
        return None
    return (sum(b.x + b.w * 0.5 for b in bs) / len(bs), sum(b.y + b.h * 0.5 for b in bs) / len(bs))


# ---- partitions D0-D4 ---------------------------------------------------------
def _partition_d0(sim, res):
    return {b.uid: "all" for b in res}


def _partition_d1(sim, res):
    fb = sim.fountain
    cx = (fb.x + fb.w * 0.5) if fb else 31.5
    cy = (fb.y + fb.h * 0.5) if fb else 56.5
    out = {}
    for b in res:
        mx, my = b.x + b.w * 0.5, b.y + b.h * 0.5
        out[b.uid] = ("W" if mx < cx else "E") + ("N" if my < cy else "S")
    return out


def _partition_d2(sim, res, limit=10):
    """Connected components of residences linked by <= limit road steps between adjacent roads."""
    parent = {b.uid: b.uid for b in res}

    def find(u):
        while parent[u] != u:
            parent[u] = parent[parent[u]]
            u = parent[u]
        return u

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    cell_to_res = defaultdict(list)
    for b in res:
        for i in _res_adj_roads(sim, b):
            cell_to_res[i].append(b.uid)
    for b in res:
        src = _res_adj_roads(sim, b)
        if not src:
            continue
        dist = _bfs_road(sim, src, limit)
        seen_other = set()
        for i, d in dist.items():
            if d > limit:
                continue
            for u in cell_to_res.get(i, ()):
                if u != b.uid:
                    seen_other.add(u)
        for u in seen_other:
            union(b.uid, u)
    groups = defaultdict(list)
    for b in res:
        groups[find(b.uid)].append(b.uid)
    label_of = {}
    for members in groups.values():
        # stable label = smallest building uid in component
        lab = "r%d" % min(members)
        for u in members:
            label_of[u] = lab
    # inaccessible residences get their own label
    for b in res:
        if not b.accessible:
            label_of[b.uid] = "x%d" % b.uid
    return label_of


def _partition_d3(sim, res):
    """Residences connected through shared commerce service (routes, geometric fallback)."""
    parent = {b.uid: b.uid for b in res}

    def find(u):
        while parent[u] != u:
            parent[u] = parent[parent[u]]
            u = parent[u]
        return u

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    shops = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"]
    shop_res = defaultdict(list)
    for b in res:
        rl = sim.routes.get(b.uid) or []
        suids = [suid for _d, suid in rl]
        if not suids:
            for s in shops:
                if s.accessible and rect_dist(b.x, b.y, b.w, b.h, s.x, s.y, s.w, s.h) <= float(s.d.get("dist", 10.0)) + EPS:
                    suids.append(s.uid)
        for suid in suids:
            shop_res[suid].append(b.uid)
    for suid, rs in shop_res.items():
        for u in rs[1:]:
            union(rs[0], u)
    groups = defaultdict(list)
    for b in res:
        groups[find(b.uid)].append(b.uid)
    label_of = {}
    for members in groups.values():
        lab = "s%d" % min(members)
        for u in members:
            label_of[u] = lab
    return label_of


def _partition_d4(sim, res):
    """Service areas centered on shops / public facilities; label = center building uid."""
    centers = []
    for b in sim.buildings:
        if b.state != 1:
            continue
        if b.d["cat"] == "commerce":
            centers.append((b, "shop", float(b.d.get("dist", 10.0))))
        elif b.d["cat"] == "public":
            centers.append((b, "public", float(b.d.get("radius", 8.0))))
    label_of = {}
    for r in res:
        rl = {suid: d for d, suid in (sim.routes.get(r.uid) or [])}
        best = None
        for c, kind, rng in centers:
            if kind == "shop":
                if c.uid in rl:
                    d = rl[c.uid]
                else:
                    dd = rect_dist(r.x, r.y, r.w, r.h, c.x, c.y, c.w, c.h)
                    if dd > rng + EPS:
                        continue
                    d = dd + 100.0  # detour proxy behind routed shops
            else:
                dd = rect_dist(r.x, r.y, r.w, r.h, c.x, c.y, c.w, c.h)
                if dd > rng + EPS:
                    continue
                d = dd + 50.0
            key = (d, c.uid)
            if best is None or key < best[0]:
                best = (key, c.uid)
        label_of[r.uid] = ("c%d" % best[1]) if best else "unserved"
    return label_of


def partition_residences(sim, mode="D2"):
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence"]
    if mode == "D0":
        return _partition_d0(sim, res)
    if mode == "D1":
        return _partition_d1(sim, res)
    if mode == "D2":
        return _partition_d2(sim, res)
    if mode == "D3":
        return _partition_d3(sim, res)
    if mode == "D4":
        return _partition_d4(sim, res)
    raise ValueError("unknown partition: " + str(mode))


def partition_stability_score(old, new):
    """Align labels by max overlap; return fraction of residences keeping same district identity."""
    if not old:
        return 1.0
    pairs = Counter((old[u], new.get(u)) for u in old)
    used_old, used_new = set(), set()
    matched = 0
    for (ol, nl), n in sorted(pairs.items(), key=lambda kv: -kv[1]):
        if ol in used_old or nl in used_new:
            continue
        used_old.add(ol)
        used_new.add(nl)
        matched += n
    return matched / float(len(old))


# ---- need checks --------------------------------------------------------------
def _pop_of(res, proj=1.0):
    return sum(float(b.b.get("pop", 0.0)) for b in res) * proj


def _route_shops(sim, res):
    """Map shop uid -> number of target residences served via routes (geometric fallback)."""
    shops = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"]
    reach = Counter()
    for r in res:
        rl = sim.routes.get(r.uid) or []
        suids = [suid for _d, suid in rl]
        if not suids:
            for s in shops:
                if s.accessible and rect_dist(r.x, r.y, r.w, r.h, s.x, s.y, s.w, s.h) <= float(s.d.get("dist", 10.0)) + EPS:
                    suids.append(s.uid)
        for suid in suids:
            reach[suid] += 1
    return reach


def check_need(key, sim, uids, ctx, proj=1.0):
    """Return None if satisfied, else {'severity': float, ...}."""
    uids = set(uids)
    res = [b for b in ctx["res"] if b.uid in uids and b.accessible]
    if key == "commerce_capacity":
        if not res:
            return None
        demand = sum(b.b.get("demand_ps", 0.0) for b in res) * proj
        if demand < 0.004:
            return None
        reach = _route_shops(sim, res)
        cap = sum(s.b.get("sales_ps", 0.0) for s in ctx["shops"] if s.accessible and s.uid in reach)
        shortage = demand - cap
        if shortage > max(0.0015, 0.08 * demand / max(1.0, proj)):
            return {"severity": round(shortage / max(demand, 1e-9), 3), "demand_ps": round(demand, 4),
                    "cap_ps": round(cap, 4), "shortage_ps": round(shortage, 4)}
        return None
    if key == "commerce_access":
        if len(res) < 2:
            return None
        bad = 0
        for b in res:
            rl = sim.routes.get(b.uid) or []
            if not rl:
                bad += 1
            elif min(d for d, _s in rl) > 16:
                bad += 1
        if bad >= 1:
            return {"severity": round(bad / float(len(res)), 3), "bad_res": bad}
        return None
    if key == "public_clinic":
        need = [b for b in res if not b.d.get("no_life", False)]
        pop = _pop_of(need, proj)
        if len(need) < 2 or pop < 20:
            return None
        if any("clinic_life" in b.effects for b in need):
            return None
        return {"severity": round(min(1.0, pop / 100.0), 3), "pop_need": round(pop, 1)}
    if key == "public_market":
        if len(res) < 3:
            return None
        if any("market_demand" in b.effects for b in res):
            return None
        return {"severity": round(min(1.0, len(res) / 12.0), 3), "res_n": len(res)}
    if key == "public_clock":
        pop = _pop_of(res, proj)
        if len(res) < 4 or pop < 45:
            return None
        if any("clock_tower_res" in b.effects for b in res):
            return None
        return {"severity": round(min(1.0, pop / 150.0), 3), "pop": round(pop, 1)}
    if key == "environment":
        c = _centroid(sim, uids)
        shops_near = [s for s in ctx["shops"] if c and rect_dist(c[0], c[1], 1, 1, s.x, s.y, s.w, s.h) <= 14]
        n = len(res) + len(shops_near)
        if n < 5 or c is None:
            return None
        road_mode = sim.flag.get("m2") in ("B", "C", "D", "E")
        scn_pool = [s for s in ctx["scn"] if (not road_mode) or sim.adj_road.get(s.uid)]
        scn_near = sum(1 for s in scn_pool if rect_dist(c[0], c[1], 1, 1, s.x, s.y, s.w, s.h) <= 8)
        if scn_near >= 2:
            return None
        return {"severity": round(1.0 - scn_near / 2.0, 3), "scenery_near": scn_near, "n": n}
    if key == "agri_market":
        c = _centroid(sim, uids)
        if c is None:
            return None
        prods = [b for b in ctx["prods"] if rect_dist(c[0], c[1], 1, 1, b.x, b.y, b.w, b.h) <= 18]
        if len(prods) < 2:
            return None
        markets = [b for b in ctx["pubs"] if b.bid == "market"]
        if any(rect_dist(p.x, p.y, p.w, p.h, m.x, m.y, m.w, m.h) <= 16 for p in prods for m in markets):
            return None
        return {"severity": round(min(1.0, len(prods) / 4.0), 3), "prod_near": len(prods)}
    if key == "coast_fishery":
        if len(res) < 2:
            return None
        coastal = [b for b in res if sim.coast.get(b.uid)]
        if len(coastal) < 2:
            return None
        served = False
        for b in coastal:
            for _d, suid in (sim.routes.get(b.uid) or []):
                s = sim.by_uid.get(suid)
                if s is not None and s.bid == "fish_shop":
                    served = True
                    break
            if served:
                break
        if not served:
            fish = [p for p in ctx["prods"] if p.bid == "fishery"]
            served = any(rect_dist(b.x, b.y, b.w, b.h, f.x, f.y, f.w, f.h) <= 10 for b in coastal for f in fish)
        if served:
            return None
        return {"severity": round(len(coastal) / float(len(res)), 3), "coastal": len(coastal)}
    if key == "road_link":
        if len(res) < 2:
            return None
        depth = ctx["depth"]
        ds = [_res_road_distance(sim, b, depth) for b in res]
        bad = [d for d in ds if d >= INF]
        finite = [d for d in ds if d < INF]
        mean_d = (sum(finite) / len(finite)) if finite else 0.0
        if bad or mean_d > 16:
            sev = 1.0 if bad else min(1.0, (mean_d - 16) / 10.0 + 0.2)
            return {"severity": round(sev, 3), "mean_road_dist": round(mean_d, 1), "unreachable": len(bad)}
        return None
    if key == "land_upgrade":
        if len(res) < 4:
            return None
        low = sum(1 for b in res if b.bid in ("harbor_hut", "garden_cabin", "stone_house"))
        if low < 0.6 * len(res):
            return None
        rect = _res_bbox(sim, uids, pad=4)
        if rect is None:
            return None
        x0, y0, w, h = rect
        W, H, legal = C.legal_cells()
        occ = sim.occ
        legal_n = occ_n = 0
        for yy in range(y0, min(H, y0 + h)):
            base = yy * W
            for xx in range(x0, min(W, x0 + w)):
                i = base + xx
                if i in legal:
                    legal_n += 1
                    if occ[i] >= 0:
                        occ_n += 1
        ratio = occ_n / float(max(1, legal_n))
        if ratio < 0.45:
            return None
        return {"severity": round(min(1.0, ratio), 3), "low_share": round(low / float(len(res)), 2),
                "local_occupancy": round(ratio, 3)}
    if key == "supply_shortage":
        if len(res) < 2:
            return None
        last = ctx.get("last_daily") or {}
        prev_short = float(last.get("life_short", 0.0))
        stock_ratio = sim.stock / max(1.0, sim.cap)
        if prev_short < 0.2 and stock_ratio > 0.12:
            return None
        return {"severity": round(min(1.0, max(1.0 - stock_ratio, min(1.0, prev_short / 10.0))), 3),
                "stock_ratio": round(stock_ratio, 3), "prev_life_short": round(prev_short, 2)}
    return None


def need_context(sim):
    ctx = _active(sim)
    ctx["depth"] = _road_depth_map(sim)
    ctx["last_daily"] = sim.daily[-1] if sim.daily else None
    return ctx


def feasible_counts(sim, key, uids, ctx):
    """(solution_type_count, concrete_candidate_count) at current state."""
    d = NEED_BY_KEY[key]
    sol_types = set(d.get("alt_how", []))
    concrete = 0
    rect = _res_bbox(sim, uids, pad=2) or (0, 0, sim.w, sim.h)
    for bid in d["bids"]:
        if bid not in sim.by_id or not sim.unlocked(bid):
            continue
        if bid == "road":
            continue
        cost = sim.unit_cost(bid)
        sl = _slots().get(bid) or []
        valid = 0
        for s in sl[:200]:
            if sim.occ[s["y"] * sim.w + s["x"]] >= 0:
                continue
            if not sim.can_place(bid, s["x"], s["y"]):
                continue
            # within 12 cells of target bbox
            gx = max(0, max(s["x"], rect[0]) - min(s["x"] + s["w"], rect[0] + rect[2]))
            gy = max(0, max(s["y"], rect[1]) - min(s["y"] + s["h"], rect[1] + rect[3]))
            if math.hypot(gx, gy) <= 12:
                valid += 1
                if valid >= 8:
                    break
        concrete += valid
    # existing movable candidates
    if "move" in sol_types:
        concrete += sum(1 for b in sim.buildings if b.bid in d["bids"] and b.state == 1 and not b.is_gift)
    if "road" in sol_types:
        concrete += 1
    return len(sol_types), concrete


# ---- need system --------------------------------------------------------------
class NeedRecord:
    def __init__(self, nid, key, label, uids, day, deadline, severity, details, feasible_types, feasible_concrete,
                 duplicate_of=None, forced=False):
        self.id = nid
        self.key = key
        self.title = NEED_BY_KEY[key]["title"]
        self.label = label
        self.uids = sorted(uids)
        self.created_day = int(day)
        self.deadline_day = None if deadline is None else int(deadline)
        self.severity = severity
        self.details = details
        self.feasible_types = feasible_types
        self.feasible_concrete = feasible_concrete
        self.duplicate_of = duplicate_of
        self.forced = bool(forced)
        self.status = "open"
        self.completed_day = None
        self.completion_mode = ""
        self.targeted = False
        self.targeted_success = False
        self.targeted_actions = 0
        self.action_bids = set()
        self.spend_at_creation = 0.0
        self.cost = None
        self.window_spend = 0.0
        self.layout_shift = 0.0
        self.removed_frac = 0.0

    def record(self, run_id):
        return {
            "run_id": run_id, "need_id": self.id, "type": self.key, "title": self.title,
            "category": NEED_BY_KEY[self.key]["cat"], "district": self.label,
            "created_day": self.created_day, "deadline_day": self.deadline_day,
            "status": self.status, "severity": self.severity,
            "target_n": len(self.uids), "feasible_types": self.feasible_types,
            "feasible_concrete": self.feasible_concrete, "duplicate_of": self.duplicate_of or "",
            "forced_fixed": int(self.forced), "targeted": int(self.targeted),
            "targeted_success": int(self.targeted_success), "action_bids": ";".join(sorted(self.action_bids)),
            "targeted_actions": self.targeted_actions,
            "completed_day": self.completed_day if self.completed_day is not None else "",
            "elapsed_days": (self.completed_day - self.created_day) if self.completed_day is not None else "",
            "completion_mode": self.completion_mode,
            "cost": round(self.cost, 2) if self.cost is not None else "",
            "window_spend": round(self.window_spend, 2),
            "layout_shift": round(self.layout_shift, 3), "removed_frac": round(self.removed_frac, 3),
        }


class NeedSystem:
    def __init__(self, partition="D2", generation="B", cap=2, duration=None, reward="none",
                 funds_amount=500.0, ongoing_pct=0.10, ongoing_days=3, memory_pts=1,
                 mixed_funds=100.0, mixed_ongoing_pct=0.05, start_day=2, offer_days=GEN_E_OFFER_DAYS):
        self.partition = partition
        self.generation = generation
        self.cap = int(cap)
        self.duration = None if duration in (None, "inf", "None", 0) else int(duration)
        self.reward = reward
        self.funds_amount = float(funds_amount)
        self.ongoing_pct = float(ongoing_pct)
        self.ongoing_days = int(ongoing_days)
        self.memory_pts = int(memory_pts)
        self.mixed_funds = float(mixed_funds)
        self.mixed_ongoing_pct = float(mixed_ongoing_pct)
        self.start_day = int(start_day)
        self.offer_days = set(offer_days or GEN_E_OFFER_DAYS)
        self.needs = []
        self.open = []
        self.next_id = 1
        self.last_gen_day = 0
        self.daily_created = []
        self.daily_active = []
        self.daily_completed = []
        self.cur_day_created = 0
        self.cur_day_completed = 0
        self.max_simultaneous = 0
        self.suppressed_by_cap = 0
        self.reward_cash = 0.0
        self.reward_memory = 0
        self.reward_combo = 0
        self.history = {}  # (key,label) -> [created_days]
        self.last_completed = {}  # (key,label) -> day
        self.solver_actions = 0
        self.solver_success = 0

    # ---- generation helpers ----
    def _next_day(self, sim, created_day):
        if self.duration is None:
            return None
        return created_day + self.duration - 1

    def _proj_factor(self, sim):
        if self.generation != "C":
            return 1.0
        d = sim.daily
        if len(d) >= 2 and d[-2].get("pop", 0) > 0:
            g = (d[-1].get("pop", 0) - d[-2].get("pop", 0)) / float(max(1.0, d[-2]["pop"]))
            g = max(0.0, min(0.4, g))
        else:
            g = 0.15
        return min(2.0, 1.0 + 3.0 * g)

    def _all_candidates(self, sim, ctx, proj=1.0):
        labels = partition_residences(sim, self.partition)
        by_label = defaultdict(set)
        for uid, lab in labels.items():
            by_label[lab].add(uid)
        cands = []
        for lab, uids in sorted(by_label.items()):
            for key in ALL_KEYS:
                res = check_need(key, sim, uids, ctx, proj=proj)
                if res is None:
                    continue
                ft, fc = feasible_counts(sim, key, uids, ctx)
                cands.append({"key": key, "label": lab, "uids": set(uids), "severity": res["severity"],
                              "details": res, "feasible_types": ft, "feasible_concrete": fc})
        cands.sort(key=lambda c: (-c["severity"], c["key"], c["label"]))
        return cands, labels

    def _profile_candidates(self, sim, ctx):
        """Generation D: district-characteristic driven selection, one per district."""
        labels = partition_residences(sim, self.partition)
        by_label = defaultdict(set)
        for uid, lab in labels.items():
            by_label[lab].add(uid)
        expired_at = {}
        for rec in self.needs:
            if rec.status in ("expired", "impossible"):
                expired_at[(rec.label, rec.key)] = rec.created_day
        out = []
        for lab, uids in sorted(by_label.items()):
            res = [b for b in ctx["res"] if b.uid in uids and b.accessible]
            c = _centroid(sim, uids)
            if c is None:
                continue
            prods_near = sum(1 for p in ctx["prods"] if rect_dist(c[0], c[1], 1, 1, p.x, p.y, p.w, p.h) <= 18)
            shops_near = sum(1 for s in ctx["shops"] if rect_dist(c[0], c[1], 1, 1, s.x, s.y, s.w, s.h) <= 16)
            coastal_n = sum(1 for b in res if sim.coast.get(b.uid))
            if prods_near >= 2:
                order = ["agri_market", "supply_shortage", "road_link", "environment"]
            elif coastal_n >= 2:
                order = ["coast_fishery", "commerce_access", "environment", "public_clinic"]
            elif shops_near >= 3 and shops_near >= len(res):
                order = ["supply_shortage", "commerce_capacity", "public_clock", "environment"]
            elif len(res) >= 3:
                order = ["public_clinic", "public_market", "environment", "land_upgrade", "public_clock"]
            else:
                order = ["commerce_access", "environment", "road_link"]
            valid = []
            for key in order:
                r = check_need(key, sim, uids, ctx)
                if r is not None:
                    ft, fc = feasible_counts(sim, key, uids, ctx)
                    valid.append({"key": key, "label": lab, "uids": set(uids), "severity": r["severity"],
                                  "details": r, "feasible_types": ft, "feasible_concrete": fc})
            if not valid:
                continue
            fresh = [v for v in valid if (lab, v["key"]) not in expired_at]
            pool = fresh if fresh else sorted(valid, key=lambda v: expired_at.get((lab, v["key"]), -1))
            out.append(pool[0])
        out.sort(key=lambda c: (-c["severity"], c["label"]))
        return out, labels

    def _create(self, sim, cand, day, forced=False):
        key = cand["key"]
        label = cand["label"]
        dup_of = None
        hist = self.history.get((key, label), [])
        if hist and any(day - d <= 2 for d in hist):
            dup_of = "%s:%s" % (label, key)
        nid = self.next_id
        self.next_id += 1
        deadline = self._next_day(sim, day)
        rec = NeedRecord(nid, key, label, cand["uids"], day, deadline, cand["severity"], cand["details"],
                         cand["feasible_types"], cand["feasible_concrete"], duplicate_of=dup_of, forced=forced)
        rec.spend_at_creation = float(sim.flow.get("spend", 0.0))
        self.needs.append(rec)
        self.open.append(rec)
        self.history.setdefault((key, label), []).append(day)
        self.cur_day_created += 1
        return rec

    def _cooldown_ok(self, cand, day):
        if cand["feasible_types"] == 0 and cand["feasible_concrete"] == 0:
            return False
        hist = self.history.get((cand["key"], cand["label"]), [])
        if not hist:
            return True
        # allow re-issue after 2 days cooldown from last creation
        return day - hist[-1] >= 2

    def generate(self, sim, day):
        ctx = need_context(sim)
        proj = self._proj_factor(sim)
        slots_left = self.cap - len(self.open)
        if slots_left <= 0:
            self.suppressed_by_cap += 1
            return
        gen = self.generation
        if gen == "A":
            key = GEN_A_SCHEDULE.get(day)
            if key is None:
                return
            cands, labels = self._all_candidates(sim, ctx, proj=1.0)
            same = [c for c in cands if c["key"] == key]
            if same:
                self._create(sim, same[0], day)
            else:
                # fixed target district: largest district, forced need
                by_label = defaultdict(set)
                for uid, lab in labels.items():
                    by_label[lab].add(uid)
                if by_label:
                    lab = max(by_label, key=lambda l: (len(by_label[l]), l == "all"))
                    ret = check_need(key, sim, by_label[lab], ctx) or {"severity": 0.0}
                    ft, fc = feasible_counts(sim, key, by_label[lab], ctx)
                    self._create(sim, {"key": key, "label": lab, "uids": set(by_label[lab]),
                                       "severity": ret["severity"], "details": ret,
                                       "feasible_types": ft, "feasible_concrete": fc}, day, forced=True)
            return
        if gen == "D":
            cands, _labels = self._profile_candidates(sim, ctx)
        else:
            cands, _labels = self._all_candidates(sim, ctx, proj=proj)
        if gen == "E":
            if day not in self.offer_days:
                return
            for c in cands:
                if self._cooldown_ok(c, day) and c["feasible_concrete"] > 0:
                    self._create(sim, c, day)
                    return
            return
        # B / C / D / E(no) : fill up to cap with type-diverse candidates
        active_types = Counter(r.key for r in self.open)
        taken_types = set()
        n_new = 0
        for c in cands:
            if n_new >= slots_left:
                break
            if not self._cooldown_ok(c, day):
                continue
            if c["key"] in taken_types or (active_types.get(c["key"], 0) >= 1 and len(cands) > 2):
                continue
            if c["feasible_concrete"] == 0 and c["feasible_types"] == 0:
                continue
            self._create(sim, c, day)
            taken_types.add(c["key"])
            n_new += 1

    # ---- completion / expiry ----
    def _check_state(self, sim, rec, state_day, ctx):
        cur_labels = partition_residences(sim, self.partition)
        stay = sum(1 for u in rec.uids if cur_labels.get(u) == rec.label)
        rec.layout_shift = 1.0 - stay / float(max(1, len(rec.uids)))
        active_ids = set(b.uid for b in sim.buildings if b.state == 1)
        removed = sum(1 for u in rec.uids if u not in active_ids)
        rec.removed_frac = removed / float(max(1, len(rec.uids)))
        return check_need(rec.key, sim, rec.uids, ctx)

    def _complete(self, sim, rec, state_day):
        rec.status = "completed"
        rec.completed_day = state_day
        rec.completion_mode = "active" if rec.targeted_success else "natural"
        rec.window_spend = max(0.0, float(sim.flow.get("spend", 0.0)) - rec.spend_at_creation)
        rec.cost = rec.window_spend
        self.cur_day_completed += 1
        self.apply_reward(sim, rec)

    def apply_reward(self, sim, rec):
        if self.reward == "none":
            return
        active_ids = set(b.uid for b in sim.buildings if b.state == 1)
        target_active = [b for b in sim.buildings if b.uid in rec.uids and b.uid in active_ids]
        now = sim.t
        if self.reward == "funds":
            _grant_cash(sim, self.funds_amount)
            self.reward_cash += self.funds_amount
            return
        if self.reward == "memory":
            self.reward_memory += self.memory_pts
            sim._memory_events.append({"type": "need", "day": sim.day, "key": rec.key, "pts": self.memory_pts})
            return
        if self.reward == "combo":
            per = {}
            for b in target_active:
                if b.d["cat"] == "residence":
                    per[b.uid] = {"income_res": 0.05}
                elif b.d["cat"] == "commerce":
                    per[b.uid] = {"price_shop": 0.08, "sales_shop": 0.08}
                elif b.d["cat"] == "production":
                    per[b.uid] = {"prod_prod": 0.05}
            if per:
                sim.add_need_reward(per, until=1e18, instance={"kind": "need_combo", "need": rec.id})
                self.reward_combo += 1
                sim.dirty = True
                sim._recompute()
            return
        # ongoing / mixed
        if self.reward == "mixed":
            if self.mixed_funds:
                _grant_cash(sim, self.mixed_funds)
                self.reward_cash += self.mixed_funds
            self.reward_memory += 1
            sim._memory_events.append({"type": "need_mixed", "day": sim.day, "key": rec.key, "pts": 1})
            pct = self.mixed_ongoing_pct
        else:
            pct = self.ongoing_pct
        until = now + self.ongoing_days * float(sim.rules["day_seconds"])
        per = {}
        for b in target_active:
            if b.d["cat"] == "residence":
                per[b.uid] = {"income_res": pct}
            elif b.d["cat"] == "commerce":
                per[b.uid] = {"sales_shop": pct * 0.5, "price_shop": pct * 0.5}
            elif b.d["cat"] == "production":
                per[b.uid] = {"prod_prod": pct * 0.5}
        if per:
            sim.add_need_reward(per, until=until)
            sim.dirty = True
            sim._recompute()

    def evaluate(self, sim, state_day, final=False):
        ctx = need_context(sim)
        still_open = []
        for rec in self.open:
            res = self._check_state(sim, rec, state_day, ctx)
            if res is None:
                self._complete(sim, rec, state_day)
                self.last_completed[(rec.key, rec.label)] = state_day
                continue
            if rec.removed_frac > 0.5:
                rec.status = "impossible"
                rec.completed_day = state_day
                rec.window_spend = max(0.0, float(sim.flow.get("spend", 0.0)) - rec.spend_at_creation)
                continue
            if rec.deadline_day is not None and ((final and state_day >= rec.deadline_day) or
                                                (not final and state_day > rec.deadline_day)):
                rec.status = "expired"
                rec.completed_day = state_day
                rec.window_spend = max(0.0, float(sim.flow.get("spend", 0.0)) - rec.spend_at_creation)
                continue
            still_open.append(rec)
        self.open = still_open

    def on_day_start(self, sim):
        day = sim.day
        state_day = day - 1
        if day > 1:
            self.evaluate(sim, state_day, final=False)
        self.daily_created.append(0)
        self.daily_active.append(0)
        self.daily_completed.append(0)
        if self.start_day <= day <= 9 and day != self.last_gen_day:
            self.last_gen_day = day
            self.generate(sim, day)
        self.daily_created[-1] = self.cur_day_created
        self.daily_active[-1] = len(self.open)
        self.daily_completed[-1] = self.cur_day_completed
        self.max_simultaneous = max(self.max_simultaneous, len(self.open))
        self.cur_day_created = 0
        self.cur_day_completed = 0

    def finalize(self, sim):
        # end of day 9: evaluate completions then expiries against final state
        self.evaluate(sim, 9, final=True)
        if len(self.daily_completed) == 9:
            self.daily_completed[8] = self.cur_day_completed
            self.cur_day_completed = 0
        for rec in self.open:
            rec.status = "open_at_end"
        return self.summary()

    # ---- solver ----
    def _solution_plan(self, sim, rec):
        d = NEED_BY_KEY[rec.key]
        data = sim.by_id
        uids = [u for u in rec.uids if u in sim.by_uid and sim.by_uid[u].state == 1]
        c = _centroid(sim, uids) if uids else None
        rect = None
        if c is not None:
            rect = (max(0, int(c[0]) - 2), max(0, int(c[1]) - 2), 4, 4)
        anchor = rect if rect is not None else ("compact", None)
        if rec.key == "road_link":
            return ("__road__", "compact", None, None, False) if sim.funds >= 5.0 else None
        aff = []
        for bid in d["bids"]:
            if bid not in data or not sim.unlocked(bid):
                continue
            c = sim.unit_cost(bid)
            if c is None or sim.funds + 1e-9 < c:
                continue
            if bid == "fishery":
                # only if a fishery slot is available
                if not any(sim.can_place("fishery", s["x"], s["y"]) for s in (_slots().get("fishery") or [])[:12]):
                    continue
            aff.append((bid, c))
        if not aff:
            return None
        if rec.key in ("commerce_capacity", "commerce_access"):
            def cap(bid):
                dd = data[bid]
                return float(dd.get("sales", 0.0)) * float(dd.get("price", 0.0))
            aff.sort(key=lambda z: (-(cap(z[0]) if rec.key == "commerce_capacity" else float(data[z[0]].get("sales", 0))), z[1], z[0]))
        elif rec.key == "environment":
            aff.sort(key=lambda z: (z[1], z[0]))
        elif rec.key == "land_upgrade":
            aff.sort(key=lambda z: (-float(data[z[0]].get("pop", 0)), z[1]))
        elif rec.key == "supply_shortage":
            aff.sort(key=lambda z: (-float(data[z[0]].get("out", 0)) / max(1.0, float(data[z[0]].get("cycle", 90) or 90)), z[1]))
        else:
            aff.sort(key=lambda z: (z[1], z[0]))
        bid = aff[0][0]
        mode = "near" if rect is not None else "compact"
        return (bid, mode, rect, "pumpkin" if bid == "farm" else None, False)

    def solver_plan(self, sim):
        if not self.open:
            return None, None
        cand = sorted(self.open, key=lambda r: (r.deadline_day if r.deadline_day is not None else 99,
                                                -r.severity, r.created_day))
        for rec in cand:
            plan = self._solution_plan(sim, rec)
            if plan is not None:
                rec.targeted = True
                return plan, rec.id
        return None, None

    def mark_solver_action(self, sim, need_id, new_buildings):
        rec = next((r for r in self.needs if r.id == need_id), None)
        if rec is None:
            return
        self.solver_actions += 1
        rec.targeted_actions += 1
        bids = [b.bid for b in new_buildings]
        allowed = set(NEED_BY_KEY[rec.key]["bids"]) | {"road"}
        if any(b in allowed for b in bids) or (rec.key == "road_link" and any(b.is_road for b in new_buildings)):
            if not rec.targeted_success:
                self.solver_success += 1
            rec.targeted_success = True
            rec.action_bids.update(b for b in bids if b in allowed)

    # ---- summary ----
    def summary(self):
        comp = [r for r in self.needs if r.status == "completed"]
        cnt = Counter(r.key for r in self.needs)
        completed_days = [r.completed_day - r.created_day for r in comp if r.completed_day is not None]
        costs = [r.cost for r in comp]
        return {
            "needs_created": len(self.needs),
            "completed": len(comp),
            "completed_natural": sum(1 for r in comp if r.completion_mode == "natural"),
            "completed_active": sum(1 for r in comp if r.completion_mode == "active"),
            "expired": sum(1 for r in self.needs if r.status == "expired"),
            "impossible": sum(1 for r in self.needs if r.status == "impossible"),
            "open_at_end": sum(1 for r in self.needs if r.status == "open_at_end"),
            "max_simultaneous": self.max_simultaneous,
            "suppressed_by_cap": self.suppressed_by_cap,
            "duplicates": sum(1 for r in self.needs if r.duplicate_of),
            "layout_shifted": sum(1 for r in self.needs if r.status in ("expired", "open_at_end") and r.layout_shift >= 0.5),
            "forced_demolish": 0,
            "avg_completion_days": round(sum(completed_days) / float(len(completed_days)), 2) if completed_days else None,
            "avg_cost": round(sum(costs) / float(len(costs)), 1) if costs else None,
            "avg_feasible_types": round(sum(r.feasible_types for r in self.needs) / float(max(1, len(self.needs))), 2),
            "avg_feasible_concrete": round(sum(r.feasible_concrete for r in self.needs) / float(max(1, len(self.needs))), 2),
            "distinct_types": len(cnt),
            "type_counts": json_dumps(cnt),
            "daily_created": ";".join(str(x) for x in self.daily_created),
            "daily_active": ";".join(str(x) for x in self.daily_active),
            "daily_completed": ";".join(str(x) for x in self.daily_completed),
            "reward_cash": round(self.reward_cash, 2),
            "reward_memory": self.reward_memory,
            "reward_combo": self.reward_combo,
            "solver_actions": self.solver_actions,
            "solver_success": self.solver_success,
        }


def json_dumps(obj):
    import json
    return json.dumps(obj, ensure_ascii=False, sort_keys=True)


def _grant_cash(sim, amt):
    """External cash reward booked as refund so the engine's daily conservation check stays valid."""
    amt = float(amt)
    if amt == 0.0:
        return
    sim.funds += amt
    sim.flow["refund"] = sim.flow.get("refund", 0.0) + amt
    if sim.day_stats is not None:
        sim.day_stats["refund"] += amt
    sim.ledger_add("need_reward", cash=amt, note="need")


class NeedSolverStrategy(TownStrategy):
    """Base strategy + bounded active need solver (<= quota solver actions per day)."""

    def __init__(self, base_name="balanced", system=None, seed=0, skill="optimizer", params=None, quota=2):
        self.system = system
        self.last_need_id = None
        self.quota = int(quota)
        self._quota_day = 0
        self._quota_left = self.quota
        super().__init__(base_name, skill=skill, seed=seed, params=params)

    def reset(self):
        super().reset()
        self.last_need_id = None
        self._quota_day = 0
        self._quota_left = self.quota

    def _anchor_rect(self, sim, anchor_spec):
        if isinstance(anchor_spec, tuple) and len(anchor_spec) == 4:
            return anchor_spec
        return super()._anchor_rect(sim, anchor_spec)

    def _solver_try(self, sim, plan):
        bid, mode, rect, crop, is_true = plan
        if bid == "__road__":
            blocks, _parents = get_skeleton()
            if rect is None:
                cur = 0
                while cur in self.built_blocks:
                    cur += 1
                if cur >= len(blocks):
                    return False
                return self.ensure_block(sim, cur, max_new=2)
            best = None
            for i, (bx, by) in enumerate(blocks):
                if i in self.built_blocks:
                    continue
                gx = max(0, max(bx, rect[0]) - min(bx + 2, rect[0] + rect[2]))
                gy = max(0, max(by, rect[1]) - min(by + 2, rect[1] + rect[3]))
                dd = math.hypot(gx, gy)
                if best is None or dd < best[0]:
                    best = (dd, i)
            if best is None or best[0] > 16:
                return False
            return self.ensure_block(sim, best[1], max_new=2)
        s, ok = self.pick_slot(sim, bid, "near" if rect is not None else "compact", anchor=rect)
        road_mode = sim.flag.get("m2") in ("B", "C", "D", "E")
        if (s is None or not ok) and rect is not None and not road_mode:
            d = get_data()["by_id"].get(bid) or {}
            if d.get("cat") in ("scenery", "public"):
                best = None
                for sl in _slots().get(bid) or []:
                    if not sim.can_place(bid, sl["x"], sl["y"]):
                        continue
                    gx = max(0, max(sl["x"], rect[0]) - min(sl["x"] + sl["w"], rect[0] + rect[2]))
                    gy = max(0, max(sl["y"], rect[1]) - min(sl["y"] + sl["h"], rect[1] + rect[3]))
                    key = (math.hypot(gx, gy), sl["x"], sl["y"])
                    if best is None or key < best[0]:
                        best = (key, sl)
                if best is not None:
                    s, ok = best[1], True
        if s is None or not ok:
            return False
        if not sim.can_place(bid, s["x"], s["y"]):
            return False
        b = sim.place(bid, s["x"], s["y"], crop=crop, is_true=is_true)
        if b is not None:
            sim.dirty_routes = True
        return b is not None

    def _one_action(self, sim):
        self.last_need_id = None
        if sim.day != self._quota_day:
            self._quota_day = sim.day
            self._quota_left = self.quota
        if self.system is not None and self.system.open and self._quota_left > 0:
            cand = sorted(self.system.open,
                          key=lambda r: (r.deadline_day if r.deadline_day is not None else 99,
                                         -r.severity, r.created_day))
            for rec in cand:
                plan = self.system._solution_plan(sim, rec)
                if plan is None:
                    continue
                if self._solver_try(sim, plan):
                    rec.targeted = True
                    self.last_need_id = rec.id
                    self._quota_left -= 1
                    return True
        return super()._one_action(sim)


# ---- runner -------------------------------------------------------------------
def run_job(job):
    t0 = time.time()
    try:
        sim = sim_from_config(config=job.get("config", "B0"),
                              flags=job.get("flags"), params=job.get("params"))
        system = NeedSystem(partition=job["partition"], generation=job["generation"], cap=job["cap"],
                            duration=job.get("duration"), reward=job.get("reward", "none"),
                            funds_amount=job.get("funds_amount", 500.0),
                            ongoing_pct=job.get("ongoing_pct", 0.10), ongoing_days=job.get("ongoing_days", 3),
                            memory_pts=job.get("memory_pts", 1),
                            mixed_funds=job.get("mixed_funds", 100.0),
                            mixed_ongoing_pct=job.get("mixed_ongoing_pct", 0.05),
                            start_day=job.get("start_day", 2))
        base = job.get("base_strategy", job["strategy"])
        if job.get("solver"):
            strat = NeedSolverStrategy(base, system=system, seed=job["seed"], skill=job.get("skill", "optimizer"),
                                       params=job.get("params"))
        else:
            strat = TownStrategy(base, skill=job.get("skill", "optimizer"), seed=job["seed"],
                                 params=job.get("params"))
        strat.bind(sim)
        total = int(sim.rules["days"]) * int(sim.rules["day_seconds"])
        while sim.t < total:
            if sim.t % 120 == 0:
                system.on_day_start(sim)
            strat.last_need_id = None
            before_actions = sim.actions
            before_n = len(sim.buildings)
            sim._tick(strat)
            if strat.last_need_id is not None and sim.actions > before_actions:
                system.mark_solver_action(sim, strat.last_need_id, sim.buildings[before_n:])
        sim._finalize_game()
        sys_sum = system.finalize(sim)
        row = C.summarize(sim, strat, t0, full=False)
        run_id = "%s|%s|%s|%s|%s|%s|%s|s%d" % (
            job.get("tag", ""), job.get("config", "B0"), job["partition"], job["generation"],
            job["cap"], job.get("duration"), job.get("reward", "none"), job["seed"])
        if job.get("solver"):
            row_strategy = "solver:" + base
        else:
            row_strategy = base
        out = {
            "kind": "district_need", "phase": "phase1", "run_id": run_id, "tag": job.get("tag", ""),
            "config": job.get("config", "B0"), "partition": job["partition"], "generation": job["generation"],
            "cap": job["cap"], "duration": job.get("duration"), "reward": job.get("reward", "none"),
            "funds_amount": job.get("funds_amount", ""), "ongoing_pct": job.get("ongoing_pct", ""),
            "strategy": row_strategy, "base_strategy": base, "solver": bool(job.get("solver")),
            "seed": job["seed"],
            "runtime_s": round(time.time() - t0, 3),
        }
        out.update(sys_sum)
        for k in ("final_funds", "total_income", "net_assets", "building_residual", "final_pop",
                  "coverage_total", "effective_served", "served_rate", "actions", "moves", "combo_count",
                  "richness", "policy_fails", "shortage_events", "stockout_events", "unsold", "life_short"):
            out[k] = row.get(k)
        out["need_records"] = [r.record(run_id) for r in system.needs]
        out["valid"] = True
        return out
    except Exception as e:
        import traceback
        return {"kind": "district_need", "phase": "phase1", "error": str(e),
                "trace": traceback.format_exc()[-600:], "valid": False, "job": {k: v for k, v in job.items() if k != "data"}}


# ---- job matrix ---------------------------------------------------------------
def phase1_jobs():
    jobs = []
    base_strats = ["balanced", "residence", "commercial", "district"]
    # core matrix: partitions x cap x duration (generation B, reward none, passive)
    for D in ("D0", "D1", "D2", "D3", "D4"):
        for cap in (1, 2, 3, 5):
            for dur in (1, 2, 3, None):
                for st in base_strats:
                    for seed in (1101, 1102):
                        jobs.append({"kind": "district_need", "tag": "core", "config": "B0", "strategy": st,
                                     "partition": D, "generation": "B", "cap": cap, "duration": dur,
                                     "reward": "none", "seed": seed, "solver": False})
    # generation compare A-E on D1-D4 (cap 2, duration 2)
    for D in ("D1", "D2", "D3", "D4"):
        for gen in ("A", "B", "C", "D", "E"):
            for st in ("balanced", "commercial", "district"):
                for seed in (1101, 1102):
                    jobs.append({"kind": "district_need", "tag": "generation", "config": "B0", "strategy": st,
                                 "partition": D, "generation": gen, "cap": 2, "duration": 2,
                                 "reward": "none", "seed": seed, "solver": False})
    # solver vs passive
    for D in ("D0", "D2", "D3", "D4"):
        for gen in ("B", "D", "E"):
            for reward in ("none", "funds", "ongoing"):
                for solver, base in ((True, "balanced"), (True, "residence"), (False, "balanced")):
                    for seed in (1101, 1102):
                        job = {"kind": "district_need", "tag": "solver", "config": "B0",
                               "strategy": base, "base_strategy": base, "partition": D, "generation": gen,
                               "cap": 2, "duration": 2, "reward": reward, "seed": seed, "solver": solver}
                        if reward == "funds":
                            job["funds_amount"] = 500.0
                        if reward == "ongoing":
                            job["ongoing_pct"] = 0.10
                        jobs.append(job)
    # reward scan on D2/gen B/cap 3/dur 2 with solver
    rewards = [("none", {}), ("funds", {"funds_amount": 200.0}), ("funds", {"funds_amount": 500.0}),
               ("funds", {"funds_amount": 1000.0}), ("ongoing", {"ongoing_pct": 0.05}),
               ("ongoing", {"ongoing_pct": 0.10}), ("ongoing", {"ongoing_pct": 0.20}),
               ("combo", {}), ("memory", {}), ("mixed", {})]
    for reward, extra in rewards:
        for st in ("balanced", "residence", "commercial", "district"):
            for seed in (1101, 1102):
                job = {"kind": "district_need", "tag": "reward", "config": "B0", "strategy": st,
                       "base_strategy": st, "partition": "D2", "generation": "B", "cap": 3,
                       "duration": 2, "reward": reward, "seed": seed, "solver": True}
                job.update(extra)
                jobs.append(job)
    # B1 cross-check on headline configs (corrected baseline)
    for solver, base in ((False, "balanced"), (True, "balanced"), (False, "district"), (True, "district")):
        for D in ("D2", "D4"):
            for reward in ("none", "ongoing"):
                for seed in (1101, 1102, 2201, 3301):
                    jobs.append({"kind": "district_need", "tag": "b1_check", "config": "B1", "strategy": base,
                                 "base_strategy": base, "partition": D, "generation": "B", "cap": 2,
                                 "duration": 2, "reward": reward, "ongoing_pct": 0.10, "seed": seed,
                                 "solver": solver})
    return jobs


# ---- stability experiment -----------------------------------------------------
def _perturb_states():
    """Build states from natural runs and measure D0-D4 partition stability after layout edits."""
    states = []
    for strat in ("balanced", "commercial", "district"):
        for seed in (1101, 1102):
            sim = sim_from_config(config="B0")
            st = TownStrategy(strat, skill="optimizer", seed=seed)
            st.bind(sim)
            for target_day in (4, 6, 8):
                while sim.t < (target_day - 1) * 120:
                    sim._tick(st)
                states.append((strat, seed, target_day, copy.deepcopy(sim)))
    rows = []
    for strat, seed, day, base_sim in states:
        for mode in ("D0", "D1", "D2", "D3", "D4"):
            old = partition_residences(base_sim, mode)
            # perturbation 1: remove the farthest leaf road building (non-critical when possible)
            for pname, fn in (
                ("add_road_near_far_res", _perturb_add_road),
                ("remove_leaf_road", _perturb_remove_leaf),
                ("remove_bridge_road", _perturb_remove_bridge),
                ("move_shop", _perturb_move_shop),
            ):
                s = copy.deepcopy(base_sim)
                changed = fn(s)
                if not changed:
                    rows.append({"strategy": strat, "seed": seed, "day": day, "partition": mode,
                                 "perturb": pname, "applied": 0, "stability": None,
                                 "n_old": len(set(old.values())), "n_new": None})
                    continue
                s._recompute()
                new = partition_residences(s, mode)
                st_score = partition_stability_score(old, new)
                rows.append({"strategy": strat, "seed": seed, "day": day, "partition": mode,
                             "perturb": pname, "applied": 1, "stability": round(st_score, 4),
                             "n_old": len(set(old.values())), "n_new": len(set(new.values()))})
    return rows


def _perturb_add_road(sim):
    """Place one legal road tile adjacent to the farthest accessible residence's road."""
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence" and b.accessible]
    if not res:
        return False
    res.sort(key=lambda b: -b.uid)
    for b in res[:6]:
        for yy in range(b.y - 2, b.y + b.h + 2):
            for xx in range(b.x - 2, b.x + b.w + 2):
                if 0 <= xx < sim.w and 0 <= yy < sim.h and sim.can_place("road", xx, yy):
                    b2 = sim.place("road", xx, yy, quiet=True)
                    if b2 is not None:
                        return True
    return False


def _perturb_remove_leaf(sim):
    roads = [b for b in sim.buildings if b.is_road and not b.is_gift and b.state == 1]
    if not roads:
        return False
    # choose a road far from fountain (likely leaf) and demolish
    roads.sort(key=lambda b: -((b.x - 31) ** 2 + (b.y - 56) ** 2))
    for r in roads[:8]:
        sim.demolish(r.uid, quiet=True)
        return True
    return False


def _perturb_move_shop(sim):
    shops = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce" and not b.is_gift]
    if not shops:
        return False
    shops.sort(key=lambda b: -b.uid)
    for sh in shops[:5]:
        slots = _slots().get(sh.bid) or []
        for s in slots:
            if s["x"] == sh.x and s["y"] == sh.y:
                continue
            if not sim.can_place(sh.bid, s["x"], s["y"], ignore_uid=sh.uid):
                continue
            old_xy = (sh.x, sh.y)
            if sim.move(sh.uid, s["x"], s["y"], quiet=True):
                sim._compute_roads()
                if any(_su == sh.uid for rl in sim.routes.values() for _d, _su in rl):
                    return True
                sim.move(sh.uid, old_xy[0], old_xy[1], quiet=True)
                sim._compute_roads()
    return False


def _perturb_remove_bridge(sim):
    """Cut a full road corridor band (1-10 road buildings) and keep it if D2 clusters change."""
    roads = [b for b in sim.buildings if b.is_road and not b.is_gift and b.state == 1
             and (b.y * sim.w + b.x) in sim.root_set]
    if len(roads) < 3:
        return False
    old = partition_residences(sim, "D2")
    xs = sorted(b.x for b in roads)
    ys = sorted(b.y for b in roads)
    lines = []
    for q in (0.25, 0.75):
        lines.append(("v", xs[int(q * (len(xs) - 1))]))
        lines.append(("h", ys[int(q * (len(ys) - 1))]))
    for axis, pos in lines:
        if axis == "v":
            cut = [b for b in roads if b.x - 1 <= pos <= b.x + b.w]
        else:
            cut = [b for b in roads if b.y - 1 <= pos <= b.y + b.h]
        if not cut or len(cut) > 10:
            continue
        for b in cut:
            sim.demolish(b.uid, quiet=True)
        sim._compute_roads()
        new = partition_residences(sim, "D2")
        if partition_stability_score(old, new) < 0.999:
            return True
        for b in cut:
            sim.place("road", b.x, b.y, free=True, quiet=True)
        sim._compute_roads()
    return False


def stability_table(workers=1):
    rows = _perturb_states()
    C.write_csv(os.path.join(C.RESULTS, "R1201_district_stability.csv"), rows)
    agg = defaultdict(list)
    for r in rows:
        if r["applied"]:
            agg[(r["partition"], r["perturb"])].append(r["stability"])
    summary = []
    for (mode, p), vals in sorted(agg.items()):
        summary.append({"partition": mode, "perturb": p, "n": len(vals), "stability_mean": C.mean(vals),
                        "stability_min": min(vals)})
    C.write_csv(os.path.join(C.RESULTS, "R1201_district_stability_summary.csv"), summary)
    return rows, summary


def run_phase1(workers=14):
    C.ensure_dir(PHASE1_DIR)
    rows = C.run_jobs("phase1", phase1_jobs(), "r1201lib.districts:run_job", workers=workers)
    good = [r for r in rows if r.get("valid") and not r.get("error")]
    # flatten main CSV (drop need_records), write detail CSV
    main_rows = []
    detail_rows = []
    for r in good:
        recs = r.pop("need_records", [])
        main_rows.append(r)
        detail_rows.extend(recs)
    main_cols = ["run_id", "tag", "config", "partition", "generation", "cap", "duration", "reward",
                 "funds_amount", "ongoing_pct", "strategy", "base_strategy", "solver", "seed",
                 "needs_created", "completed", "completed_natural", "completed_active", "expired",
                 "impossible", "open_at_end", "max_simultaneous", "suppressed_by_cap", "duplicates",
                 "layout_shifted", "avg_completion_days", "avg_cost", "avg_feasible_types",
                 "avg_feasible_concrete", "distinct_types", "type_counts", "daily_created",
                 "daily_active", "daily_completed", "reward_cash", "reward_memory", "reward_combo",
                 "solver_actions", "solver_success", "final_funds", "total_income", "net_assets",
                 "building_residual", "final_pop", "coverage_total", "effective_served", "served_rate",
                 "actions", "moves", "combo_count", "richness", "runtime_s"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_district_needs.csv"), main_rows, main_cols)
    detail_cols = ["run_id", "need_id", "type", "title", "category", "district", "created_day",
                   "deadline_day", "status", "severity", "target_n", "feasible_types", "feasible_concrete",
                   "duplicate_of", "forced_fixed", "targeted", "targeted_success", "targeted_actions",
                   "action_bids", "completed_day", "elapsed_days", "completion_mode", "cost",
                   "window_spend", "layout_shift", "removed_frac"]
    C.write_csv(os.path.join(C.RESULTS, "R1201_district_needs_detail.csv"), detail_rows, detail_cols)
    stab_rows, stab_sum = stability_table()
    # aggregated summary CSV by tag/config/partition/generation/cap/duration/reward/solver/strategy
    agg = aggregate(main_rows)
    C.write_csv(os.path.join(C.RESULTS, "R1201_district_needs_agg.csv"), agg)
    C.jdump(os.path.join(PHASE1_DIR, "summary.json"),
            {"n_jobs": len(phase1_jobs()), "n_rows": len(rows), "n_valid": len(good),
             "errors": [r.get("error") for r in rows if r.get("error")][:5],
             "stability": stab_sum})
    md = write_summary_md(agg, stab_sum)
    io.open(os.path.join(C.RESULTS, "R1201_district_needs_summary.md"), "w", encoding="utf-8",
            newline="\n").write("\n".join(md))
    return {"n_valid": len(good), "agg": agg, "stability": stab_sum}


def aggregate(rows):
    keys = ["tag", "config", "partition", "generation", "cap", "duration", "reward",
            "funds_amount", "ongoing_pct", "solver", "base_strategy", "strategy"]
    g = defaultdict(list)
    for r in rows:
        g[tuple(r.get(k) for k in keys)].append(r)
    out = []
    num_cols = ["needs_created", "completed", "completed_natural", "completed_active", "expired",
                "impossible", "open_at_end", "max_simultaneous", "duplicates", "layout_shifted",
                "avg_completion_days", "avg_cost", "avg_feasible_types", "avg_feasible_concrete",
                "distinct_types", "reward_cash", "reward_memory", "solver_actions", "solver_success",
                "final_funds", "total_income", "net_assets", "final_pop", "coverage_total",
                "effective_served", "served_rate", "actions", "combo_count"]
    for key, rs in sorted(g.items(), key=lambda kv: str(kv[0])):
        row = dict(zip(keys, key))
        row["n"] = len(rs)
        for c in num_cols:
            row[c + "_mean"] = C.mean(r.get(c) for r in rs)
        cr = row["needs_created_mean"] or 0
        row["completion_rate"] = round((row["completed_mean"] or 0) / cr, 3) if cr else None
        row["natural_rate"] = round((row["completed_natural_mean"] or 0) / cr, 3) if cr else None
        row["active_rate"] = round((row["completed_active_mean"] or 0) / cr, 3) if cr else None
        out.append(row)
    return out


def write_summary_md(agg, stab_sum):
    """Compact Phase 1 summary markdown for the final report."""
    lines = ["# R12.0.1 Phase 1：动态街区需求（摘要）", ""]
    lines.append("## 分区稳定性（单格道路增删 / 商铺搬迁后同身份住宅比例）")
    lines.append("")
    lines.append("| 分区 | 扰动 | n | 平均稳定度 | 最低 |")
    lines.append("|---|---|---:|---:|---:|")
    for s in stab_sum:
        lines.append("| %s | %s | %d | %s | %s |" % (s["partition"], s["perturb"], s["n"],
                                                    s["stability_mean"], s["stability_min"]))
    lines.append("")
    lines.append("## 核心矩阵（generation=B, reward=none, passive）")
    lines.append("")
    lines.append("| 分区 | cap | 持续 | 建出 | 完成 | 自然完成 | 过期 | 无法完成 | 最大并发 |")
    lines.append("|---|---:|---|---:|---:|---:|---:|---:|---:|")
    core = [a for a in agg if a.get("tag") == "core"]
    for D in ("D0", "D1", "D2", "D3", "D4"):
        for cap in (1, 2, 3, 5):
            for dur in (1, 2, 3, None):
                rs = [a for a in core if a["partition"] == D and a["cap"] == cap and str(a["duration"]) == str(dur)]
                if not rs:
                    continue
                lines.append("| %s | %d | %s | %s | %s | %s | %s | %s | %s |" % (
                    D, cap, dur, C.mean(a["needs_created_mean"] for a in rs),
                    C.mean(a["completed_mean"] for a in rs), C.mean(a["completed_natural_mean"] for a in rs),
                    C.mean(a["expired_mean"] for a in rs), C.mean(a["impossible_mean"] for a in rs),
                    C.mean(a["max_simultaneous_mean"] for a in rs)))
    lines.append("")
    lines.append("## 生成方式对比（cap=2, duration=2）")
    lines.append("")
    lines.append("| 分区 | 生成 | 建出 | 完成 | 自然 | 过期 | 无法 | 平均可行类型 | 平均可行操作 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|")
    genr = [a for a in agg if a.get("tag") == "generation"]
    for D in ("D1", "D2", "D3", "D4"):
        for gen in ("A", "B", "C", "D", "E"):
            rs = [a for a in genr if a["partition"] == D and a["generation"] == gen]
            if not rs:
                continue
            lines.append("| %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
                D, gen, C.mean(a["needs_created_mean"] for a in rs), C.mean(a["completed_mean"] for a in rs),
                C.mean(a["completed_natural_mean"] for a in rs), C.mean(a["expired_mean"] for a in rs),
                C.mean(a["impossible_mean"] for a in rs), C.mean(a["avg_feasible_types_mean"] for a in rs),
                C.mean(a["avg_feasible_concrete_mean"] for a in rs)))
    lines.append("")
    lines.append("## 主动调整 vs 被动（solver=balanced，2 seeds）")
    lines.append("")
    lines.append("| 分区 | 生成 | 奖励 | 主动完成 | 被动完成 | 主动资金 | 被动资金 |")
    lines.append("|---|---|---|---:|---:|---:|---:|")
    sv = [a for a in agg if a.get("tag") == "solver"]
    for D in ("D0", "D2", "D3", "D4"):
        for gen in ("B", "D", "E"):
            for rw_name in ("none", "funds", "ongoing"):
                act = [a for a in sv if a["partition"] == D and a["generation"] == gen and a["reward"] == rw_name
                       and a["strategy"] == "solver:balanced"]
                pas = [a for a in sv if a["partition"] == D and a["generation"] == gen and a["reward"] == rw_name
                       and a["strategy"] == "balanced" and not a.get("solver")]
                if not act or not pas:
                    continue
                lines.append("| %s | %s | %s | %s | %s | %s | %s |" % (
                    D, gen, rw_name, act[0]["completed_mean"], pas[0]["completed_mean"],
                    act[0]["final_funds_mean"], pas[0]["final_funds_mean"]))
    lines.append("")
    lines.append("## 奖励扫描（D2/B/cap3/dur2，solver=balanced）")
    lines.append("")
    lines.append("| 奖励 | 金额/比例 | 完成 | 奖励现金 | 期末资金 | 净资产 | 累计收入 |")
    lines.append("|---|---|---:|---:|---:|---:|---:|")
    rw = [a for a in agg if a.get("tag") == "reward" and a.get("strategy") == "solver:balanced"]
    for a in sorted(rw, key=lambda x: (x["reward"], x["n"])):
        lines.append("| %s | %s/%s | %s | %s | %s | %s | %s |" % (
            a["reward"], a.get("funds_amount"), a.get("ongoing_pct"), a["completed_mean"],
            a["reward_cash_mean"], a["final_funds_mean"], a["net_assets_mean"], a["total_income_mean"]))
    lines.append("")
    return lines
