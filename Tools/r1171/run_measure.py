# -*- coding: utf-8 -*-
"""R11.7.1: independent measurement of the 33 R11.6.2-A sprites (footprint + orientation) and decisions."""
import csv, hashlib, json, math, sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1171/input_r1162a"
OUT = ROOT / "_r1171/out"
CELL, HALF, AX, AY = 70.71067811865476, 35.35533905932738, 600.0, 1150.0
TOL_W = TOL_D = 0.05
TOL_CENTER = 0.15
TOL_OVERFLOW = 0.15
IOU_RECT, IOU_OPEN, MAX_UPSCALE = 0.90, 0.75, 4.0 / 3.0


def px2uv(x, y):
    return (((x - AX) / CELL + (AY - y) / HALF) / 2.0, ((AY - y) / HALF - (x - AX) / CELL) / 2.0)


def poly_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return abs(s) * 0.5


def signed_area(p):
    s = 0.0
    for i in range(len(p)):
        x1, y1 = p[i]; x2, y2 = p[(i + 1) % len(p)]
        s += x1 * y2 - x2 * y1
    return s * 0.5


def clip_poly(subject, clip):
    def inside(p, a, b):
        return (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) >= 0

    def inter(p1, p2, a, b):
        x1, y1 = p1; x2, y2 = p2; x3, y3 = a; x4, y4 = b
        den = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4)
        if abs(den) < 1e-12:
            return p2
        t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / den
        return (x1 + t * (x2 - x1), y1 + t * (y2 - y1))
    if signed_area(clip) < 0:
        clip = list(reversed(clip))
    out = list(subject)
    for i in range(len(clip)):
        a = clip[i]; b = clip[(i + 1) % len(clip)]
        inp = out; out = []
        if not inp:
            break
        s = inp[-1]
        for e in inp:
            if inside(e, a, b):
                if not inside(s, a, b):
                    out.append(inter(s, e, a, b))
                out.append(e)
            elif inside(s, a, b):
                out.append(inter(s, e, a, b))
            s = e
    return out


def metrics_for(p, wl, hl, iou_min):
    us = [q[0] for q in p]; vs = [q[1] for q in p]
    u0, v0, u1, v1 = min(us), min(vs), max(us), max(vs)
    W = u1 - u0; D = v1 - v0
    cu = (u0 + u1) * 0.5; cv = (v0 + v1) * 0.5
    center = math.hypot(cu - wl * 0.5, cv - hl * 0.5)
    ov = max(0.0, -u0, u1 - wl, -v0, v1 - hl)
    inter = clip_poly(p, [(0.0, 0.0), (wl, 0.0), (wl, hl), (0.0, hl)])
    ai = poly_area(inter); ap = poly_area(p); al = float(wl * hl)
    iou = ai / (ap + al - ai) if ap + al - ai > 1e-9 else 0.0
    return dict(u0=u0, v0=v0, u1=u1, v1=v1, W=W, D=D, werr=(W - wl) / wl, derr=(D - hl) / hl,
                cu=cu, cv=cv, center=center, ov=ov, iou=iou, iou_min=iou_min)


def passes(m):
    return (abs(m["werr"]) <= TOL_W + 1e-9 and abs(m["derr"]) <= TOL_D + 1e-9 and m["center"] <= TOL_CENTER + 1e-9
            and m["ov"] <= TOL_OVERFLOW + 1e-9 and m["iou"] >= m["iou_min"] - 1e-9)


def centered(p, s, wl, hl, iou_min):
    us = [q[0] for q in p]; vs = [q[1] for q in p]
    cu = (min(us) + max(us)) * 0.5; cv = (min(vs) + max(vs)) * 0.5
    du = wl * 0.5 - s * cu; dv = hl * 0.5 - s * cv
    return metrics_for([(q[0] * s + du, q[1] * s + dv) for q in p], wl, hl, iou_min), du, dv


def fit_for(p, wl, hl, cls):
    iou_min = IOU_OPEN if cls == "building_open" else IOU_RECT
    pre = metrics_for(p, wl, hl, iou_min)
    W, D = pre["W"], pre["D"]
    if passes(pre) and pre["ov"] <= 1e-6:
        return pre, dict(s=1.0, du=0.0, dv=0.0), pre, "passed", ""
    # 贴合占地：等比缩放到完全落在逻辑占地内并居中，越界必须为 0（相邻有效地面重叠 0）
    s_fit = min(wl / W if W > 1e-9 else 9.0, hl / D if D > 1e-9 else 9.0)
    if s_fit <= MAX_UPSCALE + 1e-9:
        m, du, dv = centered(p, s_fit, wl, hl, iou_min)
        if passes(m) and m["ov"] <= 1e-6:
            return pre, dict(s=s_fit, du=du, dv=dv), m, "fixed_and_passed", "等比缩放贴合占地+锚点平移居中（零越界）"
    m_fit, _, _ = centered(p, min(s_fit, MAX_UPSCALE), wl, hl, iou_min)
    return pre, dict(s=s_fit, du=0.0, dv=0.0), m_fit, "needs_redraw", ("needs_upscale" if s_fit > MAX_UPSCALE else "aspect_conflict")


def to_world(s, du, dv):
    return round(s, 6), round((du - dv) / 7.0710678, 6), round((du + dv) / 14.1421356, 6)


def lfr_quad(row, src_w):
    lx, ly, fx, fy, rx, ry = [float(t) for t in row["sourceLFR"].split()]
    s = float(row["scale"])
    if row["view"] == "mirror":
        lx, fx, rx = src_w - 1 - lx, src_w - 1 - fx, src_w - 1 - rx
        lx, ly, rx, ry = rx, ry, lx, ly
    F = px2uv(AX, AY)
    L = px2uv(AX + (lx - fx) * s, AY + (ly - fy) * s)
    R = px2uv(AX + (rx - fx) * s, AY + (ry - fy) * s)
    B = (L[0] + R[0] - F[0], L[1] + R[1] - F[1])
    return [F, R, B, L]


# 人工复核的结构线归类（LSD 聚类取自 _r1171/clusters_dump.txt）：(family, offset, deg, L, span_cells)
O = {}
O["stilt_house_o0"] = dict(
    body=[("u", 1.89, -0.83, 310, 3.88), ("v", 1.48, 2.07, 248, 3.07)],
    roof=[("u", 5.12, -2.78, 148, 1.82), ("u", 6.74, -4.92, 160, 1.36), ("u", 6.83, -3.94, 108, 0.46)],
    sec=[("deck_left", 2.43, 9.12, 215, 1.56), ("deck_left", 3.23, 9.54, 149, 0.76), ("deck_left", 3.86, 11.14, 130, 0.54),
         ("v", 3.01, 7.57, 128, 0.79), ("v", 4.57, 15.50, 114, 0.67), ("porch_u", 4.63, -6.47, 170, 0.76)],
    excl="u rake +15.02; short u -7.57/-12.45", body_note="房屋右前墙脚/台面脚 -0.83°、左地缘 +2.07°；左侧甲板栏杆/围板 +7.6~+11.1°")
O["r60_wine_bar_o0"] = dict(body=[("u", 2.89, -0.59, 470, 5.91), ("v", 2.88, 1.32, 471, 5.88)],
    roof=[("u", 9.61, -3.71, 200, 2.43), ("u", 6.25, -2.12, 130, 0.46)], sec=[("v", 4.01, 6.03, 125, 0.83), ("ground_v", 0.32, 3.18, 264, 0.59)],
    excl="v +12.46/+12.56 gable rake; v -7.86/-15.07", body_note="前墙脚 -0.59°、左墙脚 +1.32°")
O["r60_wine_bar_o1"] = dict(body=[("u", 2.87, -1.32, 475, 5.93), ("v", 2.91, 0.59, 470, 5.91)],
    roof=[("v", 9.62, 3.71, 199, 2.39), ("v", 6.28, 2.18, 124, 0.46)], sec=[("u", 3.66, 5.57, 147, 0.90), ("ground_u", 0.28, -2.82, 198, 0.58)],
    excl="u +12.47/+12.56 gable rake", body_note="o0 镜像一致")
O["r60_ice_cream_o0"] = dict(body=[("u", 3.04, -0.80, 324, 3.55), ("v", 1.66, 2.14, 329, 3.49)],
    roof=[("u", 9.40, -5.26, 278, 3.33), ("u", 6.89, -5.56, 188, 1.07)],
    sec=[("ground_u", 0.57, -2.90, 205, 1.40), ("ground_v", 0.24, 4.61, 203, 0.53), ("eave_v", 4.60, -0.51, 190, 2.41)],
    excl="v +15.23/+13.54 rake; u +21.15/+20.17; v -15.63", body_note="右墙脚 -0.80°、左墙脚 +2.14°；檐口 -5.3~-5.6°")
O["r60_ice_cream_o1"] = dict(body=[("u", 1.65, -2.18, 329, 3.49), ("v", 3.05, 0.80, 324, 3.55)],
    roof=[("v", 9.41, 5.26, 278, 3.33), ("v", 6.90, 5.43, 187, 1.07)],
    sec=[("rake_u", 4.38, -13.51, 196, 0.99), ("eave_u", 4.60, 0.51, 190, 2.41), ("ground_v", 0.58, 3.17, 225, 1.4)],
    excl="u -13.51 rake", body_note="o0 镜像一致")
O["cafe_v2_o0"] = dict(body=[("u", 1.69, -1.64, 325, 3.41), ("v", 2.19, 2.17, 367, 4.01), ("u", 4.60, -0.19, 193, 2.44)],
    roof=[("u", 7.25, -10.73, 224, 2.25), ("u", 9.19, -7.99, 159, 1.60), ("u", 3.60, -10.65, 259, 1.04), ("u", 4.84, -12.32, 221, 1.29)],
    sec=[("ground_v", 0.83, 3.29, 219, 0.49), ("v", 2.64, 6.04, 185, 0.98)],
    excl="v +17.73/+13.41 rake; v -13.47/-15.1", body_note="墙体对齐，但屋顶檐口 -10.7°、屋脊 -8.0°")
O["cafe_v2_o1"] = dict(body=[("u", 2.18, -2.06, 347, 4.01), ("v", 1.69, 1.64, 325, 3.41), ("v", 4.61, 0.19, 193, 2.44)],
    roof=[("v", 7.26, 10.73, 224, 2.25), ("v", 3.60, 10.61, 264, 1.04), ("v", 4.85, 12.32, 221, 1.29)],
    sec=[("v", 2.64, 6.04, 185, 0.98)], excl="u -13.41/-14.5 rake; u -17.72", body_note="o0 镜像一致：檐口 +10.7°、屋脊 +10.6°")
O["clinic_o0"] = dict(body=[("u", 2.90, -1.37, 503, 5.84), ("v", 2.86, 1.81, 471, 5.84), ("u", 2.44, -2.16, 206, 1.96), ("u", 4.54, -1.24, 196, 2.17), ("v", 1.24, 2.30, 114, 0.51)],
    roof=[("u", 9.00, -6.34, 328, 3.87), ("u", 8.38, -7.09, 137, 0.47), ("u", 7.93, -4.02, 114, 0.90)],
    sec=[("v", 3.97, 10.16, 138, 0.82), ("v", 2.79, 9.43, 111, 0.38), ("ground_v", 0.32, 2.17, 182, 0.52), ("v", 3.10, 2.60, 111, 0.57)],
    excl="v +15.96 rake", body_note="前墙脚 -1.37°、左墙脚 +1.81°；檐口 -6.3°")
O["flower_shop_v0_o0"] = dict(body=[("u", 1.94, -1.04, 333, 3.90), ("v", 1.92, 1.24, 315, 3.94)],
    roof=[("u", 5.54, -13.53, 350, 3.36)],
    sec=[("side_v", 2.97, 7.32, 258, 1.68), ("u", 2.79, -10.48, 84, 0.54), ("ground_v", 0.20, 2.90, 147, 0.37)],
    excl="v -15.94/-16.62 rake; u +3.06", body_note="墙体对齐，屋顶檐口 -13.5°（3.36 格长）")
O["flower_shop_v0_o1"] = dict(body=[("u", 1.91, -1.24, 315, 3.94), ("v", 1.95, 1.04, 333, 3.90)],
    roof=[("v", 5.55, 13.53, 350, 3.36)], sec=[("side_u", 2.96, -7.32, 258, 1.68)],
    excl="u +15.89/+18.07 rake", body_note="o0 镜像一致：檐口 +13.5°")
O["flower_shop_v1_o0"] = dict(body=[("v", 1.84, 3.82, 407, 3.83), ("u", 2.18, 0.57, 193, 2.46)],
    roof=[("u", 6.27, -3.03, 253, 2.83), ("u", 5.54, -1.94, 171, 1.52), ("u", 6.88, -3.56, 148, 1.81)],
    sec=[("side_v", 2.64, 9.20, 196, 1.91), ("v", 2.36, 8.92, 63, 0.72), ("v", 2.46, 10.49, 60, 0.68), ("u", 4.95, 4.03, 171, 0.55)],
    excl="u +14.88 rake; u +22.21", body_note="左墙脚 +3.82°（3.83 格，3-5 待复核）；左侧线 +9.2°（1.91 格）")
O["flower_shop_v1_o1"] = dict(body=[("u", 1.83, -3.82, 407, 3.83), ("v", 2.19, -0.57, 193, 2.46)],
    roof=[("v", 6.28, 3.03, 253, 2.83), ("v", 5.55, 1.93, 171, 1.52), ("v", 6.89, 3.56, 148, 1.81)],
    sec=[("side_u", 2.63, -9.20, 196, 1.91), ("v", 4.94, 3.03, 171, 0.55)], excl="v -14.9 rake", body_note="o0 镜像一致")
O["flower_shop_v2_o0"] = dict(body=[("u", 1.41, -0.51, 226, 2.85), ("v", 1.95, 1.43, 312, 3.89), ("u", 3.44, 0.88, 93, 1.19), ("u", 1.66, -1.74, 101, 0.38)],
    roof=[("u", 6.40, -2.40, 488, 3.09), ("u", 5.94, -2.41, 173, 1.63)],
    sec=[("frame_v", 5.23, 4.55, 227, 1.44), ("v", 2.12, 5.69, 189, 1.05), ("v", 5.91, 3.49, 151, 1.60), ("v", 4.86, 3.66, 87, 0.61)],
    excl="v -16.51 rake", body_note="前墙脚 -0.51°、左墙脚 +1.43°；檐口 -2.4°；架/台边 +3.5~+5.7°")
O["flower_shop_v2_o1"] = dict(body=[("v", 1.94, -1.43, 312, 3.89), ("u", 1.42, 0.51, 226, 2.85), ("v", 3.45, -0.88, 93, 1.19)],
    roof=[("v", 6.41, 2.40, 488, 3.09), ("v", 5.95, 2.41, 173, 1.63)],
    sec=[("frame_u", 5.22, -4.53, 227, 1.44), ("u", 2.11, -5.65, 192, 1.05)], excl="u +16.55 rake", body_note="o0 镜像一致")
O["r60_fish_stall_o0"] = dict(body=[("u", 0.99, 1.23, 163, 2.09), ("v", 0.92, 0.77, 180, 1.93)],
    roof=[("u", 2.94, -1.70, 120, 1.49)], sec=[("post_v", 2.31, 5.01, 99, 0.66), ("u", 0.88, 1.69, 49, 0.64)],
    excl="u +22.18/+22.88 canopy rake", body_note="摊位底边 +1.23°、左边 +0.77°；棚檐 -1.70°")
O["r60_fish_stall_o1"] = dict(body=[("u", 0.91, -0.77, 180, 1.93), ("v", 1.00, -1.23, 163, 2.09)],
    roof=[("v", 2.95, 1.70, 120, 1.49)], sec=[("post_u", 2.30, -5.10, 100, 0.68)],
    excl="v -22.18 canopy rake", body_note="o0 镜像一致")
O["r60_lemonade_cart_o0"] = dict(body=[("u", 0.99, 2.33, 219, 2.09), ("v", 0.93, 1.14, 155, 1.95)],
    roof=[("u", 2.94, -1.76, 121, 1.50), ("v", 3.53, -0.97, 124, 1.29), ("v", 3.43, -0.05, 111, 1.41)],
    sec=[("v", 2.40, 4.46, 52, 0.62), ("v", 2.27, 5.70, 41, 0.49), ("u", 1.12, 5.12, 80, 0.41)],
    excl="u +22.18 canopy rake; u +16.45", body_note="底边 +2.33°、左边 +1.14°；棚檐 -1.76/-0.97/-0.05°")
O["r60_lemonade_cart_o1"] = dict(body=[("u", 0.93, -1.14, 155, 1.95), ("v", 1.00, -2.30, 219, 2.09)],
    roof=[("v", 2.95, 1.76, 121, 1.50), ("u", 3.51, 0.95, 122, 1.27), ("u", 3.42, 0.05, 111, 1.41)],
    sec=[("u", 2.39, -4.44, 52, 0.62), ("u", 2.27, -5.28, 40, 0.49)],
    excl="v -22.18 canopy rake", body_note="o0 镜像一致")
O["garden_cabin_o0"] = dict(body=[("u", 2.89, -0.62, 468, 5.89), ("u", 3.72, -0.95, 341, 4.28), ("v", 1.78, 2.07, 380, 3.63), ("v", 4.70, 0.71, 176, 2.20)],
    roof=[("u", 9.30, -6.00, 359, 3.47), ("u", 6.80, -5.06, 198, 1.12), ("u", 6.10, -5.40, 173, 0.65), ("u", 6.48, -4.98, 130, 0.96)],
    sec=[("ground_v", 0.35, 1.92, 218, 0.53), ("v", 1.33, 4.61, 130, 0.72), ("v", 0.84, 3.32, 114, 0.40)],
    excl="v +10.6 rake; v -11.78/-19.55; u +15.07", body_note="前墙脚 -0.62°、左墙脚 +2.07°；檐口 -6.0°")
O["villa_o0"] = dict(body=[("u", 1.03, -2.47, 171, 2.11), ("u", 4.88, -1.81, 144, 1.79), ("v", 2.42, 2.61, 229, 2.82)],
    roof=[], sec=[("roof_u", 8.99, 19.23, 241, 3.63), ("roof_v", 7.59, 15.61, 185, 1.71), ("roof_v", 8.73, 10.95, 180, 1.11), ("roof_v", 9.77, 12.47, 168, 0.88)],
    excl="屋顶/山墙线 10-22°", body_note="墙体 <=2.6°，但接地实体仅 5.95x5.95（8x8 逻辑占地）")
O["courtyard_house_o0"] = dict(body=[("u", 2.78, -0.37, 509, 5.62), ("v", 3.15, 2.49, 531, 6.54), ("u", 6.51, 2.23, 167, 1.82), ("v", 6.43, 2.16, 144, 1.79), ("v", 9.29, 1.81, 167, 2.07)],
    roof=[], sec=[("roof_u", 9.77, 14.35, 325, 2.13), ("roof_v", 11.63, -12.76, 269, 2.59), ("roof_u", 6.59, 18.12, 202, 1.34), ("roof_v", 11.95, -11.80, 252, 2.18)],
    excl="屋顶/山墙线 11-22°", body_note="墙体 <=2.5°，接地 7.64x6.62（宽 -4.5%、深 -17.3%）")
O["r60_clock_shop_o0"] = dict(body=[("u", 2.43, -1.66, 506, 4.91), ("u", 3.10, -2.64, 253, 2.26), ("u", 3.65, -2.38, 224, 0.92), ("u", 6.39, -0.35, 228, 2.40), ("v", 1.83, 0.42, 230, 2.90)],
    roof=[("u", 9.77, -1.85, 428, 1.78), ("u", 9.08, -0.68, 287, 2.92), ("u", 11.49, -0.87, 267, 0.78), ("v", 10.62, 1.61, 279, 0.80), ("v", 10.24, 2.45, 168, 0.76)],
    sec=[("v", 10.36, 1.63, 122, 0.72), ("v", 9.99, 1.33, 102, 0.76)], excl="v -14.01/-17.08 rake; u +17.61",
    body_note="墙体/屋顶均 <=2.6°，但接地 6.46x3.54（宽 +7.7%、深 -11.6%）")
O["r60_clock_shop_o1"] = dict(body=[("u", 2.97, -0.23, 553, 6.09), ("u", 2.17, -0.09, 134, 1.70), ("v", 1.44, 14.44, 289, 3.12), ("v", 2.02, 18.51, 145, 0.73), ("v", 2.31, 15.66, 140, 0.52)],
    roof=[("u", 8.24, 1.07, 401, 5.13), ("u", 11.19, -1.39, 283, 0.82), ("u", 9.46, -1.08, 258, 0.83), ("v", 10.52, 1.50, 210, 0.80)],
    sec=[("u", 5.30, 6.41, 339, 2.18), ("v", 5.79, -8.87, 138, 0.39)], excl="v -13.73/-13.95 rake; u +4.6",
    body_note="左墙脚 +14.4~+18.5°（3.12 格）>5°；底板/前墙 -0.23°")
O["r60_instrument_shop_o0"] = dict(body=[("u", 2.34, -1.85, 432, 4.81), ("u", 2.67, -3.00, 274, 1.90), ("u", 2.79, -2.55, 232, 1.56), ("u", 5.36, -2.07, 322, 3.98), ("u", 5.65, -0.53, 202, 1.50), ("v", 2.75, 0.45, 130, 1.64)],
    roof=[("u", 6.99, -1.62, 186, 1.03), ("v", 7.98, 2.50, 177, 0.60), ("v", 7.36, -0.64, 119, 0.75)],
    sec=[("u", 5.46, 3.26, 180, 1.44), ("v", 4.75, 5.11, 183, 0.88)], excl="v -15.42/-14.02 rake; u +16.85; v +15.91",
    body_note="墙体/屋顶 <=3.0°，但接地 6.34x3.66（宽 +5.7%、深 -8.6%）")
O["r60_instrument_shop_o1"] = dict(body=[("u", 2.91, -0.67, 500, 6.05), ("v", 2.13, 16.52, 302, 1.74), ("v", 1.84, 17.51, 152, 1.28), ("v", 0.68, 13.28, 129, 1.11), ("v", 2.21, 17.28, 110, 0.95)],
    roof=[("u", 6.61, 1.36, 211, 2.71), ("u", 7.85, 0.68, 173, 1.96), ("u", 9.01, 0.19, 164, 2.08)],
    sec=[("u", 4.93, 3.36, 319, 2.14), ("v", 4.62, 3.73, 147, 0.95)], excl="v -14.37/-14.18 rake",
    body_note="左墙脚 +16.5~+17.5° >5°；前墙 -0.67°")
O["r60_seafood_restaurant_o0"] = dict(body=[("u", 2.87, -1.80, 676, 5.85), ("v", 2.84, 1.99, 473, 5.86), ("u", 2.03, 0.29, 142, 0.45)],
    roof=[("u", 9.82, 0.42, 438, 4.71), ("u", 7.82, 1.09, 228, 1.26), ("u", 13.11, -0.49, 183, 1.86), ("u", 13.81, -1.62, 158, 1.08)],
    sec=[("u", 6.93, -5.51, 155, 0.75), ("v", 10.17, -7.83, 232, 0.41), ("v", 8.64, -7.41, 178, 0.48)],
    excl="v -17.34/-18.60 rake; u +18.28", body_note="墙体 <=2.0°、屋脊 +0.42°；接地 7.49x5.90（宽 -6.4%、深 -1.6%）可等比 1.017 修复")
O["r60_seafood_restaurant_o1"] = dict(body=[("u", 3.90, 0.34, 661, 8.12), ("v", 2.00, 20.04, 468, 4.31), ("v", 3.01, 22.33, 312, 1.38), ("v", 2.46, 21.05, 290, 2.02)],
    roof=[("u", 11.10, 0.48, 502, 6.38), ("u", 10.02, 0.73, 247, 1.31), ("u", 6.71, 0.48, 230, 2.63)],
    sec=[("u", 7.30, 7.63, 314, 3.53), ("v", 14.12, 3.83, 251, 1.07)], excl="v -15.04/-15.30 rake",
    body_note="左墙脚 +20.0~+22.3° >5°；前墙 +0.34°；接地 9.75x4.40（宽 +21.9%、深 -26.6%）")
O["coastal_restaurant_o0"] = dict(body=[("u", 2.68, -2.44, 496, 5.04), ("v", 2.06, 2.68, 379, 4.33)],
    roof=[("u", 6.22, -2.39, 370, 1.96), ("u", 8.12, -0.73, 234, 1.40), ("u", 12.31, -1.29, 192, 2.40), ("u", 12.59, -1.69, 187, 1.58), ("u", 13.80, -3.24, 193, 1.11), ("u", 9.59, -1.58, 183, 2.02)],
    sec=[("u", 7.05, 18.44, 247, 1.88)], excl="v -11.52/-10.87/-12.77/-12.22 rake; u +18.44",
    body_note="前墙脚 -2.44°、左墙脚 +2.68°；檐口/屋脊 -0.7~-3.2°；接地 7.57x5.92（宽 -5.4%、深 -1.3%）可等比 1.017 修复")
O["r59_white_stone_cottage_o0"] = dict(body=[("u", 1.68, -1.67, 359, 3.56), ("u", 1.86, -2.14, 179, 1.20), ("v", 2.26, 0.96, 399, 4.67)],
    roof=[("u", 6.32, 8.86, 212, 1.64), ("u", 7.13, 5.32, 202, 0.44), ("u", 7.89, 6.62, 180, 1.28), ("u", 6.57, 4.29, 170, 0.33), ("v", 9.96, 0.25, 332, 2.14), ("v", 7.00, 0.33, 304, 1.86)],
    sec=[("v", 11.53, 3.20, 164, 0.83), ("v", 5.46, -3.29, 152, 1.73), ("v", 6.17, 2.17, 116, 0.41)],
    excl="u +8.9 eave; v -3.29", body_note="墙体 <=2.1°，檐口 +4.3~+8.9°；接地 3.59x6.53（宽 -10.2%、深 +8.8%）")
O["r59_white_stone_cottage_o1"] = dict(body=[("u", 2.25, -0.96, 399, 4.67), ("v", 1.69, 1.67, 359, 3.56), ("v", 1.87, 2.14, 179, 1.20)],
    roof=[("v", 9.95, -0.25, 332, 2.14), ("v", 6.99, -0.33, 304, 1.86), ("v", 10.33, 2.73, 161, 0.77)],
    sec=[("v", 7.13, -5.15, 199, 0.43), ("v", 6.59, -8.78, 156, 2.16), ("u", 11.52, -3.01, 159, 0.77)],
    excl="v -8.78 rake", body_note="镜像后 6.53x3.59（宽 +8.8%、深 -10.2%）")
O["fish_shop_v0_o0"] = dict(body=[("u", 1.71, -1.55, 314, 3.62), ("v", 2.48, 0.71, 434, 5.01)],
    roof=[("u", 6.75, 10.61, 255, 2.83), ("u", 7.17, 10.36, 162, 2.27), ("u", 7.43, 9.50, 159, 1.61), ("v", 6.39, 1.39, 223, 2.78), ("v", 8.28, 0.65, 142, 0.98)],
    sec=[("v", 2.62, 6.19, 307, 1.53), ("v", 5.31, 3.21, 159, 1.25), ("u", 5.69, 7.55, 170, 0.38)],
    excl="u +13.77/+15.12 rake; v -14.61; v +11.41", body_note="墙体 <=1.6°，檐口 +9.5~+10.6°；接地 3.58x6.45（宽 -10.4%、深 +7.5%）")
O["fish_shop_v0_o1"] = dict(body=[("v", 2.73, 0.37, 445, 5.61), ("v", 4.04, 0.71, 297, 3.07), ("u", 4.30, -0.04, 107, 0.55)],
    roof=[("v", 7.33, -0.89, 359, 4.59), ("v", 7.80, -1.13, 242, 3.09), ("v", 8.64, -0.90, 166, 1.79)],
    sec=[("roof_u", 6.41, 12.53, 734, 3.68), ("gable_u", 1.51, -20.99, 321, 3.20), ("v", 4.92, -7.60, 240, 1.75), ("v", 4.68, -8.11, 174, 2.39)],
    excl="u -22.76/-22.31 rake; v -21.52", body_note="o1 赤陶顶 vs o0 蓝顶（外观不匹配）；接地 4.83x6.87（宽 -20.8%、深 +14.5%）")
O["harbor_hut_o0"] = dict(body=[("u", 2.13, -2.28, 353, 4.36), ("v", 1.62, 2.44, 271, 3.34)],
    roof=[("u", 4.87, -2.54, 377, 3.31), ("u", 6.05, -2.86, 244, 1.33), ("u", 5.97, -3.03, 223, 1.18), ("u", 5.16, -2.45, 176, 1.25), ("u", 4.19, -2.39, 173, 1.49), ("u", 5.00, -2.47, 151, 1.63)],
    sec=[("v", 3.59, 2.75, 139, 1.01), ("v", 4.55, -0.07, 74, 0.94), ("v", 1.19, 1.24, 91, 0.51)],
    excl="u -4.06 roof", body_note="墙体/屋顶 <=3.0°，但外置货架/木箱使接地 4.56x3.44（宽 +14.1%、深 -14.1%）")

FIX = {
    "stilt_house_o0": ("installed", "单朝向 4x4；墙体 <=2.07°；屋顶檐口 -3.9° 待复核；甲板左侧栏杆 +7.6~+11.1° 待下一轮美术修正"),
    "r60_wine_bar_o0": ("installed", "o0；墙体 <=1.32°；檐口 -3.7° 备注"),
    "r60_wine_bar_o1": ("installed", "o1；镜像一致；檐口 +3.7° 备注"),
    "r60_ice_cream_o0": ("installed", "o0；墙体 <=2.14°；檐口 -5.3~-5.6° 备注"),
    "r60_ice_cream_o1": ("installed", "o1；镜像一致；檐口 +5.3~+5.4° 备注"),
    "cafe_v2_o0": ("held_roof_skew", "暂缓：屋顶檐口 -10.7°、屋脊 -8.0°（墙体 <=2.2°、占地通过）-> 需美术重绘屋顶方向"),
    "cafe_v2_o1": ("held_roof_skew", "暂缓：镜像后檐口 +10.7°、屋脊 +10.6° -> 需美术重绘屋顶方向"),
    "clinic_o0": ("installed", "墙体 <=2.30°；檐口 -6.3° 备注；花坛/围墙取代空白铺装"),
    "flower_shop_v0_o0": ("held_roof_skew", "暂缓：屋顶檐口 -13.5°（3.36 格长）+ 侧檐/棚 +7.3° -> 需美术重绘屋顶"),
    "flower_shop_v0_o1": ("held_roof_skew", "暂缓：镜像后檐口 +13.5° -> 需美术重绘屋顶"),
    "flower_shop_v1_o0": ("held_body_needs_review", "暂缓：左墙脚 +3.82°（待复核）、左侧线 +9.2°（1.91 格）>5°；檐口 -3.0°"),
    "flower_shop_v1_o1": ("held_body_needs_review", "暂缓：镜像一致（+3.82°/+9.2°）"),
    "flower_shop_v2_o0": ("held_variant_fit_conflict", "暂缓：几何通过（墙体 <=1.4°、檐口 -2.4°），宽 +4.8% 需等比 0.988+平移（缩放后宽 +3.5%、深 -1.2%）；v0/v1/v2 共用同一 visual_fit 条目无法单独拟合 -> 需美术按 4.00x4.00 重导出或下轮加按变体拟合"),
    "flower_shop_v2_o1": ("held_variant_fit_conflict", "暂缓：镜像一致（宽 +4.8% 需等比 0.988）"),
    "r60_fish_stall_o0": ("held_aspect_conflict_zero_spill", "暂缓（需重绘）：无铺装图接地 2.122x1.978（宽 +6.1%、深 -1.1%）；等比缩到 2x2 占地内 s=0.942 则深 -6.8% 超 5%，均衡缩放 s=0.975 虽 ±5% 内但越界 0.035 格（破坏有效地面零越界/相邻重叠 0）-> 美术将接地宽度收窄到 2.00"),
    "r60_fish_stall_o1": ("held_aspect_conflict_zero_spill", "暂缓（需重绘）：镜像 1.978x2.122（宽 -1.1%、深 +6.1%）；同上"),
    "r60_lemonade_cart_o0": ("installed", "o0；无铺装 np 图；结构线 <=2.33°；棚檐 -1.76/-0.97/-0.05° 备注"),
    "r60_lemonade_cart_o1": ("installed", "o1；镜像一致；棚檐 +1.76/+0.95/+0.05° 备注"),
    "garden_cabin_o0": ("installed", "墙体 <=2.07°；檐口 -6.0° 备注"),
    "villa_o0": ("rejected_upscale_cap", "不接入：接地 5.95x5.95（宽/深 -25.7%、IoU 0.474），需放大 1.346 超 4/3 上限；原画仅覆盖 6x6 庭院 -> 美术按 8x8 重绘"),
    "courtyard_house_o0": ("rejected_aspect", "不接入：接地 7.64x6.62（宽 -4.5%、深 -17.3%、IoU 0.687），等比无可行区间（宽需 <=1.055、深需 >=1.105）-> 美术加深 1.4 格重绘"),
    "r60_clock_shop_o0": ("rejected_aspect", "不接入：方向全部 <=2.6° 合格，但接地 6.46x3.54（宽 +7.7%、深 -11.6%、IoU 0.824），等比不可行（宽需 0.928、深需 1.13）-> 美术收窄 0.46 格、加深 0.46 格"),
    "r60_clock_shop_o1": ("rejected_aspect_and_direction", "不接入：左墙脚 +14.4~+18.5°（3.12 格）>5° + 接地 9.75x4.72（宽 +16.0%、深 -23.5%、IoU 0.684）-> 美术重绘 o1（底板 -0.23° 正确，墙体与 o0 不一致）"),
    "r60_instrument_shop_o0": ("rejected_aspect", "不接入：方向 <=3.0° 合格，但接地 6.34x3.66（宽 +5.7%、深 -8.6%、IoU 0.872），等比不可行（宽需 0.946、深需 1.094）-> 美术收窄 0.34 格、加深 0.34 格"),
    "r60_instrument_shop_o1": ("rejected_aspect_and_direction", "不接入：左墙脚 +16.5~+17.5° >5° + 接地（宽 +14.3%、深 -21.4%、IoU 0.661）-> 美术重绘 o1（前墙 -0.67° 正确）"),
    "r60_seafood_restaurant_o0": ("held_pair_orientation", "暂缓（可修）：墙体 <=2.0°、屋脊 +0.42°，接地 7.49x5.90 可用等比 1.017-1.05 + 平移修复；但成对 o1 主体方向 +20° 失败 -> o0/o1 成对保留旧图"),
    "r60_seafood_restaurant_o1": ("rejected_aspect_and_direction", "不接入：左墙脚 +20.0~+22.3°（4.31 格）>5° + 接地 9.75x4.40（宽 +21.9%、深 -26.6%、IoU 0.614）-> 美术重绘 o1"),
    "coastal_restaurant_o0": ("installed", "单朝向；墙体 <=2.68°、屋脊 <=3.24° 合格；接地面斜 2.4° 备注"),
    "r59_white_stone_cottage_o0": ("rejected_aspect", "不接入：接地 3.59x6.53（宽 -10.2%、深 +8.8%、IoU 0.830），等比不可行（宽需 >=1.05、深需 <=0.96）；檐口 +4.3~+8.9° -> 美术重绘（宽加 0.41 格、深减 0.53 格）"),
    "r59_white_stone_cottage_o1": ("rejected_aspect", "不接入：镜像 6.53x3.59（宽 +8.8%、深 -10.2%）-> 与 o0 一并重绘"),
    "fish_shop_v0_o0": ("rejected_aspect", "不接入：接地 3.58x6.45（宽 -10.4%、深 +7.5%、IoU 0.845），等比不可行；檐口 +9.5~+10.6° -> 美术重绘（宽加 0.42 格、深减 0.45 格，檐口归零）"),
    "fish_shop_v0_o1": ("rejected_appearance_and_aspect", "不接入：o1 外观与 o0 不匹配（o0 蓝顶 / o1 赤陶顶）+ 接地 4.83x6.87（宽 -20.8%、深 +14.5%、IoU 0.607）-> 美术重绘 o1"),
    "harbor_hut_o0": ("rejected_aspect", "不接入：方向 <=3.0° 合格，但接地 4.56x3.44（宽 +14.1%、深 -14.1%、IoU 0.744）-> 美术收窄 0.56 格、加深 0.56 格"),
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    fit = list(csv.DictReader(open(INP / "fit.csv", encoding="utf-8")))
    aud = list(csv.DictReader(open(ROOT / "Tools/r1162b/out/R1162B_建筑方向审计.csv", encoding="utf-8-sig")))
    info = {}
    for r in aud:
        if r["mode"] == "normal":
            info.setdefault(r["sprite_path"], dict(id=r["resource_id"], w=int(r["logical_w"]), h=int(r["logical_h"]),
                cls=r["cls"], rule=r["footprint_rule"], old_w=float(r["measured_w"] or 0), old_d=float(r["measured_d"] or 0),
                old_werr=r["width_err"], old_derr=r["depth_err"], old_ctr=r["center_offset"], old_ov=r["max_overflow"],
                old_iou=r["iou"], old_verdict=r["orientation_verdict"], old_fp=r["footprint_status"]))
    ng = {}
    for r in aud:
        if r["mode"] != "normal":
            ng.setdefault(r["sprite_path"], []).append((r["resource_id"], r["mode"], r["is_true"], r["orientation"]))
    rows, dec_rows, rem_rows, upd = [], [], [], {}
    for r in fit:
        s = r["sprite"]
        meta = info[r["baselinePath"]]
        wl, hl, cls = meta["w"], meta["h"], meta["cls"]
        sw = Image.open(INP / "source" / (r["original"] + ".png")).size[0]
        quad = lfr_quad(r, sw)
        pre, f, post, status, reason = fit_for(quad, wl, hl, cls)
        o = O[s]
        bmax = max(abs(x[2]) for x in o["body"]) if o["body"] else 0.0
        bmean = sum(abs(x[2]) * x[3] for x in o["body"]) / sum(x[3] for x in o["body"]) if o["body"] else 0.0
        rmax = max(abs(x[2]) for x in o["roof"]) if o["roof"] else 0.0
        rmean = sum(abs(x[2]) * x[3] for x in o["roof"]) / sum(x[3] for x in o["roof"]) if o["roof"] else 0.0
        verdict = "aligned"
        if bmax > 5.0 or rmax > 8.0:
            verdict = "misaligned"
        elif bmax > 3.0 or rmax > 5.0:
            verdict = "needs_review"
        if status == "passed":
            fp_status = "pass"
        elif status == "fixed_and_passed":
            fp_status = "fixable_uniform_scale"
        else:
            fp_status = "fail_" + reason
        code, txt = FIX[s]
        if code.startswith("installed") and status == "needs_redraw":
            code = "held_zero_spill_iou_conflict"
            txt = ("暂缓（约束冲突）：贴合占地零越界 s=%.4f -> 宽 %+.1f%%、深 %+.1f%%、IoU %.3f < %.2f；"
                   "原均衡 s=1.035 虽 IoU 0.913 但越界 0.065 格（破坏零越界/相邻重叠 0）-> 美术修正接地面四边形；%s") % (
                       f["s"], post["werr"] * 100, post["derr"] * 100, post["iou"], post["iou_min"], txt)
        installed = code.startswith("installed")
        if installed and status == "fixed_and_passed":
            code = "installed_with_fit"
            txt = "接入（等比 %.4f + 锚点平移居中，零越界：宽 %+.1f%%、深 %+.1f%%）：%s" % (f["s"], post["werr"] * 100, post["derr"] * 100, txt)
        elif installed:
            code = "installed_with_note"
            txt = "接入（恒等）：" + txt
        rec = dict(sprite=s, status_pack=r["status"], resource_id=meta["id"], baselinePath=r["baselinePath"], logical_w=wl, logical_h=hl, cls=cls,
                   view=r["view"], pack_scale=r["scale"], pack_uErrPct=r["uErrPct"], pack_vErrPct=r["vErrPct"],
                   rawW=round(pre["W"], 3), rawD=round(pre["D"], 3), werr_pct=round(pre["werr"] * 100, 1), derr_pct=round(pre["derr"] * 100, 1),
                   center_offset=round(pre["center"], 3), max_overflow=round(pre["ov"], 3), iou=round(pre["iou"], 3), iou_min=pre["iou_min"],
                   quad_f=("%.2f,%.2f" % quad[0]), quad_r=("%.2f,%.2f" % quad[1]), quad_b=("%.2f,%.2f" % quad[2]), quad_l=("%.2f,%.2f" % quad[3]),
                   fp_status=fp_status, s_fit=round(f["s"], 4), fit_status=status, fit_reason=reason,
                   post_werr_pct=round(post["werr"] * 100, 1) if status != "needs_redraw" else "", post_derr_pct=round(post["derr"] * 100, 1) if status != "needs_redraw" else "",
                   post_iou=round(post["iou"], 3) if status != "needs_redraw" else "",
                   body_lines="; ".join("%s off=%.2f deg=%+.2f L=%d span=%.2f" % x for x in o["body"]),
                   body_max_deg=round(bmax, 2), body_wmean_deg=round(bmean, 2),
                   roof_lines="; ".join("%s off=%.2f deg=%+.2f L=%d span=%.2f" % x for x in o["roof"]),
                   roof_max_deg=round(rmax, 2), roof_wmean_deg=round(rmean, 2),
                   secondary_lines="; ".join("%s off=%.2f deg=%+.2f L=%d span=%.2f" % x for x in o["sec"]),
                   excluded=o["excl"], body_note=o["body_note"], orientation_verdict=verdict,
                   decision=code, decision_reason=txt, ngplus_same_sprite=len(ng.get(r["baselinePath"], [])))
        rows.append(rec)
        if installed:
            s0, dx, dy = to_world(f["s"], f["du"], f["dv"])
            rec["fit_s"] = s0; rec["fit_dx"] = dx; rec["fit_dy"] = dy
            upd[(meta["id"], 1 if s.endswith("_o1") else 0)] = dict(sprite=s, orient=1 if s.endswith("_o1") else 0, s=s0, dx=dx, dy=dy, quad=quad, pre=pre, post=post)
        if not installed:
            rem_rows.append(dict(sprite=s, resource_id=meta["id"], pack_bucket=r["status"], decision=code,
                                 logical="%dx%d" % (wl, hl), measured="%.2f x %.2f" % (pre["W"], pre["D"]),
                                 width_err_pct=round(pre["werr"] * 100, 1), depth_err_pct=round(pre["derr"] * 100, 1),
                                 center_offset=round(pre["center"], 3), max_overflow=round(pre["ov"], 3), iou=round(pre["iou"], 3),
                                 body_max_deg=round(bmax, 2), roof_max_deg=round(rmax, 2), orientation_verdict=verdict,
                                 s_fit=round(f["s"], 4), required_fix=txt, evidence=o["body_note"]))
    cols = list(rows[0].keys())
    extra = ["fit_s", "fit_dx", "fit_dy"]
    with open(OUT / "R1171_geometry_audit.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=cols + extra); w.writeheader()
        for x in rows: w.writerow(x)
    dec_cols = ["sprite", "resource_id", "status_pack", "baselinePath", "logical_w", "logical_h", "cls", "decision", "decision_reason",
                "werr_pct", "derr_pct", "center_offset", "max_overflow", "iou", "s_fit", "fit_status", "fit_reason", "body_max_deg", "roof_max_deg", "orientation_verdict", "fit_s", "fit_dx", "fit_dy", "ngplus_same_sprite"]
    with open(OUT / "R1171_asset_decisions.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=dec_cols, extrasaction="ignore"); w.writeheader()
        for x in rows: w.writerow(x)
    with open(OUT / "R1171_remaining_art.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rem_rows[0].keys())); w.writeheader()
        for x in rem_rows: w.writerow(x)
    map_rows = []
    for r in fit:
        s = r["sprite"]; meta = info[r["baselinePath"]]; rec = [x for x in rows if x["sprite"] == s][0]
        oldp = ROOT / "_r1171/old_sprites" / Path(r["baselinePath"]).name
        if not oldp.exists():
            oldp = ROOT / r["baselinePath"]
        newp = INP / ("candidate" if r["status"] == "candidate" else "review") / (s + ".png")
        map_rows.append(dict(sprite=s, resource_id=meta["id"], orientation=1 if s.endswith("_o1") else 0,
                             logical="%dx%d" % (meta["w"], meta["h"]), cls=meta["cls"],
                             old_path=r["baselinePath"], old_sha256=hashlib.sha256(oldp.read_bytes()).hexdigest()[:16] if oldp.exists() else "",
                             old_measured="%.2f x %.2f" % (meta["old_w"], meta["old_d"]), old_werr_pct=meta["old_werr"], old_derr_pct=meta["old_derr"],
                             old_center=meta["old_ctr"], old_overflow=meta["old_ov"], old_iou=meta["old_iou"], old_orientation_verdict=meta["old_verdict"], old_footprint_status=meta["old_fp"],
                             new_pack_path="R1162A.zip/" + ("candidate/" if r["status"] == "candidate" else "review/") + s + ".png",
                             new_sha256=hashlib.sha256(newp.read_bytes()).hexdigest()[:16],
                             new_measured="%.2f x %.2f" % (rec["rawW"], rec["rawD"]), new_werr_pct=rec["werr_pct"], new_derr_pct=rec["derr_pct"],
                             new_center=rec["center_offset"], new_overflow=rec["max_overflow"], new_iou=rec["iou"],
                             new_body_max_deg=rec["body_max_deg"], new_roof_max_deg=rec["roof_max_deg"], new_orientation_verdict=rec["orientation_verdict"],
                             decision=rec["decision"], reason=rec["decision_reason"]))
    with open(OUT / "R1171_mapping.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(map_rows[0].keys())); w.writeheader()
        for x in map_rows: w.writerow(x)
    fits = {}
    for (rid, _o), u in upd.items():
        o = u["orient"]; pre = u["pre"]; post = u["post"]; q = u["quad"]
        e = fits.setdefault(rid, {"id": rid})
        sfx = "" if o == 0 else "1"
        e["scale" + sfx] = u["s"]; e["dx" + sfx] = u["dx"]; e["dy" + sfx] = u["dy"]
        e["rawW" + sfx] = round(pre["W"], 4); e["rawH" + sfx] = round(pre["D"], 4)
        e["rawU0" + sfx] = round(pre["u0"], 4); e["rawV0" + sfx] = round(pre["v0"], 4); e["rawU1" + sfx] = round(pre["u1"], 4); e["rawV1" + sfx] = round(pre["v1"], 4)
        e["werr" + sfx] = round(post["werr"], 4); e["derr" + sfx] = round(post["derr"], 4); e["centerErr" + sfx] = round(post["center"], 4)
        e["overflow" + sfx] = round(post["ov"], 4); e["iou" + sfx] = round(post["iou"], 4); e["fixedW" + sfx] = round(post["W"], 3); e["fixedD" + sfx] = round(post["D"], 3)
        e["groundPoly" + ("0" if o == 0 else "1")] = [round(v, 4) for p in q for v in p]
        e["iouMin" + sfx] = pre["iou_min"]
    for rid, e in fits.items():
        for k in list(e.keys()):
            if k.endswith("1") and k[:-1] in e and k not in ("id",):
                pass
        base = {k: e[k] for k in ("scale", "dx", "dy", "rawW", "rawH", "rawU0", "rawV0", "rawU1", "rawV1", "werr", "derr", "centerErr", "overflow", "iou", "fixedW", "fixedD", "iouMin", "groundPoly0") if k in e}
        for k, v in base.items():
            k1 = k[:-1] + "1" if k[-1].isdigit() else None
            if k == "groundPoly0":
                k1 = "groundPoly1"
            elif k in ("scale", "dx", "dy", "rawW", "rawH", "iou", "overflow", "werr", "derr", "centerErr", "fixedW", "fixedD", "iouMin"):
                k1 = k + "1"
            elif k in ("rawU0", "rawV0", "rawU1", "rawV1"):
                k1 = k + "1"
            if k1 and k1 not in e:
                e[k1] = v
    json.dump(fits, open(OUT / "R1171_visual_fit_updates.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    from collections import Counter
    c = Counter(x["decision"] for x in rows)
    print("decisions:", dict(c))
    print("installed files:", sum(1 for x in rows if x["decision"].startswith("installed")), "ids:", sorted(set(k[0] for k in upd)))
    for x in rows:
        print("%-28s %-9s fp=%-22s W%+6.1f D%+6.1f ctr%.3f ov%.3f IoU%.3f | body%5.2f roof%5.2f v=%-12s | %-28s s=%.4f" % (
            x["sprite"], x["status_pack"], x["fp_status"], x["werr_pct"], x["derr_pct"], x["center_offset"], x["max_overflow"], x["iou"],
            x["body_max_deg"], x["roof_max_deg"], x["orientation_verdict"], x["decision"], x["s_fit"]))
    for rid, e in fits.items():
        print("FIT", rid, json.dumps({k: v for k, v in e.items() if not k.startswith("groundPoly")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
