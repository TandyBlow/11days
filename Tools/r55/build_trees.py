# -*- coding: utf-8 -*-
"""R55 three landscape trees: coastal pine + orange + re-scaled R54 broadleaf."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
from config import SRC, SRC_FILES, OUT, PREV, TREES, ROOT, CANVAS, ANCHOR
from common import clean_source_alpha, pack_canvas, save_rgba, preview_on, contact_sheet, tight_bbox, resize_rgba

R54_TREES = ROOT / "Assets/Resources/R54/TreeSprites"


def scale_canvas_sprite(src, target_h, out_path):
    arr = np.asarray(Image.open(src).convert("RGBA"))
    x0, y0, x1, y1 = tight_bbox(arr, 16)
    h = y1 - y0
    s = target_h / float(h)
    crop = arr[y0:y1, x0:x1]
    nw, nh = max(1, round(crop.shape[1] * s)), max(1, round(crop.shape[0] * s))
    rs = resize_rgba(crop, (nw, nh)).round().astype(np.uint8)
    out = np.zeros((CANVAS, CANVAS, 4), np.uint8)
    # root anchor of R54 sprites: (600, 1150) at canvas
    ox = int(round(600 - (600 - x0) * s))
    oy = int(round(1150 - (1150 - y0) * s))
    xa, ya, xb, yb = max(0, ox), max(0, oy), min(CANVAS, ox + nw), min(CANVAS, oy + nh)
    out[ya:yb, xa:xb] = rs[ya - oy:yb - oy, xa - ox:xb - ox]
    save_rgba(out_path, out)
    return dict(scale=round(float(s), 4), bbox=[xa, ya, xb, yb])


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True); TREES.mkdir(parents=True, exist_ok=True)
    im = np.asarray(Image.open(SRC / SRC_FILES["trees"]).convert("RGBA"))
    meta = []
    cuts = {}
    # left x 30..880 pine, right x 920..1740 orange
    for key, box in [("pine", (20, 20, 900, 870)), ("orange", (920, 20, 1750, 870))]:
        x0, y0, x1, y1 = box
        sub = im[y0:y1, x0:x1].copy()
        sub = clean_source_alpha(sub, core_thresh=240, min_area=64, norm=248.0)
        cuts[key] = sub
        save_rgba(OUT / f"tree_{key}_cut.png", sub)
        bx0, by0, bx1, by1 = tight_bbox(sub, 16)
        # trunk base near bottom center of lowest opaque rows
        rows = sub[by1 - 18:by1, :, 3] > 96
        xs = np.where(rows.any(axis=0))[0]
        root_x = float(xs.mean()) if len(xs) else (bx0 + bx1) / 2.0
        target_h = 560 if key == "pine" else 510
        packed, info = pack_canvas(sub, (root_x, by1), target_h=target_h)
        save_rgba(TREES / f"r55_tree_{key}_2x2.png", packed)
        meta.append(dict(tag=f"r55_tree_{key}_2x2", species=key, cells=2, height_world=target_h / 500.0,
                         root_src=[round(root_x, 1), by1], **info))
        print(key, info)

    # broadleaf 2x2: R54 medium reduced ~30% (750 -> 525 px height)
    for v in range(4):
        info = scale_canvas_sprite(R54_TREES / f"r54_tree_medium_{v}.png", 525, TREES / f"r55_tree_broadleaf_2x2_{v}.png")
        meta.append(dict(tag=f"r55_tree_broadleaf_2x2_{v}", species="broadleaf", cells=2, variant=v, height_world=525 / 500.0, **info))
    # large park broadleaf 3x3 candidate (kept near R54 large)
    for v in range(4):
        info = scale_canvas_sprite(R54_TREES / f"r54_tree_large_{v}.png", 1010, TREES / f"r55_tree_broadleaf_large_3x3_{v}.png")
        meta.append(dict(tag=f"r55_tree_broadleaf_large_3x3_{v}", species="broadleaf_large", cells=3, variant=v, height_world=1010 / 500.0, **info))
    (OUT / "tree_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")

    tiles, labels = [], []
    for key, cut in cuts.items():
        for bgc, bname in [((24, 28, 34), "dark"), ((244, 240, 228), "light")]:
            tiles.append(preview_on(bgc, cut, size=(420, 420)))
            labels.append(f"{key}_{bname}")
    for tag in ["r55_tree_pine_2x2", "r55_tree_orange_2x2", "r55_tree_broadleaf_2x2_0", "r55_tree_broadleaf_large_3x3_0"]:
        arr = np.asarray(Image.open(TREES / f"{tag}.png").convert("RGBA"))
        tiles.append(preview_on((118, 156, 76), arr, size=(420, 420), crop=(0, 120, 1200, 1200)))
        labels.append(tag.replace("r55_tree_", ""))
    contact_sheet(tiles, 4, 420, 420, PREV / "trees_sheet.jpg", labels)


if __name__ == "__main__":
    main()
