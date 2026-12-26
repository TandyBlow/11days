# -*- coding: utf-8 -*-
"""Zoomed map-coordinate views (0.5 cell grid + labels) for annotating body hints."""
import csv, json, math, os, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1171/input_r1162a"
OUT = ROOT / "_r1171/annot"
CELL = 70.71067811865476
HALF = CELL * 0.5
AX, AY = 600.0, 1150.0


def font(size):
    return ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", size)


def uv2px(u, v):
    return AX + (u - v) * CELL, AY - (u + v) * HALF


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(open(INP / "fit.csv", encoding="utf-8")))
    aud = list(csv.DictReader(open(ROOT / "Tools/r1162b/out/R1162B_建筑方向审计.csv", encoding="utf-8-sig")))
    log = {r["sprite_path"]: (int(r["logical_w"]), int(r["logical_h"])) for r in aud if r["mode"] == "normal"}
    only = set(sys.argv[1:])
    for r in rows:
        s = r["sprite"]
        if only and s not in only:
            continue
        b = "candidate" if r["status"] == "candidate" else "review"
        w, h = log[r["baselinePath"]]
        im = Image.open(INP / b / (s + ".png")).convert("RGBA")
        bg = Image.new("RGBA", im.size, (250, 249, 245, 255))
        bg.alpha_composite(im)
        dr = ImageDraw.Draw(bg)
        f = font(15)
        for k in [x * 0.5 for x in range(-2, 2 * (w + 2) + 1)]:
            a = uv2px(k, -0.5); c = uv2px(k, min(h + 0.5, 5.0))
            dr.line([a, c], fill=(170, 170, 165, 255) if abs(k - round(k)) > 1e-6 else (120, 120, 115, 255), width=1)
        for k in [x * 0.5 for x in range(-1, 2 * min(h + 1, 5) + 1)]:
            a = uv2px(-0.5, k); c = uv2px(w + 0.5, k)
            dr.line([a, c], fill=(170, 170, 165, 255) if abs(k - round(k)) > 1e-6 else (120, 120, 115, 255), width=1)
        for k in range(0, w + 1):
            x, y = uv2px(k, -0.5); dr.text((x - 8, y + 2), "u%d" % k, font=f, fill=(0, 0, 180, 255))
        for k in range(0, min(h, 5) + 1):
            x, y = uv2px(-0.5, k); dr.text((x - 22, y - 8), "v%d" % k, font=f, fill=(180, 60, 0, 255))
        dr.polygon([uv2px(0, 0), uv2px(w, 0), uv2px(w, h), uv2px(0, h)], outline=(20, 150, 40, 255), width=3)
        cs = [uv2px(u, v) for u in (-0.6, w + 0.6) for v in (-0.6, min(h + 0.6, 5.2))]
        x0 = max(0, int(min(p[0] for p in cs))); y0 = max(0, int(min(p[1] for p in cs)))
        x1 = min(1200, int(max(p[0] for p in cs))); y1 = min(1200, int(max(p[1] for p in cs)))
        crop = bg.crop((x0, y0, x1, y1)).convert("RGB")
        sc = 1100.0 / max(crop.size)
        crop = crop.resize((int(crop.size[0] * sc), int(crop.size[1] * sc)), Image.LANCZOS)
        top = Image.new("RGB", (crop.size[0], crop.size[1] + 26), (255, 255, 255))
        top.paste(crop, (0, 26))
        ImageDraw.Draw(top).text((6, 3), "%s  %dx%d  (0.5 cell grid; green=logical)" % (s, w, h), font=font(16), fill=(0, 0, 0))
        top.save(OUT / (s + ".jpg"), quality=88)
    print("ok")


if __name__ == "__main__":
    main()
