# -*- coding: utf-8 -*-
"""R4.1：概念图岩石样本局部裁切（3x，供形体研究）。"""
import os

import cv2

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
OUT = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1", "crops")
os.makedirs(OUT, exist_ok=True)

CROPS = {
    "rockA_topright": (840, 220, 1080, 520),
    "rockB_west_bedding": (180, 350, 440, 720),
}


def main():
    img = cv2.imread(SRC)
    for name, (x0, y0, x1, y1) in CROPS.items():
        c = img[y0:y1, x0:x1]
        c3 = cv2.resize(c, (c.shape[1] * 3, c.shape[0] * 3), interpolation=cv2.INTER_LANCZOS4)
        p = os.path.join(OUT, name + "_3x.png")
        cv2.imwrite(p, c3)
        print("wrote", p, c3.shape[:2])


if __name__ == "__main__":
    main()
