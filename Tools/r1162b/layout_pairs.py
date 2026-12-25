# -*- coding: utf-8 -*-
"""R11.6.2-B Task G: paired layout snapshots from one real Day-9 town snapshot (same buildings/pop)."""
import copy, json, math, os, sys, random

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT_DIR = os.path.join(ROOT, "_r1162b", "layoutpairs")
CFG_PATH = os.path.join(ROOT, "Assets/Resources/EconomyR3/r2_rec_config.json")

DEF_HIGH = {"clinic", "market", "clock_tower", "lookout", "well", "stilt_house", "villa", "row_house",
            "apartment", "fish_shop", "pottery_shop", "coastal_restaurant", "bakery", "flower_shop", "cafe"}


def load_base(path):
    d = json.load(open(path, encoding="utf-8-sig"))
    w, h, n = d["width"], d["height"], d["width"] * d["height"]
    cells = [0] * n
    if "rle" in d["terrain"]:
        p = 0
        for code, cnt in d["terrain"]["rle"]:
            for _ in range(int(cnt)):
                if p < n:
                    cells[p] = int(code)
                    p += 1
    else:
        cells = [int(x) for x in d["terrain"]["cells"]]
    land = set((i % w, i // w) for i, c in enumerate(cells) if c == 0)
    plaza = set((x, y) for x, y in (d.get("plaza") or {}).get("cells") or [])
    if not plaza:
        plaza = set((x, y) for x, y in (d.get("plazaKeepOut") or {}).get("cells") or [])
    return d, w, h, land, plaza


def valid_tile(x, y, w, h, land, plaza, used):
    if x < 0 or y < 0 or x + w > w or y + h > h:
        return False
    for dx in range(w):
        for dy in range(h):
            c = (x + dx, y + dy)
            if c not in land or c in plaza or c in used:
                return False
    return True


def tile_ok(x, y, land, plaza, bounds):
    w, h = bounds
    if x < 0 or y < 0 or x + 2 > w or y + 2 > h:
        return False
    for dx in (0, 1):
        for dy in (0, 1):
            c = (x + dx, y + dy)
            if c not in land or c in plaza:
                return False
    return True


def plaza_adjacent_tiles(w, h, land, plaza):
    out = []
    for y in range(0, h - 1, 2):
        for x in range(0, w - 1, 2):
            if not tile_ok(x, y, land, plaza, (w, h)):
                continue
            adj = False
            for dx in (0, 1):
                for dy in (0, 1):
                    cx, cy = x + dx, y + dy
                    for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                        if (nx, ny) in plaza:
                            adj = True
            if adj:
                out.append((x, y))
    return out


def road_tiles(w, h, land, plaza, count, mode):
    ent = plaza_adjacent_tiles(w, h, land, plaza)
    cx0, cy0 = 31, 56
    ent.sort(key=lambda t: (abs(t[0] - cx0) + abs(t[1] - cy0), t[1], t[0]))
    if mode == "multi":
        # pick entrances on different sides
        groups = {"N": [], "S": [], "E": [], "W": []}
        for x, y in ent:
            mx, my = x + 1, y + 1
            if my <= cy0 - 4:
                groups["N"].append((x, y))
            elif my >= cy0 + 4:
                groups["S"].append((x, y))
            elif mx <= cx0 - 4:
                groups["W"].append((x, y))
            elif mx >= cx0 + 4:
                groups["E"].append((x, y))
        seeds = []
        for k in ("N", "S", "E", "W"):
            if groups[k]:
                g = groups[k]
                g.sort(key=lambda t: abs(t[0] - cx0) + abs(t[1] - cy0))
                seeds.append((g[0], k))
        seeds = seeds[:3] if len(seeds) >= 3 else seeds
    else:
        north = [t for t in ent if t[1] < cy0 - 4]
        north.sort(key=lambda t: abs(t[0] - cx0) + abs(t[1] - cy0))
        seeds = [((north[0] if north else ent[0]), "N")]
    roads = set()
    dirs = {"N": (0, -1), "S": (0, 1), "E": (1, 0), "W": (-1, 0)}

    def add(x, y):
        roads.add((x, y))

    def can(x, y):
        return tile_ok(x, y, land, plaza, (w, h)) and (x, y) not in roads

    for (sx, sy), side in seeds:
        add(sx, sy)

    if mode in ("single", "multi", "standard"):
        # straight arms + perpendicular branches until count
        arms = []
        for (sx, sy), side in seeds:
            dx, dy = dirs[side]
            arms.append([sx, sy, dx, dy, 0, side])
            # symmetric side arms for standard/multi
            if mode in ("multi", "standard"):
                px, py = -dy, dx
                arms.append([sx, sy, px, py, 0, side])
                arms.append([sx, sy, -px, -py, 0, side])
        guard = 0
        while len(roads) < count and guard < 4000:
            guard += 1
            progressed = False
            for a in arms:
                x, y, dx, dy, step, side = a
                nx, ny = x + dx * 2, y + dy * 2
                if can(nx, ny):
                    # also require bridging tile? macro tile step 2 cells = adjacent macro cells
                    add(nx, ny)
                    a[0], a[1] = nx, ny
                    a[4] += 1
                    progressed = True
                    if len(roads) >= count:
                        break
                    # spawn branches every 5 tiles
                    if a[4] % 5 == 0:
                        px, py = -dy, dx
                        arms.append([nx, ny, px, py, 0, side])
                        arms.append([nx, ny, -px, -py, 0, side])
                    break
            if not progressed:
                # restart from existing tiles with unused direction
                cand = []
                for (rx, ry) in list(roads):
                    for dx, dy in dirs.values():
                        if can(rx + dx * 2, ry + dy * 2):
                            cand.append((rx, ry, dx, dy))
                if not cand:
                    break
                c = cand[(guard * 7) % len(cand)]
                arms.append([c[0], c[1], c[2], c[3], 1, "N"])
        # fill remaining if short with DFS growth
        if len(roads) < count:
            roads |= grow_fill(roads, count, w, h, land, plaza)
    elif mode == "detour":
        rng = random.Random(20261225)
        stack = []
        for (sx, sy), side in seeds:
            stack.append((sx, sy, None))
        last_dir = {}
        guard = 0
        while len(roads) < count and stack and guard < 200000:
            guard += 1
            x, y, ld = stack[-1]
            opts = []
            for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                nx, ny = x + dx, y + dy
                if can(nx, ny):
                    turn = 1 if (ld is not None and (dx, dy) != ld) else 0
                    # prefer turning, and prefer away from plaza alternating rows
                    dist = abs(nx - cx0) + abs(ny - cy0)
                    opts.append((turn * 3 + rng.random() * 0.5 - dist * 0.002, nx, ny, (dx, dy)))
            if not opts:
                stack.pop()
                continue
            opts.sort(reverse=True)
            _, nx, ny, nd = opts[0]
            add(nx, ny)
            stack.append((nx, ny, nd))
        if len(roads) < count:
            roads |= grow_fill(roads, count, w, h, land, plaza)
    return roads


def grow_fill(roads, count, w, h, land, plaza):
    extra = set()
    frontier = [(x + dx, y + dy) for (x, y) in roads for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2))]
    seen = set()
    frontier.sort(key=lambda t: abs(t[0] - 31) + abs(t[1] - 56))
    while len(roads) + len(extra) < count and frontier:
        nxt = []
        for (x, y) in frontier:
            if (x, y) in seen or (x, y) in roads:
                continue
            seen.add((x, y))
            if tile_ok(x, y, land, plaza, (w, h)):
                extra.add((x, y))
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                    nxt.append((x + dx, y + dy))
                if len(roads) + len(extra) >= count:
                    break
        frontier = nxt
    return extra


def build_snapshot(base, w, h, land, plaza, roads, mode_score, tag, meta):
    d = copy.deepcopy(base)
    road_cells = set()
    for (x, y) in roads:
        for dx in (0, 1):
            for dy in (0, 1):
                road_cells.add((x + dx, y + dy))
    items = [b for b in d["buildings"] if b.get("kind") != "road" and b.get("kind") != "fountain"]
    roads_spec = [b for b in d["buildings"] if b.get("kind") == "road"]
    used = set(road_cells) | plaza
    # rebuild road rows keeping same uids / count
    new_b = []
    rl = sorted(roads)
    for i, b in enumerate(roads_spec[:len(rl)]):
        nb = copy.deepcopy(b)
        nb["x"], nb["y"], nb["w"], nb["h"] = rl[i][0], rl[i][1], 2, 2
        new_b.append(nb)
    # sort buildings big first; decorations last, smallest
    def is_def(b):
        return b.get("defId", "").startswith("r61_") or b.get("kind") == "decoration"
    order = sorted(range(len(items)), key=lambda i: (is_def(items[i]), -(items[i]["w"] * items[i]["h"]), items[i]["defId"]))
    placed = [None] * len(items)
    nonadj = 0
    for idx in order:
        b = items[idx]
        bw, bh = b["w"], b["h"]
        isdec = is_def(b)
        isdef = b.get("defId") in DEF_HIGH
        step = 1 if (bw % 2 or bh % 2) else 2
        best = None
        for y in range(0, h - bh + 1, step):
            for x in range(0, w - bw + 1, step):
                ok = True
                adj = 0
                for dx in range(bw):
                    for dy in range(bh):
                        c = (x + dx, y + dy)
                        if c not in land or c in used:
                            ok = False
                            break
                    if not ok:
                        break
                if not ok:
                    continue
                # road adjacency count
                for dx in range(-1, bw + 1):
                    for yy in (y - 1, y + bh):
                        if (x + dx, yy) in road_cells:
                            adj += 1
                for dy in range(-1, bh + 1):
                    for xx in (x - 1, x + bw):
                        if (xx, y + dy) in road_cells:
                            adj += 1
                if not isdec and adj == 0:
                    continue
                cx, cy = x + bw / 2.0, y + bh / 2.0
                dist = abs(cx - 31.0) + abs(cy - 56.0)
                if mode_score == "concentrated":
                    sc = dist
                elif mode_score == "dispersed":
                    sc = -dist
                elif mode_score == "def_near":
                    sc = dist * (0.25 if isdef else 1.0)
                elif mode_score == "def_far":
                    sc = -dist * (0.25 if isdef else 1.0) if isdef else dist * 0.6
                else:
                    sc = dist
                if isdec:
                    sc = dist + 25
                key = (round(sc, 2), -adj, y, x)
                if best is None or key < best[0]:
                    best = (key, x, y)
        if best is None:
            # fallback without road adjacency for functional
            for y in range(0, h - bh + 1, step):
                for x in range(0, w - bw + 1, step):
                    if all((x + dx, y + dy) in land and (x + dx, y + dy) not in used for dx in range(bw) for dy in range(bh)):
                        dist = abs(x - 31) + abs(y - 56)
                        key = (dist, y, x)
                        if best is None or key < best[0]:
                            best = (key, x, y)
            if best is not None:
                nonadj += 1
        if best is None:
            raise RuntimeError("no slot for %s in %s" % (b.get("defId"), tag))
        _, x, y = best
        for dx in range(bw):
            for dy in range(bh):
                used.add((x + dx, y + dy))
        nb = copy.deepcopy(b)
        nb["x"], nb["y"] = x, y
        placed[idx] = nb
    for nb in placed:
        new_b.append(nb)
    d["buildings"] = new_b
    d["id"] = "r1162_layout_" + tag
    d["title"] = "R11.6.2-B 布局配对 " + tag
    d["note"] = "Derived from real Day-9 snapshot %s; same buildings/pop/terrain/plaza; roads rebuilt for paired layout." % base.get("id")
    d["source"] = "r1162b_layout_pair:" + tag
    d["pairMeta"] = meta
    stats = []
    for nb in placed:
        if nb is None:
            continue
        cx, cy = nb["x"] + nb["w"] / 2.0, nb["y"] + nb["h"] / 2.0
        stats.append({"defId": nb.get("defId"), "isDef": nb.get("defId") in DEF_HIGH, "dist": round(abs(cx - 31) + abs(cy - 56), 1)})
    func = [s for s in stats if not s["defId"].startswith("r61_")]
    dfs = [s["dist"] for s in func if s["isDef"]]
    nfs = [s["dist"] for s in func if not s["isDef"]]
    meta2 = dict(meta)
    meta2.update({
        "roadTiles": len(rl), "buildings": len(placed), "nonadjacentFallback": nonadj,
        "meanDistAll": round(sum(s["dist"] for s in stats) / max(1, len(stats)), 2),
        "meanDistFunctional": round(sum(s["dist"] for s in func) / max(1, len(func)), 2),
        "meanDistDefense": round(sum(dfs) / max(1, len(dfs)), 2),
        "meanDistNonDefense": round(sum(nfs) / max(1, len(nfs)), 2),
    })
    d["pairMeta"] = meta2
    os.makedirs(OUT_DIR, exist_ok=True)
    p = os.path.join(OUT_DIR, tag + ".json")
    with open(p, "w", encoding="utf-8") as f:
        json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
    print("PAIRLAYOUT", tag, "roads", len(rl), "buildings", len(placed), "nonadj", nonadj,
          "meanFuncDist", meta2["meanDistFunctional"], "meanDefDist", meta2["meanDistDefense"], "->", p)
    return p, meta2


def main(base_path):
    base, w, h, land, plaza = load_base(base_path)
    road_count = sum(1 for b in base["buildings"] if b.get("kind") == "road")
    print("base", os.path.basename(base_path), "roads", road_count, "buildings", len(base["buildings"]), "land", len(land), "plaza", len(plaza))
    r_std = road_tiles(w, h, land, plaza, road_count, "standard")
    r_single = road_tiles(w, h, land, plaza, road_count, "single")
    r_multi = road_tiles(w, h, land, plaza, road_count, "multi")
    r_straight = road_tiles(w, h, land, plaza, road_count, "single")
    r_detour = road_tiles(w, h, land, plaza, road_count, "detour")
    print("road sets", len(r_std), len(r_single), len(r_multi), len(r_detour))
    made = {}
    specs = [
        ("conc_concentrated", r_std, "concentrated", {"pair": "concentrated_vs_dispersed"}),
        ("conc_dispersed", r_std, "dispersed", {"pair": "concentrated_vs_dispersed"}),
        ("entry_single", r_single, "standard", {"pair": "single_vs_multi_entrance"}),
        ("entry_multi", r_multi, "standard", {"pair": "single_vs_multi_entrance"}),
        ("route_detour", r_detour, "standard", {"pair": "straight_vs_detour_route"}),
        ("route_straight", r_straight, "standard", {"pair": "straight_vs_detour_route"}),
        ("def_near", r_std, "def_near", {"pair": "defense_near_vs_perimeter"}),
        ("def_far", r_std, "def_far", {"pair": "defense_near_vs_perimeter"}),
    ]
    for tag, roads, score, meta in specs:
        p, m = build_snapshot(base, w, h, land, plaza, roads, score, tag, meta)
        made[tag] = {"path": p, "meta": m}
    json.dump(made, open(os.path.join(OUT_DIR, "manifest.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "_r1162b", "runs", "organic_seed", "r7_snapshot.json"))
