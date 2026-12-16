# -*- coding: utf-8 -*-
"""R57 road tile math: analytic boundary, curb strip sampling, fringe/decor, sprite compositing."""
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from config import (W, H, PAD, CX, CY, PX_CELL, HY_CELL, EDGE_INSET, EDGE_WOBBLE, CURB_W,
                    ROUND_K, CHAMFER_CUT, GRASS_BAND, FRONT_H, W_OUT, SIDE_W,
                    ROAD_TILE_U, ROAD_TILE_V, SIDE_TILE_U, SIDE_TILE_V)

BITS = [1, 2, 4, 8]          # +x, +y, -x, -y
SIDE_NAMES = ["px", "py", "mx", "my"]
PHASES = [(0.6, 1.9, 0.3), (2.1, 0.4, 1.7), (4.0, 2.6, 0.9), (5.2, 3.3, 2.4)]


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def grid_coords(ss=1):
    """Pixel-center grid coordinates for the road tile canvas (local gx, gy)."""
    xs = (np.arange(W * ss) + 0.5) / ss
    ys = (np.arange(H * ss) + 0.5) / ss
    px, py = np.meshgrid(xs, ys)
    A = (px - CX) / PX_CELL
    B = (CY - py) / HY_CELL
    return (A + B) * 0.5, (B - A) * 0.5, px, py


def edge_curve(side_idx, t):
    p0, p1, p2 = PHASES[side_idx]
    w = (0.55 * np.sin(np.pi * t + p0) + 0.30 * np.sin(2 * np.pi * t + p1) + 0.15 * np.sin(3 * np.pi * t + p2))
    return EDGE_INSET + EDGE_WOBBLE * w


def side_field(side_idx, gx, gy, fade_lo=False, fade_hi=False):
    """Positive distance (grid cells) inside the side boundary + boundary inset curve e(t)."""
    if side_idx == 0:      # +x : gx = 2 - e(gy)
        t, d_raw, e = gy, (2.0 - gx), edge_curve(0, gy)
    elif side_idx == 1:    # +y : gy = 2 - e(gx)
        t, d_raw, e = gx, (2.0 - gy), edge_curve(1, gx)
    elif side_idx == 2:    # -x : gx = e(gy)
        t, d_raw, e = gy, gx, edge_curve(2, gy)
    else:                  # -y : gy = e(gx)
        t, d_raw, e = gx, gy, edge_curve(3, gx)
    if fade_lo:
        e = e * smoothstep(t / 0.40)
    if fade_hi:
        e = e * (1.0 - smoothstep((t - 1.60) / 0.40))
    return d_raw - e, e


def combine_sides(dlist, corner_style="round", active_idx=None):
    """Combine per-side inside distances into one shape distance (round smin or chamfer)."""
    if not dlist:
        return np.full_like(next(iter(dlist.values())) if dlist else np.zeros(1), 6.0)
    vals = list(dlist.values())
    if corner_style == "round":
        d = vals[0]
        for v in vals[1:]:
            d = smin(d, v, ROUND_K)
        return d
    d = vals[0]
    for v in vals[1:]:
        d = np.minimum(d, v)
    idxs = sorted(dlist.keys())
    for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
        if a in dlist and b in dlist:
            dc = (dlist[a] + dlist[b] - CHAMFER_CUT) / math.sqrt(2.0)
            d = np.minimum(d, dc)
    return d


def guard_band(gx, gy):
    return smoothstep(np.minimum(np.minimum(gx + 0.03, 2.03 - gx), np.minimum(gy + 0.03, 2.03 - gy)) / 0.012)


def base_fields(gx, gy, mask, corner_style="round"):
    active = [i for i, b in enumerate(BITS) if not (mask & b)]
    dlist = {}
    for i in active:
        # perpendicular side at t=0 / t=2
        lo = (i - 1) % 4 if i in (0, 2) else (2 if i == 1 else 2)
        # explicit mapping per side
        if i == 0:  prev, nxt = 3, 1      # +x: t=gy -> -y at 0, +y at 2
        elif i == 1: prev, nxt = 2, 0     # +y: t=gx -> -x at 0, +x at 2
        elif i == 2: prev, nxt = 3, 1     # -x: t=gy
        else: prev, nxt = 2, 0            # -y: t=gx
        fade_lo = bool(mask & BITS[prev])
        fade_hi = bool(mask & BITS[nxt])
        d, e = side_field(i, gx, gy, fade_lo, fade_hi)
        dlist[i] = d
    return dlist, combine_sides(dlist, corner_style)


def sample_tex(tex, u, v):
    th, tw = tex.shape[:2]
    x = (u % 1.0) * tw - 0.5
    y = (v % 1.0) * th - 0.5
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[..., None]
    fy = (y - y0)[..., None]
    x1 = (x0 + 1) % tw
    y1 = (y0 + 1) % th
    x0 %= tw
    y0 %= th
    c00 = tex[y0, x0].astype(np.float32)
    c10 = tex[y0, x1].astype(np.float32)
    c01 = tex[y1, x0].astype(np.float32)
    c11 = tex[y1, x1].astype(np.float32)
    return (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy


def sample_strip(strip, u, v):
    """Curb strip: u wraps (period 4 stones = 2 cells), v in [0,1] across all rows (top + front)."""
    h, w = strip.shape[:2]
    x = (u % 1.0) * w - 0.5
    y = np.clip(v, 0.0, 1.0) * (h - 1)
    x0 = np.floor(x).astype(int)
    y0 = np.floor(y).astype(int)
    fx = (x - x0)[..., None]
    fy = (y - y0)[..., None]
    x1 = (x0 + 1) % w
    x0 %= w
    y1 = np.clip(y0 + 1, 0, h - 1)
    c00 = strip[y0, x0].astype(np.float32)
    c10 = strip[y0, x1].astype(np.float32)
    c01 = strip[y1, x0].astype(np.float32)
    c11 = strip[y1, x1].astype(np.float32)
    return (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy


def along_of(side_idx, gx, gy):
    return gy if side_idx in (0, 2) else gx


def side_world_dist(side_idx, gx, gy):
    """Raw grid-coordinate distance from the side boundary line (ignores e)."""
    if side_idx == 0: return 2.0 - gx
    if side_idx == 1: return 2.0 - gy
    if side_idx == 2: return gx
    return gy


TOP_ROWS = 192
FRONT_ROWS = 64


def curb_top_color(strip, side_idx, gx, gy, d_norm):
    a = along_of(side_idx, gx, gy)
    u = (a / 2.0) % 1.0
    front_at_hi = side_idx in (0, 1)
    vf = d_norm if front_at_hi else (1.0 - d_norm)
    v = vf * (TOP_ROWS - 1) / (strip.shape[0] - 1)
    return sample_strip(strip, u, v)


def curb_front_color(strip, side_idx, gx, gy, delta):
    a = along_of(side_idx, gx, gy)
    u = (a / 2.0) % 1.0
    v = (TOP_ROWS + np.clip(delta / FRONT_H, 0, 1) * (FRONT_ROWS - 1)) / (strip.shape[0] - 1)
    return sample_strip(strip, u, v)


def draw_decor(gx, gy, active_dlist, S_shape, seed, density=1.0, ss=3):
    """Grass tufts / tiny flowers / pebbles just outside disconnected boundaries (drawn at 3x)."""
    rng = np.random.RandomState(seed)
    ov = Image.new("RGBA", (W * ss, H * ss), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)

    def grid_to_px(x, y):
        return ((CX + (x - y) * PX_CELL) * ss, (CY - (x + y) * HY_CELL) * ss)

    for side_idx, d in active_dlist.items():
        sx = ((1 if side_idx in (0, 2) else 0) * 0)  # unused placeholder
        # boundary curve parameterized by t in [0.2, 1.8]
        n_tufts = max(1, int(round(rng.randint(2, 4) * density)))
        for _ in range(n_tufts):
            t = rng.uniform(0.25, 1.75)
            off = rng.uniform(0.03, 0.12)
            if side_idx == 0:
                x, y = 2.0 - edge_curve(0, t) + off, t
                nx, ny = 1.0, 0.0
            elif side_idx == 1:
                x, y = t, 2.0 - edge_curve(1, t) + off
                nx, ny = 0.0, 1.0
            elif side_idx == 2:
                x, y = edge_curve(2, t) - off, t
                nx, ny = -1.0, 0.0
            else:
                x, y = t, edge_curve(3, t) - off
                nx, ny = 0.0, -1.0
            # screen outward normal (from grid normal)
            nsx, nsy = (nx - ny) * PX_CELL, -(nx + ny) * HY_CELL
            nl = math.hypot(nsx, nsy)
            nsx, nsy = nsx / nl, nsy / nl
            tsx, tsy = -nsy, nsx
            ox, oy = grid_to_px(x, y)
            nblades = rng.randint(4, 6)
            maxlen = max(2.5, (0.30 - off) * 155.0)
            for _b in range(nblades):
                tan = rng.uniform(-9.0, 9.0) * ss
                bx = ox + tsx * tan + nsx * rng.uniform(0.0, 4.0) * ss
                by = oy + tsy * tan + nsy * rng.uniform(0.0, 4.0) * ss
                L = min(maxlen * ss, rng.uniform(16.0, 38.0) * ss)
                lean = rng.uniform(-0.5, 0.5)
                dx = (nsx + tsx * lean) * L
                dy = (nsy + tsy * lean) * L
                wb = rng.uniform(2.2, 3.6) * ss
                px1, py1 = -tsy * wb, tsx * wb
                g = rng.randint(132, 190)
                col = (int(g * 0.68), min(255, g + 16), int(g * 0.27), 255)
                dr.polygon([(bx - px1, by - py1), (bx + px1, by + py1),
                            (bx + dx + px1 * 0.22, by + dy + py1 * 0.22),
                            (bx + dx - px1 * 0.22, by + dy - py1 * 0.22)], fill=col)
            if rng.random() < 0.32:
                fx = ox + nsx * rng.uniform(5, 13) * ss + tsx * rng.uniform(-6, 6) * ss
                fy = oy + nsy * rng.uniform(5, 13) * ss + tsy * rng.uniform(-6, 6) * ss
                for _f in range(rng.randint(2, 4)):
                    px = fx + rng.uniform(-10, 10) * ss
                    py = fy + rng.uniform(-8, 5) * ss
                    r = rng.uniform(3.0, 4.4) * ss
                    fc = (255, 252, 240, 250) if rng.random() < 0.78 else (255, 228, 120, 250)
                    dr.ellipse([px - r * 1.5, py - r, px + r * 1.5, py + r], fill=fc)
                    dr.ellipse([px - r * 0.5, py - r * 0.45, px + r * 0.5, py + r * 0.45], fill=(240, 188, 62, 250))
        if rng.random() < 0.45:
            t = rng.uniform(0.3, 1.7)
            off = rng.uniform(0.04, 0.12)
            if side_idx == 0: x, y = 2.0 - edge_curve(0, t) + off, t
            elif side_idx == 1: x, y = t, 2.0 - edge_curve(1, t) + off
            elif side_idx == 2: x, y = edge_curve(2, t) - off, t
            else: x, y = t, edge_curve(3, t) - off
            ox, oy = grid_to_px(x, y)
            rx = rng.uniform(4.5, 8.0) * ss
            ry = rx * rng.uniform(0.5, 0.68)
            tone = rng.randint(168, 208)
            pts = []
            for k in range(10):
                th = k / 10.0 * 2 * math.pi
                pts.append((ox + rx * math.cos(th), oy + ry * math.sin(th)))
            dr.polygon(pts, fill=(tone, int(tone * 0.93), int(tone * 0.80), 250))
            dr.ellipse([ox - rx * 0.6, oy - ry * 0.6, ox + rx * 0.6, oy + ry * 0.2],
                       fill=(min(255, tone + 24), min(255, int(tone * 0.98) + 20), min(255, int(tone * 0.86) + 14), 250))
    ov = ov.resize((W, H), Image.Resampling.LANCZOS)
    return np.asarray(ov).astype(np.float32)


def fringe_layer(gx, gy, d, seed, density=1.0, band=GRASS_BAND):
    """Soft shadow/grass fringe outside the shape boundary; returns premultiplied color, alpha."""
    t = np.clip(-d, 0.0, None)
    s1 = seed % 97
    n = 0.5 + 0.30 * np.sin(gx * 7.3 + gy * 4.1 + s1 * 0.7) + 0.22 * np.sin(gx * 13.7 - gy * 11.2 + s1 * 1.3)
    fade = 1.0 - smoothstep((t - 0.03) / band)
    irregular = np.clip(0.62 + 0.38 * n, 0, 1) * density
    a = fade * irregular * (1.0 - smoothstep(d / 0.004 + 0.5))  # zero inside shape
    # near-boundary grounded shadow -> grass blend
    shadow_c = np.array([78, 94, 42], np.float32)
    earth_c = np.array([120, 128, 62], np.float32)
    grass_c = np.array([150, 176, 70], np.float32)
    w1 = smoothstep(t / 0.07)[..., None]
    w2 = smoothstep((t - 0.05) / 0.16)[..., None]
    col = shadow_c * (1 - w1) + earth_c * w1
    col = col * (1 - w2) + grass_c * w2
    col = col * (0.94 + 0.12 * n[..., None])
    return col, np.clip(a, 0, 1)


def over(dst_rgb, dst_a, src_rgb, src_a):
    """Porter-Duff over, straight alpha accumulators."""
    out_a = src_a + dst_a * (1 - src_a)
    out_rgb = np.where(out_a[..., None] > 1e-5,
                       (src_rgb * src_a[..., None] + dst_rgb * (dst_a * (1 - src_a))[..., None]) / np.maximum(out_a[..., None], 1e-5),
                       0.0)
    return out_rgb, out_a


def front_face_from_top(top_bin, gx, gy, side_dlist, strip, active_sides, front_h=FRONT_H):
    """Down-extrude the curb top band's lower silhouette; returns rgba arrays + mask."""
    h, w = top_bin.shape
    F = np.zeros((h, w), bool)
    rgb = np.zeros((h, w, 3), np.float32)
    cols = np.where(top_bin.any(axis=0))[0]
    for x in cols:
        ys = np.where(top_bin[:, x])[0]
        if len(ys) == 0:
            continue
        ylow = int(ys.max())
        # side nearest at the silhouette pixel
        s = None
        best = 1e9
        for i in active_sides:
            v = side_dlist[i][ylow, x]
            if v < best:
                best, s = v, i
        if s is None:
            continue
        # sample source along coordinate at silhouette pixel
        gxt = gx[ylow, x]
        gyt = gy[ylow, x]
        a0 = gxt if s in (0, 2) else gyt
        y1 = min(h - 1, ylow + int(front_h))
        for y in range(ylow + 1, y1 + 1):
            delta = y - ylow
            u = (a0 / 2.0) % 1.0
            v = (TOP_ROWS + (delta / float(front_h)) * (FRONT_ROWS - 1)) / (strip.shape[0] - 1)
            c = sample_strip(strip, np.array([[u]]), np.array([[v]]))[0, 0]
            rgb[y, x] = c[:3] * 0.96
            F[y, x] = True
    a = F.astype(np.float32)
    return rgb, a, F


def blur_shift_shadow(mask, shift=5, sigma=3.0, strength=0.30):
    m = mask.astype(np.float32)
    shifted = np.zeros_like(m)
    if shift > 0:
        shifted[shift:] = m[:-shift]
    else:
        shifted = m
    blurred = ndi.gaussian_filter(shifted, sigma=sigma)
    return np.clip(blurred * strength, 0, 1)


def save_rgba(rgb, a, path):
    arr = np.dstack([np.clip(rgb, 0, 255), np.clip(a * 255.0, 0, 255)]).round().astype(np.uint8)
    Image.fromarray(arr, "RGBA").save(path)
    return arr


def save_mask(mask, path):
    m = np.clip(mask * 255.0, 0, 255).round().astype(np.uint8)
    rgb = np.dstack([m, m, m])
    Image.fromarray(rgb, "RGB").save(path)
