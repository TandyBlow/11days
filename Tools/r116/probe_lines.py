# -*- coding: utf-8 -*-
"""Probe line/edge detection on new art for ground-contact and orientation measurement."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "lines"
OUT.mkdir(parents=True, exist_ok=True)
ISO = math.degrees(math.atan(0.5))  # 26.565


def px_to_uv(x, y):
    u = ((x - 600.0) / 70.710678 + (1150.0 - y) / 35.355339) / 2.0
    v = ((1150.0 - y) / 35.355339 - (x - 600.0) / 70.710678) / 2.0
    return u, v


def uv_to_px(u, v):
    return 600.0 + (u - v) * 70.710678, 1150.0 - (u + v) * 35.355339


def entries():
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            yield b, it


def detect(it, tag, ang_tol=4.0, min_len=22):
    im = Image.open(it["src"]).convert("RGBA")
    a = np.array(im)
    alpha = a[:, :, 3]
    rgb = a[:, :, :3]
    gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
    blurred = cv2.GaussianBlur(gray, (3, 3), 0)
    edges = cv2.Canny(blurred, 40, 110)
    edges[alpha < 128] = 0
    lsd = cv2.createLineSegmentDetector(cv2.LSD_REFINE_STD)
    lines = lsd.detect(gray)[0]
    segs = []
    if lines is None:
        return segs
    vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    for ln in lines[:, 0]:
        x1, y1, x2, y2 = [float(v) for v in ln]
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        if L < min_len:
            continue
        ang = math.degrees(math.atan2(dy, dx))
        # normalize to (-90, 90]
        if ang > 90: ang -= 180
        if ang <= -90: ang += 180
        kind = None
        for target, name in ((ISO, "u"), (-ISO, "v")):
            if abs(ang - target) <= ang_tol:
                kind = name
                break
        if kind is None:
            continue
        mx, my = (x1 + x2) / 2, (y1 + y2) / 2
        # alpha check along endpoints
        if not (0 <= int(mx) < 1200 and 0 <= int(my) < 1200 and alpha[int(my), int(mx)] >= 128):
            continue
        u1, v1 = px_to_uv(x1, y1); u2, v2 = px_to_uv(x2, y2)
        if kind == "u":
            # direction +u: constant v
            c = (v1 + v2) / 2
            lo, hi = sorted([u1, u2])
        else:
            c = (u1 + u2) / 2
            lo, hi = sorted([v1, v2])
        segs.append(dict(kind=kind, c=c, lo=lo, hi=hi, length_px=L, ang=ang,
                         p1=[round(x1, 1), round(y1, 1)], p2=[round(x2, 1), round(y2, 1)],
                         err_deg=ang - (ISO if kind == "u" else -ISO)))
        color = (0, 0, 255) if kind == "u" else (255, 80, 0)
        cv2.line(vis, (int(x1), int(y1)), (int(x2), int(y2)), color, 1, cv2.LINE_AA)
    # vertical lines
    vcount = 0
    for ln in lines[:, 0]:
        x1, y1, x2, y2 = [float(v) for v in ln]
        dx, dy = x2 - x1, y2 - y1
        L = math.hypot(dx, dy)
        if L < 30: continue
        ang = math.degrees(math.atan2(dy, dx))
        if ang > 90: ang -= 180
        if ang <= -90: ang += 180
        if abs(abs(ang) - 90) <= 1.5:
            vcount += 1
            cv2.line(vis, (int(x1), int(y1)), (int(x2), int(y2)), (0, 180, 0), 1, cv2.LINE_AA)
    cv2.imwrite(str(OUT / (tag + ".jpg")), vis, [cv2.IMWRITE_JPEG_QUALITY, 88])
    return segs, vcount


def main():
    tags = sys.argv[1:]
    out = {}
    for b, it in entries():
        tag = "%s_%s" % (b, it["id"])
        if b == "B" and (it.get("v") or ""):
            tag += "_" + it["v"]
        tag += "_o%s" % (it.get("o") if it.get("o") not in (None, "") else 0)
        if tags and not any(t in tag for t in tags):
            continue
        segs, vc = detect(it, tag)
        out[tag] = dict(n=len(segs), vertical=vc, segs=segs)
    json.dump(out, open(OUT / "_lines.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for tag, d in out.items():
        print(tag, "segments", d["n"], "vertical", d["vertical"])
        # cluster by kind + intercept (0.15 cell bins)
        for kind in ("u", "v"):
            ss = sorted([s for s in d["segs"] if s["kind"] == kind], key=lambda s: s["c"])
            groups = []
            for s in ss:
                if groups and abs(s["c"] - groups[-1][-1]["c"]) < 0.12:
                    groups[-1].append(s)
                else:
                    groups.append([s])
            for g in groups:
                w = sum(x["length_px"] for x in g)
                if w < 60: continue
                c = sum(x["c"] * x["length_px"] for x in g) / w
                lo = min(x["lo"] for x in g); hi = max(x["hi"] for x in g)
                print("   %s c=%.2f span=[%.2f,%.2f] px=%.0f n=%d" % (kind, c, lo, hi, w, len(g)))


if __name__ == "__main__":
    main()
