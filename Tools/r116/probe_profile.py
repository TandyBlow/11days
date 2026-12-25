# -*- coding: utf-8 -*-
"""Ground-plane scanline profiles in uv space to locate wall-base transitions numerically."""
import json, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
CELL = 70.710678
HALF = 35.355339


def find(it):
    for b in ("A", "B", "C", "D"):
        for f in VER["batches"][b]["files"]:
            tag = "%s_%s_o%s" % (b, f["id"], f.get("o", 0))
            if b == "B" and f.get("v"):
                tag += "_" + f["v"]
            if tag == it or f["id"] == it:
                return f
    return None


def sample(im, u, v):
    x = 600.0 + (u - v) * CELL
    y = 1150.0 - (u + v) * HALF
    xi, yi = int(round(x)), int(round(y))
    if 0 <= xi < 1200 and 0 <= yi < 1200:
        return im[yi, xi][:3].astype(int)
    return None


def main():
    it = find(sys.argv[1])
    w, d = it["w"], it["d"]
    im = np.array(Image.open(it["src"]).convert("RGBA"))
    # paving reference palettes: outer border band (center of band) and inner ring
    for u in np.arange(0.6, w - 0.5, 0.5):
        line = []
        for v in np.arange(0.0, d + 0.01, 0.1):
            c = sample(im, u, v)
            line.append("%02x%02x%02x" % tuple(c) if c is not None else "------")
        print("u=%.1f " % u, " ".join(line))
    print()
    for v in np.arange(0.6, d - 0.5, 0.5):
        line = []
        for u in np.arange(0.0, w + 0.01, 0.1):
            c = sample(im, u, v)
            line.append("%02x%02x%02x" % tuple(c) if c is not None else "------")
        print("v=%.1f " % v, " ".join(line))


if __name__ == "__main__":
    main()
