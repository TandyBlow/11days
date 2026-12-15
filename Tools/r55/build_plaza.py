# -*- coding: utf-8 -*-
"""R55 circular plaza paving: top-down art -> 2:1 isometric ground ellipse, several sizes."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from config import SRC, SRC_FILES, OUT, PREV, PLAZA, FXDIR
from common import save_rgba, preview_on, make_noise, smoothstep, decontaminate

RAW_SIZES = [16, 20, 22, 24]
SELECTED = 20


def make_plaza(src, cells):
    x0, y0, x1, y1 = 0, 0, src.shape[1], src.shape[0]
    a = src[..., 3] > 16
    ys, xs = np.where(a)
    x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    crop = src[y0:y1, x0:x1].astype(np.float32)
    tw, th = cells * 100, cells * 50
    rgb = crop[..., :3] / 255.0
    al = crop[..., 3] / 255.0
    pm = cv2.resize(rgb * al[..., None], (tw, th), interpolation=cv2.INTER_CUBIC)
    am = cv2.resize(al, (tw, th), interpolation=cv2.INTER_CUBIC)
    am = np.clip(am, 0, 1)
    # organic watercolor edge: slight radius wobble + feather last 2%
    yy, xx = np.mgrid[0:th, 0:tw].astype(np.float32)
    nx = (xx + 0.5 - tw / 2) / (tw / 2)
    ny = (yy + 0.5 - th / 2) / (th / 2)
    r = np.sqrt(nx * nx + ny * ny)
    noise = make_noise(th, tw, scales=(12, 28, 60), seed=cells)
    edge = (1.0 - r) * min(tw, th) * 0.5
    am = am * np.clip((edge - (noise - 0.5) * 2.0) / 3.0, 0, 1)
    rgbo = np.where(am[..., None] > 1e-4, pm / np.maximum(am[..., None], 1e-4), 0)
    out = np.dstack([np.clip(rgbo, 0, 1), am]) * 255.0
    return out.round().astype(np.uint8)


def make_shadow(w=512, h=256):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx + 0.5 - w / 2) / (w / 2)
    ny = (yy + 0.5 - h / 2) / (h / 2)
    r = np.sqrt(nx * nx + ny * ny)
    n = make_noise(h, w, scales=(8, 18, 36), seed=77)
    a = (1 - smoothstep(np.clip((r - 0.88 + (n - 0.5) * 0.05) / 0.12, 0, 1))) * 0.75
    out = np.zeros((h, w, 4), dtype=np.float32)
    out[..., 0] = 44
    out[..., 1] = 52
    out[..., 2] = 38
    out[..., 3] = np.clip(a, 0, 1) * 255
    return out.astype(np.uint8)


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True); PLAZA.mkdir(parents=True, exist_ok=True); FXDIR.mkdir(parents=True, exist_ok=True)
    src = np.asarray(Image.open(SRC / SRC_FILES["plaza"]).convert("RGBA"))
    # top-down alpha cleanup
    a = src.astype(np.float32)
    core = a[..., 3] >= 245
    a[..., :3] = decontaminate(a[..., :3], core)
    src = a.round().astype(np.uint8)
    save_rgba(OUT / "plaza_topdown_clean.png", src)
    metas = {}
    for cells in RAW_SIZES:
        pl = make_plaza(src, cells)
        save_rgba(PLAZA / f"r55_plaza_{cells}.png", pl)
        metas[str(cells)] = dict(cells=cells, size=[int(pl.shape[1]), int(pl.shape[0])], radius_world=cells * 0.1)
        print("plaza", cells, pl.shape)
    save_rgba(FXDIR / "plaza_shadow.png", make_shadow())
    (OUT / "plaza_meta.json").write_text(json.dumps(metas, ensure_ascii=False, indent=2), encoding="utf-8")
    # preview sheet over grass: sizes 16/20/24 scaled same px/world 500
    tiles, labels = [], []
    for cells in [16, 20, 22, 24]:
        pl = np.asarray(Image.open(PLAZA / f"r55_plaza_{cells}.png").convert("RGBA"))
        tiles.append(preview_on((118, 156, 76), pl, size=(520, 260)))
        labels.append(f"{cells} cells / {cells*0.2:.1f}w")
    sheet = Image.new("RGB", (1040, 520), (20, 22, 24))
    for i, im in enumerate(tiles):
        sheet.paste(im.resize((520, 260), Image.Resampling.LANCZOS), ((i % 2) * 520, (i // 2) * 260))
    sheet.save(PREV / "plaza_sizes_sheet.jpg", quality=92)


if __name__ == "__main__":
    main()
