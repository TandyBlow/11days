import os

import numpy as np
from PIL import Image

BASE = os.path.join(
    r"D:\others\TapTapGameJam\11days_2\ArtSource\R45Evidence\R4.1", "r2_inputs"
)
NAMES = [
    "rockA_cutout.png",
    "rockA_cutout_wbg.png",
    "rockA_repaint.png",
    "rockB_cutout.png",
    "rockB_cutout_wbg.png",
    "rockB_repaint.png",
    os.path.join("photos", "rockA_ref_45406670.jpg"),
    os.path.join("photos", "rockB_ref_60349554.jpg"),
]

for name in NAMES:
    im = Image.open(os.path.join(BASE, name))
    arr = np.asarray(im)
    parts = [name, im.mode, "%dx%d" % im.size]
    if im.mode == "RGBA":
        alpha = arr[..., 3]
        rgb = arr[..., :3].astype(np.float32)
        comp = rgb * (alpha[..., None] / 255.0) + 255.0 * (
            1.0 - alpha[..., None] / 255.0
        )
        parts.append(
            "alpha_min=%d max=%d mean=%.1f frac=%0.3f"
            % (alpha.min(), alpha.max(), alpha.mean(), (alpha > 8).mean())
        )
    else:
        comp = arr.astype(np.float32)
    nearwhite = float((comp >= 250.0).all(axis=-1).mean())
    parts.append(
        "nearwhite=%.3f mean=%.1f std=%.1f" % (nearwhite, comp.mean(), comp.std())
    )
    print(" ".join(parts), flush=True)
