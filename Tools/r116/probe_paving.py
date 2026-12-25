# -*- coding: utf-8 -*-
"""Probe paving-vs-body segmentation using front-edge paving samples + Lab kmeans."""
import json, math, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "paving"
OUT.mkdir(parents=True, exist_ok=True)


def entries():
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            yield b, it


def analyze(it, tag):
    a = np.array(Image.open(it["src"]).convert("RGBA"))
    rgb = a[:, :, :3]
    alpha = a[:, :, 3]
    opaque = alpha >= 128
    ys, xs = np.where(opaque)
    ymax = ys.max()
    # front edge band: opaque pixels in bottom 16% of the opaque vertical span
    y_lo = ys.min()
    band = opaque & (np.arange(1200)[:, None] > ymax - max(60, (ymax - y_lo) * 0.16))
    lab = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB).astype(np.float32)
    samp = lab[band]
    # kmeans on sample (subsample)
    idx = np.random.RandomState(0).choice(len(samp), min(20000, len(samp)), replace=False)
    crit = (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 30, 0.5)
    K = 5
    _, labels, centers = cv2.kmeans(samp[idx], K, None, crit, 3, cv2.KMEANS_PP_CENTERS)
    # classify all opaque pixels by nearest center
    d = np.full((1200, 1200), 1e9, np.float32)
    for c in centers:
        dc = ((lab - c) ** 2).sum(axis=2)
        d = np.minimum(d, dc)
    pave = opaque & (d < 22 ** 2)
    # clean small noise: open/close
    m = pave.astype(np.uint8) * 255
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    pave2 = m > 0
    body = opaque & ~pave2
    vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    ov = vis.copy()
    ov[pave2] = (0.45 * ov[pave2] + 0.55 * np.array([0, 200, 0])).astype(np.uint8)
    ov[body] = (0.35 * ov[body] + 0.65 * np.array([0, 0, 230])).astype(np.uint8)
    # draw body bottom boundary: lowest body pixel per x
    pts = []
    for x in range(1200):
        col = np.where(body[:, x])[0]
        if len(col):
            y = col.max()
            if y > ymax - 500:
                pts.append((x, int(y)))
    for p in pts[::3]:
        cv2.circle(ov, p, 2, (255, 255, 0), -1)
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 88])
    return dict(centers=[c.tolist() for c in centers], pave_px=int(pave2.sum()), body_px=int(body.sum()))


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
        out[tag] = analyze(it, tag)
    print("done", len(out))


if __name__ == "__main__":
    main()
