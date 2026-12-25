# -*- coding: utf-8 -*-
"""Probe texture-based body segmentation (building body vs flat paving)."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "tex"
OUT.mkdir(parents=True, exist_ok=True)


def entries():
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            yield b, it


def analyze(it, tag, thr=13.0):
    a = np.array(Image.open(it["src"]).convert("RGBA"))
    rgb = a[:, :, :3]
    alpha = a[:, :, 3]
    opaque = alpha >= 128
    med = cv2.medianBlur(rgb, 9)
    diff = np.abs(rgb.astype(np.float32) - med.astype(np.float32)).mean(axis=2)
    # local average of diff
    tex = cv2.blur(diff, (11, 11))
    # saturation
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    sat = hsv[:, :, 1].astype(np.float32)
    # bright & flat => paving
    pave_like = opaque & (tex < thr) & (hsv[:, :, 2] > 135)
    body = opaque & ~pave_like
    # clean
    b = body.astype(np.uint8) * 255
    b = cv2.morphologyEx(b, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    body2 = b > 0
    # keep components > 400 px
    n, lab, stats, _ = cv2.connectedComponentsWithStats(body2.astype(np.uint8), 8)
    keep = np.zeros_like(body2)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 400:
            keep |= lab == i
    body2 = keep
    vis = cv2.cvtColor(rgb, cv2.COLOR_RGB2BGR)
    ov = vis.copy()
    ov[pave_like] = (0.5 * ov[pave_like] + 0.5 * np.array([0, 200, 0])).astype(np.uint8)
    ov[body2] = (0.4 * ov[body2] + 0.6 * np.array([0, 0, 230])).astype(np.uint8)
    # bottom boundary of body2
    for x in range(0, 1200, 2):
        col = np.where(body2[:, x])[0]
        if len(col):
            cv2.circle(ov, (x, int(col.max())), 1, (255, 255, 0), -1)
    cv2.imwrite(str(OUT / (tag + ".jpg")), ov, [cv2.IMWRITE_JPEG_QUALITY, 88])
    return int(body2.sum())


def main():
    tags = sys.argv[1:]
    for b, it in entries():
        tag = "%s_%s" % (b, it["id"])
        if b == "B" and (it.get("v") or ""):
            tag += "_" + it["v"]
        tag += "_o%s" % (it.get("o") if it.get("o") not in (None, "") else 0)
        if tags and not any(t in tag for t in tags):
            continue
        analyze(it, tag)


if __name__ == "__main__":
    main()
