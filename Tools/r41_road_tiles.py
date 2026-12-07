# -*- coding: utf-8 -*-
"""R41 road paving: watercolor flagstones aligned to the world axes.

Outputs 16 autotile masks to ArtSource/R41Ground/roads_r41 plus a preview.
Install by copying road_*.png over Assets/Resources/Ground/Road (backup first).
Run with: python -I Tools/r41_road_tiles.py
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "ArtSource", "R41Ground", "roads_r41")
TEX_PATH = os.path.join(ROOT, "ArtSource", "R41Ground", "ground_sand_seamless.png")

W, H = 283, 142
SS = 4
COLS = 5          # stones across the cell (u axis)
ROWS = 5          # stones across the cell (v axis)
INSET = 0.022     # stone margin inside its lattice cell, in uv units

JOINT = (138, 117, 90)
RIM = (112, 92, 70)
GRASS = (118, 164, 84)
PALETTE = [
    (184, 161, 126), (196, 174, 138), (174, 152, 118), (188, 166, 130),
    (200, 178, 142), (166, 148, 116), (190, 168, 132), (204, 184, 148),
]

rng = np.random.default_rng(4181)

_tex = None
if os.path.exists(TEX_PATH):
    _tex = Image.open(TEX_PATH).convert("RGB")


def uv_of(x: float, y: float) -> tuple[float, float]:
    a = (x - W / 2.0) / W
    b = y / H
    return a + b, b - a


def px_of(u: float, v: float) -> tuple[float, float]:
    return W / 2.0 + (u - v) * W / 2.0, (u + v) * H / 2.0


def lattice_vertex(i: int, j: int) -> tuple[float, float]:
    """Periodic jittered lattice vertex; index wraps so tile edges match."""
    wi, wj = i % COLS, j % ROWS
    du = (hash((wi, wj, 11)) % 1000 / 1000.0 - 0.5) * 0.36
    dv = (hash((wi, wj, 23)) % 1000 / 1000.0 - 0.5) * 0.36
    # half-stone shift so no joint lies on the cell border (double stroke = dark line)
    return (i + du + 0.5) / COLS, (j + dv + 0.5) / ROWS


def stone_polys() -> list[tuple[list[tuple[float, float]], tuple[int, int, int]]]:
    stones = []
    for i in range(COLS):
        for j in range(ROWS):
            quad = []
            for di, dj in ((0, 0), (1, 0), (1, 1), (0, 1)):
                u, v = lattice_vertex(i + di, j + dj)
                quad.append((u, v))
            stones.append(quad)
    return stones


def rand_color(salt: int) -> tuple[int, int, int]:
    c = PALETTE[hash(salt) % len(PALETTE)]
    j = (hash((salt, 7)) % 21) - 10
    return tuple(int(np.clip(ch + j, 0, 255)) for ch in c)


def draw_stone(base: Image.Image, blotch: Image.Image, quad, color, seed: int):
    d = ImageDraw.Draw(base)
    bd = ImageDraw.Draw(blotch)
    pts = []
    cx = sum(p[0] for p in quad) / 4.0
    cy = sum(p[1] for p in quad) / 4.0
    for u, v in quad:
        # pull corners toward the centre: rounded flagstone, wet margin stays visible
        uu = u + (cx - u) * INSET
        vv = v + (cy - v) * INSET
        x, y = px_of(uu, vv)
        pts.append((x * SS, y * SS))
    d.polygon(pts, fill=color + (255,))
    # interior watercolor blotches; slight spillover past the joint reads as wash
    for k in range(3):
        t = (seed * 37 + k * 91) % 1000 / 1000.0
        bx = (cx + (t - 0.5) * 0.10)
        by = (cy + (((t * 7) % 1.0) - 0.5) * 0.10)
        x, y = px_of(bx, by)
        r = (0.045 + t * 0.06) * W
        if k == 0:
            tone = tuple(int(np.clip(ch - 16, 0, 255)) for ch in color)
            alpha = 85
        elif k == 1:
            tone = tuple(int(np.clip(ch + 10, 0, 255)) for ch in color)
            alpha = 55
        else:
            tone = tuple(int(np.clip(ch - 6, 0, 255)) for ch in color)
            alpha = 45
        bd.ellipse([(x - r) * SS, (y - r * 0.62) * SS, (x + r) * SS, (y + r * 0.62) * SS], fill=tone + (alpha,))
    return


def edge_rims(mask: int):
    cx, cy = W / 2, H / 2
    top, right, bottom, left = (cx, 0), (W, cy), (cx, H), (0, cy)
    segs = []
    if not (mask & 1): segs.append((top, right))
    if not (mask & 2): segs.append((left, top))
    if not (mask & 4): segs.append((left, bottom))
    if not (mask & 8): segs.append((bottom, right))
    return segs


def draw_tile(mask: int, double: bool = False) -> Image.Image:
    w = W * 2 if double else W
    ww = w * SS
    img = Image.new("RGBA", (ww, H * SS), (0, 0, 0, 0))
    stones = Image.new("RGBA", img.size, JOINT + (255,))
    blotch = Image.new("RGBA", img.size, (0, 0, 0, 0))

    polys = stone_polys()
    colors = [rand_color(k + mask * 97) for k in range(len(polys))]
    for k, quad in enumerate(polys):
        # draw each stone in every wrapped position that can touch the canvas
        for ou in ([-1, 0, 1] if not double else [-2, -1, 0, 1, 2]):
            for ov in (-1, 0, 1):
                shifted = [((u + ou), (v + ov)) for u, v in quad]
                xs = [px_of(u, v)[0] for u, v in shifted]
                if max(xs) < -8 or min(xs) > w + 8:
                    continue
                ys = [px_of(u, v)[1] for u, v in shifted]
                if max(ys) < -8 or min(ys) > H + 8:
                    continue
                draw_stone(stones, blotch, shifted, colors[k], k * 13 + mask)

    stones = Image.alpha_composite(stones, blotch)

    # wet edge around every stone, blended as an overlay so the joints stay opaque
    edge_layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    edge = ImageDraw.Draw(edge_layer)
    for k, quad in enumerate(polys):
        cx = sum(p[0] for p in quad) / 4.0
        cy = sum(p[1] for p in quad) / 4.0
        for ou in ([-1, 0, 1] if not double else [-2, -1, 0, 1, 2]):
            pts = []
            for u, v in quad:
                uu = u + ou
                uu = uu + (cx + ou - uu) * INSET
                vv = v + (cy - v) * INSET
                x, y = px_of(uu, vv)
                pts.append((x * SS, y * SS))
            edge.line(pts + [pts[0]], fill=(86, 68, 50, 70), width=int(1.2 * SS), joint="curve")
    stones = Image.alpha_composite(stones, edge_layer)

    # paper granulation from a seamless watercolour texture, wrapped in uv so
    # neighbouring tiles meet without a brightness step
    arr = np.array(stones).astype(np.float32)
    if _tex is not None:
        yy, xx = np.mgrid[0:H * SS, 0:ww]
        fx = (xx + 0.5) / ww - 0.5
        fy = (yy + 0.5) / (H * SS)
        uu = fx + fy
        vv = fy - fx
        tx = ((uu * 3.0) % 1.0) * (_tex.width - 1)
        ty = ((vv * 3.0) % 1.0) * (_tex.height - 1)
        lum_img = np.asarray(_tex.convert("L")).astype(np.float32)
        x0 = np.floor(tx).astype(int)
        y0 = np.floor(ty).astype(int)
        x1 = np.minimum(x0 + 1, _tex.width - 1)
        y1 = np.minimum(y0 + 1, _tex.height - 1)
        wx = tx - x0
        wy = ty - y0
        lum = (lum_img[y0, x0] * (1 - wx) * (1 - wy) + lum_img[y0, x1] * wx * (1 - wy)
               + lum_img[y1, x0] * (1 - wx) * wy + lum_img[y1, x1] * wx * wy)
        lum = 1.0 + (lum - float(np.asarray(_tex.convert("L")).mean())) / 255.0 * 0.30
        arr[:, :, :3] *= lum[:, :, None]
    arr[:, :, :3] = np.clip(arr[:, :, :3], 0, 255)
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")

    # hard diamond mask (double tile keeps both diamonds merged)
    diamond = Image.new("L", img.size, 0)
    dd = ImageDraw.Draw(diamond)
    n = 2 if double else 1
    for c in range(n):
        cx = W / 2 + c * W
        dd.polygon([(cx * SS, 0), ((cx + W / 2) * SS, H / 2 * SS), (cx * SS, H * SS), ((cx - W / 2) * SS, H / 2 * SS)], fill=255)
    # bleed past the diamond so neighbouring cells overlap instead of showing a 1px ground crack
    diamond = diamond.filter(ImageFilter.MaxFilter(9))
    img.putalpha(Image.composite(img.getchannel("A"), Image.new("L", img.size, 0), diamond))

    # exposed-edge rim, uneven like a worn painted line; overlay keeps the alpha
    overlay = Image.new("RGBA", img.size, (0, 0, 0, 0))
    rim = ImageDraw.Draw(overlay)
    for a, b in edge_rims(mask):
        for c in range(n):
            off = c * W
            seg = [(a[0] + off, a[1]), (b[0] + off, b[1])]
            for t in np.linspace(0.04, 0.96, 11):
                x = seg[0][0] + (seg[1][0] - seg[0][0]) * t
                y = seg[0][1] + (seg[1][1] - seg[0][1]) * t
                r = (1.5 + (hash((mask, c, int(t * 100))) % 100) / 100.0 * 1.2) * SS
                rim.ellipse([x * SS - r, y * SS - r, x * SS + r, y * SS + r], fill=RIM + (110,))

    # grass bites on exposed edges
    for a, b in edge_rims(mask):
        for c in range(n):
            off = c * W
            for _ in range(3):
                t = rng.uniform(0.18, 0.82)
                x = a[0] + off + (b[0] - a[0]) * t
                y = a[1] + (b[1] - a[1]) * t
                nx, ny = x - (W / 2 + off), y - H / 2
                ln = math.hypot(nx, ny) or 1.0
                nx, ny = nx / ln, ny / ln
                for _ in range(3):
                    sx, sy = x + nx * rng.uniform(0.5, 3.0), y + ny * rng.uniform(0.5, 3.0)
                    ex = sx + nx * rng.uniform(2, 5) + rng.uniform(-1.5, 1.5)
                    ey = sy + ny * rng.uniform(2, 5) - rng.uniform(2, 6)
                    rim.line([(sx * SS, sy * SS), (ex * SS, ey * SS)], fill=GRASS + (150,), width=int(1.6 * SS))
    img = Image.alpha_composite(img, overlay)

    img = img.resize((w, H), Image.LANCZOS)

    fringe_layer = Image.new("RGBA", (w, H), (0, 0, 0, 0))
    fringe = ImageDraw.Draw(fringe_layer)
    for a, b in edge_rims(mask):
        for c in range(n):
            off = c * W
            for _ in range(14):
                t = rng.uniform(0.12, 0.88)
                x = a[0] + off + (b[0] - a[0]) * t
                y = a[1] + (b[1] - a[1]) * t
                nx, ny = x - (W / 2 + off), y - H / 2
                ln = math.hypot(nx, ny) or 1.0
                nx, ny = nx / ln, ny / ln
                sx, sy = x + nx * rng.uniform(0.5, 2.0), y + ny * rng.uniform(0.5, 2.0)
                ex = sx + nx * rng.uniform(4.0, 10.0) + rng.uniform(-1.6, 1.6)
                ey = sy + ny * rng.uniform(1.0, 4.0)
                fringe.line([(sx, sy), (ex, ey)], fill=GRASS + (int(rng.integers(90, 160)),), width=1)
    img = Image.alpha_composite(img, fringe_layer)
    return img


def iso_field() -> Image.Image:
    """A real diamond grid: neighbours offset by (W/2, H/2) must meet without seams."""
    n = 5
    fw, fh = W * n, H * n
    field = Image.new("RGBA", (fw, fh), (126, 168, 96, 255))
    full = Image.open(os.path.join(OUT_DIR, "road_15.png"))
    for i in range(-1, n + 1):
        for j in range(-1, n + 1):
            x = (i - j) * W / 2 + fw / 2 - W / 2
            y = (i + j) * H / 2
            field.paste(full, (int(round(x)), int(round(y))), full)
    return field


def seam_metric() -> None:
    """Gradient on the shared diamond edges vs the interior; ~1.0 means no seam."""
    field = np.asarray(iso_field().convert("L")).astype(np.float32)
    gy, gx = np.gradient(field)
    grad = np.hypot(gx, gy)
    h, w = grad.shape
    edges, interior = [], []
    for i in range(1, 4):
        for j in range(1, 4):
            cx = (i - j + 2) * W / 2
            cy = (i + j + 1) * H / 2
            segs = [((cx, cy - H / 2), (cx + W / 2, cy)), ((cx + W / 2, cy), (cx, cy + H / 2)),
                    ((cx, cy + H / 2), (cx - W / 2, cy)), ((cx - W / 2, cy), (cx, cy - H / 2))]
            for (ax, ay), (bx, by) in segs:
                for t in np.linspace(0.15, 0.85, 20):
                    x = int(ax + (bx - ax) * t)
                    y = int(ay + (by - ay) * t)
                    if 2 < x < w - 2 and 2 < y < h - 2:
                        edges.append(grad[y, x])
            for t in np.linspace(0, 2 * np.pi, 40, endpoint=False):
                x = int(cx + 0.35 * W / 2 * np.cos(t))
                y = int(cy + 0.35 * H / 2 * np.sin(t))
                if 2 < x < w - 2 and 2 < y < h - 2:
                    interior.append(grad[y, x])
    e, n = float(np.mean(edges)), float(np.mean(interior))
    print("edge gradient", round(e, 2), "interior", round(n, 2), "ratio", round(e / max(1e-6, n), 2))


def preview() -> None:
    pad = 12
    sheet = Image.new("RGB", (W * 4 + pad * 5, H * 4 + pad * 5 + 2 * H + 40), (126, 168, 96))
    for mask in range(16):
        tile = Image.open(os.path.join(OUT_DIR, f"road_{mask:02d}.png"))
        x = pad + (mask % 4) * (W + pad)
        y = pad + (mask // 4) * (H + pad)
        sheet.paste(tile, (x, y), tile)
    y0 = pad + 4 * (H + pad)
    field = iso_field()
    field = field.crop((W, H, W * 4, H * 3))
    sheet.paste(field, (pad, y0), field)
    crop = field.crop((W // 2, 0, W // 2 + W * 2, H)).resize((W * 4, H * 2), Image.LANCZOS)
    sheet.paste(crop, (pad + W * 5 + pad, y0), crop)
    path = os.path.join(ROOT, "ArtSource", "R41Ground", "roads_r41_preview.png")
    sheet.save(path)
    print("preview", path)


def main() -> None:
    os.makedirs(OUT_DIR, exist_ok=True)
    for mask in range(16):
        tile = draw_tile(mask)
        tile.save(os.path.join(OUT_DIR, f"road_{mask:02d}.png"))
    seam_metric()
    preview()
    print("wrote 16 tiles to", OUT_DIR)


if __name__ == "__main__":
    main()
