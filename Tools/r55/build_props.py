# -*- coding: utf-8 -*-
"""R55 bench 2x1 + street lamp 1x1 cutouts, packed on the 1200 sprite canvas."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from config import SRC, SRC_FILES, OUT, PREV, SPR, FXDIR
from common import clean_source_alpha, pack_canvas, save_rgba, preview_on, contact_sheet, tight_bbox

# source components on 1254 sheet: bench left, lamp right
SRC_BOXES = {
    "bench": (40, 250, 910, 1170),
    "lamp": (920, 10, 1230, 1200),
}


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True); SPR.mkdir(parents=True, exist_ok=True)
    im = np.asarray(Image.open(SRC / SRC_FILES["props"]).convert("RGBA"))
    cuts = {}
    for key, (x0, y0, x1, y1) in SRC_BOXES.items():
        sub = im[y0:y1, x0:x1].copy()
        sub = clean_source_alpha(sub, core_thresh=245, min_area=64)
        cuts[key] = sub
        save_rgba(OUT / f"prop_{key}_cut.png", sub)

    meta = {}
    # bench: 2x1 footprint, anchor bottom center
    bench = cuts["bench"]
    bx0, by0, bx1, by1 = tight_bbox(bench, 16)
    bench_anchor = ((bx0 + bx1) / 2.0, by1)
    bench_packed, bi = pack_canvas(bench, bench_anchor, target_w=286)
    save_rgba(SPR / "r55_bench_2x1.png", bench_packed)
    meta["bench"] = dict(tag="r55_bench_2x1", width=2, height=1, source_size=[bench.shape[1], bench.shape[0]], **bi)

    # lamp: 1x1, anchor bottom center, target height 520 px
    lamp = cuts["lamp"]
    lx0, ly0, lx1, ly1 = tight_bbox(lamp, 16)
    lamp_anchor = ((lx0 + lx1) / 2.0, ly1)
    lamp_packed, li = pack_canvas(lamp, lamp_anchor, target_h=520)
    save_rgba(SPR / "r55_lamp_1x1.png", lamp_packed)
    meta["lamp"] = dict(tag="r55_lamp_1x1", width=1, height=1, source_size=[lamp.shape[1], lamp.shape[0]], **li)
    # lantern head emissive: 只点亮暖色玻璃面，保留窗框暗线
    ys = np.arange(lamp_packed.shape[0], dtype=np.float32)
    head = np.clip((802.0 - ys) / 14.0, 0.0, 1.0)
    rgb = lamp_packed[..., :3].astype(np.float32) / 255.0
    a = lamp_packed[..., 3].astype(np.float32) / 255.0
    bright = rgb.mean(axis=2)
    warm = rgb[..., 0] - rgb[..., 2]
    pane = np.clip((bright - 0.45) / 0.38, 0.0, 1.0) * np.clip((warm - 0.02) / 0.10, 0.0, 1.0)
    pane = np.clip(0.12 + 0.88 * pane, 0.0, 1.0)
    em = np.zeros_like(lamp_packed)
    em[..., 0] = 255; em[..., 1] = 228; em[..., 2] = 178
    em[..., 3] = (a * head[:, None] * pane * 255.0).round().astype(np.uint8)
    FXDIR.mkdir(parents=True, exist_ok=True)
    save_rgba(FXDIR / "lamp_emissive.png", em)
    meta["lamp"]["emissive_bbox"] = list(tight_bbox(em, 8))
    (OUT / "props_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")

    tiles, labels = [], []
    for key, cut in cuts.items():
        for bgc, bname in [((24, 28, 34), "dark"), ((244, 240, 228), "light")]:
            tiles.append(preview_on(bgc, cut, size=(420, 420)))
            labels.append(f"{key}_{bname}")
    for tag in ["r55_bench_2x1", "r55_lamp_1x1"]:
        arr = np.asarray(Image.open(SPR / f"{tag}.png").convert("RGBA"))
        tiles.append(preview_on((118, 156, 76), arr, size=(420, 420), crop=(150, 500, 1050, 1200)))
        labels.append(tag)
    contact_sheet(tiles, 3, 420, 420, PREV / "props_sheet.jpg", labels)
    print(meta)


if __name__ == "__main__":
    main()
