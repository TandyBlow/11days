# -*- coding: utf-8 -*-
"""Round 32 P1 colour pass: stone house, mansion, shops 2/3/4.

Style targets (docs/ART-SPEC-round30.md): L 150±10, sat 0.35-0.45,
upper-left key L-R +20±5, T-B +10±5. Keeps alpha and baked contact lines.
"""
import os
import shutil

from PIL import Image, ImageEnhance, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
BACKUP = os.path.join(ROOT, "ArtSource", "Backup", "r32_grade")

# color: saturation multiplier; contrast; unsharp (radius, percent, threshold);
# blur (radius, mix); kv: top-bright; kh: right-bright; warm rgb multiplier
PARAMS = {
    "Resident_03_final": dict(color=1.62, contrast=1.05, brightness=1.04,
                              unsharp=(1.0, 70, 2), kv=0.14, kh=0.10,
                              warm=(1.00, 0.99, 0.96)),
    "Resident_07_final": dict(color=0.92, contrast=1.00, brightness=1.02,
                              blur=(0.6, 0.35), kv=0.12, kh=-0.12,
                              warm=(1.00, 0.98, 0.95)),
    "Shop_2": dict(color=0.68, contrast=1.02, brightness=1.04,
                   kv=-0.12, kh=0.0, warm=(1.02, 0.99, 0.94)),
    "Shop_3": dict(color=0.80, contrast=1.02, brightness=1.04,
                   kv=-0.12, kh=0.0, warm=(0.96, 0.99, 1.03)),
    "Shop_4": dict(color=0.80, contrast=1.02, brightness=1.04,
                   kv=-0.12, kh=0.0, warm=(0.90, 0.99, 1.08)),
}


def grade(im, p):
    alpha = im.getchannel("A")
    rgb = im.convert("RGB")
    rgb = ImageEnhance.Brightness(rgb).enhance(p.get("brightness", 1.0))
    rgb = ImageEnhance.Contrast(rgb).enhance(p.get("contrast", 1.0))
    rgb = ImageEnhance.Color(rgb).enhance(p.get("color", 1.0))
    if "unsharp" in p:
        r, pct, th = p["unsharp"]
        rgb = rgb.filter(ImageFilter.UnsharpMask(radius=r, percent=pct, threshold=th))
    if "blur" in p:
        rad, mix = p["blur"]
        rgb = Image.blend(rgb, rgb.filter(ImageFilter.GaussianBlur(rad)), mix)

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
            out[y * w + x] = (
                min(255, max(0, int(r * wr * shade))),
                min(255, max(0, int(g * wg * shade))),
                min(255, max(0, int(b * wb * shade))),
            )
    res = Image.new("RGB", rgb.size)
    res.putdata(out)
    res = res.convert("RGBA")
    res.putalpha(alpha)
    return res


def stats(im):
    alpha = im.getchannel("A")
    px = im.convert("RGB").load()
    a = alpha.load()
    n = 0
    lum = sat = 0.0
    w, h = im.size
    for y in range(0, h, 4):
        for x in range(0, w, 4):
            if a[x, y] < 128:
                continue
            r, g, b = px[x, y]
            lum += 0.299 * r + 0.587 * g + 0.114 * b
            mx, mn = max(r, g, b), min(r, g, b)
            sat += 0 if mx == 0 else (mx - mn) / mx
            n += 1
    return (lum / n, sat / n) if n else (0, 0)


def main():
    os.makedirs(BACKUP, exist_ok=True)
    for name, params in PARAMS.items():
        path = os.path.join(SPRITES, name + ".png")
        if not os.path.exists(path):
            print("missing", name)
            continue
        backup = os.path.join(BACKUP, name + ".pre_r32.png")
        if not os.path.exists(backup):
            shutil.copy2(path, backup)
        # always grade from the pre-pass backup so reruns are idempotent
        before = Image.open(backup).convert("RGBA")
        after = grade(before, params)
        after.save(path)
        l0, s0 = stats(before)
        l1, s1 = stats(after)
        print(f"{name}: L {l0:.0f}->{l1:.0f}  sat {s0:.2f}->{s1:.2f}")


if __name__ == "__main__":
    main()
