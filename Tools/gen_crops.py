# -*- coding: utf-8 -*-
"""Scaffolding overlay, construction bubble and three crop icons."""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
RES_UI = os.path.join(ROOT, "Assets", "Resources", "UI")
SS = 3
rng = np.random.default_rng(21)

OUTLINE = (58, 42, 32, 255)
WOOD_D = (94, 59, 40, 255)
WOOD = (140, 90, 58, 255)
WOOD_L = (176, 120, 80, 255)
WOOD_HL = (206, 152, 104, 255)
CREAM = (247, 238, 216, 255)


def poly(d, pts, fill, outline=OUTLINE, width=2):
    p = [(x * SS, y * SS) for x, y in pts]
    d.polygon(p, fill=fill)
    if outline:
        d.line(p + [p[0]], fill=outline, width=max(1, int(width * SS)), joint="curve")


def line(d, pts, fill, width=2):
    d.line([(x * SS, y * SS) for x, y in pts], fill=fill, width=max(1, int(width * SS)), joint="curve")


def ellipse(d, box, fill, outline=None, width=2):
    b = [v * SS for v in box]
    d.ellipse(b, fill=fill)
    if outline:
        d.ellipse(b, outline=outline, width=max(1, int(width * SS)))


def shade(c, k):
    return tuple(int(max(0, min(255, c[i] * k))) for i in range(3)) + (255,)


def finish(img, w, h):
    arr = np.array(img).astype(np.float32)
    n = rng.normal(0, 4, (arr.shape[0], arr.shape[1], 1))
    arr[:, :, :3] = np.clip(arr[:, :, :3] + n, 0, 255)
    img = Image.fromarray(arr.astype(np.uint8), "RGBA")
    return img.resize((w, h), Image.LANCZOS)


# ------------------------------------------------------------------ scaffold
def make_scaffold(w=566, h=520):
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    base = h - 12
    cx = w / 2

    def pole(x, top, bottom, width=13):
        poly(d, [(x - width, top), (x - width + width * 0.4, bottom), (x + width, bottom), (x + width * 0.6, top)], WOOD)
        line(d, [(x - width + 3, top + 8), (x - width * 0.6, bottom - 8)], WOOD_L, 2)

    pole(cx - 150, base - 430, base)
    pole(cx + 150, base - 430, base)
    pole(cx - 60, base - 470, base - 40)
    pole(cx + 60, base - 470, base - 40)

    # cross braces
    line(d, [(cx - 152, base - 400), (cx + 152, base - 300)], WOOD_D, 9)
    line(d, [(cx - 152, base - 300), (cx + 152, base - 400)], WOOD_D, 9)
    line(d, [(cx - 62, base - 440), (cx + 62, base - 340)], WOOD_D, 7)
    line(d, [(cx - 62, base - 340), (cx + 62, base - 440)], WOOD_D, 7)
    # planks
    for y, alpha in ((base - 300, 1.0), (base - 180, 1.0)):
        poly(d, [(cx - 158, y), (cx + 158, y - 10), (cx + 158, y + 16), (cx - 158, y + 26)], shade(WOOD_L, 0.95))
        line(d, [(cx - 150, y + 4), (cx + 150, y - 5)], WOOD, 3)
        line(d, [(cx - 150, y + 14), (cx + 150, y + 5)], WOOD_D, 2)
    # rope + bucket
    line(d, [(cx + 60, base - 470), (cx + 60, base - 520)], WOOD_D, 2)
    line(d, [(cx + 60, base - 520), (cx + 30, base - 500)], WOOD_D, 2)
    poly(d, [(cx + 16, base - 502), (cx + 44, base - 502), (cx + 39, base - 478), (cx + 21, base - 478)], shade(WOOD, 0.9))
    # small dust / nails
    for _ in range(12):
        x = cx + rng.uniform(-150, 150)
        y = base - rng.uniform(20, 440)
        ellipse(d, (x - 2, y - 1, x + 2, y + 1), WOOD_D)
    return finish(img, w, h)


# ------------------------------------------------------------------ bubble
def bubble_base(size, d):
    r = size / 2 - 8
    cx, cy = size / 2, size / 2 - 2
    d.rounded_rectangle([((cx - r) * SS), ((cy - r) * SS), ((cx + r) * SS), ((cy + r) * SS)],
                        radius=int(r * 0.42 * SS), fill=CREAM, outline=OUTLINE, width=2 * SS)
    d.polygon([((cx - 12) * SS, (cy + r - 3) * SS), ((cx + 12) * SS, (cy + r - 3) * SS),
               ((cx + 2) * SS, (cy + r + 14) * SS)], fill=CREAM, outline=OUTLINE, width=2 * SS)
    d.rectangle([((cx - 10) * SS), ((cy + r - 8) * SS), ((cx + 10) * SS), ((cy + r - 1) * SS)], fill=CREAM)


def make_build_bubble(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    bubble_base(size, d)
    cx, cy = size / 2, size / 2 - 2
    # hammer head
    d.rounded_rectangle([((cx - 22) * SS), ((cy - 26) * SS), ((cx + 14) * SS), ((cy - 8) * SS)],
                        radius=4 * SS, fill=(150, 152, 150, 255), outline=OUTLINE, width=2 * SS)
    d.line([((cx - 16) * SS, (cy - 20) * SS), ((cx + 8) * SS, (cy - 20) * SS)], fill=(196, 198, 194, 255), width=2 * SS)
    # handle
    d.polygon([((cx - 4) * SS, (cy - 8) * SS), ((cx + 8) * SS, (cy - 8) * SS),
               ((cx + 20) * SS, (cy + 28) * SS), ((cx + 8) * SS, (cy + 28) * SS)],
              fill=WOOD, outline=OUTLINE, width=2 * SS)
    return finish(img, size, size)


# ------------------------------------------------------------------ crops
def crop_radish(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = size / 2, size / 2 + 6
    # root
    d.polygon([((cx - 16) * SS, (cy - 6) * SS), ((cx + 16) * SS, (cy - 6) * SS),
               ((cx + 4) * SS, (cy + 30) * SS), ((cx - 2) * SS, (cy + 30) * SS)],
              fill=(246, 240, 228, 255), outline=(120, 96, 80, 255), width=2 * SS)
    d.ellipse([((cx - 17) * SS), ((cy - 22) * SS), ((cx + 17) * SS), ((cy + 6) * SS)],
              fill=(248, 244, 234, 255), outline=(120, 96, 80, 255), width=2 * SS)
    # leaves
    for ang in (-0.7, -0.2, 0.3, 0.8):
        ex = cx + math.sin(ang) * 22
        ey = cy - 34
        d.polygon([((cx - 3) * SS, (cy - 18) * SS), ((ex - 8) * SS, (ey - 8) * SS),
                   ((ex + 2) * SS, (ey + 2) * SS), ((cx + 4) * SS, (cy - 16) * SS)],
                  fill=(96, 150, 72, 255), outline=(50, 90, 44, 255), width=1 * SS)
    return finish(img, size, size)


def crop_wheat(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = size / 2, size / 2 + 22
    line(d, [(cx, cy), (cx + 4, cy - 46)], (176, 132, 60, 255), 3)
    for k in range(5):
        y = cy - 20 - k * 10
        off = 6 if k % 2 == 0 else -6
        ellipse(d, (cx + off - 7, y - 5, cx + off + 7, y + 7), (238, 196, 92, 255), (150, 110, 40, 255), 1)
        line(d, [(cx + off - 4, y), (cx + off + 4, y - 6)], (250, 222, 140, 255), 1)
    # leaves
    line(d, [(cx, cy - 8), (cx - 22, cy - 20)], (102, 138, 70, 255), 3)
    line(d, [(cx, cy - 16), (cx + 20, cy - 30)], (102, 138, 70, 255), 3)
    return finish(img, size, size)


def crop_pumpkin(size=96):
    img = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = size / 2, size / 2 + 10
    for dx, rr in ((-14, 22), (0, 25), (14, 22)):
        d.ellipse([((cx + dx - rr) * SS), ((cy - 24) * SS), ((cx + dx + rr) * SS), ((cy + 26) * SS)],
                  fill=(224, 128, 52, 255), outline=(120, 62, 30, 255), width=2 * SS)
    d.ellipse([((cx - 18) * SS), ((cy - 18) * SS), ((cx - 4) * SS), ((cy - 6) * SS)],
              fill=(244, 170, 90, 220))
    # stem
    d.rectangle([((cx - 4) * SS), ((cy - 36) * SS), ((cx + 4) * SS), ((cy - 22) * SS)],
                fill=(90, 120, 60, 255), outline=(50, 70, 40, 255), width=2 * SS)
    return finish(img, size, size)


def main():
    make_scaffold().save(os.path.join(RES_UI, "Scaffold.png"))
    make_build_bubble().save(os.path.join(RES_UI, "bubble_build.png"))
    crop_radish().save(os.path.join(RES_UI, "crop_radish.png"))
    crop_wheat().save(os.path.join(RES_UI, "crop_wheat.png"))
    crop_pumpkin().save(os.path.join(RES_UI, "crop_pumpkin.png"))
    print("crops props written")


if __name__ == "__main__":
    main()
