# -*- coding: utf-8 -*-
"""Independent calibration checkpoints on rock/shore features + boundary edge cells."""
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import EVAL, PREVIEW, PLATE, GRID_W, GRID_H, world_to_small
from zoning import get_zoning, cell_quad, cell_center, point_in_poly

z = get_zoning()
raw = z.raw
labels = {zz["name"]: zz["points"] for zz in z.zones if zz["kind"] == "label"}
small = Image.open(PLATE).convert("RGB").resize((1369, 1185), Image.LANCZOS)
SPX = 50.0  # px per world at 0.25 scale


def w2s(wx, wy):
    return world_to_small(wx, wy)


def pick_spread(cands, k, min_dist=0.6):
    picked = []
    for c in cands:
        if all(math.hypot(c[0][0] - p[0][0], c[0][1] - p[0][1]) >= min_dist for p in picked):
            picked.append(c)
        if len(picked) >= k:
            break
    return picked


points = []
seen = set()


def add_point(name, kind, x, y, note=""):
    if (x, y) in seen:
        return
    seen.add((x, y))
    wx, wy = cell_center(x, y)
    sx, sy = w2s(wx, wy)
    zone = z.zone_at(wx, wy)
    points.append({
        "id": len(points) + 1, "name": name, "kind": kind, "note": note,
        "grid": [x, y], "world": [round(wx, 3), round(wy, 3)], "smallPx": [round(sx, 1), round(sy, 1)],
        "platePx": [round(sx * 4, 1), round(sy * 4, 1)], "labelZone": zone,
        "inFlat": bool(z.in_flat(x, y)), "buildable": bool(z.cell_ok(x, y)),
        "cornerChecks": [bool(point_in_poly(p[0], p[1], z.flat)) for p in cell_quad(x, y)],
    })


# negative feature cells inside each labeled rock/shore zone
neg_specs = [
    ("东侧崖岩·红顶铺原址", "draft_east_cliff", 3, "岩面/悬崖顶，禁止普通建筑、道路、装饰"),
    ("南侧礁石", "draft_reef_south", 3, "礁石区，禁止"),
    ("海滩", "draft_beach", 3, "沙滩单独标注，不开放普通建造"),
    ("石柱岩", "draft_rock_pillar", 2, "岩柱，禁止"),
    ("北侧崖脚(复核后剔除)", "draft_north_cliff_review", 3, "标注区内的岩面格，剔除"),
]
for name, zone_name, k, note in neg_specs:
    poly = labels[zone_name]
    cands = []
    for x in range(GRID_W):
        for y in range(GRID_H):
            wx, wy = cell_center(x, y)
            if point_in_poly(wx, wy, poly) and not z.cell_ok(x, y):
                cands.append(((wx, wy), x, y))
    # prefer cells that old center-mask allowed (shows the fix), else any
    cands.sort(key=lambda c: -(1 if z.in_flat(c[1], c[2]) else 0))
    for (_, x, y) in pick_spread(cands, k, 1.2):
        add_point(name, "negative_rock_shore", x, y, note)

# positive boundary edge cells (buildable, touching non-buildable) in 8 compass sectors
cx, cy = 2.9, 0.7
edge = []
for x in range(GRID_W):
    for y in range(GRID_H):
        if not z.cell_ok(x, y):
            continue
        touch = False
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            xx, yy = x + dx, y + dy
            if 0 <= xx < GRID_W and 0 <= yy < GRID_H and not z.cell_ok(xx, yy):
                touch = True
                break
        if touch:
            wx, wy = cell_center(x, y)
            edge.append(((wx, wy), x, y))
sectors = {}
for (wx, wy), x, y in edge:
    ang = math.degrees(math.atan2(wy - cy, wx - cx))
    sec = int(((ang + 180 + 22.5) % 360) // 45)
    d = math.hypot(wx - cx, wy - cy)
    if sec not in sectors or d > sectors[sec][0]:
        sectors[sec] = (d, x, y)
for sec in sorted(sectors):
    _, x, y = sectors[sec]
    if (x, y) in seen:
        # pick next-nearest unseen edge cell in the same sector
        cand = []
        for (wx, wy), ex, ey in edge:
            ang = math.degrees(math.atan2(wy - cy, wx - cx))
            if int(((ang + 180 + 22.5) % 360) // 45) == sec and (ex, ey) not in seen:
                cand.append((math.hypot(wx - cx, wy - cy), ex, ey))
        cand.sort(reverse=True)
        if not cand:
            continue
        x, y = cand[0][1], cand[0][2]
    add_point("草地边缘·方位%d" % sec, "positive_edge_cell", x, y, "四角均在草地内，紧贴岩边/岸边可用")

# exception cells (re-added by repair)
for (x, y), allow in sorted(z.exceptions.items()):
    if allow:
        add_point("折线修复例外格", "positive_exception", x, y, "四角在草地，补回折线简化边缘格")

# consistency: every negative must be non-buildable, every positive buildable
ok_all = all((p["buildable"] is False) for p in points if p["kind"].startswith("negative")) and \
         all((p["buildable"] is True) for p in points if p["kind"].startswith("positive"))
summary = {
    "total": len(points),
    "negative": sum(1 for p in points if p["kind"].startswith("negative")),
    "positiveEdge": sum(1 for p in points if p["kind"] == "positive_edge_cell"),
    "positiveException": sum(1 for p in points if p["kind"] == "positive_exception"),
    "allConsistent": ok_all,
    "points": points,
}
json.dump(summary, open(EVAL / "calibration_points.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)

# render sheet: crops around each point with cell diamond and marker
TILE = 190
cols = 6
rows = (len(points) + cols - 1) // cols
sheet = Image.new("RGB", (cols * TILE, rows * (TILE + 34)), (24, 26, 30))
try:
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 13)
except Exception:
    font = ImageFont.load_default()
dr = ImageDraw.Draw(sheet)
half = 3.0  # world half extent shown
for i, p in enumerate(points):
    wx, wy = p["world"]
    sx, sy = w2s(wx, wy)
    px0 = sx - half * SPX
    py0 = sy - half * SPX
    crop = small.crop((int(px0), int(py0), int(px0 + 2 * half * SPX), int(py0 + 2 * half * SPX))).resize((TILE, TILE), Image.LANCZOS)
    col = i % cols
    row = i // cols
    ox, oy = col * TILE, row * (TILE + 34)
    sheet.paste(crop, (ox, oy))
    d2 = ImageDraw.Draw(sheet)
    # cell quad
    quad = [w2s(*q) for q in cell_quad(*p["grid"])]
    pts_s = [((qx - px0) * TILE / (2 * half * SPX), (qy - py0) * TILE / (2 * half * SPX)) for qx, qy in quad]
    color = (255, 90, 70) if p["kind"].startswith("negative") else (60, 255, 120)
    d2.polygon(pts_s, fill=(color[0], color[1], color[2], 70), outline=color, width=2)
    mx, my = (sx - px0) * TILE / (2 * half * SPX), (sy - py0) * TILE / (2 * half * SPX)
    d2.ellipse([mx - 4, my - 4, mx + 4, my + 4], fill=(255, 255, 0))
    label = f"#{p['id']} {p['name'][:12]}"
    d2.text((ox + 4, oy + TILE + 2), label, font=font, fill=color)
    d2.text((ox + 4, oy + TILE + 17), "可建" if p["buildable"] else "禁止", font=font, fill=(230, 230, 230))
sheet.save(PREVIEW / "_calibration_points.jpg", quality=90)
print("points", len(points), "consistent", ok_all)
