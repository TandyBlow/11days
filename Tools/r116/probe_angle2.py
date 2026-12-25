# -*- coding: utf-8 -*-
"""Wall-base angle via paving-to-wall transition in uv scanlines (ROI constrained by annotation)."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
CELL = 70.710678; HALF = 35.355339


def tag_of(b, it):
    if b == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (b, it["id"], it.get("o", 0))


def paving_like(c, strict):
    r, g, b = int(c[0]), int(c[1]), int(c[2])
    if r < 190 or g < 140 or b < 100: return False
    if not (r >= g >= b - 4): return False
    rg = r - g; gb = g - b
    if rg < 18 or rg > 62 or gb < 18 or gb > 68: return False
    if strict:
        return (r - b) <= 98
    return (r - b) <= 112


def uv_sample(im, u, v):
    x = int(round(600.0 + (u - v) * CELL)); y = int(round(1150.0 - (u + v) * HALF))
    if 0 <= x < 1200 and 0 <= y < 1200:
        return im[y, x]
    return np.array([0, 0, 0, 0], np.uint8)


def ransac(xs, ys, tol=0.035, iters=400, max_slope=0.12):
    pts = np.stack([xs, ys], axis=1).astype(np.float64)
    if len(pts) < 6: return None
    rng = np.random.RandomState(0); best = None
    for _ in range(iters):
        i, j = rng.choice(len(pts), 2, replace=False)
        if abs(pts[i, 0] - pts[j, 0]) < 0.3: continue
        a = (pts[j, 1] - pts[i, 1]) / (pts[j, 0] - pts[i, 0])
        if abs(a) > max_slope: continue
        c = pts[i, 1] - a * pts[i, 0]
        inl = np.abs(pts[:, 1] - (a * pts[:, 0] + c)) < tol
        if best is None or inl.sum() > best[0]: best = (int(inl.sum()), inl)
    if best is None or best[0] < 5: return None
    P = pts[best[1]]
    a, c = np.linalg.lstsq(np.stack([P[:, 0], np.ones(len(P))], axis=1), P[:, 1], rcond=None)[0]
    return dict(angle_deg=round(math.degrees(math.atan(a)), 2), n=int(best[0]), tot=len(pts))


def scan_line(im, fixed, start, end, axis, strict):
    """Walk outward (from inside the wall towards the paving); return last non-paving coord before a paving run."""
    vals = []
    for t in np.arange(start, end, -0.015):
        c = uv_sample(im, t, fixed) if axis == "u" else uv_sample(im, fixed, t)
        vals.append((t, c))
    run = 0
    last_non = None
    for t, c in vals:
        if c[3] < 128:
            run = 0; continue
        if paving_like(c, strict):
            run += 1
            if run >= 3 and last_non is not None:
                return last_non
        else:
            last_non = t; run = 0
    return None


def run(it, body, strict):
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    u0, v0, u1, v1 = body
    fx = []; fy = []
    for u in np.arange(u0 + 0.15, u1 - 0.15, 0.03):
        v = scan_line(im, u, v0 + 0.30, max(0.05, v0 - 0.30), "v", strict)
        if v is not None:
            fx.append(u); fy.append(v)
    front = ransac(fx, fy)
    lx = []; ly = []
    for v in np.arange(v0 + 0.15, v1 - 0.15, 0.03):
        u = scan_line(im, v, u0 + 0.30, max(0.05, u0 - 0.30), "u", strict)
        if u is not None:
            lx.append(v); ly.append(u)
    left = ransac(lx, ly)
    return front, left


def main():
    only = sys.argv[1:]
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); tag = tag_of(b, it)
            if only and not any(o in tag for o in only): continue
            a = ANN[tag]
            strict = not (b == "D" or it["id"] in ("r59_color_terrace", "r59_flower_vine_cabin", "r59_white_stone_cottage", "row_house", "stone_house"))
            fr, lf = run(it, a["body"], strict)
            print("%-32s F=%s L=%s" % (tag, fr, lf))


if __name__ == "__main__":
    main()
