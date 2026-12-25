# -*- coding: utf-8 -*-
"""Fit body ground-contact bounds from texture mask bottom contour."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "bodyfit"
OUT.mkdir(parents=True, exist_ok=True)


def px_to_uv(x, y):
    return (((x - 600.0) / 70.710678 + (1150.0 - y) / 35.355339) / 2.0,
            ((1150.0 - y) / 35.355339 - (x - 600.0) / 70.710678) / 2.0)


def uv_to_px(u, v):
    return 600.0 + (u - v) * 70.710678, 1150.0 - (u + v) * 35.355339


def entries():
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            yield b, it


def analyze(it, tag):
    a = np.array(Image.open(it["src"]).convert("RGBA"))
    rgb = a[:, :, :3]
    alpha = a[:, :, 3]
    opaque = alpha >= 128
    med = cv2.medianBlur(rgb, 9)
    diff = np.abs(rgb.astype(np.float32) - med.astype(np.float32)).mean(axis=2)
    tex = cv2.blur(diff, (11, 11))
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    pave_like = opaque & (tex < 13.0) & (hsv[:, :, 2] > 135)
    body = opaque & ~pave_like
    b = cv2.morphologyEx(body.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats((b > 0).astype(np.uint8), 8)
    keep = np.zeros((1200, 1200), bool)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 800:
            keep |= lab == i
    body2 = keep
    # bottom boundary points per x column
    pts = []
    for x in range(1200):
        col = np.where(body2[:, x])[0]
        if len(col):
            pts.append((x, int(col.max())))
    if not pts:
        return None
    pts = np.array(pts, dtype=np.float32)
    uv = np.array([px_to_uv(x, y) for x, y in pts])
    # keep ground-ish points: below 35% of opaque height from bottom
    ys = np.where(opaque)[0]
    ymax = ys.max(); ymin = ys.min()
    sel = pts[:, 1] > (ymax - (ymax - ymin) * 0.45)
    # remove outliers by alpha edge proximity? just compute robust percentile bounds
    u = uv[sel, 0]; v = uv[sel, 1]
    res = {}
    for q in (1, 3, 5):
        res["u%02d" % q] = float(np.percentile(u, q)); res["v%02d" % q] = float(np.percentile(v, q))
    for q in (95, 97, 99):
        res["u%02d" % q] = float(np.percentile(u, q)); res["v%02d" % q] = float(np.percentile(v, q))
    # median u of points near lower-left envelope: u < p10; and v < p10
    vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    ov = cv2.addWeighted(vis, 0.55, np.full_like(vis, 255), 0.45, 0)
    ov[body2] = (0.6 * vis[body2] + 0.4 * np.array([0, 0, 230])).astype(np.uint8)
    for x, y in pts[::4]:
        cv2.circle(ov, (int(x), int(y)), 1, (255, 0, 0), -1)
    # draw percentile rect
    rect = [res["u05"], res["v05"], res["u95"], res["v95"]]
    corners = [(rect[0], rect[1]), (rect[2], rect[1]), (rect[2], rect[3]), (rect[0], rect[3])]
    for i in range(4):
        p0 = uv_to_px(*corners[i]); p1 = uv_to_px(*corners[(i + 1) % 4])
        cv2.line(ov, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), (0, 255, 255), 2, cv2.LINE_AA)
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 88])
    res["rect_5_95"] = [round(x, 2) for x in rect]
    res["logical"] = [it["w"], it["d"]]
    return res


def main():
    tags = sys.argv[1:]
    for b, it in entries():
        tag = "%s_%s" % (b, it["id"])
        if b == "B" and (it.get("v") or ""):
            tag += "_" + it["v"]
        tag += "_o%s" % (it.get("o") if it.get("o") not in (None, "") else 0)
        if tags and not any(t in tag for t in tags):
            continue
        r = analyze(it, tag)
        print(tag, r)


if __name__ == "__main__":
    main()
