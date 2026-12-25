# -*- coding: utf-8 -*-
"""Orientation audit via Hough straight segments: main wall-foot lines vs map grid axes."""
import json, math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
MEAS = json.load(open(ROOT / "Tools" / "r116" / "out" / "measure_new.json", encoding="utf-8"))
CELL = 70.710678; HALF = 35.355339


def tag_of(b, it):
    if b == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (b, it["id"], it.get("o", 0))


def px2uv(x, y):
    return (((x - 600.0) / CELL + (1150.0 - y) / HALF) / 2.0,
            ((1150.0 - y) / HALF - (x - 600.0) / CELL) / 2.0)


def analyze(it, body, w, d):
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    gray = cv2.cvtColor(im[:, :, :3], cv2.COLOR_RGB2GRAY)
    mask = (im[:, :, 3] >= 128).astype(np.uint8) * 255
    edges = cv2.bitwise_and(cv2.Canny(gray, 50, 130), mask)
    lines = cv2.HoughLinesP(edges, 1, np.pi / 360, threshold=28, minLineLength=42, maxLineGap=5)
    segs_v = []  # constant-v lines ("/"): front-facing walls
    segs_u = []  # constant-u lines ("\"): left-facing walls
    vert = []
    if lines is not None:
        for l in lines[:, 0]:
            x1, y1, x2, y2 = [float(t) for t in l]
            dx, dy = x2 - x1, y2 - y1
            L = math.hypot(dx, dy)
            ang = math.degrees(math.atan2(dy, dx))
            u1, v1 = px2uv(x1, y1); u2, v2 = px2uv(x2, y2)
            um = (u1 + u2) / 2; vm = (v1 + v2) / 2
            # ignore segments far outside plot
            if um < -0.3 or um > w + 0.3 or vm < -0.3 or vm > d + 0.3:
                continue
            if -35.5 <= ang <= -17.5:
                if abs(u2 - u1) > 0.25:
                    a = (v2 - v1) / (u2 - u1)
                    segs_v.append(dict(dev=math.degrees(math.atan(a)), v=(v1 + v2) / 2, u0=min(u1, u2), u1=max(u1, u2), cellL=math.hypot(u2 - u1, v2 - v1)))
            elif 17.5 <= ang <= 35.5:
                if abs(v2 - v1) > 0.25:
                    b = (u2 - u1) / (v2 - v1)
                    segs_u.append(dict(dev=math.degrees(math.atan(b)), u=(u1 + u2) / 2, v0=min(v1, v2), v1=max(v1, v2), cellL=math.hypot(u2 - u1, v2 - v1)))
            elif -8.0 <= abs(math.degrees(math.atan2(dx, dy))) <= 8.0 and L >= 42:
                vert.append(abs(math.degrees(math.atan2(dx, dy))))
    u0, v0, u1, v1 = body
    def pick(segs, key, span, rng, minL=0.8):
        # segments overlapping the wall span and near the annotated base line
        cand = [s for s in segs if s["cellL"] >= minL and s[span[0]] <= rng[1] + 0.15 and s[span[1]] >= rng[0] - 0.15]
        return cand
    cand_v = pick(segs_v, "v", ("u0", "u1"), (u0, u1))
    cand_u = pick(segs_u, "u", ("v0", "v1"), (v0, v1))
    def summarize(cand, key, target):
        if not cand:
            return None
        cand = sorted(cand, key=lambda s: (abs(s[key] - target), -s["cellL"]))
        s = cand[0]
        return dict(dev=round(s["dev"], 2), pos=round(s[key], 3), cellL=round(s["cellL"], 2), n=len(cand),
                    alts=[(round(c["dev"], 1), round(c[key], 2)) for c in cand[:3]])
    fv = summarize(cand_v, "v", v0)
    lu = summarize(cand_u, "u", u0)
    vt = dict(n=len(vert))
    if vert:
        vt.update(median_abs=round(float(np.median(vert)), 2), p90_abs=round(float(np.percentile(vert, 90)), 2), max_abs=round(float(max(vert)), 2))
    return fv, lu, vt


def main():
    out = {}
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); tag = tag_of(b, it)
            a = ANN[tag]; m = MEAS[tag]
            fv, lu, vt = analyze(it, a["body"], it["w"], it["d"])
            out[tag] = dict(front=fv, left=lu, vertical=vt)
            print("%-32s F=%s  L=%s  V=%s" % (tag, fv, lu, vt))
    json.dump(out, open(ROOT / "Tools" / "r116" / "out" / "orientation_hough.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
