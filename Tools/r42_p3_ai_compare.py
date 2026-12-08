# -*- coding: utf-8 -*-
import json
from pathlib import Path

import numpy as np
from PIL import Image

root = Path(r"D:/others/TapTapGameJam/11days_2")
orig = Image.open(root / "Assets/Sprites/Resident_03_final.png").convert("RGBA")
block = Image.open(root / "ArtSource/R42Structures/Resident_03/block.png").convert("RGBA")
ai = Image.open(root / "ArtSource/R42Evidence/P3/ai_r03/c0e8f19c_000.png")
ai_rgba = ai.convert("RGBA")
arr = np.asarray(ai_rgba).astype(np.int16)
bg = np.median(np.concatenate([arr[:8, :8].reshape(-1, 4), arr[:8, -8:].reshape(-1, 4),
                               arr[-8:, :8].reshape(-1, 4), arr[-8:, -8:].reshape(-1, 4)]), axis=0)
dist = np.abs(arr[:, :, :3] - bg[:3]).sum(axis=2)
fg = dist > 90
ba = np.asarray(block)[:, :, 3] > 127
inter = np.logical_and(fg, ba).sum()
union = np.logical_or(fg, ba).sum()
iou = float(inter) / float(union) if union else 0.0

h = 752
def fit(im):
    im = im.convert("RGBA")
    w = int(round(im.width * (h / im.height)))
    return im.resize((w, h), Image.LANCZOS)

panels = [fit(orig), fit(block), fit(ai_rgba)]
gap = 12
sheet = Image.new("RGBA", (sum(p.width for p in panels) + gap * 2, h), (28, 28, 30, 255))
x = 0
for p in panels:
    sheet.alpha_composite(p, (x, 0))
    x += p.width + gap
sheet.convert("RGB").save(root / "ArtSource/R42Evidence/P3/ai_r03/compare.png")

res = {
    "output_mode": ai.mode,
    "output_size": list(ai.size),
    "corner_background_rgb": [int(v) for v in bg[:3]],
    "foreground_pixels": int(fg.sum()),
    "block_alpha_pixels": int(ba.sum()),
    "foreground_vs_block_iou": round(iou, 4),
    "verdict": "rejected",
    "reason": "silhouette follows the plan (IoU 0.981) but the result is a flat two-tone paper cutout: no C9 watercolor texture, no doors/windows/roof tiles, opaque brown background; the plan itself lacks those details",
}
json.dump(res, open(root / "ArtSource/R42Evidence/P3/ai_r03/verdict.json", "w", encoding="utf-8"),
          ensure_ascii=False, indent=2)
print(json.dumps(res, indent=2))
