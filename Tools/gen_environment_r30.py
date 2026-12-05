# -*- coding: utf-8 -*-
"""Procedural storybook rocks/bushes for the non-buildable island rim."""
import hashlib
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Props")
TEMPLATE_META = os.path.join(OUT, "prop_crate.png.meta")
SS = 3
INK = (52, 40, 30, 255)


def shadow(size, cx, cy, rx, ry):
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=(20, 24, 14, 95))
    return layer.filter(ImageFilter.GaussianBlur(4 * SS))


def leaf_cluster(d, cx, cy, rx, ry, color, seed):
    rng = random.Random(seed)
    for i in range(4):
        a = rng.uniform(0, math.tau)
        ox = math.cos(a) * rx * rng.uniform(0.15, 0.5)
        oy = math.sin(a) * ry * rng.uniform(0.15, 0.45)
        rr = rng.uniform(0.42, 0.62)
        d.ellipse([cx + ox - rx * rr, cy + oy - ry * rr,
                   cx + ox + rx * rr, cy + oy + ry * rr], fill=color, outline=INK,
                  width=max(1, int(2.2 * SS)))


def draw_bush(seed):
    w, h = 256, 192
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    img.alpha_composite(shadow(img.size, 128 * SS, 176 * SS, 78 * SS, 15 * SS))
    d = ImageDraw.Draw(img)
    rng = random.Random(seed)
    base = (86, 112, 54)
    tones = [(70, 96, 44), (94, 124, 60), (112, 142, 72)]
    for i, (ox, oy, rx, ry) in enumerate([(0, 0, 62, 50), (-34, 12, 40, 34), (36, 10, 42, 36),
                                          (-16, -30, 38, 32), (22, -26, 36, 30), (0, 22, 46, 30)]):
        col = tones[i % len(tones)]
        d.ellipse([(128 + ox - rx) * SS, (128 + oy - ry) * SS,
                   (128 + ox + rx) * SS, (128 + oy + ry) * SS], fill=col, outline=INK,
                  width=max(1, int(2.4 * SS)))
    # leaf strokes on the lit side
    for _ in range(55):
        x = rng.uniform(72, 188)
        y = rng.uniform(80, 156)
        ln = rng.uniform(4, 11)
        d.line([(x * SS, y * SS), ((x + ln * 0.5) * SS, (y - ln) * SS)],
               fill=(150, 178, 96, 200), width=max(1, int(1.5 * SS)))
    # top-left: a few lighter leaf clumps, not one flat blob
    for ox, oy, rr in [(52, 86, 16), (70, 74, 13), (88, 68, 12), (60, 104, 11), (98, 84, 10)]:
        d.ellipse([(ox - rr) * SS, (oy - rr * 0.75) * SS,
                   (ox + rr) * SS, (oy + rr * 0.75) * SS],
                  fill=(142, 172, 92, 150), outline=(70, 96, 44, 160),
                  width=max(1, int(1.2 * SS)))
    img = img.resize((w, h), Image.LANCZOS)
    px = img.load()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a:
                n = ((x * 7349 + y * 9151 + seed) % 13) - 6
                px[x, y] = (max(0, min(255, r + n)), max(0, min(255, g + n)),
                            max(0, min(255, b + n)), a)
    return img


def draw_rock(seed):
    w, h = 256, 160
    img = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
    img.alpha_composite(shadow(img.size, 128 * SS, 146 * SS, 82 * SS, 13 * SS))
    d = ImageDraw.Draw(img)
    # back boulder
    back = [(150, 132), (156, 96), (184, 74), (214, 86), (224, 118), (210, 140)]
    d.polygon([(x * SS, y * SS) for x, y in back], fill=(112, 104, 92), outline=INK,
              width=int(2.4 * SS))
    d.polygon([(156 * SS, 96 * SS), (184 * SS, 74 * SS), (200 * SS, 80 * SS),
               (178 * SS, 104 * SS)], fill=(148, 138, 120), outline=INK,
              width=int(1.6 * SS))
    # main boulder: irregular multi-point silhouette
    body = [(38, 148), (34, 122), (46, 104), (62, 92), (74, 70), (96, 58), (118, 50),
            (142, 56), (160, 66), (180, 84), (194, 106), (198, 130), (188, 148)]
    side = [(34, 148), (34, 124), (70, 120), (76, 148)]
    top = [(74, 70), (96, 58), (118, 50), (142, 56), (150, 76), (128, 90), (100, 96), (78, 88)]
    d.polygon([(x * SS, y * SS) for x, y in body], fill=(128, 116, 100), outline=INK,
              width=int(3 * SS))
    d.polygon([(x * SS, y * SS) for x, y in side], fill=(92, 84, 74), outline=INK,
              width=int(2 * SS))
    d.polygon([(x * SS, y * SS) for x, y in top], fill=(166, 156, 136), outline=INK,
              width=int(2 * SS))
    # cracks
    for a, b in [((70, 82), (96, 110)), ((132, 96), (150, 122)), ((104, 128), (124, 144))]:
        d.line([(a[0] * SS, a[1] * SS), (b[0] * SS, b[1] * SS)], fill=(82, 74, 64, 200),
               width=max(1, int(1.4 * SS)))
    for _ in range(14):
        rng = random.Random(seed + _)
        mx = rng.uniform(70, 196)
        my = rng.uniform(100, 146)
        d.ellipse([(mx - 8) * SS, (my - 4) * SS, (mx + 8) * SS, (my + 4) * SS],
                  fill=(96, 124, 62, 180))
    img = img.resize((w, h), Image.LANCZOS)
    px = img.load()
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a:
                n = ((x * 5171 + y * 3253 + seed) % 11) - 5
                px[x, y] = (max(0, min(255, r + n)), max(0, min(255, g + n)),
                            max(0, min(255, b + n)), a)
    return img


def write_meta(name):
    with open(TEMPLATE_META, encoding="utf-8") as f:
        text = f.read()
    guid = hashlib.md5(("r30_env_" + name).encode()).hexdigest()
    text = text.replace("guid: 2633a63eaa1ee6e46bf8eec42aabd8ef", "guid: " + guid)
    with open(os.path.join(OUT, name + ".png.meta"), "w", encoding="utf-8") as f:
        f.write(text)


def main():
    for name, im in [("rock_a", draw_rock(11)), ("rock_b", draw_rock(23)),
                     ("bush_a", draw_bush(31)), ("bush_b", draw_bush(47))]:
        im.save(os.path.join(OUT, name + ".png"))
        write_meta(name)
        print("wrote", name, im.size)


if __name__ == "__main__":
    main()
