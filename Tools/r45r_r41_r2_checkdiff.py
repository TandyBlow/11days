# -*- coding: utf-8 -*-
"""Check repaint locality: diff inside vs outside the mask, save a diff viz."""
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(BASE, "r2_inputs")
WORK = os.path.join(OUT, "_work")


def main():
    for name in ("rockA", "rockB"):
        src = Image.open(os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1",
                                      "crops", "rockA_topright_3x.png" if name == "rockA" else "rockB_west_bedding_3x.png")).convert("RGB")
        rep = Image.open(os.path.join(OUT, name + "_repaint.png")).convert("RGB")
        msk = np.asarray(Image.open(os.path.join(OUT, name + "_repaint_mask.png")).convert("L")) > 127
        a = np.asarray(src, np.float32)
        b = np.asarray(rep, np.float32)
        d = np.abs(a - b).mean(axis=2)
        din = float(d[msk].mean()) if msk.any() else 0.0
        dout = float(d[~msk].mean())
        print("%s: mask %.1f%% | mean|diff| inside %.1f outside %.1f (0-255)" % (
            name, 100.0 * msk.mean(), din, dout))
        viz = np.stack([np.clip(d * 3, 0, 255)] * 3, axis=2).astype(np.uint8)
        Image.fromarray(viz).save(os.path.join(WORK, name + "_repaint_diff.png"))


if __name__ == "__main__":
    main()
