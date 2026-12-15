"""Special scenario fixtures: crops, roads, shortage, stockout, moves, scenery stacking, competition, coast."""
from gen_fixtures import Case, DATA
from gen_place import (place_best, run_step, run_policy, find_building, anchor_bfs,
                       anchor_is_road, find_goal_path, enable_planned)


def near(target, max_dist, road=True, **kw):
    return {"target": target, "max_dist": max_dist, "road": road, **kw}


def adjacent_to_root(sim, x, y, w, h):
    W = sim.w
    root = sim.root_set
    x0, y0, x1, y1 = x, y, x + w - 1, y + h - 1
    for xx in range(x0, x1 + 1):
        if y0 - 1 >= 0:
            i = (y0 - 1) * W + xx
            if sim.road_at[i] >= 0 and i in root:
                return True
        if y1 + 1 < sim.h:
            i = (y1 + 1) * W + xx
            if sim.road_at[i] >= 0 and i in root:
                return True
    for yy in range(y0, y1 + 1):
        if x0 - 1 >= 0:
            i = yy * W + x0 - 1
            if sim.road_at[i] >= 0 and i in root:
                return True
        if x1 + 1 < W:
            i = yy * W + x1 + 1
            if sim.road_at[i] >= 0 and i in root:
                return True
    return False


def move_near_root(case, b, max_r=14):
    sim = case.sim
    w, h = b.w, b.h
    cands = []
    for yy in range(max(0, b.y - max_r), min(sim.h - h, b.y + max_r) + 1):
        for xx in range(max(0, b.x - max_r), min(sim.w - w, b.x + max_r) + 1):
            if not sim.can_place(b.bid, xx, yy, ignore_uid=b.uid):
                continue
            if not adjacent_to_root(sim, xx, yy, w, h):
                continue
            cands.append((abs(xx - b.x) + abs(yy - b.y), xx, yy))
    cands.sort()
    for _, xx, yy in cands:
        if xx == b.x and yy == b.y:
            continue
        case.move(b.uid, xx, yy)
        return xx, yy
    raise RuntimeError(f"{case.name}: no move spot for {b.bid} uid={b.uid}")


def road_uid_adjacent(sim, b):
    W = sim.w
    x0, y0, x1, y1 = b.x, b.y, b.x + b.w - 1, b.y + b.h - 1
    per = []
    for yy in range(y0, y1 + 1):
        if x0 - 1 >= 0:
            per.append((x0 - 1, yy))
        if x1 + 1 < W:
            per.append((x1 + 1, yy))
    for xx in range(x0, x1 + 1):
        if y0 - 1 >= 0:
            per.append((xx, y0 - 1))
        if y1 + 1 < sim.h:
            per.append((xx, y1 + 1))
    for cx, cy in per:
        u = sim.road_at[cy * W + cx]
        if u >= 0:
            return sim.by_uid[u]
    raise RuntimeError("no road adjacent to building")


def opening_sample():
    c = Case("opening_sample", "opening: one coast hut, farm, stall, scenery tree, two-day trace", free_mode=False)
    items = [
        {"t": 0, "bid": "harbor_hut", "mode": "coast"},
        {"t": 0, "bid": "farm", "mode": "fountain"},
        {"t": 0, "bid": "big_tree", "mode": "adj", "target": "harbor_hut", "road": False},
        {"t": 0, "bid": "stall", "mode": "near", "target": "harbor_hut", "max_dist": 5},
        {"t": 10, "bid": "garden_cabin", "mode": "fountain"},
        {"t": 20, "bid": "big_tree", "mode": "adj", "target": "garden_cabin", "road": False},
        {"t": 40, "bid": "farm", "mode": "fountain"},
        {"t": 60, "bid": "stall", "mode": "near", "target": "garden_cabin", "max_dist": 5},
    ]
    enable_planned(c)
    run_policy(c, items, 240)
    return c


def crops_4():
    c = Case("crops_4", "four crops with mid-cycle switching, well and clock tower", free_mode=True, funds=1000000)
    sim = c.sim
    f1 = place_best(c, "farm", "fountain", {"crop": "wheat"}).uid
    f2 = place_best(c, "farm", "fountain", {"crop": "carrot"}).uid
    f3 = place_best(c, "farm", "fountain", {"crop": "tomato"}).uid
    f4 = place_best(c, "farm", "fountain", {"crop": "pumpkin"}).uid
    place_best(c, "well", "near", near("farm", 8, road=False))
    place_best(c, "clock_tower", "near", near("farm", 14, road=False))
    plan = {8: (f1, "tomato"), 60: (f2, "pumpkin"), 100: (f1, "carrot"), 150: (f3, "wheat"), 260: (f4, "carrot")}
    for t in range(420):
        if sim.t in plan:
            uid, crop = plan[sim.t]
            c.set_crop(uid, crop)
        c.tick()
    return c


def find_cut_road(sim, b):
    W, H = sim.w, sim.h
    f = sim.fountain
    seeds = []
    for xx in range(f.x, f.x + f.w):
        if f.y - 1 >= 0 and sim.road_at[(f.y - 1) * W + xx] >= 0:
            seeds.append((f.y - 1) * W + xx)
        if f.y + f.h < H and sim.road_at[(f.y + f.h) * W + xx] >= 0:
            seeds.append((f.y + f.h) * W + xx)
    for yy in range(f.y, f.y + f.h):
        if f.x - 1 >= 0 and sim.road_at[yy * W + f.x - 1] >= 0:
            seeds.append(yy * W + f.x - 1)
        if f.x + f.w < W and sim.road_at[yy * W + f.x + f.w] >= 0:
            seeds.append(yy * W + f.x + f.w)
    for road in [x for x in sim.buildings if x.is_road]:
        blocked = set(road.road_cells)
        root = set(i for i in seeds if i not in blocked and sim.road_at[i] >= 0)
        stack = list(root)
        while stack:
            i = stack.pop()
            x, y = i % W, i // W
            for j in ((i - 1 if x > 0 else -1), (i + 1 if x + 1 < W else -1),
                      (i - W if y > 0 else -1), (i + W if y + 1 < H else -1)):
                if j < 0 or j in root or j in blocked or sim.road_at[j] < 0:
                    continue
                root.add(j)
                stack.append(j)
        adj_root = False
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                for cx, cy in ((xx - 1, yy), (xx + 1, yy), (xx, yy - 1), (xx, yy + 1)):
                    if 0 <= cx < W and 0 <= cy < H:
                        i = cy * W + cx
                        if sim.road_at[i] >= 0 and i in root and (cx < b.x or cx >= b.x + b.w or cy < b.y or cy >= b.y + b.h):
                            adj_root = True
        if not adj_root:
            return road
    raise RuntimeError("no cut road found")


def road_disconnect_recover():
    c = Case("road_disconnect_recover", "road demolished disconnects shops then rebuilt", free_mode=True, funds=100000)
    sim = c.sim
    hut = place_best(c, "harbor_hut", "fountain")
    stall = place_best(c, "stall", "near", near("harbor_hut", 5))
    road = find_cut_road(sim, hut)
    rx, ry = road.x, road.y
    c.run(40)
    c.demolish(road.uid)
    c.run(1)
    if hut.accessible:
        raise RuntimeError("road_disconnect_recover: hut still accessible after demolish")
    c.run(29)
    c.place("road", rx, ry)
    c.run(1)
    if not hut.accessible:
        raise RuntimeError("road_disconnect_recover: hut not reconnectable")
    c.run(28)
    move_near_root(c, stall, 8)
    c.run(61)
    return c


def shortage_recover():
    c = Case("shortage_recover", "stock runs out, shortage after 20s, farm restores supply", free_mode=True,
             funds=100000, stock=0.3)
    sim = c.sim
    place_best(c, "stone_house", "fountain")
    place_best(c, "stone_house", "fountain")
    for t in range(160):
        if sim.t == 50:
            place_best(c, "farm", "fountain")
        c.tick()
    kinds = [e["kind"] for e in sim.events]
    active_any = any(b.shortage_active for b in sim.buildings)
    if kinds.count("shortage_start") != 2 or kinds.count("shortage_end") != 2 or sim.shortage_events != 2 or active_any:
        raise RuntimeError(f"shortage_recover: unexpected events {kinds} shortage_events={sim.shortage_events}")
    return c


def stockout_restock():
    c = Case("stockout_restock", "shop stockout, restock wait and restock_no_wait grocery", free_mode=True,
             funds=1000000, stock=0.3)
    sim = c.sim
    place_best(c, "harbor_hut", "fountain")
    place_best(c, "grocery", "near", near("harbor_hut", 6))
    place_best(c, "stall", "near", near("harbor_hut", 5))
    place_best(c, "farm", "fountain")
    c.run(140)
    if sim.stockout_events < 1 or sim.restock_events < 2:
        raise RuntimeError(f"stockout_restock: stockout={sim.stockout_events} restock={sim.restock_events}")
    return c


def build_move_demolish():
    c = Case("build_move_demolish", "same-tick build, move, demolish, road_path sequence", free_mode=True,
             funds=100000)
    sim = c.sim
    hut = place_best(c, "harbor_hut", "fountain")
    stall = place_best(c, "stall", "near", near("harbor_hut", 5))
    cabin = place_best(c, "garden_cabin", "fountain")
    sx, sy = stall.x, stall.y
    cabin2_spot = None
    for t in range(180):
        if sim.t == 10:
            move_near_root(c, stall, 10)
        elif sim.t == 11:
            c.move(stall.uid, sx, sy)
        elif sim.t == 15:
            c.demolish(cabin.uid)
            place_best(c, "garden_cabin", "fountain")
        elif sim.t == 20:
            road = road_uid_adjacent(sim, hut)
            rx, ry = road.x, road.y
            c.demolish(road.uid)
            c.place("road", rx, ry)
        elif sim.t == 30:
            parent = anchor_bfs(sim)
            anchors = sorted([a for a in parent if a != (22, 28)], key=lambda a: (abs(a[0] - 22) + abs(a[1] - 28), a))
            pair = None
            for a in anchors:
                for nb in ((a[0] + 2, a[1]), (a[0], a[1] + 2)):
                    if nb in parent and sim.can_place("road", a[0], a[1]) and sim.can_place("road", nb[0], nb[1]):
                        pair = [a, nb]
                        break
                if pair:
                    break
            if pair is None:
                raise RuntimeError("build_move_demolish: no road_path pair")
            c.road_path(pair)
        elif sim.t == 50:
            house = place_best(c, "stone_house", "fountain")
        elif sim.t == 70:
            house = find_building(sim, "stone_house")
            move_near_root(c, house, 10)
        c.tick()
    return c


def scenery_stack():
    c = Case("scenery_stack", "scenery decay curve, diversity, courtyard and cafe scenery bonus", free_mode=True,
             funds=1000000)
    place_best(c, "courtyard_house", "fountain")
    place_best(c, "cafe", "near", near("courtyard_house", 8))
    for _ in range(4):
        place_best(c, "big_tree", "near", near("courtyard_house", 6, road=False))
    place_best(c, "flowerbed", "near", near("courtyard_house", 6, road=False))
    place_best(c, "bench", "near", near("courtyard_house", 6, road=False))
    place_best(c, "lamp", "near", near("courtyard_house", 6, road=False))
    place_best(c, "harbor_hut", "fountain")
    place_best(c, "stall", "near", near("harbor_hut", 5))
    c.run(220)
    return c


def shop_competition():
    c = Case("shop_competition", "three shops compete for two residences via nearest-route ordering", free_mode=True,
             funds=1000000)
    place_best(c, "harbor_hut", "fountain")
    place_best(c, "harbor_hut", "near", near("harbor_hut", 6))
    place_best(c, "stall", "near", near("harbor_hut", 5))
    place_best(c, "stall", "near", near("harbor_hut", 5))
    place_best(c, "grocery", "near", near("harbor_hut", 6))
    c.run(180)
    return c


def coastal_shallow_fishery():
    c = Case("coastal_shallow_fishery", "coastal, shallow-water and fishery buildings together", free_mode=True,
             funds=1000000)
    place_best(c, "harbor_hut", "coast")
    place_best(c, "stilt_house", "shallow")
    place_best(c, "villa", "coast")
    place_best(c, "big_tree", "near", near("villa", 10, road=False))
    place_best(c, "flowerbed", "near", near("villa", 10, road=False))
    place_best(c, "bench", "near", near("villa", 10, road=False))
    place_best(c, "lamp", "near", near("villa", 10, road=False))
    place_best(c, "fishery", "fishery", {"road": False})
    place_best(c, "fish_shop", "near", near("fishery", 10))
    place_best(c, "coastal_restaurant", "coast")
    place_best(c, "harbor_hut", "near", near("coastal_restaurant", 8))
    c.run(260)
    return c


def build_specials():
    return [opening_sample(), crops_4(), road_disconnect_recover(), shortage_recover(), stockout_restock(),
            build_move_demolish(), scenery_stack(), shop_competition(), coastal_shallow_fishery()]
