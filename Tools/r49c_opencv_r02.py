# -*- coding: utf-8 -*-
"""R49C method C fallback: OpenCV inpaint on the Resident_02 opening (no GUI editor installed)."""
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
C = ROOT / "ArtSource" / "R49C"
OUT = C / "resident02_opencv"
OUT.mkdir(parents=True, exist_ok=True)

draft = Image.open(ROOT / "Assets/StrataShowcase/Art/R49B/Resident02_2D.png").convert("RGBA")
mask = Image.open(C / "ref" / "mask_open_r02.png").convert("L")
rgb = np.asarray(draft.convert("RGB"))
m = (np.asarray(mask) > 127).astype(np.uint8) * 255

for name, flag in (("telea", cv2.INPAINT_TELEA), ("ns", cv2.INPAINT_NS)):
    out = cv2.inpaint(rgb, m, 7, flag)
    rgba = np.dstack([out, np.asarray(draft)[..., 3]])
    Image.fromarray(rgba).save(OUT / ("r02_cv2_" + name + ".png"))
    print("saved", OUT / ("r02_cv2_" + name + ".png"))
