# -*- coding: utf-8 -*-
"""从运行时底图（island_r52_plate）生成可编辑边界 Assets/Resources/R58/r58_zoning.json。

流程（描边辅助，非运行时规则）：草地色掩膜 -> 形态学整理 -> 切掉东侧崖岩灌木 -> 外轮廓
-> RDP 简化 -> 世界坐标多边形。人工在 JSON 中增删点、改 exceptions 即可离线重算。
"""
import json
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from config import (ART_DIR, PLATE, PREVIEW, SMALL_SCALE, ZONING, REF_TO_PLATE, plate_to_world,
                    small_to_world, world_to_small, cell_corner_world, GRID_W, GRID_H, SQRT2)
from zoning import Zoning, cell_in_poly, point_in_poly

EAST_CUT_X = 9.86       # 东侧草坪与崖岩灌木的分界（比网格 D=gx-gy=28 线东移 0.015，避免格点压线）
EAST_CUT_Y0 = -0.40
EAST_CUT_Y1 = 2.02
RDP_EPS = 1.5           # 小图像素（0.03 world）
DRAFT_NAME = {
    "平地候选": "draft_flat_candidate",
    "沙滩预留": "draft_beach",
    "东侧崖岩": "draft_east_cliff",
    "南侧礁石": "draft_reef_south",
    "独立岩柱": "draft_rock_pillar",
    "北侧崖脚复核": "draft_north_cliff_review",
}


def build_mask():
    plate = Image.open(PLATE).convert("RGB")
    sw, sh = int(round(plate.width * SMALL_SCALE)), int(round(plate.height * SMALL_SCALE))
    ps = np.asarray(plate.resize((sw, sh), Image.LANCZOS))
    hsv = cv2.cvtColor(ps, cv2.COLOR_RGB2HSV)
    H, S, V = hsv[..., 0].astype(int), hsv[..., 1].astype(int), hsv[..., 2].astype(int)
    raw = ((H >= 29) & (H <= 55) & (S > 100) & (V > 100) & ~((H >= 47) & (S < 130))).astype(np.uint8)
    m = cv2.morphologyEx(raw, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    m = largest(m)
    # 切掉东侧崖岩上的灌木/草叶（颜色与草地相近，但不是平地）
    xs = (np.arange(sw) + 0.5) / SMALL_SCALE
    ys = (np.arange(sh) + 0.5) / SMALL_SCALE
    wx = np.array([plate_to_world(float(x), 0)[0] for x in xs])[None, :]
    wy = np.array([plate_to_world(0, float(y))[1] for y in ys])[:, None]
    kill = (wx > EAST_CUT_X) & (wy > EAST_CUT_Y0) & (wy < EAST_CUT_Y1)
    m = (m.astype(bool) & ~kill).astype(np.uint8)
    m = largest(m)
    return plate, ps, m


def largest(m):
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, 8)
    if n <= 1:
        return m
    big = 1 + int(np.argmax(stats[1:, 4]))
    return (lab == big).astype(np.uint8)


def contour_world(m):
    cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    c = max(cs, key=cv2.contourArea)
    return c


def repair_near_vertices(poly, m, margin=0.008, thresh=0.008, passes=6):
    """把贴近格点的边轻微推开/拉近，使每个格点在描边掩膜里的归属与多边形一致，留 margin 余量。"""
    P = np.array(poly, dtype=float)
    sh, sw = m.shape
    G = np.array([cell_corner_world(gx, gy) for gx in range(GRID_W + 1) for gy in range(GRID_H + 1)])
    gsx = np.clip(((G[:, 0] - 2.92) * 50.0 + 684.5).astype(int), 0, sw - 1)
    gsy = np.clip(((0.5 - (G[:, 1] - 0.69) / 23.70) * 1185.0).astype(int), 0, sh - 1)
    want_in_all = m[gsy, gsx].astype(bool)
    for _ in range(passes):
        n = len(P)
        A2 = float(sum(P[i][0] * P[(i + 1) % n][1] - P[(i + 1) % n][0] * P[i][1] for i in range(n)))
        sgn = 1.0 if A2 > 0 else -1.0
        moves = np.zeros_like(P)
        moves_n = np.zeros(n)
        changed = False
        for i in range(n):
            a = P[i]
            b = P[(i + 1) % n]
            ab = b - a
            L = float(np.hypot(ab[0], ab[1]))
            if L < 1e-6:
                continue
            e = ab / L
            nL = np.array([-e[1], e[0]])
            rel = G - a
            t = (rel @ ab) / (L * L)
            proj = a + np.clip(t, 0, 1)[:, None] * ab
            d = np.hypot(*(G - proj).T)
            sel = np.where((d < thresh) & (t > -0.02) & (t < 1.02))[0]
            for k in sel:
                v = G[k]
                want_in = bool(want_in_all[k])
                s = sgn * float(np.dot(v - a, nL))
                target = margin if want_in else -margin
                if abs(target - s) < 1e-5:
                    continue
                kk = (s - target) * sgn
                moves[i] += kk * nL
                moves[(i + 1) % n] += kk * nL
                moves_n[i] += 1
                moves_n[(i + 1) % n] += 1
                changed = True
        if not changed:
            break
        for i in range(n):
            if moves_n[i] > 0:
                P[i] = P[i] + moves[i] / moves_n[i]
    return [[round(float(x), 3), round(float(y), 3)] for x, y in P]


def main():
    plate, ps, m = build_mask()
    c = contour_world(m)
    ap = cv2.approxPolyDP(c, RDP_EPS, True)
    pts = []
    for p in ap[:, 0, :]:
        wx, wy = small_to_world(float(p[0]) + 0.5, float(p[1]) + 0.5)
        pts.append([round(float(wx), 3), round(float(wy), 3)])
    # 去掉相邻重复点
    clean = []
    for p in pts:
        if not clean or abs(clean[-1][0] - p[0]) > 1e-6 or abs(clean[-1][1] - p[1]) > 1e-6:
            clean.append(p)
    if abs(clean[0][0] - clean[-1][0]) < 1e-6 and abs(clean[0][1] - clean[-1][1]) < 1e-6:
        clean.pop()
    clean = repair_near_vertices(clean, m)

    zones = [{
        "name": "flat_grass",
        "display": "平坦草地（可建造）",
        "kind": "allow",
        "fill": "#2e8b3a",
        "points": [{"x": float(x), "y": float(y)} for x, y in clean],
    }]
    draft = json.loads((ART_DIR / "R58_zones.json").read_text(encoding="utf-8"))
    for z in draft["zones"]:
        wpts = []
        for rx, ry in z["xy"]:
            px = REF_TO_PLATE[0][0] * rx + REF_TO_PLATE[0][1] * ry + REF_TO_PLATE[0][2]
            py = REF_TO_PLATE[1][0] * rx + REF_TO_PLATE[1][1] * ry + REF_TO_PLATE[1][2]
            wx, wy = plate_to_world(px, py)
            wpts.append({"x": round(wx, 3), "y": round(wy, 3)})
        zones.append({
            "name": DRAFT_NAME.get(z["name"], z["name"]),
            "display": z["name"],
            "kind": "label",
            "source": "R58_zones.json draft mapped via ref_to_plate calibration",
            "fill": z.get("color", "#888888"),
            "points": wpts,
        })

    data = {
        "version": "r58-1",
        "note": "flat_grass 为可建造平地边界（世界坐标，与 SampleScene 一致，非参考图像素）；label 区仅作标注/统计，不参与减法；exceptions 逐格覆盖 {x,y,allow,reason}。",
        "plate": {
            "center": [2.92, 0.69], "worldSize": [27.38, 23.70], "pixels": [5476, 4740], "pixelsPerWorld": 200,
            "sprite": "Assets/Resources/IslandR52/island_r52_plate.png",
        },
        "grid": {"width": GRID_W, "height": GRID_H, "cellSize": 0.2, "origin": [-4.10, -12.422, 0],
                 "rotationZDeg": 45.0, "parentScaleY": 0.5},
        "eastCut": {"x": EAST_CUT_X, "y0": EAST_CUT_Y0, "y1": EAST_CUT_Y1,
                    "reason": "东侧崖岩灌木与草地同色，描边时人工切除；运行时只认 flat_grass 多边形"},
        "zones": zones,
        "exceptions": [],
    }
    ZONING.parent.mkdir(parents=True, exist_ok=True)
    ZONING.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")

    z = Zoning(ZONING)
    # 逐格例外：四角都在草地描边掩膜内、却被折线简化切掉的边缘格，补回可建
    from zoning import cell_quad
    sh, sw = m.shape

    def mask_at(p):
        sx, sy = world_to_small(p[0], p[1])
        ix, iy = int(sx), int(sy)
        return 0 <= ix < sw and 0 <= iy < sh and bool(m[iy, ix])

    exceptions = []
    for x in range(GRID_W):
        for y in range(GRID_H):
            if z.cell_ok(x, y):
                continue
            if all(mask_at(p) for p in cell_quad(x, y)):
                exceptions.append({"x": x, "y": y, "allow": True,
                                   "reason": "四角均在草地，补回折线简化切掉的边缘格"})
    if exceptions:
        data["exceptions"] = exceptions
        ZONING.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
        z = Zoning(ZONING)
    print("exceptions", len(exceptions))
    # 顶点到格点距离检查：避免格点落在多边形边上造成浮点分歧
    verts = np.array([cell_corner_world(gx, gy) for gx in range(GRID_W + 1) for gy in range(GRID_H + 1)])
    poly = np.array(z.flat, dtype=float)
    a = poly
    b = np.roll(poly, -1, axis=0)
    min_d = 1e9
    near = []
    for i in range(len(poly)):
        ab = b[i] - a[i]
        L2 = float(ab @ ab)
        t = np.clip(((verts - a[i]) @ ab) / max(L2, 1e-12), 0, 1)
        proj = a[i] + t[:, None] * ab
        d = np.sqrt(((verts - proj) ** 2).sum(1))
        j = int(d.argmin())
        if d[j] < min_d:
            min_d = float(d[j])
        for k in np.where(d < 0.004)[0]:
            near.append((round(float(verts[k, 0]), 3), round(float(verts[k, 1]), 3), round(float(d[k]), 4)))
    print("verts", len(clean), "area(world2)", round(abs(sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly))) / 2), 2))
    print("min grid-vertex to edge dist", round(min_d, 4), "near(<0.004)", len(near), near[:10])
    cells = sum(1 for x in range(GRID_W) for y in range(GRID_H) if z.cell_ok(x, y))
    print("flat_grass full-cell buildable:", cells)
    xs = [p[0] for p in clean]
    ys = [p[1] for p in clean]
    print("bbox world x", min(xs), max(xs), "y", min(ys), max(ys))

    # 概览图：底图 + flat 多边形填充 + 旧多边形
    sw, sh = ps.shape[1], ps.shape[0]
    ov = ps.astype(np.float32).copy()
    fill = np.zeros((sh, sw), np.uint8)
    poly_small = np.array([[world_to_small(x, y) for x, y in clean]], np.float32)
    cv2.fillPoly(fill, [np.round(poly_small * 16).astype(np.int32)], 255, shift=4)
    ov[fill > 0] = ov[fill > 0] * 0.6 + np.array([60, 200, 90]) * 0.4
    img = Image.fromarray(np.clip(ov, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img, "RGBA")
    d.line([tuple(world_to_small(x, y)) for x, y in clean] + [tuple(world_to_small(*clean[0]))], fill=(255, 40, 40, 255), width=2)
    # 格点级：允许格中心点绿色，边界附近红点
    for x in range(GRID_W):
        for y in range(GRID_H):
            cx, cy = (cell_corner_world(x, y)[0] + cell_corner_world(x + 1, y + 1)[0]) * 0.5, (cell_corner_world(x, y)[1] + cell_corner_world(x + 1, y + 1)[1]) * 0.5
            sx, sy = world_to_small(cx, cy)
            if not (0 <= sx < sw and 0 <= sy < sh):
                continue
            if z.cell_ok(x, y):
                d.ellipse([sx - 1.2, sy - 1.2, sx + 1.2, sy + 1.2], fill=(0, 110, 0, 255))
    img.save(PREVIEW / "_zoning_overview.jpg", quality=88)
    np.save(PREVIEW / "_flatmask_clean.npy", m)
    print("saved", PREVIEW / "_zoning_overview.jpg")


if __name__ == "__main__":
    main()


