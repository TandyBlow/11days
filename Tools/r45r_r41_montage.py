# -*- coding: utf-8 -*-
"""R4.1：岩石样本对照图与旋转视图拼图。"""
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
E = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")


def load(p):
    img = cv2.imread(p)
    assert img is not None, p
    return img


def pad(img, h, bg=205):
    out = np.full((h, img.shape[1], 3), bg, np.uint8)
    y = (h - img.shape[0]) // 2
    out[y:y + img.shape[0]] = img
    return out


def strip(paths):
    imgs = [load(p) for p in paths]
    h = max(i.shape[0] for i in imgs)
    return np.hstack([pad(i, h) for i in imgs])


def main():
    for name, crop in (("rockA", "rockA_topright_3x.png"), ("rockB", "rockB_west_bedding_3x.png")):
        row = strip([os.path.join(E, "crops", crop)] +
                    [os.path.join(E, "%s_%s.png" % (name, v)) for v in ("front", "side", "top")])
        s = 960.0 / row.shape[0]
        row = cv2.resize(row, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
        cv2.imwrite(os.path.join(E, "%s_views.png" % name), row)
        turns = [load(os.path.join(E, "%s_turn%d.png" % (name, k))) for k in range(8)]
        grid = np.vstack([np.hstack(turns[:4]), np.hstack(turns[4:])])
        cv2.imwrite(os.path.join(E, "%s_turns.png" % name), grid)
        print("wrote %s views/turns" % name)


if __name__ == "__main__":
    main()
