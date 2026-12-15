# -*- coding: utf-8 -*-
"""R54 stone road: seamless 06 texture, 16 connection masks x 3 variants, padded natural edges."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image, ImageDraw
from config import ROOT, WORK, SRC, OUT

ROAD_DIR = ROOT / "Assets/Resources/R54/Road"
MASK_DIR = ROOT / "Assets/Resources/R54/RoadMasks"
RES_DIR = ROOT / "Assets/Resources/R54"
W0, H0 = 566, 283
PAD = 72
W, H = W0 + 2 * PAD, H0 + 2 * PAD
CX, CY = PAD + W0 * 0.5, PAD + H0
PX_CELL = 141.421356
TILE_U, TILE_V = 5.0, 8.0
GRASS = np.array([136, 169, 56], np.float32)
VARIANTS = 3
BAND = 0.42


def make_seamless(img, ovx, ovy):
    a = img.astype(np.float32)
    Hh, Ww = a.shape[:2]
    Wp = Ww - ovx
    out = np.empty((Hh, Wp, 3), np.float32)
    for x in range(Wp):
        if x < ovx:
            t = x / max(1, ovx - 1)
            t = t * t * (3 - 2 * t)
            out[:, x] = a[:, x] * t + a[:, Ww - ovx + x] * (1 - t)
        else:
            out[:, x] = a[:, x]
    Hp = Hh - ovy
    out2 = np.empty((Hp, Wp, 3), np.float32)
    for y in range(Hp):
        if y < ovy:
            t = y / max(1, ovy - 1)
            t = t * t * (3 - 2 * t)
            out2[y] = out[y] * t + out[Hh - ovy + y] * (1 - t)
        else:
            out2[y] = out[y]
    return np.clip(out2, 0, 255).round().astype(np.uint8)


def sample_tex(tex, u, v):
    """Bilinear sample seamless texture with wrapped uv."""
    th, tw = tex.shape[:2]
    x = (u % 1.0) * tw - 0.5
    y = (v % 1.0) * th - 0.5
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    x1 = (x0 + 1) % tw; y1 = (y0 + 1) % th
    x0 %= tw; y0 %= th
    c00 = tex[y0, x0].astype(np.float32); c10 = tex[y0, x1].astype(np.float32)
    c01 = tex[y1, x0].astype(np.float32); c11 = tex[y1, x1].astype(np.float32)
    return (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def side_params(rng):
    return [(rng.uniform(0, 2 * np.pi), rng.uniform(0.8, 1.4), rng.uniform(0, 2 * np.pi), rng.uniform(1.8, 2.8), rng.uniform(0, 2 * np.pi), rng.uniform(4.0, 6.5)) for _ in range(4)]


def inset_curve(t, params, base=0.150):
    p0, f0, p1, f1, p2, f2 = params
    e = base + 0.018 * np.sin(f0 * t + p0) + 0.011 * np.sin(f1 * t + p1) + 0.006 * np.sin(f2 * t + p2)
    return np.clip(e, 0.108, 0.200)


def tile_fields(mask, var, rng):
    ys, xs = np.mgrid[0:H, 0:W].astype(np.float32)
    A = (xs + 0.5 - CX) / PX_CELL
    B = (CY - (ys + 0.5)) / 70.710678
    gx = (A + B) * 0.5
    gy = (B - A) * 0.5
    conn = {s: bool(mask & b) for s, b in (("px", 1), ("py", 2), ("mx", 4), ("my", 8))}
    pars = side_params(rng)

    def fade0(t, connected):
        return smoothstep(t / 0.40) if connected else np.ones_like(t)

    def fade2(t, connected):
        return 1.0 - smoothstep((t - 1.60) / 0.40) if connected else np.ones_like(t)

    e_fns = {
        "mx": lambda t: inset_curve(t, pars[0]) * fade0(t, conn["my"]) * fade2(t, conn["py"]),
        "px": lambda t: inset_curve(t, pars[1]) * fade0(t, conn["my"]) * fade2(t, conn["py"]),
        "my": lambda t: inset_curve(t, pars[2]) * fade0(t, conn["mx"]) * fade2(t, conn["px"]),
        "py": lambda t: inset_curve(t, pars[3]) * fade0(t, conn["mx"]) * fade2(t, conn["px"]),
    }
    e_mx = e_fns["mx"](gy); e_px = e_fns["px"](gy)
    e_my = e_fns["my"](gx); e_py = e_fns["py"](gx)
    BIG = 6.0
    c_mx = gx - e_mx if not conn["mx"] else np.full_like(gx, BIG)
    c_px = (2.0 - e_px) - gx if not conn["px"] else np.full_like(gx, BIG)
    c_my = gy - e_my if not conn["my"] else np.full_like(gx, BIG)
    c_py = (2.0 - e_py) - gy if not conn["py"] else np.full_like(gx, BIG)
    d = smin(smin(c_mx, c_px, 0.16), smin(c_my, c_py, 0.16), 0.16)
    S0 = smoothstep(d / 0.010 + 0.5)
    # guard band lets bilinear filtering blend safely across shared tile edges
    guard = smoothstep(np.minimum(np.minimum(gx + 0.03, 2.03 - gx), np.minimum(gy + 0.03, 2.03 - gy)) / 0.012)
    out_guard = np.ones_like(gx)
    if conn["mx"]: out_guard *= smoothstep(gx / 0.02)
    if conn["px"]: out_guard *= smoothstep((2.0 - gx) / 0.02)
    if conn["my"]: out_guard *= smoothstep(gy / 0.02)
    if conn["py"]: out_guard *= smoothstep((2.0 - gy) / 0.02)
    S = S0 * guard
    t = np.clip(-d, 0.0, BAND)
    return gx, gy, d, S, S0, t, conn, e_fns, out_guard


def draw_decor_overlay(rng, conn, e_fns):
    """Grass tufts, pebbles and tiny flowers along disconnected edges (drawn at 3x)."""
    S2 = 3
    ov = Image.new("RGBA", (W * S2, H * S2), (0, 0, 0, 0))
    dr = ImageDraw.Draw(ov)

    def grid_to_px(gx, gy):
        return ((CX + (gx - gy) * PX_CELL) * S2, (CY - (gx + gy) * 70.710678) * S2)

    sides = []
    if not conn["mx"]: sides.append(("mx", e_fns["mx"], (-1.0, 0.0)))
    if not conn["px"]: sides.append(("px", e_fns["px"], (1.0, 0.0)))
    if not conn["my"]: sides.append(("my", e_fns["my"], (0.0, -1.0)))
    if not conn["py"]: sides.append(("py", e_fns["py"], (0.0, 1.0)))
    for name, efn, outv in sides:
        sx = (outv[0] - outv[1]) * PX_CELL
        sy = -(outv[0] + outv[1]) * 70.710678
        sl = math.hypot(sx, sy)
        nx, ny = sx / sl, sy / sl
        tx, ty = -ny, nx

        def side_point(t, off):
            e = float(efn(t))
            if name == "mx": gx, gy = e - off, t
            elif name == "px": gx, gy = 2.0 - e + off, t
            elif name == "my": gx, gy = t, e - off
            else: gx, gy = t, 2.0 - e + off
            px, py = grid_to_px(gx, gy)
            return e, px, py

        for _ in range(rng.randint(4, 6)):
            t = rng.uniform(0.22, 1.78)
            off = rng.uniform(0.03, 0.12)
            e, ox, oy = side_point(t, off)
            maxlen = max(2.0, (0.38 - off) * 158.11)
            nblades = rng.randint(4, 6)
            for b in range(nblades):
                tan = rng.uniform(-9.0, 9.0) * S2
                bx = ox + tx * tan + nx * rng.uniform(0.0, 4.0) * S2
                by = oy + ty * tan + ny * rng.uniform(0.0, 4.0) * S2
                L = min(maxlen * S2, rng.uniform(18.0, 42.0) * S2)
                lean = rng.uniform(-0.5, 0.5)
                dx = (nx + tx * lean) * L
                dy = (ny + ty * lean) * L
                wb = rng.uniform(2.6, 4.2) * S2
                px1, py1 = -ty * wb, tx * wb
                g = rng.randint(132, 188)
                col = (int(g * 0.68), min(255, g + 14), int(g * 0.27), 255)
                dr.polygon([(bx - px1, by - py1), (bx + px1, by + py1),
                            (bx + dx + px1 * 0.22, by + dy + py1 * 0.22),
                            (bx + dx - px1 * 0.22, by + dy - py1 * 0.22)], fill=col)
                hl = (min(255, int(g * 0.88) + 12), min(255, g + 32), int(g * 0.40) + 10, 220)
                dr.line([(bx - nx * 2.0 * S2 / 2, by - ny * 2.0 * S2 / 2), (bx + dx * 0.76, by + dy * 0.76)],
                        fill=hl, width=int(1.6 * S2))
            if rng.random() < 0.45:
                fx = ox + nx * rng.uniform(4, 14) * S2 + tx * rng.uniform(-6, 6) * S2
                fy = oy + ny * rng.uniform(4, 14) * S2 + ty * rng.uniform(-6, 6) * S2
                for f in range(rng.randint(2, 4)):
                    px = fx + rng.uniform(-12, 12) * S2
                    py = fy + rng.uniform(-9, 6) * S2
                    r = rng.uniform(3.4, 5.2) * S2
                    fc = (255, 252, 240, 252) if rng.random() < 0.75 else (255, 228, 120, 252)
                    dr.ellipse([px - r * 1.55, py - r, px + r * 1.55, py + r], fill=fc)
                    dr.ellipse([px - r * 0.5, py - r * 0.45, px + r * 0.5, py + r * 0.45], fill=(240, 188, 62, 252))
        if rng.random() < 0.85:
            for _ in range(rng.randint(1, 3)):
                t = rng.uniform(0.22, 1.78)
                off = rng.uniform(0.04, 0.14)
                e, ox, oy = side_point(t, off)
                rx = rng.uniform(5.0, 9.0) * S2
                ry = rx * rng.uniform(0.5, 0.68)
                tone = rng.randint(168, 208)
                ang = rng.uniform(-0.35, 0.35)
                pts = []
                for k in range(10):
                    th = k / 10.0 * 2 * math.pi
                    ex, ey = rx * math.cos(th), ry * math.sin(th)
                    pts.append((ox + ex * math.cos(ang) - ey * math.sin(ang),
                                oy + ex * math.sin(ang) + ey * math.cos(ang)))
                dr.polygon(pts, fill=(tone, int(tone * 0.93), int(tone * 0.80), 250))
                dr.ellipse([ox - rx * 0.6, oy - ry * 0.6, ox + rx * 0.6, oy + ry * 0.18],
                           fill=(min(255, tone + 24), min(255, int(tone * 0.98) + 20), min(255, int(tone * 0.86) + 14), 250))
    ov = ov.resize((W, H), Image.Resampling.LANCZOS)
    return np.array(ov)


def build_tile(tex, mask, var):
    rng = np.random.RandomState(1000 + var * 371 + mask * 17)
    gx, gy, d, S, S0, t, conn, e_fns, out_guard = tile_fields(mask, var, rng)
    n = 0.5 + 0.28 * np.sin(gx * 7.3 + gy * 4.1 + var * 1.7) + 0.22 * np.sin(gx * 13.7 - gy * 11.2 + mask * 0.7)
    fade_out = 1.0 - smoothstep((t - 0.08) / (BAND - 0.08))
    decor_a = (1.0 - S0) * fade_out * np.clip(0.62 + 0.38 * n, 0, 1) * out_guard
    # fringe colour: soil near stone -> warm sand -> island grass -> transparent
    earth0 = np.array([150, 122, 80], np.float32)
    earth2 = np.array([192, 166, 116], np.float32)
    green = np.array([156, 182, 64], np.float32)
    w1 = smoothstep(t / 0.10)[..., None]
    w2 = smoothstep((t - 0.07) / 0.20)[..., None]
    col = earth0 * (1 - w1) + earth2 * w1
    col = col * (1 - w2) + green * w2
    col = col * (0.94 + 0.12 * n[..., None])
    ov = draw_decor_overlay(rng, conn, e_fns)
    pu, pv = var * 0.37 + mask * 0.11, var * 0.61 + mask * 0.07
    surf = sample_tex(tex, gx / TILE_U + pu, gy / TILE_V + pv)
    mask_rgb = np.zeros((H, W, 3), np.uint8)
    mask_rgb[..., 0] = np.clip(S * 255.0, 0, 255).round().astype(np.uint8)
    mask_rgb[..., 1] = mask_rgb[..., 0]
    mask_rgb[..., 2] = mask_rgb[..., 0]
    a_road = S
    a_fr = decor_a * (1 - S)
    ov_a = ov[..., 3].astype(np.float32) / 255.0
    a_art = ov_a * np.clip(decor_a * 2.8, 0, 1)
    alpha = a_road
    rgb_accum = surf * a_road[..., None]
    rgb_accum += col * (a_fr * (1 - alpha))[..., None]
    alpha = alpha + a_fr * (1 - alpha)
    oa = np.clip(a_art * (1 - alpha * 0.10), 0, 1)
    rgb_accum = ov[..., :3].astype(np.float32) * oa[..., None] + rgb_accum * (1 - oa[..., None])
    alpha = alpha * (1 - oa) + oa
    rgb = np.where(alpha[..., None] > 1e-4, rgb_accum / np.maximum(alpha[..., None], 1e-4), 0.0)
    sprite = np.dstack([np.clip(rgb, 0, 255), np.clip(alpha * 255.0, 0, 255)]).round().astype(np.uint8)
    return sprite, mask_rgb


def compute_mask(tile_map, tx, ty):
    def road(x, y): return (x, y) in tile_map
    m = 0
    if road(tx + 2, ty): m |= 1
    if road(tx, ty + 2): m |= 2
    if road(tx - 2, ty): m |= 4
    if road(tx, ty - 2): m |= 8
    return m


def variant_for(tx, ty):
    return (((tx * 73856093) ^ (ty * 19349663)) & 0x7fffffff) % VARIANTS


def render_preview(tiles, masks, tex, cell_bounds, out_path, scale=1.0, bg_noise=True):
    """Simulate Unity shader: world-space surface + sprite mask/alpha on island grass."""
    u0, v0, u1, v1 = cell_bounds
    Xw_min = (u0 - v1) * PX_CELL
    Yw_max = (u1 + v1) * 70.710678
    Yw_min = (u0 + v0) * 70.710678
    Xw_max = (u1 - v0) * PX_CELL
    sw = int((Xw_max - Xw_min) * scale) + 2
    sh = int((Yw_max - Yw_min) * scale) + 2
    ys, xs = np.mgrid[0:sh, 0:sw].astype(np.float32)
    Xw = xs / scale + Xw_min
    Yw = Yw_max - ys / scale
    gx = 0.5 * (Xw / PX_CELL + Yw / 70.710678)
    gy = 0.5 * (Yw / 70.710678 - Xw / PX_CELL)
    rng = np.random.RandomState(77)
    grass = GRASS[None, None, :] + rng.normal(0, 5, (sh, sw, 1)).astype(np.float32)
    if bg_noise:
        grass += (np.sin(Xw * 0.11) * np.cos(Yw * 0.13) * 5.0)[..., None]
    out = np.clip(grass, 0, 255).astype(np.float32)
    surf_world = sample_tex(tex, gx / TILE_U, gy / TILE_V)
    for (tx, ty) in tiles:
        m = masks[(tx, ty)]
        var = variant_for(tx, ty)
        spr, msk = build_tile_cache(tex, m, var)
        lx = gx - tx; ly = gy - ty
        sx = np.clip(PAD + 283.0 + (lx - ly) * PX_CELL, 0, W - 1).round().astype(int)
        sy = np.clip(PAD + 283.0 - (lx + ly) * 70.710678, 0, H - 1).round().astype(int)
        sp = spr[sy, sx].astype(np.float32)
        mk = msk[sy, sx, 0].astype(np.float32) / 255.0
        a = sp[..., 3] / 255.0
        rgb = surf_world * mk[..., None] + sp[..., :3] * (1 - mk[..., None])
        out = rgb * a[..., None] + out * (1 - a[..., None])
    Image.fromarray(np.clip(out, 0, 255).round().astype(np.uint8)).save(out_path)


_CACHE = {}
def build_tile_cache(tex, mask, var):
    key = (mask, var)
    if key not in _CACHE:
        _CACHE[key] = build_tile(tex, mask, var)
    return _CACHE[key]


def grade_surface(seam):
    f = seam.astype(np.float32)
    lum = (f[..., 0] * 0.299 + f[..., 1] * 0.587 + f[..., 2] * 0.114)[..., None]
    f = lum + (f - lum) * 1.18
    f = (f - 214.0) * 1.18 + 214.0
    f = f * np.array([1.0, 0.965, 0.90], np.float32)
    f = f * 0.985
    return np.clip(f, 0, 255).round().astype(np.uint8)


def main():
    ROAD_DIR.mkdir(parents=True, exist_ok=True); MASK_DIR.mkdir(parents=True, exist_ok=True); RES_DIR.mkdir(parents=True, exist_ok=True)
    WORK.mkdir(parents=True, exist_ok=True)
    raw = np.array(Image.open(SRC / "06.png").convert("RGB"))
    seam = make_seamless(raw, 160, 200)
    seam = grade_surface(seam)
    Image.fromarray(seam).save(RES_DIR / "road_surface.png")
    Image.fromarray(seam).save(WORK / "road_surface_preview.jpg", quality=92)
    print("seamless", seam.shape, "mean", seam.reshape(-1, 3).mean(0).round(1))
    for m in range(16):
        for v in range(VARIANTS):
            spr, msk = build_tile(seam, m, v)
            Image.fromarray(spr, "RGBA").save(ROAD_DIR / f"road_{m:02d}_{v}.png")
            Image.fromarray(msk, "RGB").save(MASK_DIR / f"road_{m:02d}_{v}.png")
    print("tiles", 16 * VARIANTS, "size", W, H)
    tiles = {}; masks = {}
    for m in range(16):
        tx = (m % 4) * 3; ty = (m // 4) * 3
        tiles[(tx, ty)] = m; masks[(tx, ty)] = m
    render_preview(tiles, masks, seam, (-1, 0, 12, 13), WORK / "road_masks_sheet.png", scale=0.55)

    def make_map(placements):
        tm = {(x, y): 0 for x, y in placements}
        return tm, {k: compute_mask(tm, k[0], k[1]) for k in tm}

    tm, mk = make_map([(0, y) for y in range(0, 14, 2)])
    render_preview(tm, mk, seam, (-1, -1, 4, 15), WORK / "road_test_straight.png", scale=1.2)
    tm, mk = make_map([(2, 2), (4, 2), (4, 4), (4, 6), (6, 6), (8, 6), (8, 8), (10, 8)])
    render_preview(tm, mk, seam, (0, 0, 13, 11), WORK / "road_test_mixed.png", scale=1.2)
    tm, mk = make_map([(x, y) for x in (4, 6, 8, 10, 12) for y in (6, 8)])
    for x in (4, 6, 8, 10, 12):
        for y in (10, 12):
            tm[(x, y)] = 0
    mk = {k: compute_mask(tm, k[0], k[1]) for k in tm}
    render_preview(tm, mk, seam, (2, 3, 15, 15), WORK / "road_test_plaza.png", scale=1.2)
    spr = Image.open(ROAD_DIR / "road_05_0.png").convert("RGBA")
    bg = Image.new("RGBA", (W * 2, H * 2), (150, 180, 76, 255))
    bg.alpha_composite(spr.resize((W * 2, H * 2), Image.NEAREST))
    bg.convert("RGB").save(WORK / "road_single_5_2x.png")
    print("previews done")


if __name__ == "__main__":
    main()
