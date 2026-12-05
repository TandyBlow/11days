# -*- coding: utf-8 -*-
"""Integrate accepted Round 32 SDXL candidates.

Applies the same R30 grade (plus the Shop_4 R32 colour pass) and re-bakes
the 5 px contact line, so the new brushwork keeps the town palette.
"""
import os
import shutil

from PIL import Image, ImageChops, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
CAND = os.path.join(ROOT, "ArtSource", "Props", "gen_r19")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "r32_redraw")

PAPER = (245, 238, 225)

# sprite: (r30 brightness, contrast, saturation, lift, warm rgb)
R30 = {
    "Shop_1": (0.96, 1.10, 1.10, 0.00, (1.00, 0.97, 0.90)),
    "Shop_4": (0.97, 1.06, 1.05, 0.03, (1.00, 0.98, 0.93)),
    "Resident_05_final": (0.98, 1.03, 1.02, 0.00, (1.00, 0.98, 0.94)),
    # 塔楼：raw 太白（L190/sat0.12）；低饱和冷石压暗成暖砂岩，避免旧 sat2.4 的黄绿
    "Resident_04_final": (0.80, 1.10, 1.60, 0.00, (1.04, 1.00, 0.90)),
}

# the Shop_4 P1 colour pass from grade_buildings_r32.py
R32_SHOP4 = dict(color=0.80, contrast=1.02, brightness=1.04,
                 kv=-0.12, kh=0.0, warm=(0.90, 0.99, 1.08))

SOURCES = {
    "Shop_1": "r32_shop1_a",
    "Shop_4": "r32_shop4_a",
    "Resident_05_final": "r32_res5_a",
    "Resident_04_final": "r32_res4_b",
}


def grade_r30(im, params):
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
            out[i] = (min(255, max(0, int(r * wr * shade + noise - 3.5))),
                      min(255, max(0, int(g * wg * shade + noise - 3.5))),
                      min(255, max(0, int(bl * wb * shade + noise - 3.5))))
    res = Image.new("RGB", rgb.size)
    res.putdata(out)
    res = res.convert("RGBA")
    res.putalpha(alpha)
    return res


def grade_r32(im, p):
    alpha = im.getchannel("A")
    rgb = im.convert("RGB")
    rgb = ImageEnhance.Brightness(rgb).enhance(p.get("brightness", 1.0))
    rgb = ImageEnhance.Contrast(rgb).enhance(p.get("contrast", 1.0))
    rgb = ImageEnhance.Color(rgb).enhance(p.get("color", 1.0))
    w, h = rgb.size
    src = list(rgb.getdata())
    out = [None] * len(src)
    wr, wg, wb = p.get("warm", (1.0, 1.0, 1.0))
    kv, kh = p.get("kv", 0.0), p.get("kh", 0.0)
    for y in range(h):
        v = 1.0 - (y + 0.5) / h
        for x in range(w):
            shade = 1.0 + kv * (v - 0.5) + kh * ((x + 0.5) / w - 0.5)
            r, g, b = src[y * w + x]
            out[y * w + x] = (min(255, max(0, int(r * wr * shade))),
                              min(255, max(0, int(g * wg * shade))),
                              min(255, max(0, int(b * wb * shade))))
    res = Image.new("RGB", rgb.size)
    res.putdata(out)
    res = res.convert("RGBA")
    res.putalpha(alpha)
    return res


def bake_contact(im, band=5, strength=0.55, ink=(26, 20, 15)):
    w, h = im.size
    alpha = im.getchannel("A")
    solid = alpha.point(lambda v: 255 if v >= 128 else 0)
    mask = Image.new("L", (w, h), 0)
    for k in range(1, band + 1):
        shifted = Image.new("L", (w, h), 0)
        shifted.paste(solid, (0, k))
        below_clear = ImageChops.multiply(solid, ImageChops.invert(shifted))
        weight = int((1.0 - (k - 1) / float(band)) * 255)
        mask = ImageChops.lighter(mask, below_clear.point(lambda v, wt=weight: wt if v else 0))
    mask = mask.point(lambda v: int(v * strength))
    rgb = Image.composite(Image.new("RGB", (w, h), ink), im.convert("RGB"), mask)
    out = rgb.convert("RGBA")
    out.putalpha(alpha)
    return out


def stats(im):
    alpha = im.getchannel("A")
    px = im.convert("RGB").load()
    ap = alpha.load()
    n = 0
    lum = sat = 0.0
    w, h = im.size
    for y in range(0, h, 4):
        for x in range(0, w, 4):
            if ap[x, y] < 128:
                continue
            r, g, b = px[x, y]
            lum += 0.299 * r + 0.587 * g + 0.114 * b
            mx, mn = max(r, g, b), min(r, g, b)
            sat += 0 if mx == 0 else (mx - mn) / mx
            n += 1
    return (lum / n, sat / n) if n else (0, 0)


def main():
    os.makedirs(BACKUP, exist_ok=True)
    for sprite, cand in SOURCES.items():
        cand_path = os.path.join(CAND, cand + ".png")
        if not os.path.exists(cand_path):
            print("missing candidate", cand_path)
            continue
        path = os.path.join(SPRITES, sprite + ".png")
        backup = os.path.join(BACKUP, sprite + ".pre_r32redraw.png")
        if not os.path.exists(backup):
            shutil.copy2(path, backup)
        im = Image.open(cand_path).convert("RGBA")
        im = grade_r30(im, R30[sprite])
        if sprite == "Shop_4":
            im = grade_r32(im, R32_SHOP4)
        im = bake_contact(im)
        im.save(path)
        l0, s0 = stats(Image.open(backup).convert("RGBA"))
        l1, s1 = stats(im)
        print(f"{sprite}: {cand}  L {l0:.0f}->{l1:.0f}  sat {s0:.2f}->{s1:.2f}  {im.size}")


if __name__ == "__main__":
    main()
