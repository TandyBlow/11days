# -*- coding: utf-8 -*-
"""Body ground-contact fit v2: keep tall texture components (buildings), drop low props/garden beds."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "bodyfit2"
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


def analyze(it, tag, min_h=140, debug=True):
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
    b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    n, lab, stats, _ = cv2.connectedComponentsWithStats((b > 0).astype(np.uint8), 8)
    keep = np.zeros((1200, 1200), bool)
    comps = []
    for i in range(1, n):
        x, y, w, h, area = [int(v) for v in stats[i]]
        if area < 300:
            continue
        comps.append((i, x, y, w, h, area))
        if h >= min_h:
            keep |= lab == i
    comps.sort(key=lambda c: -c[5])
    pts = []
    for x in range(1200):
        col = np.where(keep[:, x])[0]
        if len(col):
            pts.append((x, int(col.max())))
    pts = np.array(pts, dtype=np.float32)
    uv = np.array([px_to_uv(x, y) for x, y in pts]) if len(pts) else np.zeros((0, 2))
    res = {"logical": [it["w"], it["d"]], "ncomp": len(comps),
           "comps": [(c[1], c[2], c[3], c[4], c[5]) for c in comps[:6]]}
    if len(uv) > 10:
        # robust bounds
        for name, q in (("u03", 3), ("u97", 97), ("v03", 3), ("v97", 97)):
            arr = uv[:, 0] if name[0] == "u" else uv[:, 1]
            res[name] = round(float(np.percentile(arr, q)), 3)
        res["body_envelope"] = [res["u03"], res["v03"], res["u97"], res["v97"]]
    else:
        res["body_envelope"] = None
    if debug:
        vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
        ov = cv2.addWeighted(vis, 0.55, np.full_like(vis, 255), 0.45, 0)
        ov[keep] = (0.55 * vis[keep] + 0.45 * np.array([0, 0, 230])).astype(np.uint8)
        for c in comps[:12]:
            i, x, y, w, h, area = c
            col = (0, 200, 0) if h >= min_h else (160, 160, 160)
            cv2.rectangle(ov, (x, y), (x + w, y + h), col, 1)
        for x, y in pts[::3]:
            cv2.circle(ov, (int(x), int(y)), 2, (255, 255, 0), -1)
        if res["body_envelope"]:
            e = res["body_envelope"]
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
        r = analyze(it, tag)
        print(tag, r)


if __name__ == "__main__":
    main()
