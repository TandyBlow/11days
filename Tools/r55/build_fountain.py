# -*- coding: utf-8 -*-
"""R55 fountain: split base/front/pools/pearl layers, generate watercolor FX textures and FX layout."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from config import SRC, SRC_FILES, OUT, PREV, FOUNTAIN, FXDIR, CANVAS, ANCHOR
from common import (clean_source_alpha, save_rgba, resize_rgba, preview_on, contact_sheet,
                    make_noise, make_soft_dot, smoothstep, decontaminate, tight_bbox)

FOOT_CENTER_LOCAL = (0.0, 2.8284271)
BASE_WIDTH_PX = 800.0  # 8 cells circle -> 1.6 world = 800 canvas px


def load_sources():
    raw02 = np.asarray(Image.open(SRC / SRC_FILES["fountain_base"]).convert("RGBA"))
    raw01 = np.asarray(Image.open(SRC / SRC_FILES["fountain_ref"]).convert("RGBA"))
    clean02 = clean_source_alpha(raw02, core_thresh=245, min_area=48, norm=250.0)
    return clean02, raw01


def find_teal_comps(src):
    a = src[..., 3].astype(np.float32)
    r, g, b = [src[..., i].astype(np.float32) for i in range(3)]
    teal = (a > 180) & (b > r + 18) & (g > r + 8) & ((g + b) * 0.5 > 105)
    n, lab, stats, cents = cv2.connectedComponentsWithStats(teal.astype(np.uint8), 8)
    comps = []
    for i in range(1, n):
        x, y, w, h, area = [int(v) for v in stats[i]]
        if area < 1000:
            continue
        comps.append(dict(mask=(lab == i), area=area, x=x, y=y, w=w, h=h,
                          cx=float(cents[i][0]), cy=float(cents[i][1])))
    comps.sort(key=lambda c: c["area"], reverse=True)
    base = max([c for c in comps if c["cy"] > 700], key=lambda c: c["area"])
    mid = max([c for c in comps if 400 < c["cy"] < 650], key=lambda c: c["area"])
    upper = max([c for c in comps if c["cy"] < 330 and c["w"] > 150], key=lambda c: c["area"])
    pearl = max([c for c in comps if c["cy"] < 260 and 30 < c["w"] < 100], key=lambda c: c["area"])
    return dict(base=base, mid=mid, upper=upper, pearl=pearl, all=comps)


def source_mapping(src):
    x0, y0, x1, y1 = tight_bbox(src, 40)
    bw = x1 - x0
    scale = BASE_WIDTH_PX / float(bw)
    cx = (x0 + x1) / 2.0
    cy_base = y1 - bw / 4.0
    cy_canvas = ANCHOR[1] - FOOT_CENTER_LOCAL[1] * 100.0  # 1150-282.8427
    return dict(x0=x0, y0=y0, x1=x1, y1=y1, bw=bw, scale=scale, cx=cx, cy_base=cy_base,
                cx_canvas=ANCHOR[0], cy_canvas=cy_canvas)


def warp_to_canvas(rgba, mp):
    a = rgba.astype(np.float32) / 255.0
    pm = np.dstack([a[..., :3] * a[..., 3:4], a[..., 3]])
    s, cx, cy = mp["scale"], mp["cx"], mp["cy_base"]
    tx = mp["cx_canvas"] - cx * s
    ty = mp["cy_canvas"] - cy * s
    M = np.array([[s, 0, tx], [0, s, ty]], dtype=np.float32)
    out = cv2.warpAffine(pm, M, (CANVAS, CANVAS), flags=cv2.INTER_LANCZOS4,
                         borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    al = np.clip(out[..., 3:4], 0, 1)
    rgb = np.where(al > 1e-4, out[..., :3] / np.maximum(al, 1e-4), 0.0)
    return (np.dstack([np.clip(rgb, 0, 1), al]) * 255.0).round().astype(np.uint8)


def make_layout(src, comps, mp):
    s = mp["scale"]
    def to_local(sx, sy):
        return ((sx - mp["cx"]) * s / 100.0, FOOT_CENTER_LOCAL[1] + (mp["cy_base"] - sy) * s / 100.0)

    def ellipse_pt(comp, fx, fy=0.0):
        cx = comp["x"] + comp["w"] / 2.0
        cy = comp["y"] + comp["h"] / 2.0
        rx, ry = comp["w"] / 2.0, comp["h"] / 2.0
        return cx + fx * rx, cy + fy * ry

    rng = np.random.default_rng(55)
    pools = {}
    for name in ["upper", "mid", "base"]:
        c = comps[name]
        cx, cy = c["x"] + c["w"] / 2.0, c["y"] + c["h"] / 2.0
        lx, ly = to_local(cx, cy)
        pools[name] = dict(x=round(lx, 4), y=round(ly, 4),
                           rx=round(c["w"] / 2.0 * s / 100.0, 4),
                           ry=round(c["h"] / 2.0 * s / 100.0, 4),
                           src=(cx, cy, c["w"] / 2.0, c["h"] / 2.0))
    pc = comps["pearl"]
    px, py = pc["x"] + pc["w"] / 2.0, pc["y"] + pc["h"] / 2.0
    plx, ply = to_local(px, py)
    pearl = dict(x=round(plx, 4), y=round(ply, 4), r=round(max(pc["w"], pc["h"]) / 2.0 * s / 100.0, 4))

    arcs, falls, splashes, ripples, sparkles = [], [], [], [], []

    def add_arc(bucket, start_src, end_src, h, t, w0, w1, alpha, drops, kind=0, phase=None):
        sx, sy = to_local(*start_src)
        ex, ey = to_local(*end_src)
        ph = float(rng.random()) if phase is None else phase
        bucket.append(dict(sx=round(sx, 4), sy=round(sy, 4), ex=round(ex, 4), ey=round(ey, 4),
                           h=round(h, 4), t=round(t, 4), w0=round(w0, 4), w1=round(w1, 4),
                           alpha=round(alpha, 3), phase=round(ph, 3), drops=int(drops), kind=int(kind)))

    def add_splash(x_src, y_src, size, strength=1.0, period=None, phase=None, tex=None):
        lx, ly = to_local(x_src, y_src)
        splashes.append(dict(x=round(lx, 4), y=round(ly, 4), size=round(size, 4),
                             phase=round(float(rng.random()) if phase is None else phase, 3),
                             period=round(float(period if period else rng.uniform(0.95, 1.45)), 3),
                             tex=int(rng.integers(0, 3)) if tex is None else tex,
                             strength=round(strength, 3)))

    def add_ripple(x_src, y_src, rx, ry, alpha=0.34, period=None, phase=None):
        lx, ly = to_local(x_src, y_src)
        ripples.append(dict(x=round(lx, 4), y=round(ly, 4), rx=round(rx, 4), ry=round(ry, 4),
                            alpha=round(alpha, 3),
                            phase=round(float(rng.random()) if phase is None else phase, 3),
                            period=round(float(period if period else rng.uniform(2.6, 4.6)), 3)))

    up_c, mid_c, base_c = comps["upper"], comps["mid"], comps["base"]
    up_cx, up_cy = up_c["x"] + up_c["w"] / 2.0, up_c["y"] + up_c["h"] / 2.0
    mid_cx, mid_cy = mid_c["x"] + mid_c["w"] / 2.0, mid_c["y"] + mid_c["h"] / 2.0
    base_cx, base_cy = base_c["x"] + base_c["w"] / 2.0, base_c["y"] + base_c["h"] / 2.0

    # 1) top jets: arc from behind shell top into the upper basin
    top_start = (623.0, 158.0)
    for fx, hh, tt, w0 in [(-0.86, 1.02, 0.96, 0.135), (-0.60, 0.88, 0.86, 0.150),
                           (-0.33, 0.76, 0.78, 0.160), (0.33, 0.76, 0.80, 0.160),
                           (0.60, 0.90, 0.88, 0.150), (0.86, 1.04, 0.98, 0.135)]:
        ex, ey = ellipse_pt(up_c, fx, 0.35)
        st = (top_start[0] + fx * 8.0, top_start[1] + abs(fx) * 10.0)
        add_arc(arcs, st, (ex, ey), hh, tt, w0, w0 * 0.45, 0.86, 6, kind=0)
        add_splash(ex, ey, 0.26 + 0.07 * abs(fx), strength=0.75, period=1.05)
    # central compact jets
    for fx, tt in [(-0.10, 0.72), (0.12, 0.76)]:
        ex, ey = ellipse_pt(up_c, fx, 0.15)
        add_arc(arcs, (623.0 + fx * 14.0, 150.0), (ex, ey), 0.98, tt, 0.105, 0.045, 0.8, 4, kind=0)
        add_splash(ex, ey, 0.20, strength=0.6, period=0.9)

    # 2) upper bowl -> middle bowl: fine veil polyline + side streams
    top_pts, bot_pts = [], []
    for k in range(25):
        t = -0.96 + 1.92 * k / 24.0
        w = math.sqrt(max(0.0, 1.0 - t * t))
        top_x = 623.0 + 162.0 * t
        top_y = 316.0 + 44.0 * w
        bot_x = mid_cx + 315.0 * t
        bot_y = mid_cy + 0.62 * 75.5 * w + 8.0
        top_pts.append(dict(x=round(to_local(top_x, top_y)[0], 4), y=round(to_local(top_x, top_y)[1], 4)))
        bot_pts.append(dict(x=round(to_local(bot_x, bot_y)[0], 4), y=round(to_local(bot_x, bot_y)[1], 4)))
    veil = dict(top=top_pts, bottom=bot_pts, alpha=0.55)
    for k, t in enumerate([-0.86, -0.58, -0.30, 0.0, 0.30, 0.58, 0.86]):
        w = math.sqrt(max(0.0, 1.0 - t * t))
        tx, ty = 623.0 + 162.0 * t, 316.0 + 44.0 * w
        bx, by = mid_cx + 315.0 * t, mid_cy + 0.62 * 75.5 * w + 8.0
        add_arc(falls, (tx, ty), (bx, by), 0.06 + 0.03 * abs(t), 0.46 + 0.10 * abs(t),
                0.072, 0.030, 0.68, 3, kind=1)
        add_splash(bx, by - 4.0, 0.22 + 0.05 * (1 - abs(t)), strength=0.65, period=0.86 + 0.1 * abs(t))
    # side streams beyond bowl silhouette
    for st, end, hh in [((485, 322), (452, 438), 0.16), ((505, 332), (486, 454), 0.11),
                        ((762, 322), (798, 438), 0.16), ((744, 332), (764, 454), 0.11)]:
        add_arc(falls, st, end, hh, 0.58, 0.090, 0.045, 0.72, 4, kind=2)
        add_splash(end[0], end[1], 0.32, strength=0.8, period=1.15)

    # 3) middle bowl -> base pool: natural falls around the rim
    rim_cx, rim_cy, rim_rx, rim_ry = 626.0, 455.0, 372.0, 92.0
    fall_specs = [(258, 0.58, 0.125), (322, 0.54, 0.105), (402, 0.46, 0.080),
                  (468, 0.56, 0.070), (786, 0.56, 0.070), (848, 0.46, 0.080),
                  (922, 0.54, 0.105), (986, 0.58, 0.125)]
    for tx, tt, w0 in fall_specs:
        dx = tx - base_cx
        rel = np.clip(abs(dx) / (base_c["w"] / 2.0), 0.0, 0.92)
        ey = base_cy + 0.70 * (base_c["h"] / 2.0) * math.sqrt(max(0.0, 1.0 - rel * rel))
        rdx = np.clip(dx * 0.84, -rim_rx * 0.94, rim_rx * 0.94)
        sy = rim_cy + rim_ry * math.sqrt(max(0.0, 1.0 - (rdx / rim_rx) ** 2)) + 6.0
        sx = 626.0 + rdx
        add_arc(falls, (sx, sy), (tx, ey), 0.08 + 0.05 * rel, tt, w0, w0 * 0.42, 0.80, 5, kind=3)
        add_splash(tx, ey + 4.0, 0.36 + 0.20 * rel, strength=0.95, period=1.2 + 0.15 * rel)
        add_ripple(tx, ey, 0.70 + 0.35 * rel, 0.21 + 0.12 * rel, alpha=0.30,
                   period=3.2 + 0.8 * rel)

    # ambient ripples on the three pools
    for fx in [-0.55, 0.10, 0.62]:
        add_ripple(up_cx + fx * up_c["w"] / 2, up_cy + 6.0, 0.36, 0.065, alpha=0.32, period=2.8)
    for fx, fy, rr in [(-0.52, 0.12, 0.9), (-0.12, -0.18, 0.7), (0.25, 0.08, 1.0), (0.62, 0.10, 0.75)]:
        add_ripple(mid_cx + fx * mid_c["w"] / 2, mid_cy + fy * mid_c["h"] / 2,
                   rr, rr * 0.27, alpha=0.30, period=3.4 + 0.5 * fx)
    for fx, fy, rr in [(-0.56, 0.14, 1.55), (-0.22, -0.10, 1.15), (0.10, 0.24, 1.35),
                       (0.42, 0.02, 1.25), (0.70, 0.12, 1.05), (0.0, -0.22, 0.8)]:
        add_ripple(base_cx + fx * base_c["w"] / 2, base_cy + fy * base_c["h"] / 2,
                   rr, rr * 0.31, alpha=0.28, period=3.8 + 0.6 * abs(fx))

    # sparkles scattered inside water pools
    for _ in range(16):
        tier = rng.choice(["base", "base", "mid", "mid", "upper"])
        c = comps[tier]
        ang = rng.uniform(0, 2 * math.pi)
        rad = math.sqrt(rng.uniform(0.02, 0.82))
        sx = c["x"] + c["w"] / 2 + math.cos(ang) * rad * c["w"] / 2 * 0.9
        sy = c["y"] + c["h"] / 2 + math.sin(ang) * rad * c["h"] / 2 * 0.85
        lx, ly = to_local(sx, sy)
        sparkles.append(dict(x=round(lx, 4), y=round(ly, 4),
                             size=round(float(rng.uniform(0.07, 0.15)), 4),
                             phase=round(float(rng.random()), 3),
                             period=round(float(rng.uniform(2.8, 6.8)), 3)))

    pool_list = [dict(x=pools[n]["x"], y=pools[n]["y"], rx=pools[n]["rx"], ry=pools[n]["ry"])
                 for n in ["upper", "mid", "base"]]
    return dict(arcs=arcs, falls=falls, veil=veil, splashes=splashes, ripples=ripples,
                sparkles=sparkles, pools=pool_list, pearl=pearl,
                scale=mp["scale"], map_center=[mp["cx"], mp["cy_base"]])


# ---------------- watercolor FX textures ----------------
def periodic_1d(n, freqs=(1, 2, 3, 5, 8), seed=0, gain=0.65):
    rng = np.random.default_rng(seed)
    x = np.linspace(0, 2 * np.pi, n, endpoint=False)
    out = np.zeros(n, np.float32)
    amp = 1.0
    tot = 0.0
    for f in freqs:
        out += np.sin(x * f + rng.uniform(0, 2 * np.pi)) * amp
        tot += amp
        amp *= gain
    out = out / max(tot, 1e-5)
    return (out - out.min()) / max(out.max() - out.min(), 1e-5)


def make_stream_strip(w=512, h=64):
    y = np.arange(h)[:, None].astype(np.float32)
    x = np.arange(w)[None, :].astype(np.float32)
    cy = h * 0.5
    wob = (periodic_1d(w, (1, 2, 3, 5), 11) - 0.5) * h * 0.16
    cyline = cy + wob[None, :]
    half_w = h * (0.22 + 0.11 * periodic_1d(w, (1, 2, 4, 7), 12))[None, :]
    d = np.abs(y - cyline) / np.maximum(half_w, 1e-3)
    core = np.clip(1.0 - d, 0, 1) ** 0.75
    edge = np.clip(1.45 - d, 0, 1)
    grain = make_noise(h, w, scales=(6, 14, 32), seed=13)
    # periodic break-up along length
    br = periodic_1d(w, (2, 3, 5, 9, 13), 14)[None, :]
    alpha = edge * (0.36 + 0.48 * br) * (0.72 + 0.45 * grain)
    alpha *= np.clip(1.15 - d * 0.55, 0, 1)
    white = np.clip(core * 1.15, 0, 1)
    rgb = np.zeros((h, w, 3), np.float32)
    deep = np.array([118, 186, 208], np.float32)
    mid = np.array([188, 229, 238], np.float32)
    hi = np.array([250, 253, 250], np.float32)
    t = np.clip(core * 0.95 + 0.25 * grain, 0, 1)[..., None]
    rgb = deep * (1 - t) + mid * t
    rgb = np.where(white[..., None] > 0.62, hi * 0.92 + rgb * 0.08, rgb)
    out = np.dstack([rgb, np.clip(alpha, 0, 1) * 255]).round().astype(np.uint8)
    return out


def make_veil_strip(w=128, h=512):
    y = np.arange(h)[:, None].astype(np.float32)
    x = np.arange(w)[None, :].astype(np.float32)
    # seamless vertical column streaks
    col_n = periodic_1d(w, (1, 2, 4, 7, 11), 21)[None, :]
    streak = np.abs(np.sin((x / w) * np.pi * 10 + col_n * 2.4)) ** 2.2
    streak = np.broadcast_to(streak, (h, w))
    fine = 0.45 + 0.55 * periodic_1d(w, (3, 5, 8, 13), 22)[None, :]
    flow = periodic_1d(h, (1, 2, 3, 5, 8), 23)[:, None]
    grain = make_noise(h, w, scales=(8, 24, 48), seed=24)
    alpha = (0.20 + 0.50 * streak) * fine * (0.55 + 0.55 * flow) * (0.8 + 0.3 * grain)
    alpha *= (0.75 + 0.25 * np.sin((y / h) * np.pi))
    rgb = np.zeros((h, w, 3), np.float32)
    deep = np.array([138, 201, 221], np.float32)
    light = np.array([241, 251, 252], np.float32)
    t = np.clip(streak * 1.1, 0, 1)[..., None]
    rgb = deep * (1 - t) + light * t
    out = np.dstack([rgb, np.clip(alpha, 0, 1) * 215]).round().astype(np.uint8)
    return out


def make_splash(size=128, seed=0, variant=0):
    rng = np.random.default_rng(seed + variant * 17)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    x = (xx + 0.5 - size / 2) / (size / 2)
    y = (yy + 0.5 - size / 2) / (size / 2)
    r = np.sqrt(x * x + y * y)
    ang = np.arctan2(y, x)
    n = make_noise(size, size, scales=(6, 14, 30), seed=seed + variant)
    a = np.zeros((size, size), np.float32)
    rgb = np.zeros((size, size, 3), np.float32)
    base = np.array([150, 208, 226], np.float32)
    light = np.array([250, 253, 252], np.float32)
    # irregular foam crown
    lobes = 0.55 + 0.45 * np.sin(ang * (5 + variant * 2) + n * 5.0 + variant)
    crown = np.clip((0.82 - r * (1.05 + 0.25 * lobes)) * 3.2, 0, 1) * np.clip(1.15 - r, 0, 1)
    crown *= (0.55 + 0.65 * n)
    a = np.maximum(a, crown * 0.85)
    rgb = base * (1 - crown[..., None]) + light * crown[..., None]
    # little flung droplets around
    for _ in range(10 + variant * 3):
        da = rng.uniform(0, 2 * np.pi)
        dr = rng.uniform(0.42, 0.92)
        cx, cy = size / 2 + np.cos(da) * dr * size / 2, size / 2 + np.sin(da) * dr * size / 2
        rad = rng.uniform(1.2, 3.4)
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        m = np.clip(1 - (d - rad) / 1.6, 0, 1) * rng.uniform(0.5, 0.95)
        a = np.maximum(a, m)
        rgb = np.where(m[..., None] > 0.05, light * 0.85 + rgb * 0.15, rgb)
    # bright center foam
    center = np.clip(1 - r / 0.34, 0, 1) ** 1.4 * 0.85
    a = np.maximum(a, center)
    rgb = np.where(center[..., None] > 0.10, light, rgb)
    a = np.clip(a * 1.1, 0, 1) * 235
    return np.dstack([np.clip(rgb, 0, 255), a]).round().astype(np.uint8)


def make_ripple(w=256, h=128):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = (xx + 0.5 - w / 2) / (w / 2)
    y = (yy + 0.5 - h / 2) / (h / 2)
    r = np.sqrt(x * x + y * y)
    ang = np.arctan2(y, x)
    n = make_noise(h, w, scales=(6, 16, 40), seed=31)
    ring = np.clip(1 - np.abs(r - 0.78 + (n - 0.5) * 0.10) / 0.13, 0, 1)
    ring = ring ** 1.4
    break_up = 0.55 + 0.45 * np.sin(ang * 7 + n * 3.0)
    inner = np.clip(1 - np.abs(r - 0.55) / 0.08, 0, 1) * 0.30
    a = np.clip(ring * break_up + inner, 0, 1) * 0.9
    rgb = np.zeros((h, w, 3), np.float32)
    deep = np.array([156, 214, 229], np.float32)
    light = np.array([248, 253, 252], np.float32)
    t = np.clip(ring * 1.2, 0, 1)[..., None]
    rgb = deep * (1 - t) + light * t
    out = np.dstack([rgb, a * 235]).round().astype(np.uint8)
    return out


def make_sparkle(size=64, seed=0):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    x = (xx + 0.5 - size / 2) / (size / 2)
    y = (yy + 0.5 - size / 2) / (size / 2)
    n = make_noise(size, size, scales=(4, 10, 20), seed=seed)
    core = np.clip(1 - np.sqrt(x * x + y * y) / 0.30, 0, 1) ** 1.8
    cross = (np.clip(1 - np.abs(x) / 0.10, 0, 1) * np.clip(1 - np.abs(y) / 0.95, 0, 1) +
             np.clip(1 - np.abs(y) / 0.10, 0, 1) * np.clip(1 - np.abs(x) / 0.95, 0, 1))
    diag = (np.clip(1 - np.abs(x - y) / 0.07, 0, 1) + np.clip(1 - np.abs(x + y) / 0.07, 0, 1)) * np.clip(1 - np.sqrt(x * x + y * y), 0, 1) * 0.35
    a = np.clip(core * 1.2 + cross * 0.55 + diag, 0, 1) * (0.75 + 0.35 * n)
    rgb = np.zeros((size, size, 3), np.float32)
    rgb[..., 0] = 250; rgb[..., 1] = 252; rgb[..., 2] = 246
    out = np.dstack([rgb, np.clip(a, 0, 1) * 240]).round().astype(np.uint8)
    return out


def make_light_pool(w=256, h=160):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x = (xx + 0.5 - w / 2) / (w / 2)
    y = (yy + 0.5 - h / 2) / (h / 2)
    r = np.sqrt(x * x + y * y)
    n = make_noise(h, w, scales=(12, 30), seed=41)
    a = (1 - smoothstep(np.clip((r - 0.20 + (n - 0.5) * 0.08) / 0.80, 0, 1))) ** 1.35
    out = np.zeros((h, w, 4), np.uint8)
    out[..., :3] = 255
    out[..., 3] = (np.clip(a, 0, 1) * 255).astype(np.uint8)
    return out


def make_glow(size=256):
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    x = (xx + 0.5 - size / 2) / (size / 2)
    y = (yy + 0.5 - size / 2) / (size / 2)
    r = np.sqrt(x * x + y * y)
    n = make_noise(size, size, scales=(12, 32), seed=51)
    a = (1 - smoothstep(np.clip((r - 0.05 + (n - 0.5) * 0.06) / 0.95, 0, 1))) ** 1.6
    out = np.zeros((size, size, 4), np.uint8)
    out[..., :3] = 255
    out[..., 3] = (np.clip(a, 0, 1) * 255).astype(np.uint8)
    return out


def write_fx_textures():
    FXDIR.mkdir(parents=True, exist_ok=True)
    save_rgba(FXDIR / "stream_strip.png", make_stream_strip())
    save_rgba(FXDIR / "veil_strip.png", make_veil_strip())
    for i in range(3):
        save_rgba(FXDIR / f"splash_{i}.png", make_splash(128, seed=60, variant=i))
    save_rgba(FXDIR / "ripple_ring.png", make_ripple())
    save_rgba(FXDIR / "sparkle_0.png", make_sparkle(64, 70))
    save_rgba(FXDIR / "sparkle_1.png", make_sparkle(64, 71))
    save_rgba(FXDIR / "soft_glow.png", make_glow())
    save_rgba(FXDIR / "lamp_light_pool.png", make_light_pool())
    save_rgba(FXDIR / "soft_dot.png", make_soft_dot(128, 1.8))


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    FOUNTAIN.mkdir(parents=True, exist_ok=True); FXDIR.mkdir(parents=True, exist_ok=True)
    src, raw01 = load_sources()
    save_rgba(OUT / "fountain_clean_02.png", src)
    comps = find_teal_comps(src)
    mp = source_mapping(src)
    print("mapping", {k: round(v, 2) for k, v in mp.items()})

    # masks
    masks = {}
    for name in ["upper", "mid", "base"]:
        m = comps[name]["mask"].astype(np.uint8)
        m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)))
        masks[name] = m > 0
    pool_union = masks["upper"] | masks["mid"] | masks["base"]
    pool_d = ndi.binary_dilation(pool_union, iterations=2)
    pool_soft = np.clip(ndi.gaussian_filter(pool_d.astype(np.float32), 1.1), 0, 1)

    pc = comps["pearl"]
    yy, xx = np.mgrid[0:src.shape[0], 0:src.shape[1]]
    pcx, pcy = pc["x"] + pc["w"] / 2.0, pc["y"] + pc["h"] / 2.0
    prx, pry = pc["w"] / 2.0 + 2.0, pc["h"] / 2.0 + 2.0
    pearl_m = (((xx - pcx) / prx) ** 2 + ((yy - pcy) / pry) ** 2) <= 1.0
    pearl_soft = np.clip(ndi.gaussian_filter(pearl_m.astype(np.float32), 1.0), 0, 1)

    sa = src.astype(np.float32)
    base_layer = src.copy()
    pools_layer = src.copy(); pools_layer[..., 3] = np.clip(sa[..., 3] * pool_soft, 0, 255).round().astype(np.uint8)
    front_layer = src.copy(); front_layer[..., 3] = np.clip(sa[..., 3] * (1 - pool_soft) * (1 - pearl_soft), 0, 255).round().astype(np.uint8)
    pearl_layer = src.copy(); pearl_layer[..., 3] = np.clip(sa[..., 3] * pearl_soft, 0, 255).round().astype(np.uint8)

    for name, layer in [("base", base_layer), ("pools", pools_layer), ("front", front_layer), ("pearls", pearl_layer)]:
        save_rgba(OUT / f"fountain_{name}_sr.png", layer)
        warped = warp_to_canvas(layer, mp)
        save_rgba(FOUNTAIN / f"r55_fountain_{name}.png", warped)
        print("layer", name, tight_bbox(warped, 8))

    layout = make_layout(src, comps, mp)
    (FOUNTAIN / "fountain_fx_layout.json").write_text(json.dumps(layout, ensure_ascii=False, indent=1), encoding="utf-8")
    (OUT / "fountain_meta.json").write_text(json.dumps(dict(mapping=mp, pearl=layout["pearl"], pools=layout["pools"]), ensure_ascii=False, indent=2), encoding="utf-8")
    write_fx_textures()

    # previews: layer stack + masks
    base_c = np.asarray(Image.open(FOUNTAIN / "r55_fountain_base.png").convert("RGBA"))
    pool_c = np.asarray(Image.open(FOUNTAIN / "r55_fountain_pools.png").convert("RGBA"))
    front_c = np.asarray(Image.open(FOUNTAIN / "r55_fountain_front.png").convert("RGBA"))
    pearl_c = np.asarray(Image.open(FOUNTAIN / "r55_fountain_pearls.png").convert("RGBA"))
    tiles, labels = [], []
    for bgc, bn in [((24, 28, 34), "dark"), ((118, 156, 76), "grass")]:
        for name, arr in [("base", base_c), ("front", front_c), ("pools", pool_c), ("pearls", pearl_c)]:
            tiles.append(preview_on(bgc, arr, size=(420, 420), crop=(200, 300, 1000, 1100)))
            labels.append(f"{name}_{bn}")
    contact_sheet(tiles, 4, 420, 420, PREV / "fountain_layers_sheet.jpg", labels)
    # fx textures sheet on dark
    tiles, labels = [], []
    for name in ["stream_strip.png", "veil_strip.png", "splash_0.png", "splash_1.png", "ripple_ring.png", "sparkle_0.png", "soft_glow.png"]:
        arr = np.asarray(Image.open(FXDIR / name).convert("RGBA"))
        tiles.append(preview_on((28, 46, 60), arr, size=(320, 240)))
        labels.append(name)
    contact_sheet(tiles, 4, 320, 240, PREV / "fountain_fx_sheet.jpg", labels)
    # arclength/pool layout overlay on source
    ov = preview_on((28, 45, 55), src).copy()
    d = ImageDraw.Draw(ov)
    s = mp["scale"]; cx, cy = mp["cx"], mp["cy_base"]
    def back(p):
        return (cx + p[0] * 100.0 / s, cy - (p[1] - FOOT_CENTER_LOCAL[1]) * 100.0 / s)
    for kind, col in [("arcs", (255, 235, 120)), ("falls", (120, 240, 255))]:
        for it in layout[kind]:
            pts = []
            s0, e0 = (it["sx"], it["sy"]), (it["ex"], it["ey"])
            for k in range(21):
                t = k / 20.0
                x = s0[0] + (e0[0] - s0[0]) * t
                y = s0[1] + (e0[1] - s0[1]) * t + 4 * it["h"] * t * (1 - t)
                pts.append(back((x, y)))
            d.line(pts, fill=col, width=2)
    for sp in layout["splashes"]:
        x, y = back((sp["x"], sp["y"])); r = sp["size"] * 100 / s * 0.6
        d.ellipse([x - r, y - r, x + r, y + r], outline=(255, 255, 255))
    ov.save(PREV / "fountain_layout_overlay.jpg", quality=92)


if __name__ == "__main__":
    main()
