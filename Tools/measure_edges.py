# -*- coding: utf-8 -*-
"""Round 38 实测边缘：在贴图上检测实际墙边/底座边/横梁线段并标注测量角度。

不做凸包；直接用 Canny + 概率霍夫提取长线段，按角度分类：
- 等距轴（26.565°/153.435°）±2° 内：水平结构边
- 竖直 90° ±1° 内：竖直结构边
- 其余为屋顶坡面/装饰，单独列出
用法：python Tools/measure_edges.py <png> [png...] [--min-len 35]
输出：每张图打印角度表，并写 ArtSource/R38Verify/<name>_edges.png 标注图
"""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

from skimage.feature import canny
from skimage.morphology import erosion
from skimage.transform import probabilistic_hough_line

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R38Verify")
ISO = 26.565


def load_masks(path: str):
    im = Image.open(path).convert("RGBA")
    a = np.asarray(im)
    alpha = a[..., 3]
    rgb = a[..., :3].astype(np.float32)
    gray = (0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]) / 255.0
    has_alpha = int(alpha.max()) > 8 and int(alpha.max()) - int(alpha.min()) > 8
    if has_alpha:
        fg = alpha > 128
    elif path.endswith("_flat.png"):
        sil = path[:-len("_flat.png")] + "_sil.png"
        if os.path.exists(sil):
            fg = np.asarray(Image.open(sil).convert("L")) > 128
        else:
            fg = gray > 0.12
    else:
        fg = gray > 0.12
    return im, gray, fg


def edge_map(gray: np.ndarray, fg: np.ndarray) -> np.ndarray:
    e = canny(gray, sigma=1.2, low_threshold=0.06, high_threshold=0.18)
    if fg.any() and not fg.all():
        boundary = fg ^ erosion(fg, np.ones((3, 3), bool))
        e |= boundary
    return e


def angle_of(p, q) -> float:
    return math.degrees(math.atan2(q[1] - p[1], q[0] - p[0])) % 180.0


def dist_axis(a: float, target: float) -> float:
    d = abs(a - target)
    return min(d, 180.0 - d)


def classify(a: float):
    d = min(dist_axis(a, ISO), dist_axis(a, 180.0 - ISO))
    dv = dist_axis(a, 90.0)
    dh = dist_axis(a, 0.0)
    if d <= 2.0:
        return "iso", d
    if dv <= 1.0:
        return "vert", dv
    if dh <= 15.0:
        return "near_horiz", dh
    if d <= 15.0:
        return "near_iso", d
    return "other", d


def measure(path: str, min_len: int = 35) -> dict:
    im, gray, fg = load_masks(path)
    e = edge_map(gray, fg)
    lines = probabilistic_hough_line(e, threshold=16, line_length=min_len, line_gap=4, rng=0)
    segs = []
    for p, q in lines:
        L = float(math.hypot(q[0] - p[0], q[1] - p[1]))
        a = angle_of(p, q)
        cls, d = classify(a)
        segs.append({"p": p, "q": q, "len": round(L, 1), "angle": round(a, 2), "class": cls, "dev": round(d, 2)})
    segs.sort(key=lambda s: -s["len"])
    iso = [s for s in segs if s["class"] == "iso"]
    vert = [s for s in segs if s["class"] == "vert"]
    near = [s for s in segs if s["class"] == "near_iso"]
    horiz = [s for s in segs if s["class"] == "near_horiz"]
    other = [s for s in segs if s["class"] == "other"]
    return {
        "path": os.path.relpath(path, ROOT),
        "size": list(im.size),
        "segments": segs,
        "iso": iso, "vert": vert, "near_iso": near, "near_horiz": horiz, "other": other,
    }


def annotate(path: str, res: dict, out_path: str) -> None:
    im = Image.open(path).convert("RGBA")
    w, h = im.size
    bg = Image.new("RGBA", (w, h), (245, 238, 225, 255))
    bg.alpha_composite(im)
    d = ImageDraw.Draw(bg)
    colors = {"iso": (210, 40, 40), "vert": (30, 90, 220), "near_iso": (230, 140, 20),
              "near_horiz": (200, 40, 160), "other": (150, 150, 150)}
    for s in res["segments"]:
        p, q = tuple(s["p"]), tuple(s["q"])
        c = colors[s["class"]]
        d.line([p, q], fill=c + (230,), width=2)
        if s["class"] in ("iso", "vert", "near_iso", "near_horiz") and s["len"] >= 60:
            mx, my = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            label = "%.1f" % s["angle"]
            d.text((mx + 3, my - 11), label, fill=c + (255,))
    legend = ["iso 26.565 axis: %d segs / %.0f px" % (len(res["iso"]), sum(s["len"] for s in res["iso"])),
              "vertical 90: %d segs / %.0f px" % (len(res["vert"]), sum(s["len"] for s in res["vert"])),
              "near-iso (dev 2-15): %d segs" % len(res["near_iso"]),
              "low-angle (roof rake/decor): %d segs / %.0f px" % (len(res["near_horiz"]), sum(s["len"] for s in res["near_horiz"])),
              "other (roof slope etc): %d segs" % len(res["other"])]
    for i, t in enumerate(legend):
        d.text((8, 8 + i * 14), t, fill=(40, 40, 40, 255))
    bg.convert("RGB").save(out_path)


def main() -> None:
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    min_len = 35
    for a in sys.argv[1:]:
        if a.startswith("--min-len"):
            min_len = int(a.split("=")[-1])
    if not args:
        print(__doc__)
        return
    os.makedirs(OUT, exist_ok=True)
    for p in args:
        if not os.path.exists(p):
            print("missing", p)
            continue
        r = measure(p, min_len)
        name = os.path.splitext(os.path.basename(p))[0]
        if r["iso"]:
            devs = [s["dev"] for s in r["iso"]]
            angles = [s["angle"] for s in r["iso"]]
            iso_txt = "iso segs=%d angles=%s maxdev=%.2f" % (
                len(r["iso"]), ",".join("%.1f" % a for a in angles[:8]), max(devs))
        else:
            iso_txt = "iso segs=0"
        if r["vert"]:
            vdev = [s["dev"] for s in r["vert"]]
            vert_txt = "vert segs=%d maxdev=%.2f longest=%.0f" % (len(r["vert"]), max(vdev), r["vert"][0]["len"])
        else:
            vert_txt = "vert segs=0"
        near_txt = "near_iso=%d" % len(r["near_iso"])
        hz = r["near_horiz"]
        hz_txt = "lowang=%d/%.0fpx" % (len(hz), sum(s["len"] for s in hz))
        print("%-34s %s | %s | %s | %s" % (name, iso_txt, vert_txt, near_txt, hz_txt))
        annotate(p, r, os.path.join(OUT, name + "_edges.png"))
        with open(os.path.join(OUT, name + "_edges.json"), "w", encoding="utf-8") as f:
            json.dump(r, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
