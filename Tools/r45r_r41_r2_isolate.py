# -*- coding: utf-8 -*-
"""R4.1 r2：生成白底独立岩石输入与补全掩码（去绿边、去周围语境）。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INP = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "r2_inputs")


def main():
    for name in ("rockA", "rockB"):
        cut = cv2.imread(os.path.join(INP, name + "_cutout.png"), cv2.IMREAD_UNCHANGED)
        b, g, r, a = cv2.split(cut)
        a = cv2.erode(a, np.ones((3, 3), np.uint8), iterations=3)
        m = a > 127
        canvas = np.full((a.shape[0], a.shape[1], 3), 255, np.uint8)
        canvas[m] = np.dstack([b, g, r])[m]
        rgba = np.dstack([canvas, a])
        p1 = os.path.join(INP, name + "_iso.png")
        cv2.imwrite(p1, rgba)
        mask = cv2.imread(os.path.join(INP, name + "_repaint_mask.png"), cv2.IMREAD_GRAYSCALE)
        mask = cv2.dilate(mask, np.ones((9, 9), np.uint8), iterations=2)
        mask = np.where(m, 0, mask).astype(np.uint8)
        p2 = os.path.join(INP, name + "_iso_mask.png")
        cv2.imwrite(p2, mask)
        print(name, "iso %.3f mask %.3f" % (m.mean(), (mask > 127).mean()))


if __name__ == "__main__":
    main()
