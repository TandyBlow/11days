# -*- coding: utf-8 -*-
"""Ground-region zoom with 0.5-cell grid for manual ground-contact annotation."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "zoom"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678
HALF = 35.355339


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def render(it, size=1120):
    im = Image.open(it["src"]).convert("RGBA")
    arr = np.array(im)
    alpha = arr[:, :, 3]
    w, d = it["w"], it["d"]
    # crop: whole paving diamond + building base region above it
    pts = [uv_to_px(u, v) for u, v in ((-0.15, -0.15), (w + 0.15, -0.15), (w + 0.15, d + 0.15), (-0.15, d + 0.15))]
    x0 = int(max(0, min(p[0] for p in pts) - 30)); x1 = int(min(1200, max(p[0] for p in pts) + 30))
    y0 = int(max(0, min(p[1] for p in pts) - 120))
    ys, xs = np.where(alpha >= 128)
    y1 = int(min(1200, max(p[1] for p in pts) + 25))
    y1 = max(y1, int(ys.max()) + 5)
    bg = Image.new("RGB", (1200, 1200), (250, 250, 250))
    bg.paste(im, (0, 0), im)
    crop = bg.crop((x0, y0, x1, y1))
    cw, ch = crop.size
    sc = size / float(max(cw, ch))
    out = crop.resize((int(cw * sc), int(ch * sc)), Image.LANCZOS)
    canvas = Image.new("RGB", (out.size[0], out.size[1] + 22), (255, 255, 255))
    canvas.paste(out, (0, 22))
    px0, py0 = 0, 22

    def T(x, y):
        return (px0 + (x - x0) * sc, py0 + (y - y0) * sc)

    dr = cv2.cvtColor(np.array(canvas), cv2.COLOR_RGB2BGR)
    for k in np.arange(0, w + 0.001, 0.5):
        p0 = T(*uv_to_px(k, 0)); p1 = T(*uv_to_px(k, d))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])),
                 (230, 40, 40) if major else (255, 175, 175), 2 if major else 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        p0 = T(*uv_to_px(0, k)); p1 = T(*uv_to_px(w, k))
        major = abs(k - round(k)) < 1e-6
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])),
                 (40, 90, 230) if major else (175, 205, 255), 2 if major else 1, cv2.LINE_AA)
    for k in np.arange(0, w + 0.001, 0.5):
        x, y = T(*uv_to_px(k, 0))
        cv2.putText(dr, ("%g" % k), (int(x) - 8, int(y) + 18), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 190), 1, cv2.LINE_AA)
        x, y = T(*uv_to_px(k, d))
        cv2.putText(dr, ("u%g" % k), (int(x) - 8, int(y) - 6), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (0, 0, 190), 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        x, y = T(*uv_to_px(0, k))
        cv2.putText(dr, ("%g" % k), (int(x) - 18, int(y) + 5), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (150, 60, 0), 1, cv2.LINE_AA)
        x, y = T(*uv_to_px(w, k))
        cv2.putText(dr, ("v%g" % k), (int(x) + 4, int(y) + 4), cv2.FONT_HERSHEY_SIMPLEX, 0.42, (150, 60, 0), 1, cv2.LINE_AA)
    # alpha contour
    cnts, _ = cv2.findContours((alpha >= 128).astype(np.uint8) * 255, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    for c in cnts:
        cc = c[:, 0, :].astype(np.float32)
        cc = np.stack([cc[:, 0] - x0, cc[:, 1] - y0], axis=1) * sc + np.array([px0, py0])
        cv2.polylines(dr, [cc.astype(np.int32).reshape(-1, 1, 2)], True, (0, 150, 0), 2, cv2.LINE_AA)
    # target logical diamond corners (dots)
    for (u, v) in ((0, 0), (w, 0), (w, d), (0, d)):
        p = T(*uv_to_px(u, v))
        cv2.circle(dr, (int(p[0]), int(p[1])), 6, (0, 0, 255), -1)
        cv2.putText(dr, "(%d,%d)" % (u, v), (int(p[0]) + 6, int(p[1]) - 6), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (0, 0, 180), 1, cv2.LINE_AA)
    cv2.putText(dr, "%s %s o%s v%s  logical %dx%d" % (it["batch"], it["id"], it.get("o", 0), it.get("v", ""), w, d),
                (6, 17), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 0, 0), 1, cv2.LINE_AA)
    return dr


def main():
    only = sys.argv[1:]
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            tag = "%s_%s_o%s" % (b, it["id"], it.get("o", 0))
            if b == "B" and (it.get("v") or ""):
                tag += "_" + it["v"]
            if only and not any(t in tag for t in only):
                continue
            cv2.imwrite(str(OUT / (tag + ".jpg")), render(it), [cv2.IMWRITE_JPEG_QUALITY, 88])
    print("zoom written", OUT)


if __name__ == "__main__":
    main()
