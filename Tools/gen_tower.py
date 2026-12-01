# -*- coding: utf-8 -*-
"""Iso watchtower sprite drawn to match the warm storybook building set."""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Sprites", "Tower.png")
SS = 3
rng = np.random.default_rng(11)

OUTLINE = (58, 42, 32, 255)
WOOD_D = (94, 59, 40, 255)
WOOD = (140, 90, 58, 255)
WOOD_L = (176, 120, 80, 255)
WOOD_HL = (206, 152, 104, 255)
STONE_D = (112, 102, 90, 255)
STONE = (156, 146, 130, 255)
STONE_L = (196, 186, 168, 255)
TEAL = (110, 218, 206, 255)
TEAL_D = (52, 138, 132, 255)
TEAL_L = (206, 250, 242, 255)


def shade(c, k):
    return tuple(int(max(0, min(255, c[i] * k))) for i in range(3)) + (255,)


def poly(d, pts, fill, outline=OUTLINE, width=2):
    p = [(x * SS, y * SS) for x, y in pts]
    d.polygon(p, fill=fill)
    if outline:
        d.line(p + [p[0]], fill=outline, width=max(1, int(width * SS)), joint="curve")


def line(d, pts, fill, width=2):
    d.line([(x * SS, y * SS) for x, y in pts], fill=fill, width=max(1, int(width * SS)), joint="curve")


def ellipse(d, box, fill, outline=OUTLINE, width=2):
    b = [v * SS for v in box]
    d.ellipse(b, fill=fill)
    if outline:
        d.ellipse(b, outline=outline, width=max(1, int(width * SS)))


def make(w=566, h=660):
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = w / 2
    base_y = h - 14
    bw, bh, thick = 430, 215, 26

    # ---------------------------------------------------------- plinth
    top = [(cx, base_y - bh), (cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx - bw / 2, base_y - bh / 2)]
    left_face = [(cx - bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - thick), (cx - bw / 2, base_y - bh / 2 - thick)]
    right_face = [(cx + bw / 2, base_y - bh / 2), (cx, base_y), (cx, base_y - thick), (cx + bw / 2, base_y - bh / 2 - thick)]
    poly(d, left_face, shade(STONE_D, 0.78))
    poly(d, right_face, STONE_D)
    poly(d, top, STONE)
    # seams
    for k in range(1, 5):
        t = k / 5
        line(d, [(cx - bw / 2 + bw * t / 2, base_y - bh / 2 - bh * t / 2),
                 (cx + bw / 2 - bw * t / 2, base_y - bh / 2 + bh * t / 2)], shade(STONE_D, 0.92), 1)
    line(d, [(cx - 40, base_y - bh + 22), (cx - 160, base_y - bh / 2 + 6)], shade(STONE_D, 0.9), 1)
    line(d, [(cx + 50, base_y - bh / 2 + 30), (cx + 150, base_y - bh / 2 + 6)], shade(STONE_D, 0.9), 1)
    line(d, [(cx - bw / 2 + 20, base_y - bh / 2 + 4), (cx - 18, base_y - bh + 12)], STONE_L, 3)
    for _ in range(8):
        mx = cx + rng.uniform(-160, 160)
        my = base_y - rng.uniform(20, 150)
        ellipse(d, (mx - rng.uniform(10, 22), my - rng.uniform(3, 7),
                    mx + rng.uniform(10, 22), my + rng.uniform(3, 7)), (96, 124, 72, 130), None)

    # ---------------------------------------------------------- deck geometry
    deck_y = base_y - 336
    dw, dh = 152, 76
    back = (cx, deck_y - dh)
    right = (cx + dw, deck_y)
    front = (cx, deck_y + dh)
    left = (cx - dw, deck_y)
    base_back = (cx, base_y - bh + 6)
    base_right = (cx + bw / 2 - 8, base_y - bh / 2 + 4)
    base_front = (cx, base_y - 6)
    base_left = (cx - bw / 2 + 8, base_y - bh / 2 + 4)

    def leg(a, b, tone_l, tone_r, width=19):
        (x0, y0), (x1, y1) = a, b
        poly(d, [(x0 - width, y0), (x1 - width * 0.9, y1), (x1 + 2, y1), (x0 + width * 0.45, y0)], tone_l)
        poly(d, [(x0 + width * 0.45, y0 - 1), (x1 + 2, y1), (x1 + width * 0.9, y1 - 5), (x0 + width, y0 - 2)], tone_r)
        line(d, [(x0 - 1, y0 + 6), (x1 - 2, y1 - 8)], WOOD_L, 2)

    # back legs first (behind deck)
    leg(back, base_back, shade(WOOD, 0.6), shade(WOOD, 0.72), 17)
    leg(right, base_right, shade(WOOD, 0.72), shade(WOOD, 0.85))

    # ---------------------------------------------------------- deck
    deck_top = [back, right, front, left]
    deck_l = [left, front, (front[0], front[1] - 14), (left[0], left[1] - 14)]
    deck_r = [right, front, (front[0], front[1] - 14), (right[0], right[1] - 14)]
    poly(d, deck_l, shade(WOOD, 0.72))
    poly(d, deck_r, shade(WOOD, 0.52))
    poly(d, deck_top, WOOD_L)
    # plank seams
    for k in range(1, 6):
        t = k / 6
        line(d, [(cx - dw * t, deck_y - dh * t), (cx, deck_y + dh - 2 * dh * t)], shade(WOOD_D, 1.0), 1)
        line(d, [(cx + dw * t, deck_y - dh * t), (cx, deck_y + dh - 2 * dh * t)], shade(WOOD_D, 1.0), 1)
    # edge rim
    line(d, [left, back], WOOD_HL, 3)
    line(d, [back, right], WOOD_HL, 3)
    line(d, [left, front], shade(WOOD_HL, 0.92), 3)
    line(d, [right, front], shade(WOOD_HL, 0.92), 3)

    # front legs
    leg(left, base_left, shade(WOOD, 0.86), WOOD_L, 21)
    leg(front, base_front, shade(WOOD, 0.8), WOOD, 22)
    leg(right, base_right, shade(WOOD, 0.78), WOOD, 18) if False else None
    # braces on the two visible faces
    line(d, [(left[0] + 14, left[1] + 12), (front[0] - 6, base_front[1] - 52)], WOOD_D, 7)
    line(d, [(front[0] + 4, base_front[1] - 52), (right[0] - 12, right[1] + 14)], WOOD_D, 7)
    line(d, [(left[0] + 18, left[1] + 10), (front[0] - 4, base_front[1] - 54)], WOOD_L, 2)
    line(d, [(front[0] + 6, base_front[1] - 54), (right[0] - 10, right[1] + 12)], WOOD_L, 2)

    # ---------------------------------------------------------- railing
    rail_h = 46
    for i in range(1, 6):
        t = i / 6
        lx = left[0] + (front[0] - left[0]) * t
        ly = left[1] + (front[1] - left[1]) * t
        line(d, [(lx, ly), (lx, ly - rail_h)], WOOD_D, 4)
        rx = right[0] + (front[0] - right[0]) * t
        ry = right[1] + (front[1] - right[1]) * t
        line(d, [(rx, ry), (rx, ry - rail_h)], WOOD_D, 4)
    line(d, [(left[0] - 2, left[1] - rail_h), (cx, front[1] - rail_h)], WOOD, 5)
    line(d, [(cx, front[1] - rail_h), (right[0] + 2, right[1] - rail_h)], WOOD, 5)
    line(d, [(left[0] - 2, left[1] - rail_h - 2), (cx, front[1] - rail_h - 3)], WOOD_L, 2)

    # ---------------------------------------------------------- pedestal & crystal
    px, py = cx, deck_y + 6
    ellipse(d, (px - 44, py - 10, px + 44, py + 26), STONE, OUTLINE, 2)
    ellipse(d, (px - 34, py - 14, px + 30, py + 8), STONE_L, None)
    line(d, [(px - 30, py + 18), (px + 30, py + 18)], STONE_D, 2)

    orb_x, orb_y, orb_r = px, py - 96, 40
    for k, alpha in [(1.75, 20), (1.35, 32), (1.1, 50)]:
        d.ellipse([(orb_x - orb_r * k) * SS, (orb_y - orb_r * k) * SS,
                   (orb_x + orb_r * k) * SS, (orb_y + orb_r * k) * SS], fill=(118, 232, 226, alpha))
    gem = [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.72, orb_y - orb_r * 0.08),
           (orb_x, orb_y + orb_r * 0.9), (orb_x - orb_r * 0.72, orb_y - orb_r * 0.08)]
    poly(d, gem, TEAL, (38, 90, 86, 255), 2)
    poly(d, [(orb_x, orb_y - orb_r), (orb_x + orb_r * 0.72, orb_y - orb_r * 0.08), (orb_x, orb_y)], TEAL_L, None)
    poly(d, [(orb_x, orb_y + orb_r * 0.9), (orb_x - orb_r * 0.72, orb_y - orb_r * 0.08), (orb_x, orb_y)], TEAL_D, None)
    ellipse(d, (orb_x - 15, orb_y - 26, orb_x + 1, orb_y - 8), (248, 255, 252, 220), None)
    # crystal cradle
    line(d, [(orb_x - 26, orb_y + 34), (px - 18, py - 2)], WOOD_D, 5)
    line(d, [(orb_x + 26, orb_y + 34), (px + 18, py - 2)], WOOD_D, 5)
    line(d, [(orb_x - 12, orb_y + 36), (px - 8, py + 2)], WOOD, 3)
    line(d, [(orb_x + 12, orb_y + 36), (px + 8, py + 2)], WOOD, 3)

    # ---------------------------------------------------------- pennant
    fx, fy = left[0] + 10, left[1] - rail_h
    line(d, [(fx, fy), (fx - 16, fy - 96)], WOOD_D, 5)
    poly(d, [(fx - 16, fy - 96), (fx + 54, fy - 78), (fx - 18, fy - 54)], (202, 92, 70, 255), OUTLINE, 2)
    line(d, [(fx - 14, fy - 94), (fx + 46, fy - 79)], (232, 128, 98, 255), 2)

    # noise / finish
    arr = np.array(img).astype(np.float32)
    n = rng.normal(0, 4, (arr.shape[0], arr.shape[1], 1))
    arr[:, :, :3] = np.clip(arr[:, :, :3] + n, 0, 255)
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")
    return img.resize((w, h), Image.LANCZOS)


if __name__ == "__main__":
    im = make()
    im.save(OUT)
    print("wrote", OUT, im.size)
