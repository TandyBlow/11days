# -*- coding: utf-8 -*-
"""Render each sprite in map-plane (u,v) coordinates: paving becomes axis-aligned rectangle,
wall-foot base lines become horizontal/vertical, so ground contact is directly readable."""
import json, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
OUT = ROOT / "_r116" / "inspect" / "uv"
OUT.mkdir(parents=True, exist_ok=True)
CELL = 70.710678
HALF = 35.355339
PAD = 0.25
SCALE = 150.0


def render(it):
    w, d = it["w"], it["d"]
    im = np.array(Image.open(it["src"]).convert("RGBA")).astype(np.float32)
    W = int(round((w + 2 * PAD) * SCALE)) + 80
    H = int(round((d + 2 * PAD) * SCALE)) + 40
    us = np.linspace(-PAD, w + PAD, W, dtype=np.float32)
    vs = np.linspace(-PAD, d + PAD, H, dtype=np.float32)
    U, V = np.meshgrid(us, vs)
    SX = 600.0 + (U - V) * CELL
    SY = 1150.0 - (U + V) * HALF
    sample = cv2.remap(im, SX, SY, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    a = sample[:, :, 3:4] / 255.0
    rgb = sample[:, :, :3] * a + 255.0 * (1 - a)
    out = rgb.astype(np.uint8)
    # grid
    def X(u): return int(round((u + PAD) * SCALE))
    def Y(v): return int(round((v + PAD) * SCALE)) + 26
    for k in np.arange(0, w + 0.001, 0.5):
        major = abs(k - round(k)) < 1e-6
        cv2.line(out, (X(k), Y(0)), (X(k), Y(d)), (220, 40, 40) if major else (255, 180, 180), 2 if major else 1, cv2.LINE_AA)
        cv2.putText(out, "%g" % k, (X(k) - 8, Y(d) + 16), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (0, 0, 180), 1, cv2.LINE_AA)
    for k in np.arange(0, d + 0.001, 0.5):
        major = abs(k - round(k)) < 1e-6
        cv2.line(out, (X(0), Y(k)), (X(w), Y(k)), (40, 90, 220) if major else (180, 205, 255), 2 if major else 1, cv2.LINE_AA)
        cv2.putText(out, "%g" % k, (X(0) - 30, Y(k) + 5), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (150, 60, 0), 1, cv2.LINE_AA)
    # logical rect
    cv2.rectangle(out, (X(0), Y(0)), (X(w), Y(d)), (0, 120, 0), 1)
    cv2.putText(out, "u ->  %s %s o%s v%s  %dx%d   (v down)" % (it["batch"], it["id"], it.get("o", 0), it.get("v", ""), w, d),
                (4, 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5, (0, 0, 0), 1, cv2.LINE_AA)
    return out


def main():
    only = sys.argv[1:]
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            tag = "%s_%s_o%s" % (b, it["id"], it.get("o", 0))
            if b == "B" and (it.get("v") or ""):
                tag += "_" + it["v"]
            if only and not any(t in tag for t in only):
                continue
            cv2.imwrite(str(OUT / (tag + ".jpg")), cv2.cvtColor(render(it), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 90])
    print("uv views written", OUT)


if __name__ == "__main__":
    main()
