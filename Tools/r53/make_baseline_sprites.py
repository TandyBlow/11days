# -*- coding: utf-8 -*-
"""Normalize the untouched reference 04 into the 1200x1200 R52 sprite contract for baseline tests."""
from pathlib import Path
import json
import numpy as np
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "_simshots/r53_work/ref04.png"
OUT = ROOT / "Assets/Resources/R53/Sprites"
PREV = ROOT / "_simshots/r53_work/previews"
ANCHOR = (626.8552, 1156.1325)
WIDTH = 1168.9862
CANVAS = 1200
ANCHOR_OUT = (600.0, 1150.0)
PPU = 100.0
EFFECTIVE_PPU = 500.0


def resize_rgba_premultiplied(im, size):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb = a[..., :3]
    al = a[..., 3:4]
    pm = Image.fromarray((rgb * al * 255.0 + 0.5).astype(np.uint8), "RGB")
    am = Image.fromarray((al[..., 0] * 255.0 + 0.5).astype(np.uint8), "L")
    pm = pm.resize(size, Image.Resampling.LANCZOS)
    am = am.resize(size, Image.Resampling.LANCZOS)
    pmf = np.asarray(pm).astype(np.float32)
    alf = np.asarray(am).astype(np.float32) / 255.0
    rgb_out = np.where(alf[..., None] > 1e-4, pmf / np.maximum(alf[..., None], 1e-4), 0.0)
    out = np.dstack([np.clip(rgb_out, 0, 255), alf * 255.0]).round().astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def fit_sprite(im, cells, tag):
    target_w = cells * 0.2 * np.sqrt(2.0) * EFFECTIVE_PPU
    scale = target_w / WIDTH
    w2 = max(1, int(round(im.width * scale)))
    h2 = max(1, int(round(im.height * scale)))
    rs = resize_rgba_premultiplied(im, (w2, h2))
    ox = int(round(ANCHOR_OUT[0] - ANCHOR[0] * scale))
    oy = int(round(ANCHOR_OUT[1] - ANCHOR[1] * scale))
    canvas = Image.new("RGBA", (CANVAS, CANVAS), (0, 0, 0, 0))
    canvas.alpha_composite(rs, (ox, oy))
    name = f"r53_raw04_{cells}x{cells}"
    canvas.save(OUT / (name + ".png"))
    # preview on grass tone
    bg = Image.new("RGBA", (CANVAS, CANVAS), (116, 154, 67, 255))
    Image.alpha_composite(bg, canvas).convert("RGB").crop((0, 250, 1200, 1200)).save(PREV / (name + ".jpg"), quality=90)
    a = np.asarray(canvas)
    al = a[..., 3]
    ys, xs = np.where(al > 8)
    meta = {
        "tag": name, "cells": cells, "target_diamond_px": round(target_w, 3), "scale": round(float(scale), 6),
        "canvas": [CANVAS, CANVAS], "pivot_px": list(ANCHOR_OUT), "bbox_px": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
        "alpha_max": int(al.max()), "alpha_full_ratio": float((al == 255).mean()), "preview": f"previews/{name}.jpg",
    }
    print(meta)
    return meta


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True)
    im = Image.open(SRC).convert("RGBA")
    metas = [fit_sprite(im, c, "raw04") for c in (4, 5, 6, 7, 8)]
    (ROOT / "_simshots/r53_work/baseline/manifest.json").write_text(json.dumps(metas, ensure_ascii=False, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
