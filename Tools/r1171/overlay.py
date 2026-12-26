# -*- coding: utf-8 -*-
"""Render map-plane grid overlays for R11.6.2-A new sprites: logical rect, LFR ground quad, body hint."""
import csv, json, math, os, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1171/input_r1162a"
OUT = ROOT / "_r1171/overlays"
CELL = 70.71067811865476
HALF = CELL * 0.5
AX, AY = 600.0, 1150.0


def font(size):
    for p in [r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"]:
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def uv2px(u, v):
    return AX + (u - v) * CELL, AY - (u + v) * HALF


def px2uv(x, y):
    return (((x - AX) / CELL + (AY - y) / HALF) / 2.0, ((AY - y) / HALF - (x - AX) / CELL) / 2.0)


def lfr_points(row, src_w):
    lx, ly, fx, fy, rx, ry = [float(t) for t in row["sourceLFR"].split()]
    s = float(row["scale"])
    mir = row["view"] == "mirror"
    if mir:
        lx, fx, rx = src_w - 1 - lx, src_w - 1 - fx, src_w - 1 - rx
        lx, ly, rx, ry = rx, ry, lx, ly
    F = px2uv(AX, AY)
    L = px2uv(AX + (lx - fx) * s, AY + (ly - fy) * s)
    R = px2uv(AX + (rx - fx) * s, AY + (ry - fy) * s)
    B = (L[0] + R[0] - F[0], L[1] + R[1] - F[1])
    return [F, R, B, L], F, L, R


def draw(row, logical, body=None, out=None, crop_pad=3.0):
    b = "candidate" if row["status"] == "candidate" else "review"
    src = INP / b / (row["sprite"] + ".png")
    sw = Image.open(INP / "source" / (row["original"] + ".png")).size[0]
    im = Image.open(src).convert("RGBA")
    w, h = logical
    quad, F, L, R = lfr_points(row, sw)
    bg = Image.new("RGBA", im.size, (248, 246, 240, 255))
    bg.alpha_composite(im)
    dr = ImageDraw.Draw(bg)
    for k in range(-int(crop_pad), w + int(crop_pad) + 1):
        a = uv2px(k, -crop_pad); c = uv2px(k, h + crop_pad)
        dr.line([a, c], fill=(205, 205, 200, 255), width=1)
    for k in range(-int(crop_pad), h + int(crop_pad) + 1):
        a = uv2px(-crop_pad, k); c = uv2px(w + crop_pad, k)
        dr.line([a, c], fill=(205, 205, 200, 255), width=1)
    t = 0.15
    dr.polygon([uv2px(-t, -t), uv2px(w + t, -t), uv2px(w + t, h + t), uv2px(-t, h + t)], outline=(230, 130, 50, 255))
    dr.polygon([uv2px(0, 0), uv2px(w, 0), uv2px(w, h), uv2px(0, h)], outline=(30, 140, 50, 255), width=3)
    dr.polygon([uv2px(*q) for q in quad], outline=(210, 160, 20, 255), width=3)
    for p, nm in ((F, "F"), (L, "L"), (R, "R")):
        x, y = uv2px(*p)
        dr.ellipse([x - 7, y - 7, x + 7, y + 7], fill=(220, 40, 40, 255))
        dr.text((x + 9, y - 9), nm, font=font(20), fill=(160, 0, 0, 255))
    if body:
        u0, v0, u1, v1 = body
        dr.polygon([uv2px(u0, v0), uv2px(u1, v0), uv2px(u1, v1), uv2px(u0, v1)], outline=(40, 80, 220, 255), width=3)
    cs = [uv2px(u, v) for u in (-crop_pad, w + crop_pad) for v in (-crop_pad, h + crop_pad)]
    a = np.array(im)[:, :, 3] >= 16
    ys, xs = np.where(a)
    box = (max(0, int(min(min(p[0] for p in cs), xs.min() - 8))), max(0, int(min(min(p[1] for p in cs), ys.min() - 8))),
           min(1200, int(max(max(p[0] for p in cs), xs.max() + 8))), min(1200, int(max(max(p[1] for p in cs), ys.max() + 8))))
    crop = bg.crop(box).convert("RGB")
    sc = 1000.0 / max(crop.size)
    crop = crop.resize((int(crop.size[0] * sc), int(crop.size[1] * sc)), Image.LANCZOS)
    top = Image.new("RGB", (crop.size[0], crop.size[1] + 30), (255, 255, 255))
    top.paste(crop, (0, 30))
    d2 = ImageDraw.Draw(top)
    d2.text((6, 4), "%s  logical %dx%d  %s" % (row["sprite"], w, h, row["status"]), font=font(18), fill=(20, 20, 20))
    top.save(out or (OUT / (row["sprite"] + ".jpg")), quality=90)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(open(INP / "fit.csv", encoding="utf-8")))
    aud = list(csv.DictReader(open(ROOT / "Tools/r1162b/out/R1162B_建筑方向审计.csv", encoding="utf-8-sig")))
    log = {}
    for r in aud:
        if r["mode"] == "normal":
            log[r["sprite_path"]] = (int(r["logical_w"]), int(r["logical_h"]))
    ann_p = ROOT / "Tools/r1171/annotations.json"
    ann = json.load(open(ann_p, encoding="utf-8")) if ann_p.exists() else {}
    only = set(sys.argv[1:])
    for r in rows:
        if only and r["sprite"] not in only:
            continue
        draw(r, log[r["baselinePath"]], (ann.get(r["sprite"]) or {}).get("body"))
    print("overlays", len(only) if only else len(rows))


if __name__ == "__main__":
    main()
