# -*- coding: utf-8 -*-
"""Paint missing/placeholder props in the game's warm storybook palette.

Outputs (overwrites) Assets/Sprites/{Tower,Projectile,bubbleCash,bubbleGoods,Road_01_final,Decoration_01}.png
and Assets/Resources/UI/{suggestion_note,ui_icon_pop}.png
Run with: python -I Tools/gen_props.py
"""
from __future__ import annotations

import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
RES_UI = os.path.join(ROOT, "Assets", "Resources", "UI")
os.makedirs(RES_UI, exist_ok=True)

SS = 3  # supersampling
rng = np.random.default_rng(7)

OUTLINE = (58, 42, 32, 255)
WOOD_D = (94, 59, 40, 255)
WOOD = (140, 90, 58, 255)
WOOD_L = (176, 120, 80, 255)
WOOD_HL = (208, 155, 108, 255)
CREAM = (247, 238, 216, 255)
COIN = (241, 190, 76, 255)
COIN_D = (196, 138, 44, 255)
TEAL = (108, 214, 203, 255)
TEAL_D = (56, 143, 138, 255)
TEAL_L = (196, 247, 240, 255)
LEAF_D = (64, 96, 52, 255)
LEAF = (96, 134, 66, 255)
LEAF_L = (140, 172, 88, 255)
LEAF_HL = (186, 206, 120, 255)
STONE_D = (118, 108, 96, 255)
STONE = (158, 148, 132, 255)
STONE_L = (196, 186, 168, 255)
FLOWER = (246, 220, 128, 255)
FLOWER2 = (240, 176, 150, 255)


def canvas(w, h):
    return Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))


def finish(img, w, h):
    return img.resize((w, h), Image.LANCZOS)


def shade(color, k):
    r, g, b, a = color
    return (int(max(0, min(255, r * k))), int(max(0, min(255, g * k))), int(max(0, min(255, b * k))), a)


def mix(c1, c2, t):
    return tuple(int(c1[i] * (1 - t) + c2[i] * t) for i in range(4))


def add_noise(img, amount=7):
    arr = np.array(img).astype(np.float32)
    noise = rng.normal(0, amount, (arr.shape[0], arr.shape[1], 1))
    rgb = arr[:, :, :3] + noise
    arr[:, :, :3] = np.clip(rgb, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def soft_shadow(img, box, blur=18, alpha=70):
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse(box, fill=(20, 14, 10, alpha))
    layer = layer.filter(ImageFilter.GaussianBlur(blur * SS))
    return Image.alpha_composite(img, layer)


def poly(d, pts, fill, outline=OUTLINE, width=2):
    p = [(x * SS, y * SS) for x, y in pts]
    d.polygon(p, fill=fill)
    if outline:
        d.line(p + [p[0]], fill=outline, width=max(1, int(width * SS)), joint="curve")


def ellipse(d, box, fill, outline=OUTLINE, width=2):
    b = [v * SS for v in box]
    d.ellipse(b, fill=fill)
    if outline:
        d.ellipse(b, outline=outline, width=max(1, int(width * SS)))


def line(d, pts, fill, width=2):
    d.line([(x * SS, y * SS) for x, y in pts], fill=fill, width=max(1, int(width * SS)), joint="curve")


# ------------------------------------------------------------------ tree
def make_tree(w=566, h=594):
    img = canvas(w, h)
    d = ImageDraw.Draw(img)
    cx = w / 2
    base_y = h - 8

    # trunk: slightly bent, tapered
    trunk = [(cx - 26, base_y), (cx - 14, base_y - 210), (cx + 14, base_y - 215), (cx + 30, base_y - 6)]
    poly(d, trunk, WOOD)
    # trunk shading
    poly(d, [(cx + 4, base_y - 6), (cx + 12, base_y - 208), (cx + 30, base_y - 6)], WOOD_D, None)
    line(d, [(cx - 16, base_y - 20), (cx - 8, base_y - 150), (cx - 2, base_y - 200)], WOOD_L, 3)
    # roots
    for dx in (-46, 36):
        poly(d, [(cx + dx, base_y - 4), (cx + dx * 0.4, base_y - 26), (cx + dx * 0.55, base_y + 2), (cx + dx, base_y + 6)], shade(WOOD_D, 0.9))
    # branches
    branches = [
        [(cx - 10, base_y - 190), (cx - 90, base_y - 280), (cx - 104, base_y - 292)],
        [(cx + 8, base_y - 200), (cx + 90, base_y - 300), (cx + 108, base_y - 310)],
        [(cx - 4, base_y - 215), (cx - 60, base_y - 330), (cx - 66, base_y - 342)],
        [(cx + 2, base_y - 230), (cx + 54, base_y - 360)],
    ]
    for br in branches:
        line(d, br, WOOD, 8)
        line(d, [(br[0][0]-2, br[0][1]), (br[1][0]-3, br[1][1])], WOOD_L, 3)

    # canopy: clumps of layered blobs
    clumps = [
        (cx - 95, base_y - 360, 118, 104),
        (cx + 4, base_y - 430, 138, 118),
        (cx + 100, base_y - 355, 108, 96),
        (cx - 30, base_y - 320, 120, 92),
        (cx + 60, base_y - 300, 96, 82),
        (cx - 110, base_y - 290, 82, 74),
        (cx - 10, base_y - 520, 92, 78),
        (cx + 118, base_y - 440, 74, 66),
    ]
    for i, (bx, by, rw, rh) in enumerate(clumps):
        tone = [LEAF, LEAF_D, LEAF_L][i % 3]
        ellipse(d, (bx - rw / 2, by - rh / 2, bx + rw / 2, by + rh / 2), tone, OUTLINE, 2)
        # inner light
        ellipse(d, (bx - rw * 0.34, by - rh * 0.4, bx + rw * 0.18, by + rh * 0.1),
                mix(tone, LEAF_HL, 0.35), None)
    # top light dabs
    for _ in range(60):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0, 150)
        x = cx + math.cos(a) * rr
        y = base_y - 400 + math.sin(a) * rr * 0.65
        if rng.random() < 0.55:
            ellipse(d, (x - 7, y - 5, x + 7, y + 5), mix(LEAF_HL, CREAM, rng.uniform(0.1, 0.5)), None)
    # flowers
    for _ in range(22):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(30, 150)
        x = cx + math.cos(a) * rr
        y = base_y - 380 + math.sin(a) * rr * 0.7
        col = FLOWER if rng.random() < 0.7 else FLOWER2
        for k in range(5):
            aa = k * math.tau / 5
            ellipse(d, (x + math.cos(aa) * 5 - 4, y + math.sin(aa) * 4 - 4,
                        x + math.cos(aa) * 5 + 4, y + math.sin(aa) * 4 + 4), col, None)
        ellipse(d, (x - 3, y - 3, x + 3, y + 3), (248, 240, 200, 255), None)
    img = add_noise(img, 6)
    return finish(img, w, h)


# ------------------------------------------------------------------ tower
def make_tower(w=566, h=660):
    img = canvas(w, h)
    cx = w / 2
    base_y = h - 10
    bw, bh = 420, 200  # iso base diamond

    img = soft_shadow(img, (cx - 250, base_y - 96, cx + 250, base_y + 8), blur=16, alpha=85)
    d = ImageDraw.Draw(img)

    # stone platform (iso diamond with thickness)
    top = [(cx, base_y - bh), (cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx - bw / 2, base_y - bh / 2)]
    side = [(cx - bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - 26), (cx - bw / 2, base_y - bh / 2 - 26)]
    side_r = [(cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - 26), (cx + bw / 2, base_y - bh / 2 - 26)]
    poly(d, side, STONE_D)
    poly(d, side_r, shade(STONE_D, 0.85))
    poly(d, top, STONE)
    # stone seams
    for k in range(1, 5):
        t = k / 5
        line(d, [(cx - bw / 2 * t, base_y - bh / 2 - (bh / 2) * t),
                 (cx + bw / 2 * (1 - t), base_y - bh / 2 - (bh / 2) * (1 - t))], STONE_D, 2)
    # top highlight
    line(d, [(cx - bw / 2 + 20, base_y - bh / 2), (cx, base_y - bh + 18)], STONE_L, 4)

    # wooden posts
    def post(x, y0, y1, wdt=16):
        poly(d, [(x - wdt, y0), (x - wdt + 4, y1), (x + wdt - 2, y1), (x + wdt - 6, y0)], WOOD)
        line(d, [(x - wdt + 3, y0 - 4), (x - wdt + 6, y1 + 4)], WOOD_L, 3)
    for px in (cx - 132, cx - 34, cx + 66, cx + 160):
        post(px, base_y - 40, base_y - 300)
    # cross beams
    line(d, [(cx - 140, base_y - 150), (cx + 168, base_y - 160)], WOOD, 10)
    line(d, [(cx - 140, base_y - 152), (cx + 168, base_y - 162)], WOOD_L, 3)
    line(d, [(cx - 128, base_y - 250), (cx + 156, base_y - 260)], WOOD, 8)

    # railing on deck
    deck_y = base_y - 300
    poly(d, [(cx - 140, deck_y), (cx - 40, deck_y - 52), (cx + 168, deck_y - 62), (cx + 74, deck_y - 8)], shade(WOOD, 0.8))
    for i in range(5):
        t = i / 4
        x = cx - 130 + t * 280
        y = deck_y - 4 - t * 56
        line(d, [(x, y), (x, y - 58)], WOOD_D, 5)
    line(d, [(cx - 134, deck_y - 62), (cx - 34, deck_y - 116)], WOOD_L, 4)
    line(d, [(cx - 40, deck_y - 4), (cx + 164, deck_y - 66)], WOOD_HL, 3)

    # central crystal
    orb_x, orb_y, orb_r = cx + 6, base_y - 380, 58
    for k, alpha in [(3.2, 26), (2.4, 40), (1.7, 70)]:
        d.ellipse([((orb_x - orb_r * k) * SS), ((orb_y - orb_r * k) * SS),
                   ((orb_x + orb_r * k) * SS), ((orb_y + orb_r * k) * SS)],
                  fill=(120, 230, 225, alpha))
    # orb gem
    gem = [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.8, orb_y - orb_r * 0.15),
           (orb_x, orb_y + orb_r), (orb_x - orb_r * 0.8, orb_y - orb_r * 0.15)]
    poly(d, gem, TEAL, OUTLINE, 2)
    poly(d, [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.8, orb_y - orb_r * 0.15), (orb_x + 6, orb_y)],
         TEAL_L, None)
    poly(d, [(orb_x, orb_y + orb_r), (orb_x - orb_r * 0.8, orb_y - orb_r * 0.15), (orb_x - 12, orb_y)],
         TEAL_D, None)
    ellipse(d, (orb_x - 26, orb_y - 40, orb_x + 10, orb_y - 6), (240, 255, 252, 190), None)
    # crystal stand
    line(d, [(orb_x - 26, orb_y + 52), (orb_x - 40, deck_y - 46)], WOOD_D, 8)
    line(d, [(orb_x + 26, orb_y + 52), (orb_x + 40, deck_y - 52)], WOOD_D, 8)

    # little flag
    line(d, [(cx - 130, base_y - 300), (cx - 132, base_y - 392)], WOOD_D, 5)
    poly(d, [(cx - 132, base_y - 392), (cx - 68, base_y - 374), (cx - 130, base_y - 352)], (206, 96, 74, 255), OUTLINE, 2)

    # warm lantern
    lx, ly = cx + 160, deck_y - 60
    line(d, [(lx, ly), (lx, ly + 22)], WOOD_D, 3)
    ellipse(d, (lx - 14, ly + 18, lx + 14, ly + 46), (250, 206, 120, 255), OUTLINE, 2)
    ellipse(d, (lx - 8, ly + 24, lx + 2, ly + 36), (255, 244, 200, 220), None)

    img = add_noise(img, 5)
    return finish(img, w, h)


def make_tower2(w=566, h=660):
    """Solid iso watchtower: stone plinth, four legs, deck, railing, crystal."""
    img = canvas(w, h)
    d = ImageDraw.Draw(img)
    cx = w / 2
    base_y = h - 12
    bw, bh, thick = 404, 202, 24

    # plinth
    top = [(cx, base_y - bh), (cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx - bw / 2, base_y - bh / 2)]
    left = [(cx - bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - thick), (cx - bw / 2, base_y - bh / 2 - thick)]
    right = [(cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - thick), (cx + bw / 2, base_y - bh / 2 - thick)]
    poly(d, left, shade(STONE_D, 0.72))
    poly(d, right, STONE_D)
    poly(d, top, STONE)
    # paving seams
    for k in range(1, 6):
        t = k / 6
        line(d, [(cx - bw / 2 + bw * t * 0.5, base_y - bh / 2 - bh * t * 0.5),
                 (cx + bw / 2 - bw * (1 - t) * 0.5, base_y - bh / 2 + bh * (1 - t) * 0.5)], shade(STONE_D, 0.9), 1)
    for k in range(1, 4):
        t = k / 4
        line(d, [(cx - bw / 2 * (1 - t), base_y - bh / 2 - bh * (1 - t) / 2),
                 (cx + bw / 2 * t, base_y - bh / 2 - bh * t / 2)], shade(STONE_D, 0.9), 1)
    # moss patches
    for _ in range(10):
        mx = cx + rng.uniform(-150, 150)
        my = base_y - rng.uniform(30, 150)
        ellipse(d, (mx - rng.uniform(8, 20), my - rng.uniform(3, 8), mx + rng.uniform(8, 20), my + rng.uniform(3, 8)),
                (92, 122, 66, 150), None)
    line(d, [(cx - bw / 2 + 16, base_y - bh / 2 + 2), (cx - 14, base_y - bh + 14)], STONE_L, 3)

    deck_y = base_y - 372
    dw, dh, dth = 320, 160, 16
    corners = {
        "back": (cx, deck_y - dh),
        "right": (cx + dw, deck_y),
        "front": (cx, deck_y + dh),
        "left": (cx - dw, deck_y),
    }
    # legs from deck corners down to plinth
    def leg(x0, y0, x1, y1, tone_l, tone_r, width=22):
        poly(d, [(x0 - width, y0), (x1 - width * 0.8, y1), (x1, y1), (x0 + width * 0.3, y0)], tone_l)
        poly(d, [(x0 + width * 0.3, y0), (x1, y1), (x1 + width * 0.8, y1 - 6), (x0 + width, y0 - 2)], tone_r)
        line(d, [(x0 - 2, y0 - 4), (x1 - 3, y1 + 4)], WOOD_L, 2)

    leg(cx, deck_y - dh + 10, cx - 46, base_y - 36, shade(WOOD, 0.72), WOOD_D)
    leg(cx + dw, deck_y + 4, cx + 120, base_y - 30, shade(WOOD, 0.66), shade(WOOD, 0.8))
    # deck
    deck_top = [(cx, deck_y - dh), (cx + dw, deck_y), (cx, deck_y + dh), (cx - dw, deck_y)]
    deck_side_l = [(cx - dw, deck_y), (cx, deck_y + dh), (cx, deck_y + dh - dth), (cx - dw, deck_y - dth)]
    deck_side_r = [(cx + dw, deck_y), (cx, deck_y + dh), (cx, deck_y + dh - dth), (cx + dw, deck_y - dth)]
    poly(d, deck_side_l, shade(WOOD, 0.7))
    poly(d, deck_side_r, shade(WOOD, 0.5))
    poly(d, deck_top, WOOD_L)
    for k in range(1, 7):
        t = k / 7
        line(d, [(cx - dw * (1 - t), deck_y - dh * (1 - t)), (cx, deck_y + dh - dh * (1 - t) * 2)],
             shade(WOOD_D, 1.05), 1)
    # front legs over the deck edge
    leg(cx, deck_y + dh - 4, cx + 56, base_y - 20, shade(WOOD, 0.78), WOOD)
    leg(cx - dw, deck_y + 2, cx - 128, base_y - 30, shade(WOOD, 0.82), WOOD_L)
    # cross braces
    line(d, [(cx - dw + 8, deck_y + 6), (cx + 90, base_y - 44)], WOOD_D, 7)
    line(d, [(cx - 120, base_y - 40), (cx + dw - 6, deck_y + 6)], WOOD_D, 7)
    line(d, [(cx - dw + 10, deck_y + 2), (cx + 88, base_y - 42)], WOOD_L, 2)
    # railing along the two visible deck edges
    for i in range(1, 6):
        t = i / 6
        rx = cx - dw + dw * t
        ry = deck_y - dh + dh * t
        line(d, [(rx, ry), (rx, ry - 46)], WOOD_D, 4)
        rx2 = cx + dw * t
        ry2 = deck_y + dh - dh * t
        line(d, [(rx2, ry2), (rx2, ry2 - 46)], WOOD_D, 4)
    line(d, [(cx - dw - 2, deck_y - 44), (cx, deck_y - dh - 44)], WOOD, 5)
    line(d, [(cx, deck_y - dh - 44), (cx + dw + 2, deck_y - 44)], WOOD, 5)
    line(d, [(cx, deck_y + dh - 44), (cx - dw - 2, deck_y - 44)], WOOD, 5)
    line(d, [(cx, deck_y + dh - 44), (cx + dw + 2, deck_y - 44)], WOOD, 5)

    # pedestal + crystal
    px, py = cx, deck_y - 30
    ellipse(d, (px - 46, py - 12, px + 46, py + 26), STONE, OUTLINE, 2)
    ellipse(d, (px - 32, py - 20, px + 32, py + 10), STONE_L, None)
    orb_x, orb_y, orb_r = px, py - 104, 46
    for k, alpha in [(1.9, 22), (1.45, 34), (1.16, 52)]:
        d.ellipse([(orb_x - orb_r * k) * SS, (orb_y - orb_r * k) * SS,
                   (orb_x + orb_r * k) * SS, (orb_y + orb_r * k) * SS], fill=(120, 232, 226, alpha))
    gem = [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.72, orb_y - orb_r * 0.1),
           (orb_x, orb_y + orb_r * 0.92), (orb_x - orb_r * 0.72, orb_y - orb_r * 0.1)]
    poly(d, gem, TEAL, (40, 92, 88, 255), 2)
    poly(d, [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.72, orb_y - orb_r * 0.1), (orb_x, orb_y)], TEAL_L, None)
    poly(d, [(orb_x, orb_y + orb_r * 0.92), (orb_x - orb_r * 0.72, orb_y - orb_r * 0.1), (orb_x, orb_y)], TEAL_D, None)
    ellipse(d, (orb_x - 18, orb_y - 30, orb_x + 2, orb_y - 10), (245, 255, 252, 210), None)
    # small supports
    line(d, [(orb_x - 30, orb_y + 40), (px - 20, py - 6)], WOOD_D, 5)
    line(d, [(orb_x + 30, orb_y + 40), (px + 20, py - 6)], WOOD_D, 5)

    # flag
    line(d, [(cx - dw + 8, deck_y - 50), (cx - dw + 2, deck_y - 150)], WOOD_D, 5)
    poly(d, [(cx - dw + 2, deck_y - 150), (cx - dw + 70, deck_y - 132), (cx - dw, deck_y - 108)],
         (200, 92, 70, 255), OUTLINE, 2)

    img = add_noise(img, 4)
    return finish(img, w, h)


# ------------------------------------------------------------------ projectile
def make_projectile(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = cy = size / 2
    for k, alpha in [(0.44, 22), (0.34, 40), (0.26, 70)]:
        d.ellipse([((cx - size * k) * SS), ((cy - size * k) * SS),
                   ((cx + size * k) * SS), ((cy + size * k) * SS)], fill=(255, 214, 130, alpha))
    r = size * 0.155
    d.ellipse([((cx - r) * SS), ((cy - r) * SS), ((cx + r) * SS), ((cy + r) * SS)], fill=(255, 236, 176, 255),
              outline=(150, 102, 44, 255), width=2 * SS)
    d.ellipse([((cx - r * 0.55) * SS), ((cy - r * 0.55) * SS), ((cx + r * 0.15) * SS), ((cy + r * 0.15) * SS)],
              fill=(255, 255, 235, 255))
    # motion streak
    d.polygon([((cx - r * 3.2) * SS, cy * SS), ((cx - r) * SS, (cy - r * 0.5) * SS),
               ((cx - r) * SS, (cy + r * 0.25) * SS)], fill=(255, 196, 110, 120))
    return finish(img, size, size)


# ------------------------------------------------------------------ bubble icons
def bubble_base(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = size / 2 - 8
    cx, cy = size / 2, size / 2 - 2
    d.rounded_rectangle([((cx - r) * SS), ((cy - r) * SS), ((cx + r) * SS), ((cy + r) * SS)],
                        radius=int(r * 0.42 * SS), fill=CREAM, outline=OUTLINE, width=2 * SS)
    # tail
    d.polygon([((cx - 12) * SS, (cy + r - 3) * SS), ((cx + 12) * SS, (cy + r - 3) * SS),
               ((cx + 2) * SS, (cy + r + 14) * SS)], fill=CREAM, outline=OUTLINE, width=2 * SS)
    # cover the tail outline where it meets the body
    d.rectangle([((cx - 10) * SS), ((cy + r - 8) * SS), ((cx + 10) * SS), ((cy + r - 1) * SS)], fill=CREAM)
    return img, d


def make_cash_icon(size=96):
    img, d = bubble_base(size)
    cx, cy = size / 2, size / 2 - 2
    r = 23
    d.ellipse([((cx - r) * SS), ((cy - r) * SS), ((cx + r) * SS), ((cy + r) * SS)], fill=COIN,
              outline=(140, 92, 32, 255), width=2 * SS)
    d.ellipse([((cx - r * 0.62) * SS), ((cy - r * 0.62) * SS), ((cx + r * 0.62) * SS), ((cy + r * 0.62) * SS)],
              outline=(196, 138, 44, 255), width=2 * SS)
    # shine
    d.ellipse([((cx - r * 0.5) * SS), ((cy - r * 0.55) * SS), ((cx - r * 0.05) * SS), ((cy - r * 0.1) * SS)],
              fill=(255, 243, 196, 230))
    return finish(img, size, size)


def make_goods_icon(size=96):
    img, d = bubble_base(size)
    cx, cy = size / 2, size / 2 - 2
    w, h = 34, 26
    # crate top
    top = [(cx, cy - 28), (cx + w, cy - 12), (cx, cy + 4), (cx - w, cy - 12)]
    left = [(cx - w, cy - 12), (cx, cy + 4), (cx, cy + h), (cx - w, cy + 10)]
    right = [(cx + w, cy - 12), (cx, cy + 4), (cx, cy + h), (cx + w, cy + 10)]
    d.polygon([(x * SS, y * SS) for x, y in left], fill=shade(WOOD, 0.85), outline=OUTLINE, width=2 * SS)
    d.polygon([(x * SS, y * SS) for x, y in right], fill=shade(WOOD, 0.65), outline=OUTLINE, width=2 * SS)
    d.polygon([(x * SS, y * SS) for x, y in top], fill=WOOD_L, outline=OUTLINE, width=2 * SS)
    d.line([((cx - w) * SS, (cy - 12) * SS), ((cx + w) * SS, (cy - 12) * SS)], WOOD_HL, 2 * SS)
    # slats
    for t in (0.35, 0.65):
        d.line([((cx - w) * SS, (cy - 12 + 22 * t) * SS), ((cx) * SS, (cy + 4 + 22 * t) * SS)], WOOD_D, 2 * SS)
        d.line([((cx) * SS, (cy + 4 + 22 * t) * SS), ((cx + w) * SS, (cy - 12 + 22 * t) * SS)], WOOD_D, 2 * SS)
    # little sprout
    d.line([(cx * SS, (cy - 28) * SS), ((cx + 6) * SS, (cy - 40) * SS)], LEAF_D, 2 * SS)
    d.ellipse([((cx + 2) * SS), ((cy - 46) * SS), ((cx + 16) * SS), ((cy - 34) * SS)], fill=LEAF_L)
    return finish(img, size, size)


# ------------------------------------------------------------------ road
def make_road(w=283, h=142):
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def diamond(inset):
        return [(w / 2 * SS, inset * SS), ((w - inset) * SS, h / 2 * SS),
                (w / 2 * SS, (h - inset) * SS), (inset * SS, h / 2 * SS)]

    d.polygon(diamond(1), fill=(196, 143, 78, 255), outline=(148, 100, 54, 255), width=2 * SS)
    # inner warm sheen
    d.polygon(diamond(10), fill=(206, 155, 90, 255))
    # faded center
    d.polygon([(w / 2 * SS, 34 * SS), ((w / 2 + 52) * SS, h / 2 * SS),
               (w / 2 * SS, (h - 34) * SS), ((w / 2 - 52) * SS, h / 2 * SS)],
              fill=(216, 168, 104, 255))
    # small stones + cracks
    for _ in range(26):
        a = rng.uniform(0, math.tau)
        rr = rng.uniform(0, 1) ** 0.7
        x = w / 2 + math.cos(a) * (w / 2 - 18) * rr
        y = h / 2 + math.sin(a) * (h / 2 - 12) * rr
        if abs((x - w / 2) / (w / 2)) + abs((y - h / 2) / (h / 2)) > 0.92:
            continue
        rx, ry = rng.uniform(1.2, 4.0), rng.uniform(0.8, 2.2)
        d.ellipse([((x - rx) * SS), ((y - ry) * SS), ((x + rx) * SS), ((y + ry) * SS)],
                  fill=(174, 126, 70, 190))
    for _ in range(5):
        x = rng.uniform(50, w - 50)
        y = rng.uniform(38, h - 38)
        d.line([(x * SS, y * SS), ((x + rng.uniform(-18, 18)) * SS, (y + rng.uniform(-6, 6)) * SS)],
               fill=(158, 111, 62, 170), width=int(1.2 * SS))
    img = add_noise(img, 5)
    # soft alpha edge so adjacent tiles blend
    return finish(img, w, h)


# ------------------------------------------------------------------ UI paper note
def make_note(w=520, h=340):
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    # shadow
    sh = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.rounded_rectangle([26 * SS, 26 * SS, (w - 10) * SS, (h - 6) * SS], radius=22 * SS,
                         fill=(30, 20, 12, 90))
    sh = sh.filter(ImageFilter.GaussianBlur(10 * SS))
    img = Image.alpha_composite(img, sh)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([14 * SS, 14 * SS, (w - 22) * SS, (h - 22) * SS], radius=20 * SS,
                        fill=(250, 243, 225, 255), outline=(150, 118, 86, 255), width=2 * SS)
    # inner edge
    d.rounded_rectangle([24 * SS, 24 * SS, (w - 32) * SS, (h - 32) * SS], radius=14 * SS,
                        outline=(214, 196, 166, 255), width=2 * SS)
    # fiber noise
    arr = np.array(img).astype(np.int16)
    noise = rng.normal(0, 3, (arr.shape[0], arr.shape[1], 1)).astype(np.int16)
    mask = arr[:, :, 3] > 0
    arr[:, :, :3] = np.where(mask[:, :, None], np.clip(arr[:, :, :3] + noise, 0, 255), arr[:, :, :3])
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)
    # pin
    d.ellipse([(w / 2 - 12) * SS, 8 * SS, (w / 2 + 12) * SS, 32 * SS], fill=(112, 200, 190, 255),
              outline=(52, 110, 104, 255), width=2 * SS)
    d.ellipse([(w / 2 - 6) * SS, 12 * SS, (w / 2 - 1) * SS, 18 * SS], fill=(220, 250, 245, 220))
    return finish(img, w, h)


# ------------------------------------------------------------------ population icon
def make_pop_icon(size=100):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # soft cream disc
    d.ellipse([6 * SS, 6 * SS, (size - 6) * SS, (size - 6) * SS], fill=(250, 243, 225, 255),
              outline=(150, 118, 86, 255), width=2 * SS)
    cx, cy = size / 2, size / 2 + 6
    # roof
    d.polygon([((cx - 30) * SS, (cy - 12) * SS), (cx * SS, (cy - 34) * SS), ((cx + 30) * SS, (cy - 12) * SS)],
              fill=(198, 108, 78, 255), outline=(90, 52, 38, 255), width=2 * SS)
    # walls
    d.rectangle([(cx - 22) * SS, (cy - 12) * SS, (cx + 22) * SS, (cy + 22) * SS], fill=(240, 219, 180, 255),
                outline=(90, 52, 38, 255), width=2 * SS)
    # door
    d.rectangle([(cx - 6) * SS, (cy + 2) * SS, (cx + 6) * SS, (cy + 22) * SS], fill=(120, 84, 58, 255))
    return finish(img, size, size)


def main():
    outputs = {
        "Decoration_01.png": make_tree(),
        "Tower.png": make_tower2(),
        "Projectile.png": make_projectile(),
        "bubbleCash.png": make_cash_icon(),
        "bubbleGoods.png": make_goods_icon(),
        "Road_01_final.png": make_road(),
    }
    for name, img in outputs.items():
        path = os.path.join(SPRITES, name)
        img.save(path)
        print("wrote", path, img.size)
    note = make_note()
    note.save(os.path.join(RES_UI, "suggestion_note.png"))
    print("wrote note", note.size)
    icon = make_pop_icon()
    icon.save(os.path.join(RES_UI, "ui_icon_pop.png"))
    print("wrote pop icon", icon.size)


if __name__ == "__main__":
    main()
