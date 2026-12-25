# -*- coding: utf-8 -*-
"""Render annotation-verification sheets: zoomed iso crop + grid + body rect overlay."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
ANN = json.load(open(ROOT / "Tools" / "r116" / "new_annotations.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "annot"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678; HALF = 35.355339


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def tag_of(b, it):
    if b == "B" and it.get("v"):
        return "%s_%s_%s_o%s" % (b, it["id"], it["v"], it.get("o", 0))
    return "%s_%s_o%s" % (b, it["id"], it.get("o", 0))


def render(it, ann, size=900):
    im = Image.open(it["src"]).convert("RGBA")
    arr = np.array(im)
    alpha = arr[:, :, 3]
    w, d = it["w"], it["d"]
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
        x, y = T(*uv_to_px(k, 0)); cv2.putText(dr, "%g" % k, (int(x) - 8, int(y) + 18), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 190), 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        x, y = T(*uv_to_px(0, k)); cv2.putText(dr, "%g" % k, (int(x) - 18, int(y) + 5), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (150, 60, 0), 1, cv2.LINE_AA)
    u0, v0, u1, v1 = ann
    poly = [T(*uv_to_px(u0, v0)), T(*uv_to_px(u1, v0)), T(*uv_to_px(u1, v1)), T(*uv_to_px(u0, v1))]
    cv2.polylines(dr, [np.array(poly, np.int32).reshape(-1, 1, 2)], True, (255, 0, 255), 4, cv2.LINE_AA)
    for (u, v), col in (((u0, v0), (0, 0, 255)), ((u1, v0), (255, 0, 0)), ((u0, v1), (0, 180, 0))):
        p = T(*uv_to_px(u, v)); cv2.circle(dr, (int(p[0]), int(p[1])), 6, col, -1)
    cv2.putText(dr, "%s %s o%s %s %dx%d  body=[%.2f,%.2f,%.2f,%.2f]" % (it["batch"], it["id"], it.get("o", 0), it.get("v", ""), w, d, u0, v0, u1, v1),
                (6, 17), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    return dr


def main():
    only = sys.argv[1:]
    items = []
    for b in ("A", "B", "C", "D"):
        for it0 in VER["batches"][b]["files"]:
            it = dict(it0); it["batch"] = b
            t = tag_of(b, it)
            if t not in ANN:
                print("MISSING ANN", t); continue
            items.append((t, it))
    if only:
        items = [x for x in items if any(o in x[0] for o in only)]
    tiles = []
    for t, it in items:
        tiles.append(render(it, ANN[t]))
    per = 4
    names = []
    for i in range(0, len(tiles), per):
        group = tiles[i:i + per]
        H = max(g.shape[0] for g in group)
        W = max(g.shape[1] for g in group)
        sheet = np.full((2 * H + 10, 2 * W + 10, 3), 255, np.uint8)
        for j, g in enumerate(group):
            r, c = divmod(j, 2)
            sheet[r * (H + 10): r * (H + 10) + g.shape[0], c * (W + 10): c * (W + 10) + g.shape[1]] = g
        p = OUT / ("sheet_%02d.jpg" % (i // per + 1))
        cv2.imwrite(str(p), sheet, [cv2.IMWRITE_JPEG_QUALITY, 88])
        names.append((p.name, [items[i + j][0] for j in range(len(group))]))
    for n, g in names:
        print(n, g)


if __name__ == "__main__":
    main()
