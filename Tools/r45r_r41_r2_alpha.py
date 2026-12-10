# -*- coding: utf-8 -*-
"""R4.1 r2：为补全后的白底岩石生成 RGBA（alpha=岩石+补全非白区域）。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INP = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r2_inputs")


def main():
    for name in ("rockA", "rockB"):
        iso = cv2.imread(os.path.join(INP, name + "_iso.png"), cv2.IMREAD_UNCHANGED)
        rp = cv2.imread(os.path.join(INP, name + "_iso_repaint.png"))
        band = cv2.imread(os.path.join(INP, name + "_iso_mask.png"), cv2.IMREAD_GRAYSCALE)
        a0 = iso[:, :, 3]
        nonwhite = rp.min(axis=2) < 235
        a = ((a0 > 0) | ((band > 127) & nonwhite)).astype(np.uint8) * 255
        a = cv2.erode(a, np.ones((3, 3), np.uint8), iterations=2)
        b, g, r = cv2.split(rp)
        out = np.dstack([b, g, r, a])
        cv2.imwrite(os.path.join(INP, name + "_iso_rp_rgba.png"), out)
        print(name, "alpha %.3f" % ((a > 127).mean()))


if __name__ == "__main__":
    main()
