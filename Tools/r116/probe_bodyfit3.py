# -*- coding: utf-8 -*-
"""Body ground-contact fit v3: per-column tall mask -> bottom contour."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "bodyfit3"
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


def analyze(it, tag, min_col_extent=120, min_comp_h=140):
    a = np.array(Image.open(it["src"]).convert("RGBA"))
    rgb = a[:, :, :3]; alpha = a[:, :, 3]; opaque = alpha >= 128
    med = cv2.medianBlur(rgb, 9)
    diff = np.abs(rgb.astype(np.float32) - med.astype(np.float32)).mean(axis=2)
    tex = cv2.blur(diff, (11, 11))
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    pave_like = opaque & (tex < 13.0) & (hsv[:, :, 2] > 135)
    body = opaque & ~pave_like
    b = cv2.morphologyEx(body.astype(np.uint8) * 255, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats((b > 0).astype(np.uint8), 8)
    keep = np.zeros((1200, 1200), bool)
    for i in range(1, n):
        x, y, w, h, area = [int(v) for v in stats[i]]
        if area >= 300 and h >= min_comp_h:
            keep |= lab == i
    pts = []
    for x in range(1200):
        col = np.where(keep[:, x])[0]
        if len(col) and (col.max() - col.min()) >= min_col_extent:
            pts.append((x, int(col.max())))
    pts = np.array(pts, dtype=np.float32)
    res = {"logical": [it["w"], it["d"]]}
    if len(pts) > 10:
        # drop isolated columns: keep the longest contiguous x-run of tall columns
        xs = pts[:, 0].astype(int)
        runs = []; s = xs[0]; p = xs[0]
        for x in xs[1:]:
            if x - p > 6:
                runs.append((s, p)); s = x
            p = x
        runs.append((s, p))
        s, e = max(runs, key=lambda r: r[1] - r[0])
        pts = pts[(pts[:, 0] >= s) & (pts[:, 0] <= e)]
        uv = np.array([px_to_uv(x, y) for x, y in pts])
        res["u_min"] = round(float(np.percentile(uv[:, 0], 2)), 3)
        res["u_max"] = round(float(np.percentile(uv[:, 0], 98)), 3)
        res["v_min"] = round(float(np.percentile(uv[:, 1], 2)), 3)
        res["v_max"] = round(float(np.percentile(uv[:, 1], 98)), 3)
        res["rect"] = [res["u_min"], res["v_min"], res["u_max"], res["v_max"]]
        res["xrun"] = [int(s), int(e)]
    vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    ov = cv2.addWeighted(vis, 0.55, np.full_like(vis, 255), 0.45, 0)
    ov[keep] = (0.55 * vis[keep] + 0.45 * np.array([0, 0, 230])).astype(np.uint8)
    for x, y in pts[::3]:
        cv2.circle(ov, (int(x), int(y)), 2, (255, 255, 0), -1)
    if res.get("rect"):
        e = res["rect"]
        corners = [(e[0], e[1]), (e[2], e[1]), (e[2], e[3]), (e[0], e[3])]
        for i in range(4):
            p0 = uv_to_px(*corners[i]); p1 = uv_to_px(*corners[(i + 1) % 4])
            cv2.line(ov, (int(p0[0]), int(p0[1])), (int(p1[0]), int(p1[1])), (255, 0, 255), 2, cv2.LINE_AA)
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 88])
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
        print(tag, analyze(it, tag))


if __name__ == "__main__":
    main()
