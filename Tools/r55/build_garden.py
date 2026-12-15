# -*- coding: utf-8 -*-
"""R55 flowerbeds + bushes: strip baked cream cloud via source alpha, pack 2x2 / 1x1."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from scipy import ndimage as ndi
from config import SRC, SRC_FILES, OUT, PREV, SPR
from common import pack_canvas, save_rgba, preview_on, contact_sheet, tight_bbox

CELL = 512
NAMES = [
    ("r55_flowerbed_hydrangea_2x2", "绣球花坛 2×2", 2, 2, 340),
    ("r55_flowerbed_tulip_2x2", "郁金香花坛 2×2", 2, 2, 340),
    ("r55_flowerbed_daisy_2x2", "雏菊花坛 2×2", 2, 2, 350),
    ("r55_bush_a_1x1", "灌木·圆叶 1×1", 1, 1, 225),
    ("r55_bush_b_1x1", "灌木·粉花 1×1", 1, 1, 225),
    ("r55_bush_c_1x1", "灌木·白花 1×1", 1, 1, 215),
]


def cut_cell(cell):
    a = cell[..., 3].astype(np.float32)
    rgb = cell[..., :3].astype(np.float32)
    mask = (a >= 190).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(mask, 8)
    if n > 1:
        areas = stats[1:, cv2.CC_STAT_AREA]
        keep = [i + 1 for i, ar in enumerate(areas) if ar > max(1000, areas.max() * 0.05)]
        mask = np.isin(lab, keep).astype(np.uint8)
    mask = ndi.binary_fill_holes(mask).astype(np.uint8)
    mask = cv2.dilate(mask, np.ones((3, 3), np.uint8), iterations=1)
    dist = cv2.distanceTransform(mask, cv2.DIST_L2, 5)
    alpha = np.clip((a - 160.0) / 85.0, 0, 1)
    alpha = np.where(mask > 0, np.maximum(alpha, np.clip(dist / 1.5, 0, 1)), 0)
    core = a >= 238
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    rgb_fill = rgb[ind[0], ind[1]]
    out_rgb = np.where(core[..., None], rgb, rgb_fill)
    return np.dstack([out_rgb, np.clip(alpha, 0, 1) * 255]).round().astype(np.uint8)


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True); SPR.mkdir(parents=True, exist_ok=True)
    full = np.asarray(Image.open(SRC / SRC_FILES["garden"]).convert("RGBA"))
    meta = []
    cuts = []
    for i, (tag, display, w, h, target_w) in enumerate(NAMES):
        r, c = divmod(i, 3)
        cell = full[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL]
        cut = cut_cell(cell)
        cuts.append(cut)
        save_rgba(OUT / f"garden_cut_{i}.png", cut)
        x0, y0, x1, y1 = tight_bbox(cut, 16)
        bottom_cx = (x0 + x1) / 2.0
        packed, info = pack_canvas(cut, (bottom_cx, y1), target_w=target_w)
        save_rgba(SPR / f"{tag}.png", packed)
        meta.append(dict(tag=tag, display=display, cell=[c, r], width=w, height=h,
                         target_w=target_w, **info))
        print(tag, info)
    (OUT / "garden_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")

    tiles, labels = [], []
    for bgc, bname in [((24, 28, 34), "dark"), ((244, 240, 228), "light"), ((118, 156, 76), "grass")]:
        for i, cut in enumerate(cuts):
            tiles.append(preview_on(bgc, cut, size=(256, 256), crop=(20, 20, 492, 492)))
            labels.append(f"{NAMES[i][0].split('_')[1]}_{bname}")
    contact_sheet(tiles, 6, 256, 256, PREV / "garden_cut_sheet.jpg", labels)

    tiles, labels = [], []
    for tag, *_ in NAMES:
        arr = np.asarray(Image.open(SPR / f"{tag}.png").convert("RGBA"))
        for bgc, bname in [((24, 28, 34), "d"), ((236, 232, 220), "l")]:
            tiles.append(preview_on(bgc, arr, size=(300, 300), crop=(150, 650, 1050, 1200)))
            labels.append(f"{tag.split('_')[2]}_{bname}")
    contact_sheet(tiles, 4, 300, 300, PREV / "garden_sprites_sheet.jpg", labels)


if __name__ == "__main__":
    main()
