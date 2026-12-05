# -*- coding: utf-8 -*-
"""Measured value/saturation grade for the style outliers (Round 30).

Targets from docs/audit-buildings.json: interior L ~150, sat 0.35-0.45,
upper-left key. Keeps alpha and the baked contact line untouched.
"""
import os
import shutil

from PIL import Image, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "r30_grade")

# name: (brightness, contrast, saturation, lift_toward_paper, warm rgb)
PARAMS = {
    "Resident_04_final": (0.80, 1.10, 2.4, 0.00, (1.00, 0.94, 0.86)),
    "Resident_03_final": (1.30, 0.98, 1.25, 0.30, (1.00, 0.96, 0.88)),
    "Decoration_02": (0.74, 1.10, 1.55, 0.00, (1.00, 0.95, 0.87)),
    "Shop_1": (0.96, 1.10, 1.10, 0.00, (1.00, 0.97, 0.90)),
    "Shop_2": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Shop_3": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Shop_4": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Resident_01_final": (0.98, 1.04, 1.03, 0.02, (1.00, 0.98, 0.94)),
    "Resident_05_final": (0.98, 1.03, 1.02, 0.00, (1.00, 0.98, 0.94)),
    "Resident_07_final": (1.08, 1.05, 1.02, 0.04, (1.00, 0.97, 0.92)),
    "Tower": (0.98, 1.12, 1.15, 0.00, (1.00, 0.96, 0.88)),
}

PAPER = (245, 238, 225)


def grade(name, params):
    path = os.path.join(SPRITES, name + ".png")
    im = Image.open(path).convert("RGBA")
    alpha = im.getchannel("A")
    rgb = im.convert("RGB")

    b, c, s, lift, warm = params
    rgb = ImageEnhance.Brightness(rgb).enhance(b)
    rgb = ImageEnhance.Contrast(rgb).enhance(c)
    rgb = ImageEnhance.Color(rgb).enhance(s)
    if lift > 0:
        rgb = Image.blend(rgb, Image.new("RGB", rgb.size, PAPER), lift)

    w, h = rgb.size
    src = list(rgb.getdata())
    out = [None] * len(src)
    wr, wg, wb = warm
    for y in range(h):
        v = 1.0 - (y + 0.5) / h
        for x in range(w):
            i = y * w + x
            r, g, bl = src[i]
            shade = 1.0 + 0.12 * (v - (x + 0.5) / w)
            noise = ((x * 73856093) ^ (y * 19349663)) & 7
            r = min(255, max(0, int(r * wr * shade + noise - 3.5)))
            g = min(255, max(0, int(g * wg * shade + noise - 3.5)))
            bl = min(255, max(0, int(bl * wb * shade + noise - 3.5)))
            out[i] = (r, g, bl)
    graded = Image.new("RGB", rgb.size)
    graded.putdata(out)
    result = graded.convert("RGBA")
    result.putalpha(alpha)
    return result


def stats(im):
    alpha = im.getchannel("A")
    rgb = im.convert("RGB")
    px = rgb.load()
    a = alpha.load()
    n = 0
    lum = 0.0
    sat = 0.0
    w, h = im.size
    for y in range(0, h, 4):
        for x in range(0, w, 4):
            if a[x, y] < 128:
                continue
            r, g, b = px[x, y]
            lum += 0.299 * r + 0.587 * g + 0.114 * b
            mx = max(r, g, b)
            mn = min(r, g, b)
            sat += 0 if mx == 0 else (mx - mn) / mx
            n += 1
    if n == 0:
        return 0, 0
    return lum / n, sat / n


def main():
    os.makedirs(BACKUP, exist_ok=True)
    for name, params in PARAMS.items():
        path = os.path.join(SPRITES, name + ".png")
        if not os.path.exists(path):
            print("missing", name)
            continue
        backup = os.path.join(BACKUP, name + ".pre_grade.png")
        if not os.path.exists(backup):
            shutil.copy2(path, backup)
        before = Image.open(path).convert("RGBA")
        after = grade(name, params)
        after.save(path)
        l0, s0 = stats(before)
        l1, s1 = stats(after)
        print(f"{name}: L {l0:.0f}->{l1:.0f}  sat {s0:.2f}->{s1:.2f}")


if __name__ == "__main__":
    main()
