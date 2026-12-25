# -*- coding: utf-8 -*-
"""Generate labeled grid-overlay pages (o0/o1 side by side) for manual ground annotation."""
import json, math, re, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "pages"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678
HALF = 35.355339


def uv_to_px(u, v):
    return 600.0 + (u - v) * CELL, 1150.0 - (u + v) * HALF


def px_to_uv(x, y):
    return (((x - 600.0) / CELL + (1150.0 - y) / HALF) / 2.0,
            ((1150.0 - y) / HALF - (x - 600.0) / CELL) / 2.0)


def parse(files):
    groups = {}
    for it in files:
        o = it.get("o", 0)
        o = 0 if o in (None, "") else int(o)
        v = it.get("v") or "v0"
        key = (it["id"], v)
        groups.setdefault(key, {})[o] = it
    return groups


def render(it, size=760, pad=0.35):
    im = Image.open(it["src"]).convert("RGBA")
    arr = np.array(im)
    alpha = arr[:, :, 3]
    ys, xs = np.where(alpha >= 128)
    w, d = it["w"], it["d"]
    # crop bounds in uv including padding
    u0, u1, v0, v1 = -pad, w + pad, -pad, d + pad
    pts = [uv_to_px(a, b) for a, b in ((u0, v0), (u1, v0), (u1, v1), (u0, v1))]
    x0 = int(max(0, min(p[0] for p in pts) - 8)); x1 = int(min(1200, max(p[0] for p in pts) + 8))
    y0 = int(max(0, min(p[1] for p in pts) - 8)); y1 = int(min(1200, max(p[1] for p in pts) + 40))
    # ensure roof area included
    x0 = min(x0, int(xs.min())); x1 = max(x1, int(xs.max()) + 1)
    y0 = min(y0, int(ys.min())); y1 = max(y1, int(ys.max()) + 1)
    bg = Image.new("RGB", (1200, 1200), (248, 248, 248))
    bg.paste(im, (0, 0), im)
    crop = bg.crop((x0, y0, x1, y1))
    cw, ch = crop.size
    sc = size / float(max(cw, ch))
    out = crop.resize((int(cw * sc), int(ch * sc)), Image.LANCZOS)
    ox, oy = x0, y0
    canvas = Image.new("RGB", (size, size + 26), (255, 255, 255))
    px0 = (size - out.size[0]) // 2
    py0 = 26 + (size - out.size[1]) // 2
    canvas.paste(out, (px0, py0))

    def T(x, y):
        return (px0 + (x - ox) * sc, py0 + (y - oy) * sc)

    dr = cv2.cvtColor(np.array(canvas), cv2.COLOR_RGB2BGR)
    # grid 0.5 cell
    for k in np.arange(0, w + 0.001, 0.5):
        p0 = T(*uv_to_px(k, 0)); p1 = T(*uv_to_px(k, d))
        col = (255, 40, 40) if abs(k - round(k)) < 1e-6 else (255, 170, 170)
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), col, 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        p0 = T(*uv_to_px(0, k)); p1 = T(*uv_to_px(w, k))
        col = (40, 90, 255) if abs(k - round(k)) < 1e-6 else (170, 200, 255)
        cv2.line(dr, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), col, 1, cv2.LINE_AA)
    # labels: u along front-right edge, v along front-left edge
    for k in range(0, w + 1):
        x, y = T(*uv_to_px(k, 0))
        cv2.putText(dr, str(k), (int(x) - 6, int(y) + 16), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (0, 0, 180), 1, cv2.LINE_AA)
    for k in range(0, d + 1):
        x, y = T(*uv_to_px(0, k))
        cv2.putText(dr, str(k), (int(x) - 14, int(y) + 6), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (160, 70, 0), 1, cv2.LINE_AA)
    # target diamond (blue) + logical rect corners
    tpts = [T(*uv_to_px(a, b)) for a, b in ((0, 0), (w, 0), (w, d), (0, d))]
    for i in range(4):
        cv2.line(dr, (int(tpts[i][0]), int(tpts[i][1])), (int(tpts[(i + 1) % 4][0]), int(tpts[(i + 1) % 4][1])),
                 (255, 0, 0), 2, cv2.LINE_AA)
    # alpha contour
    cnts, _ = cv2.findContours((alpha >= 128).astype(np.uint8) * 255, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    for c in cnts:
        cc = c[:, 0, :].astype(np.float32)
        cc = np.stack([cc[:, 0] - ox, cc[:, 1] - oy], axis=1) * sc + np.array([px0, py0])
        cv2.polylines(dr, [cc.astype(np.int32).reshape(-1, 1, 2)], True, (0, 160, 0), 1, cv2.LINE_AA)
    cv2.putText(dr, "%s %s o%s  logical %dx%d" % (it["batch"], it["id"], it.get("o", 0), w, d),
                (6, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (0, 0, 0), 1, cv2.LINE_AA)
    return dr


def main():
    only = sys.argv[1:]
    for b in ("A", "B", "C", "D"):
        groups = parse(VER["batches"][b]["files"])
        for (cid, v), orients in sorted(groups.items()):
            tag = "%s_%s_%s" % (b, cid, v)
            if only and not any(t in tag for t in only):
                continue
            imgs = [render(orients[o]) for o in sorted(orients)]
            if len(imgs) == 1:
                page = imgs[0]
            else:
                page = np.hstack(imgs)
            cv2.imwrite(str(OUT / (tag + ".jpg")), page, [cv2.IMWRITE_JPEG_QUALITY, 88])
    print("pages written to", OUT)


if __name__ == "__main__":
    main()
