# -*- coding: utf-8 -*-
"""Check whether paving is a shared texture template across sprites (uv-aligned)."""
import json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
CELL = 70.710678
HALF = 35.355339


def sample(im, u, v):
    x = int(round(600.0 + (u - v) * CELL)); y = int(round(1150.0 - (u + v) * HALF))
    if 0 <= x < 1200 and 0 <= y < 1200:
        return im[y, x][:3].astype(int)
    return None


pts = [(0.15, 0.15), (0.15, 0.3), (0.3, 0.15), (0.45, 0.15), (0.15, 0.45), (0.65, 0.3), (0.3, 0.65), (0.8, 0.2), (0.2, 0.8)]
for b in ("A", "B", "D"):
    for f in VER["batches"][b]["files"][:8]:
        if f["id"] in ("r56_fish_shop",) and f.get("v"):
            continue
        im = np.array(Image.open(f["src"]).convert("RGBA"))
        row = []
        for u, v in pts:
            c = sample(im, u, v)
            row.append("%02x%02x%02x" % tuple(c) if c is not None else "------")
        print("%-28s %s" % (f["file"][:28], " ".join(row)))
