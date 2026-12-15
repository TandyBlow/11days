"""Placement helpers for the fixture generator (roads, candidate search, policy runner)."""
from collections import deque

from gen_fixtures import DATA, BASE, ROAD_COST, rect_overlaps, rect_hits_base
from econlab.engine import rect_dist, shared_edge

FOUNTAIN = {}


def find_building(sim, bid, index=0):
    hits = [b for b in sim.buildings if b.bid == bid]
    if len(hits) <= index:
        raise RuntimeError(f"no building {bid}[{index}] at t={sim.t}")
    return hits[index]


def anchor_is_road(sim, ax, ay):
    W = sim.w
    u = sim.road_at[ay * W + ax]
    if u < 0:
        return False
    return (sim.road_at[ay * W + ax + 1] == u and sim.road_at[(ay + 1) * W + ax] == u
            and sim.road_at[(ay + 1) * W + ax + 1] == u)


def _anchor_bfs_allowed(sim, allowed):
    if not allowed(*BASE):
        return None
    parent = {BASE: None}
    q = deque([BASE])
    while q:
        ax, ay = q.popleft()
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            na = (ax + dx, ay + dy)
            if na in parent or not allowed(*na):
                continue
            parent[na] = (ax, ay)
            q.append(na)
    return parent


def anchor_bfs(sim):
    W, H = sim.w, sim.h

    def allowed(ax, ay):
        if ax < 0 or ay < 0 or ax + 2 > W or ay + 2 > H:
            return False
        if anchor_is_road(sim, ax, ay):
            return True
        return sim.can_place("road", ax, ay)

    return _anchor_bfs_allowed(sim, allowed)


def enable_planned(case):
    """Reserve a connected street grid so scripted builds never fragment the anchor reachability."""
    sim = case.sim
    W, H = sim.w, sim.h
    cells = []
    fx, fy = sim.fountain.x, sim.fountain.y
    fw, fh = sim.fountain.w, sim.fountain.h

    def add_line(anchors):
        for ax, ay in anchors:
            if ax < 0 or ay < 0 or ax + 2 > W or ay + 2 > H:
                continue
            if not (ax + 2 <= fx or ax >= fx + fw or ay + 2 <= fy or ay >= fy + fh):
                continue
            ok = True
            for dx in (0, 1):
                for dy in (0, 1):
                    if case.m.cells[(ay + dy) * W + ax + dx] != 0:
                        ok = False
            if ok:
                cells.append((ax, ay))

    add_line([(22, y) for y in range(6, min(H - 2, 80), 2)])
    add_line([(x, 28) for x in range(6, min(W - 2, 56), 2)])
    add_line([(50, y) for y in range(8, min(H - 2, 80), 2)])
    add_line([(x, 42) for x in range(8, min(W - 2, 52), 2)])
    add_line([(x, 14) for x in range(8, min(W - 2, 52), 2)])
    add_line([(x, 56) for x in range(8, min(W - 2, 52), 2)])
    add_line([(36, y) for y in range(28, 58, 2)])
    add_line([(42, y) for y in range(14, 44, 2)])
    cand = set(cells)
    if BASE not in cand:
        cand.add(BASE)
    seen = {BASE}
    q = deque([BASE])
    while q:
        ax, ay = q.popleft()
        for nb in ((ax + 2, ay), (ax - 2, ay), (ax, ay + 2), (ax, ay - 2)):
            if nb in cand and nb not in seen:
                seen.add(nb)
                q.append(nb)
    case.planned = seen
    pc = set()
    for ax, ay in seen:
        for dx in (0, 1):
            for dy in (0, 1):
                pc.add((ax + dx, ay + dy))
    case.planned_cells = pc


def planned_bfs(case):
    W, H = case.sim.w, case.sim.h

    def allowed(ax, ay):
        if ax < 0 or ay < 0 or ax + 2 > W or ay + 2 > H:
            return False
        if (ax, ay) in case.planned:
            return True
        return anchor_is_road(case.sim, ax, ay)

    return _anchor_bfs_allowed(case.sim, allowed)


def anchor_overlaps_rect(ax, ay, rect):
    return rect_overlaps((ax, ay, 2, 2), rect)


def find_goal_path(parent, sim, rect):
    x, y, w, h = rect
    perim = [(xx, y - 1) for xx in range(x, x + w)] + [(xx, y + h) for xx in range(x, x + w)]
    perim += [(x - 1, yy) for yy in range(y, y + h)] + [(x + w, yy) for yy in range(y, y + h)]
    best = None
    best_key = None
    for cx, cy in perim:
        if cx < 0 or cy < 0:
            continue
        ax, ay = cx - (cx % 2), cy - (cy % 2)
        if (ax, ay) not in parent or anchor_overlaps_rect(ax, ay, rect):
            continue
        chain = []
        cur = (ax, ay)
        while cur is not None:
            chain.append(cur)
            cur = parent[cur]
        chain.reverse()
        if any(anchor_overlaps_rect(a[0], a[1], rect) for a in chain):
            continue
        new_nodes = [a for a in chain if not anchor_is_road(sim, a[0], a[1])]
        key = (len(new_nodes), len(chain))
        if best is None or key < best_key:
            best = chain
            best_key = key
    if best is None:
        return None
    return [a for a in best if not anchor_is_road(sim, a[0], a[1])]


def candidates(case, bid, mode, opts):
    sim = case.sim
    d = DATA["by_id"][bid]
    w, h = d["w"], d["h"]
    W, H = sim.w, sim.h
    fx, fy = case.m.fountain_pos
    target = None
    if opts.get("target"):
        target = find_building(sim, opts["target"], opts.get("target_index", 0))
    out = []
    for y in range(0, H - h + 1):
        for x in range(0, W - w + 1):
            if mode == "coast":
                if case.m.coast_dist(x, y, w, h) > DATA["rules"]["coast_range"]:
                    continue
            elif mode == "shallow":
                if case.m.coast_dist(x, y, w, h) != 0:
                    continue
            elif mode == "near":
                if target is None or rect_dist(x, y, w, h, target.x, target.y, target.w, target.h) > opts["max_dist"]:
                    continue
            elif mode == "adj":
                if target is None or not shared_edge(x, y, w, h, target.x, target.y, target.w, target.h):
                    continue
            elif mode not in ("fountain", "fishery", "any"):
                raise RuntimeError("unknown mode " + mode)
            if rect_hits_base(x, y, w, h):
                continue
            pc = getattr(case, "planned_cells", None)
            if pc and any((xx, yy) in pc for xx in range(x, x + w) for yy in range(y, y + h)):
                continue
            if not sim.can_place(bid, x, y):
                continue
            fd = rect_dist(x, y, w, h, fx, fy, 8, 8)
            if mode in ("near", "adj"):
                key = (rect_dist(x, y, w, h, target.x, target.y, target.w, target.h), fd, x, y)
            else:
                key = (fd, x, y)
            out.append((key, x, y))
    out.sort()
    return out


def place_best(case, bid, mode="fountain", opts=None):
    """Returns placed building, or None when waiting for funds/unlock. Raises if no valid spot."""
    opts = opts or {}
    sim = case.sim
    d = DATA["by_id"][bid]
    is_true = bool(opts.get("is_true", False))
    if is_true and not sim.true_allowed(bid):
        return None
    if not sim.unlocked(bid):
        return None
    cost = sim.unit_cost(bid, is_true=is_true)
    if cost is None or sim.funds + 1e-9 < cost:
        return None
    cands = candidates(case, bid, mode, opts)
    if not cands:
        if opts.get("optional"):
            return "skip"
        raise RuntimeError(f"{case.name}: no candidate for {bid} mode={mode} opts={opts} t={sim.t}")
    road = opts.get("road", True)
    if not road:
        _, x, y = cands[0]
        return case.place(bid, x, y, is_true=is_true, crop=opts.get("crop"))
    parent = planned_bfs(case) if getattr(case, "planned", None) is not None else anchor_bfs(sim)
    if parent is None:
        raise RuntimeError(f"{case.name}: base road anchor blocked at t={sim.t}")
    found = False
    for _key, x, y in cands[:1200]:
        rect = (x, y, d["w"], d["h"])
        path = find_goal_path(parent, sim, rect)
        if path is None:
            continue
        found = True
        total = cost + ROAD_COST * len(path)
        if sim.funds + 1e-9 < total:
            continue
        b = case.place(bid, x, y, is_true=is_true, crop=opts.get("crop"))
        for ax, ay in path:
            case.place("road", ax, ay)
        return b
    if not found:
        if opts.get("optional"):
            return "skip"
        raise RuntimeError(f"{case.name}: no road-connected candidate for {bid} mode={mode} opts={opts} t={sim.t}")
    return None


def step_tuple(st):
    if isinstance(st, dict):
        return st["bid"], st.get("mode", "fountain"), st
    bid = st[0]
    mode = st[1] if len(st) > 1 else "fountain"
    opts = st[2] if len(st) > 2 else {}
    return bid, mode, opts


def run_step(case, st):
    bid, mode, opts = step_tuple(st)
    b = place_best(case, bid, mode, opts)
    if b == "skip":
        return None
    if b is None:
        raise RuntimeError(f"{case.name}: run_step could not place {bid} (funds/lock) t={case.sim.t}")
    return b


def run_policy(case, items, total_ticks, state=None, max_actions_per_tick=2):
    if state is None:
        state = {"done": [False] * len(items), "i": 0}
    done = state["done"]
    while case.sim.t < total_ticks:
        for _ in range(max_actions_per_tick):
            i = state["i"]
            while i < len(items) and done[i]:
                i += 1
            state["i"] = i
            if i >= len(items):
                break
            it = items[i]
            if case.sim.t < it.get("t", 0):
                break
            b = place_best(case, it["bid"], it.get("mode", "fountain"), it)
            if b == "skip":
                done[i] = True
                state["i"] = i + 1
                continue
            if b is None:
                break
            done[i] = True
            state["i"] = i + 1
        case.tick()
    return state
