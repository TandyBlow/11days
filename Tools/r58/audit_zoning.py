# -*- coding: utf-8 -*-
"""新旧分区对比：格数、增减原因、4x4/6x6/8x8 放置位置数、差异图。"""
import json

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from config import PLATE, PREVIEW, EVAL, GRID_W, GRID_H, cell_corner_world, world_to_small, PLATE_PX, SMALL_SCALE
from zoning import Zoning, point_in_poly, get_zoning, cell_quad, seg_intersect
from legacy import load_legacy_polygon, old_mask


def cell_hits_poly(x, y, poly):
    q = cell_quad(x, y)
    for p in q:
        if point_in_poly(p[0], p[1], poly):
            return True
    for p in poly:
        if point_in_poly(p[0], p[1], q):
            return True
    n = len(poly)
    for i in range(n):
        a = poly[i]
        b = poly[(i + 1) % n]
        for k in range(4):
            if seg_intersect(a, b, q[k], q[(k + 1) % 4]):
                return True
    return False


def classify_removed(z, poly, draft_zones, wx, wy, partial, x, y):
    if partial:
        return "flat_grass_partial"
    for name, pts in draft_zones:
        if point_in_poly(wx, wy, pts):
            return name
    return "other_outside"


def placement_count(mask, w, h):
    n = 0
    for x in range(GRID_W - w + 1):
        for y in range(GRID_H - h + 1):
            ok = True
            for dx in range(w):
                for dy in range(h):
                    if not mask[x + dx][y + dy]:
                        ok = False
                        break
                if not ok:
                    break
            if ok:
                n += 1
    return n


def main():
    z = get_zoning()
    old_poly = load_legacy_polygon()
    old = old_mask(old_poly)
    new = z.valid_mask()
    old_n = sum(sum(1 for v in col if v) for col in old)
    new_n = sum(sum(1 for v in col if v) for col in new)
    added = [(x, y) for x in range(GRID_W) for y in range(GRID_H) if new[x][y] and not old[x][y]]
    removed = [(x, y) for x in range(GRID_W) for y in range(GRID_H) if old[x][y] and not new[x][y]]

    draft_zones = [(dz["display"], dz["points"]) for dz in z.zones if dz["kind"] == "label" and dz["name"] != "draft_flat_candidate"]
    reasons_removed = {}
    for x, y in removed:
        cs = [cell_corner_world(x + dx, y + dy) for dx, dy in ((0, 0), (1, 0), (1, 1), (0, 1))]
        wx = sum(c[0] for c in cs) / 4.0
        wy = sum(c[1] for c in cs) / 4.0
        r = classify_removed(z, old_poly, draft_zones, wx, wy, cell_hits_poly(x, y, z.flat), x, y)
        reasons_removed[r] = reasons_removed.get(r, 0) + 1
    # added cells: octant relative to grass centroid
    cx = sum(p[0] for p in z.flat) / len(z.flat)
    cy = sum(p[1] for p in z.flat) / len(z.flat)
    reasons_added = {}
    for x, y in added:
        cs = [cell_corner_world(x + dx, y + dy) for dx, dy in ((0, 0), (1, 0), (1, 1), (0, 1))]
        wx = sum(c[0] for c in cs) / 4.0
        wy = sum(c[1] for c in cs) / 4.0
        ang = np.degrees(np.arctan2(wy - cy, wx - cx))
        octant = ["E", "NE", "N", "NW", "W", "SW", "S", "SE"][int(((ang + 22.5) % 360) // 45)]
        reasons_added[octant] = reasons_added.get(octant, 0) + 1

    counts = {}
    for size in (1, 2, 4, 6, 8):
        counts[str(size)] = {"old": placement_count(old, size, size), "new": placement_count(new, size, size)}

    from zoning import cell_in_poly
    old_full_n = sum(1 for x in range(GRID_W) for y in range(GRID_H) if cell_in_poly(x, y, old_poly))
    rep = {
        "old_polygon_vertices": len(old_poly),
        "old_polygon_fullcell_equivalent": old_full_n,
        "new_polygon_vertices": len(z.flat),
        "old_buildable_center": old_n,
        "new_buildable_fullcell": new_n,
        "added": len(added),
        "removed": len(removed),
        "added_reasons": reasons_added,
        "removed_reasons": reasons_removed,
        "placements": counts,
        "area_old_polygon_world2": round(abs(sum(old_poly[i][0] * old_poly[(i + 1) % len(old_poly)][1] - old_poly[(i + 1) % len(old_poly)][0] * old_poly[i][1] for i in range(len(old_poly))) / 2), 2),
        "area_new_polygon_world2": round(abs(sum(z.flat[i][0] * z.flat[(i + 1) % len(z.flat)][1] - z.flat[(i + 1) % len(z.flat)][0] * z.flat[i][1] for i in range(len(z.flat))) / 2), 2),
    }
    (EVAL / "zoning_diff.json").write_text(json.dumps(rep, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(rep, ensure_ascii=False, indent=1))

    # 差异图 (2738x2370 底图)
    pw, ph = PLATE_PX
    scale = 0.5
    plate = Image.open(PLATE).convert("RGB").resize((int(pw * scale), int(ph * scale)), Image.LANCZOS)
    d = ImageDraw.Draw(plate, "RGBA")
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)

    def w2i(wx, wy):
        px, py = world_to_small(wx, wy)
        return px * (1369 / 1369) * 4 * scale, py * 4 * scale

    # 旧多边形黄色
    d.line([w2i(x, y) for x, y in old_poly] + [w2i(*old_poly[0])], fill=(255, 210, 0, 255), width=4)
    # 新多边形蓝色
    d.line([w2i(x, y) for x, y in z.flat] + [w2i(*z.flat[0])], fill=(30, 90, 255, 255), width=4)
    for x, y in added:
        wx, wy = cell_corner_world(x, y)
        c = [w2i(*cell_corner_world(x + dx, y + dy)) for dx, dy in ((0, 0), (1, 0), (1, 1), (0, 1))]
        d.polygon(c, fill=(40, 220, 90, 150))
    for x, y in removed:
        c = [w2i(*cell_corner_world(x + dx, y + dy)) for dx, dy in ((0, 0), (1, 0), (1, 1), (0, 1))]
        d.polygon(c, fill=(240, 50, 50, 150))
    plate.save(PREVIEW / "_zoning_diff.jpg", quality=88)
    print("saved", PREVIEW / "_zoning_diff.jpg")


if __name__ == "__main__":
    main()
