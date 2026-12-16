# -*- coding: utf-8 -*-
"""R59 布局生成：16 栋图鉴双朝向、住宅区/沿街/密集/花园/商住、60 栋前后对照、100 栋小镇、20 组随机、单栋与边界测试。"""
import json
import math
import random
import shutil
from collections import Counter

import config as C
import layoutlib as L
from zoning import get_zoning

Z = get_zoning()
R58_TREES = ["r58_tree_round_2x2", "r58_tree_lemon_2x2", "r58_tree_jacaranda_2x2",
             "r58_tree_cypress_1x1", "r58_tree_palm_2x2", "r58_tree_pink_2x2",
             "r58_tree_oak_3x3", "r58_tree_maple_1x1"]
R59_TAGS = [C.ASSETS[k]["tag"] for k in sorted(C.ASSETS)]
R60_REFS = ["r60_town_60_buildings", "ref_r58_town60_rev", "ref_r58_edge_snug",
            "ref_r56_random5602_illegal", "ref_r56_town60_illegal", "ref_r56_random5605"]


def road_rows(b, y0s, x0, x1):
    for y in y0s:
        for x in range(x0, x1 + 1, 2):
            b.add_road(x, y)


def road_cols(b, xs, y0, y1):
    for x in xs:
        for y in range(y0, y1 + 1, 2):
            b.add_road(x, y)


def finish(b, name, notes=""):
    data = {"version": 1, "buildings": b.items}
    a = L.audit(data, Z)
    L.save_layout(C.LAYOUTS / (name + ".json"), b.items)
    c = L.counts(data)
    return {"name": name, "counts": c, "violations": a["violationCount"], "badCells": a["badCellCount"],
            "violationSample": a["violations"][:4], "notes": notes}


def add_road_cells(b, items=None):
    s = set()
    for it in (items if items is not None else b.items):
        if it["buildingName"] == "Road_01":
            w, h = L.size_of("Road_01")
            for dx in range(w):
                for dy in range(h):
                    s.add((it["gridX"] + dx, it["gridY"] + dy))
    return s


def place_adjacent(b, tg, road_cells, region=(2, 6, 82, 94), center=None):
    """找贴着道路入口一侧、不重叠的落点；返回 True/False。"""
    if center is None:
        center = ((region[0] + region[2]) * 0.5, (region[1] + region[3]) * 0.5)
    best = None
    for o in (0, 1):
        w, h = L.size_of(tg, o)
        want_right = ((o == 0) == L.R59_SRC_RIGHT[tg])
        origins = set()
        if want_right:
            for rx, ry in road_cells:
                y = ry + 1
                if y < region[1] or y + h > region[3]:
                    continue
                for dx in range(w):
                    x = rx - dx
                    if region[0] <= x and x + w <= region[2] and b.free(x, y, w, h):
                        origins.add((x, y))
        else:
            for rx, ry in road_cells:
                x = rx + 1
                if x < region[0] or x + w > region[2]:
                    continue
                for dy in range(h):
                    y = ry - dy
                    if region[1] <= y and y + h <= region[3] and b.free(x, y, w, h):
                        origins.add((x, y))
        for x, y in origins:
            if want_right:
                front = sum(1 for dx in range(w) if (x + dx, y - 1) in road_cells)
            else:
                front = sum(1 for dy in range(h) if (x - 1, y + dy) in road_cells)
            dist = abs(x + w * 0.5 - center[0]) + abs(y + h * 0.5 - center[1])
            score = (front, -dist, -y, -x)
            if best is None or score > best[0]:
                best = (score, x, y, o)
    if best is not None and best[0][0] > 0:
        _, x, y, o = best
        st = L.best_r59_state(tg, x, y, road_cells)
        if b.add(tg, x, y, st):
            return True
    # 退化：区域扫描找最靠路的空位
    cands = []
    for x in range(region[0], region[2]):
        for y in range(region[1], region[3]):
            for o in (0, 1):
                w, h = L.size_of(tg, o)
                if x + w > region[2] or y + h > region[3] or not b.free(x, y, w, h):
                    continue
                adj = sum(1 for dx in range(w) if (x + dx, y - 1) in road_cells) + \
                      sum(1 for dy in range(h) if (x - 1, y + dy) in road_cells) + \
                      sum(1 for dx in range(w) if (x + dx, y + h) in road_cells) + \
                      sum(1 for dy in range(h) if (x + w, y + dy) in road_cells)
                cands.append((adj, -abs(x + w * 0.5 - center[0]) - abs(y + h * 0.5 - center[1]), x, y, o))
    if not cands:
        return False
    cands.sort(reverse=True)
    _, _, x, y, o = cands[0]
    st = L.best_r59_state(tg, x, y, road_cells)
    if L.size_of(tg, st) != L.size_of(tg, o):
        st = o
    return b.add(tg, x, y, st)


def place_free(b, tg, region=(4, 8, 80, 92), center=None, gap=0):
    if center is None:
        center = ((region[0] + region[2]) * 0.5, (region[1] + region[3]) * 0.5)
    cands = []
    for x in range(region[0], region[2]):
        for y in range(region[1], region[3]):
            w, h = L.size_of(tg, 0)
            if x + w > region[2] or y + h > region[3] or not b.free(x, y, w, h):
                continue
            if gap:
                ok = True
                for gx in range(x - gap, x + w + gap):
                    for gy in range(y - gap, y + h + gap):
                        if (gx, gy) in b.occ or not Z.cell_ok(gx, gy):
                            ok = False; break
                    if not ok:
                        break
                if not ok:
                    continue
            d = abs(x - center[0]) + abs(y - center[1])
            cands.append((d, x, y))
    if not cands:
        return False
    cands.sort()
    _, x, y = cands[0]
    return b.add(tg, x, y, 0)


def place_trees(b, road_cells, n, region=(4, 8, 80, 92), gap=1):
    placed = 0
    used = []
    cands = []
    for x in range(region[0], region[2]):
        for y in range(region[1], region[3]):
            if not Z.cell_ok(x, y):
                continue
            if road_cells:
                d = min(abs(x - rx) + abs(y - ry) for rx, ry in road_cells)
            else:
                d = 50
            if 1 <= d <= 14:
                cands.append((d, x, y))
    cands.sort()
    for _, x, y in cands:
        if placed >= n:
            break
        t = R58_TREES[placed % len(R58_TREES)]
        w, h = L.size_of(t)
        if b.free(x, y, w, h) and all(math.hypot(x - ux, y - uy) >= 4 for ux, uy in used):
            if b.add(t, x, y, 0):
                used.append((x, y))
                placed += 1
    return placed


def lay_gallery(state):
    b = L.Builder(Z)
    # 4×4 紧凑陈列，同尺度取景；槽位 8×8，间距 2
    x0, y0, slot, gap = 20, 30, 8, 2
    for i, tg in enumerate(R59_TAGS):
        col, row = i % 4, i // 4
        w, h = L.size_of(tg, state)
        sx = x0 + col * (slot + gap) + (slot - w) // 2
        sy = y0 + row * (slot + gap) + (slot - h) // 2
        ok = b.add(tg, sx, sy, state)
        if not ok:
            print("gallery fail", tg, state, sx, sy)
    return b


def lay_residential(z):
    b = L.Builder(z)
    road_rows(b, [24, 26, 48, 50, 72, 74], 8, 68)
    road_cols(b, [28, 30, 52, 54], 24, 74)
    rc = add_road_cells(b)
    tags = R59_TAGS + [R59_TAGS[i % 16] for i in range(24)]
    placed = 0
    for i, tg in enumerate(tags):
        if placed >= 40:
            break
        if place_adjacent(b, tg, rc, region=(4, 10, 80, 88)):
            placed += 1
    place_trees(b, rc, 14, region=(4, 10, 80, 88))
    for i in range(10):
        place_free(b, "r55_lamp_1x1", region=(4, 10, 80, 88), center=(10 + i * 0.1, 45))
    return b


def lay_street(z):
    b = L.Builder(z)
    road_rows(b, [44, 46], 8, 72)
    road_cols(b, [38, 40], 20, 70)
    rc = add_road_cells(b)
    placed = 0
    for i, tg in enumerate(R59_TAGS + R59_TAGS[:6]):
        if place_adjacent(b, tg, rc, region=(4, 10, 80, 88), center=(40, 45)):
            placed += 1
    place_trees(b, rc, 10, region=(4, 10, 80, 88))
    for i in range(12):
        place_free(b, "r55_lamp_1x1", region=(4, 10, 80, 88), center=(10 + i * 4, 50))
    return b


def shelf_pack(b, rect, tags):
    x0, y0, x1, y1 = rect
    x, y, row_h = x0, y0, 0
    placed = []
    for tg in tags:
        w, h = L.size_of(tg, 0)
        while y + h <= y1:
            if x + w <= x1 and b.free(x, y, w, h):
                if b.add(tg, x, y, 0):
                    placed.append((tg, x, y))
                    x += w
                    row_h = max(row_h, h)
                    break
            x += 1
            if x + w > x1:
                x = x0; y += max(1, row_h); row_h = 0
        else:
            continue
    return placed


def lay_dense(z):
    b = L.Builder(z)
    road_rows(b, [34], 8, 62)
    road_rows(b, [64], 8, 46)
    rc = add_road_cells(b)
    # 紧贴道路的零间距排布 + 后排
    shelf_pack(b, (8, 28, 64, 34), [R59_TAGS[0], R59_TAGS[1], R59_TAGS[2], R59_TAGS[3], R59_TAGS[6],
                                     R59_TAGS[10], R59_TAGS[11], R59_TAGS[9], R59_TAGS[4]])
    shelf_pack(b, (8, 20, 56, 26), [R59_TAGS[i % 12] for i in range(14)])
    shelf_pack(b, (8, 36, 64, 48), [R59_TAGS[5], R59_TAGS[7], R59_TAGS[8], R59_TAGS[12],
                                     R59_TAGS[0], R59_TAGS[1], R59_TAGS[2], R59_TAGS[3], R59_TAGS[6], R59_TAGS[10]])
    shelf_pack(b, (8, 48, 64, 60), [R59_TAGS[i % 12] for i in range(14)])
    shelf_pack(b, (8, 66, 50, 82), [R59_TAGS[13], R59_TAGS[14], R59_TAGS[15], R59_TAGS[12],
                                     R59_TAGS[4], R59_TAGS[5], R59_TAGS[7], R59_TAGS[8], R59_TAGS[9]])
    # 连续路灯（不强制间距）
    for x in range(10, 26):
        if Z.cell_ok(x, 63):
            b.add("r55_lamp_1x1", x, 63, 0)
    for x in range(10, 22):
        if Z.cell_ok(x, 33) and (x, 33) not in b.occ:
            b.add("r55_lamp_1x1", x, 33, 0)
    return b


def lay_garden(z):
    b = L.Builder(z)
    road_rows(b, [42, 44], 8, 72)
    road_cols(b, [40, 42], 16, 74)
    rc = add_road_cells(b)
    tags = ["13", "14", "15", "16", "05", "06", "08", "07", "12", "11", "03", "04",
            "01", "02", "09", "10", "13", "14", "15", "16", "05", "06", "08", "07", "12", "11"]
    tags = tags[:20]
    for k in tags:
        place_adjacent(b, C.ASSETS[k]["tag"], rc, region=(4, 10, 80, 88), center=(40, 45))
    place_trees(b, rc, 18, region=(4, 10, 80, 88))
    for i in range(8):
        place_free(b, "r55_lamp_1x1", region=(4, 10, 80, 88), center=(12 + i * 7, 46))
    # 花园小喷泉（Decoration_02 运行时替换为 r55_fountain_8x8）
    place_free(b, "Decoration_02", region=(4, 10, 80, 88), center=(40, 54))
    return b


def lay_mixed(z):
    b = L.Builder(z)
    road_rows(b, [36, 38], 8, 72)
    road_rows(b, [62, 64], 8, 72)
    road_cols(b, [38, 40], 36, 64)
    rc = add_road_cells(b)
    shop_tags = L.R60_SHOP_TAGS + L.R56_SHOPS
    for i, t in enumerate(shop_tags):
        want_right = (i % 2 == 0)
        # 沿两条主街两侧摆商铺，使用朝向对应路面
        placed = False
        for o in (0, 1):
            w, h = L.size_of(t, 0)
            if want_right == L.R60_SRC_RIGHT.get(t, L.R56_SRC_RIGHT.get(t, True)):
                st = L.state_r60(t, want_right) if t in L.R60_TAGS else L.state_r56(t, want_right, i % 3)
            else:
                st = L.state_r60(t, want_right) if t in L.R60_TAGS else L.state_r56(t, want_right, i % 3)
            for y0 in (40, 66):
                for x in range(8, 70):
                    if b.free(x, y0, w, h) and sum(1 for dx in range(w) if (x + dx, y0 - 1) in rc) >= max(1, w // 2):
                        if b.add(t, x, y0, st):
                            placed = True; break
                if placed: break
            if placed: break
        if not placed:
            for y0 in (30, 52):
                for x in range(8, 70):
                    if b.free(x, y0, w, h) and sum(1 for dx in range(w) if (x + dx, y0 + h) in rc) >= 1:
                        if b.add(t, x, y0, L.state_r60(t, False) if t in L.R60_TAGS else L.state_r56(t, False, i % 3)):
                            placed = True; break
                if placed: break
    for i, t in enumerate(L.R60_STALL_TAGS):
        w, h = L.size_of(t)
        done = False
        for rx, ry in sorted(rc):
            for x, y in ((rx, ry + 1), (rx + 1, ry - h), (rx - w, ry + 1), (rx + 1, ry)):
                if 4 <= x and x + w <= 80 and 10 <= y and y + h <= 88 and b.free(x, y, w, h):
                    if b.add(t, x, y, L.state_r60(t, i % 2 == 0)):
                        done = True; break
            if done: break
    for tg in R59_TAGS + R59_TAGS[:4]:
        place_adjacent(b, tg, rc, region=(4, 10, 80, 88), center=(40, 50))
    place_trees(b, rc, 12, region=(4, 10, 80, 88))
    return b


def lay_town100(z):
    b = L.Builder(z)
    for y in (20, 36, 52, 68):
        road_rows(b, [y], 6, 72)
    for x in (24, 46, 66):
        road_cols(b, [x], 20, 70)
    rc = add_road_cells(b)
    center = (40, 46)
    # 22 个商铺/摊位
    for i, t in enumerate(L.R60_SHOP_TAGS + L.R56_SHOPS + L.R60_STALL_TAGS):
        ok = False
        for attempt in range(2):
            want_right = True if attempt == 0 else False
            st = L.state_r60(t, want_right) if t in L.R60_TAGS else L.state_r56(t, want_right, i % 3)
            w, h = L.size_of(t, 0)
            best = None
            for rx, ry in rc:
                if want_right:
                    y = ry + 1
                    for dx in range(w):
                        x = rx - dx
                        if 4 <= x and x + w <= 78 and 8 <= y and y + h <= 90 and b.free(x, y, w, h):
                            front = sum(1 for d2 in range(w) if (x + d2, y - 1) in rc)
                            if front > 0:
                                sc = (front, -abs(x - 40) - abs(y - 46))
                                if best is None or sc > best[0]: best = (sc, x, y)
                else:
                    x = rx + 1
                    for dy in range(h):
                        y = ry - dy
                        if 4 <= x and x + w <= 78 and 8 <= y and y + h <= 90 and b.free(x, y, w, h):
                            front = sum(1 for d2 in range(h) if (x - 1, y + d2) in rc)
                            if front > 0:
                                sc = (front, -abs(x - 40) - abs(y - 46))
                                if best is None or sc > best[0]: best = (sc, x, y)
            if best and b.add(t, best[1], best[2], st):
                ok = True; break
        if not ok:
            place_adjacent(b, t, rc, region=(4, 8, 78, 90), center=center)
    # 78 栋住宅：16 款均衡分布
    counts = {}
    for k in sorted(C.ASSETS):
        if k in ("13", "14", "15", "16", "05", "06", "08", "09", "10"):
            counts[k] = 4
        else:
            counts[k] = 6
    order = []
    keys_sorted = sorted(counts, key=lambda k: -(C.ASSETS[k]["cells"][0] * C.ASSETS[k]["cells"][1]))
    rem = dict(counts)
    while sum(rem.values()) > 0:
        for k in keys_sorted:
            if rem[k] > 0:
                order.append(C.ASSETS[k]["tag"]); rem[k] -= 1
    for tg in order:
        if not place_adjacent(b, tg, rc, region=(0, 5, 83, 98), center=center):
            if not place_free(b, tg, region=(0, 5, 83, 98), center=center):
                if not place_free(b, tg, region=(0, 5, 83, 98), center=(40, 30), gap=0):
                    print("town100 fail", tg)
    place_trees(b, rc, 22, region=(0, 5, 83, 98))
    for i in range(20):
        place_free(b, "r55_lamp_1x1", region=(0, 5, 83, 98), center=(12 + (i % 10) * 5, 22 + (i // 10) * 16))
    return b


def lay_town60_after(src_path):
    src = L.load_layout(src_path)["buildings"]
    b = L.Builder(Z)
    old = []
    for it in src:
        if L.classify(it["buildingName"]) == "houses":
            old.append((it["gridX"], it["gridY"], it["buildingName"]))
        else:
            b.add(it["buildingName"], it["gridX"], it["gridY"], it.get("rotation", 0))
    road = b.road_cells()
    old_cells = set()
    for ox, oy, _ in old:
        for dx in range(6):
            for dy in range(6):
                old_cells.add((ox + dx, oy + dy))

    def overlap_slots(x, y, w, h):
        return sum(max(0, min(x + w, ox + 6) - max(x, ox)) * max(0, min(y + h, oy + 6) - max(y, oy)) for ox, oy, _ in old)

    def road_adj(x, y, w, h):
        return sum(1 for dx in range(w) if (x + dx, y - 1) in road) + sum(1 for dy in range(h) if (x - 1, y + dy) in road)

    # 13/14/15/16 超出原 6×6 地块，在原址附近扩占相邻空地
    placed_meta = []
    for k in ("16", "15", "14", "13"):
        a = C.ASSETS[k]; tg = a["tag"]; size = a["cells"]
        cands = []
        for x in range(2, 78 - size[0] + 1):
            for y in range(8, 90 - size[1] + 1):
                if not b.free(x, y, *size):
                    continue
                ov = overlap_slots(x, y, *size)
                if ov <= 0:
                    continue
                adj = road_adj(x, y, *size)
                dmin = min(abs(x - ox) + abs(y - oy) for ox, oy, _ in old)
                cands.append((ov * 2 + min(adj, 8) - dmin * 0.5, x, y))
        cands.sort(reverse=True)
        _, x, y = cands[0]
        st = L.best_r59_state(tg, x, y, road)
        b.add(tg, x, y, st)
        placed_meta.append({"key": k, "tag": tg, "x": x, "y": y, "state": st, "size": list(size),
                            "reason": "原 6×6 地块扩占相邻空地"})
    base = ["01", "02", "03", "04", "05", "06", "07", "08", "09", "10", "11", "12"]
    counts = {k: 3 for k in base}
    counts["01"] = 2; counts["02"] = 2  # 合计 34
    queue = []
    for k in sorted(base, key=lambda k: -(C.ASSETS[k]["cells"][0] * C.ASSETS[k]["cells"][1])):
        queue += [k] * counts[k]
    for k in queue:
        a = C.ASSETS[k]; tg = a["tag"]
        cands = []
        for x in range(0, 72):
            for y in range(8, 88):
                for o in (0, 1):
                    w, h = L.size_of(tg, o)
                    if x + w > C.GRID_W or y + h > C.GRID_H:
                        continue
                    cells = [(x + dx, y + dy) for dx in range(w) for dy in range(h)]
                    if not all(Z.cell_ok(cx, cy) and (cx, cy) not in b.occ for cx, cy in cells):
                        continue
                    if any(c not in old_cells for c in cells):
                        continue
                    is_origin = 1 if any(x == ox and y == oy for ox, oy, _ in old) else 0
                    adj = road_adj(x, y, w, h)
                    cands.append((is_origin * 100 + len(cells) * 2 + min(adj, 5) * 3, x, y, o))
        if not cands:
            print("town60 small no cand", k, tg); continue
        cands.sort(reverse=True)
        _, x, y, o = cands[0]
        st = L.best_r59_state(tg, x, y, road)
        w2, h2 = L.size_of(tg, st)
        cells2 = [(x + dx, y + dy) for dx in range(w2) for dy in range(h2)]
        if not all(Z.cell_ok(cx, cy) and (cx, cy) not in b.occ for cx, cy in cells2):
            st = o
        b.add(tg, x, y, st)
        placed_meta.append({"key": k, "tag": tg, "x": x, "y": y, "state": st, "size": list(L.size_of(tg, st))})
    # 替换记录
    new_houses = [it for it in b.items if it["buildingName"].startswith("r59_")]
    slot_log = []
    for ox, oy, old_name in old:
        ov = []
        for it in new_houses:
            w, h = L.size_of(it["buildingName"], it.get("rotation", 0))
            a = max(0, min(ox + 6, it["gridX"] + w) - max(ox, it["gridX"]))
            b2 = max(0, min(oy + 6, it["gridY"] + h) - max(oy, it["gridY"]))
            if a * b2 > 0:
                status = "原位同占地" if (it["gridX"] == ox and it["gridY"] == oy and w == 6 and h == 6) else \
                         "原址内嵌" if (it["gridX"] == ox and it["gridY"] == oy and w <= 6 and h <= 6) else \
                         "原址扩占" if w > 6 or h > 6 else "同地块错位"
                ov.append({"tag": it["buildingName"], "x": it["gridX"], "y": it["gridY"], "size": [w, h], "status": status})
        slot_log.append({"oldX": ox, "oldY": oy, "oldName": old_name, "new": ov})
    meta = {"oldHouseCount": len(old), "newHouseCount": len(new_houses),
            "oldSlots": [[ox, oy] for ox, oy, _ in old], "large": [m for m in placed_meta if m["key"] in ("13", "14", "15", "16")],
            "slots": slot_log, "fixedKept": len(src) - len(old),
            "notes": "道路/商铺/摊位/树木/相机基准完全沿用 R60；38 栋旧住宅原位替换为 16 款 R59 住宅；13/14/15/16 超出原 6×6 地块，在原址扩占相邻空地"}
    (C.EVAL / "town60_substitution.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    return b


def random_roads(b, rng):
    mode = rng.choice(["grid", "T", "L", "grid"])
    hy = rng.choice([36, 40, 44, 48, 52])
    hy2 = hy + rng.choice([18, 20, 22])
    hx0 = rng.choice([18, 22, 26])
    hx1 = rng.choice([52, 56, 60])
    road_rows(b, [hy, hy + 2] if rng.random() < 0.6 else [hy], hx0, hx1)
    if mode in ("grid", "T") and hy2 < 72:
        road_rows(b, [hy2, hy2 + 2] if rng.random() < 0.5 else [hy2], hx0, hx1)
    vx = rng.choice([34, 40, 46, 52, 58])
    vy0 = max(14, hy - rng.choice([10, 12, 14]))
    vy1 = min(80, (hy2 if mode in ("grid", "T") and hy2 < 72 else hy) + 4)
    road_cols(b, [vx, vx + 2] if rng.random() < 0.5 else [vx], vy0, vy1)
    return hy, vx


def random_place_along_road(b, nm, rc, rng):
    w0, h0 = L.size_of(nm, 0)
    cands = []
    if nm in R59_TAGS:
        for o in (0, 1):
            w, h = L.size_of(nm, o)
            want_right = ((o == 0) == L.R59_SRC_RIGHT[nm])
            for rx, ry in rc:
                if want_right:
                    y = ry + 1
                    for dx in range(w):
                        x = rx - dx
                        if 4 <= x and x + w <= 80 and 8 <= y and y + h <= 90 and b.free(x, y, w, h):
                            front = sum(1 for k in range(w) if (x + k, y - 1) in rc)
                            if front > 0:
                                cands.append((x, y, o, front))
                else:
                    x = rx + 1
                    for dy in range(h):
                        y = ry - dy
                        if 4 <= x and x + w <= 80 and 8 <= y and y + h <= 90 and b.free(x, y, w, h):
                            front = sum(1 for k in range(h) if (x - 1, y + k) in rc)
                            if front > 0:
                                cands.append((x, y, o, front))
        if not cands:
            return False
        x, y, o, _ = rng.choice(cands)
        st = L.best_r59_state(nm, x, y, rc)
        if L.size_of(nm, st) != L.size_of(nm, o):
            st = o
        return b.add(nm, x, y, st)
    want_right = rng.random() < 0.5
    st = L.state_r60(nm, want_right) if nm in L.R60_TAGS else L.state_r56(nm, want_right, rng.randrange(3))
    for rx, ry in rc:
        if want_right:
            y = ry + 1
            for dx in range(w0):
                x = rx - dx
                if 4 <= x and x + w0 <= 80 and 8 <= y and y + h0 <= 90 and b.free(x, y, w0, h0):
                    if sum(1 for k in range(w0) if (x + k, y - 1) in rc) > 0:
                        cands.append((x, y, 0, 1))
        else:
            x = rx + 1
            for dy in range(h0):
                y = ry - dy
                if 4 <= x and x + w0 <= 80 and 8 <= y and y + h0 <= 90 and b.free(x, y, w0, h0):
                    if sum(1 for k in range(h0) if (x - 1, y + k) in rc) > 0:
                        cands.append((x, y, 0, 1))
    if not cands:
        return False
    x, y, _, _ = rng.choice(cands)
    return b.add(nm, x, y, st)


def lay_random(seed, z):
    rng = random.Random(seed)
    b = L.Builder(z)
    random_roads(b, rng)
    rc = add_road_cells(b)
    pool = L.R60_SHOP_TAGS * 2 + L.R60_STALL_TAGS + L.R56_SHOPS + R59_TAGS * 5
    target = rng.randint(24, 38)
    free_quota = max(2, target // 6)
    free_placed = 0
    placed_names = []
    attempts = 0
    for _ in range(2000):
        if len(placed_names) >= target:
            break
        attempts += 1
        nm = rng.choice(pool)
        is_free = free_placed < free_quota and rng.random() < 0.3
        if is_free:
            w, h = L.size_of(nm, 0)
            x = rng.randint(6, 78 - w)
            y = rng.randint(8, 88 - h)
            ok = b.free(x, y, w, h)
            rot = 0
            if ok:
                if nm in L.R60_TAGS:
                    rot = L.state_r60(nm, rng.random() < 0.5)
                elif nm in L.R56_SHOPS:
                    rot = L.state_r56(nm, rng.random() < 0.5, rng.randrange(3))
                elif nm in R59_TAGS:
                    rot = L.best_r59_state(nm, x, y, rc)
            if ok and b.add(nm, x, y, rot):
                placed_names.append(nm)
                free_placed += 1
        else:
            if random_place_along_road(b, nm, rc, rng):
                placed_names.append(nm)
    tree_pool = R58_TREES * 2 + ["r55_tree_orange_2x2", "r55_tree_broadleaf_2x2",
                                  "r55_bush_a_1x1", "r55_bush_b_1x1", "r55_bush_c_1x1"]
    for _ in range(rng.randint(10, 22)):
        nm = rng.choice(tree_pool)
        w, h = L.size_of(nm)
        x = rng.randint(6, 80 - w); y = rng.randint(8, 90 - h)
        if b.free(x, y, w, h):
            b.add(nm, x, y, rng.randrange(3) if nm.startswith("r55_tree") or nm.startswith("r55_bush") else 0)
    return b, {"seed": seed, "attempts": attempts, "placed": len(placed_names), "freePlaced": free_placed}


def lay_edge_valid(z=None):
    b = L.Builder(Z)
    # 东岸边界：贴着可建边缘（东侧紧邻不可建）摆放 R59 住宅
    tags = [C.ASSETS[k]["tag"] for k in ["14", "15", "16", "13", "05", "06", "07", "12", "01", "02"]]
    placed = []
    for tg in tags:
        if len(placed) >= 6:
            break
        w, h = L.size_of(tg, 0)
        best = None
        for y in range(90, 8, -1):
            if y + h > C.GRID_H:
                continue
            # 找该 y 带最东侧可放位置
            for x in range(C.GRID_W - w, -1, -1):
                if not b.free(x, y, w, h):
                    continue
                east_blocked = any(not Z.cell_ok(x + w + d, y + dy) or x + w + d >= C.GRID_W
                                   for dy in range(h) for d in range(1, 3))
                if east_blocked:
                    best = (x, y)
                    break
            if best:
                break
        if best:
            x, y = best
            if b.add(tg, x, y, L.best_r59_state(tg, x, y, set())):
                placed.append((tg, x, y))
    return b


def main():
    out = {}
    # 参考布局已复制
    for name in R60_REFS:
        p = C.LAYOUTS / (name + ".json")
        if p.exists():
            data = L.load_layout(p)
            a = L.audit(data, Z)
            out[name] = {"counts": L.counts(data), "violations": a["violationCount"], "badCells": a["badCellCount"], "ref": True}
    jobs = [
        ("gallery_16_o0", lambda z: lay_gallery(0)),
        ("gallery_16_o1", lambda z: lay_gallery(1)),
        ("residential_district", lay_residential),
        ("street_side", lay_street),
        ("dense_residential", lay_dense),
        ("garden_district", lay_garden),
        ("mixed_commercial", lay_mixed),
        ("town_100", lay_town100),
        ("edge_east_valid", lay_edge_valid),
    ]
    for name, fn in jobs:
        b = fn(Z)
        r = finish(b, name)
        out[name] = r
        print(f"{name:20s} counts={r['counts']} vio={r['violations']} bad={r['badCells']} {r['violationSample']}", flush=True)
    # 60 栋旧布局与替换后
    orig = C.LAYOUTS / "r60_town_60_buildings.json"
    shutil.copyfile(orig, C.LAYOUTS / "town_60_before.json")
    d0 = L.load_layout(C.LAYOUTS / "town_60_before.json")
    out["town_60_before"] = {"counts": L.counts(d0), "violations": L.audit(d0, Z)["violationCount"]}
    b = lay_town60_after(orig)
    r = finish(b, "town_60_after")
    out["town_60_after"] = r
    print(f"{'town_60_after':20s} counts={r['counts']} vio={r['violations']} bad={r['badCells']} {r['violationSample']}", flush=True)
    # 20 组随机种子
    seeds = {}
    for i in range(20):
        seed = 5601 + i
        b, meta = lay_random(seed, Z)
        r = finish(b, f"random_{seed}")
        r["meta"] = meta
        out[f"random_{seed}"] = r
        seeds[str(seed)] = {"counts": r["counts"], "violations": r["violations"], "meta": meta}
        print(f"random_{seed} counts={r['counts']} vio={r['violations']} bad={r['badCells']}", flush=True)
    # 单栋双朝向
    for key in sorted(C.ASSETS):
        a = C.ASSETS[key]
        for st in (0, 1):
            sb = L.Builder(Z)
            w, h = L.size_of(a["tag"], st)
            ok = sb.add(a["tag"], 36, 40, st)
            r = finish(sb, f"single_{key}_o{st}", "单项同尺度图鉴")
            out[f"single_{key}_o{st}"] = r
            if not ok:
                print("single fail", a["tag"], st)
    (C.EVAL / "layout_summary.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print("done", len(out))


if __name__ == "__main__":
    main()
