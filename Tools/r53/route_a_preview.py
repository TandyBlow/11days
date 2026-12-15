# -*- coding: utf-8 -*-
"""Rejected route A (single global affine to fit fence to 2:1): preview evidence, house squashed 19.4%."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
AX, AY = 626.8552, 1156.1325
CY, TARGET_CY = 793.5, 863.886
BETA = (AY - TARGET_CY) / (AY - CY)


def main():
    im = Image.open(WORK / "ref04_clean_alpha.png").convert("RGBA")
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:4]
    pm = rgb * al
    H, W = al.shape[:2]
    # inverse vertical map y_src = AY + (y_out - AY) / BETA
    ys = np.arange(H, dtype=np.float32)
    ysrc = AY + (ys - AY) / BETA
    valid = (ysrc >= 0) & (ysrc <= H - 1)
    out = np.zeros((H, W, 4), np.float32)
    for c in range(3):
        ch = Image.fromarray(pm[..., c], mode="F")
        # PIL float resize not supported; use numpy interp per column
        pass
    for x in range(W):
        for c in range(3):
            out[:, x, c] = np.interp(ysrc, ys, pm[:, x, c], left=0, right=0)
        out[:, x, 3] = np.interp(ysrc, ys, al[:, x, 0], left=0, right=0)
    out[~valid] = 0
    alo = np.clip(out[..., 3:4], 0, 1)
    rgbo = np.where(alo > 1e-4, out[..., :3] / np.maximum(alo, 1e-4), 0)
    res = (np.dstack([rgbo, alo]) * 255).round().astype(np.uint8)
    wim = Image.fromarray(res, "RGBA")
    wim.save(WORK / "routeA_affine_v1.png")
    bg = Image.new("RGBA", (W, H), (139, 174, 66, 255))
    comp = Image.alpha_composite(bg, wim).convert("RGB")
    d = ImageDraw.Draw(comp)
    d.line([(40.671, TARGET_CY), (AX, AY), (1209.657, TARGET_CY)], fill=(0, 255, 0), width=2)
    comp.save(WORK / "routeA_affine_on_grass.jpg", quality=92)
    orig = Image.open(WORK / "ref04_clean_on_grass.jpg").convert("RGB")
    box = (240, 420, 1060, 1180)
    c1, c2, c3 = orig.crop(box), comp.crop(box), Image.open(WORK / "warp_on_grass.jpg").convert("RGB").crop(box)
    w, h = c1.size
    sheet = Image.new("RGB", (w * 3 + 20, h + 34), (24, 24, 24))
    for i, (c, lab) in enumerate(((c1, "ORIG 31.8deg"), (c2, "ROUTE A affine: fence 26.6deg, house -19.4% height"), (c3, "A+C harmonic warp: house rigid"))):
        sheet.paste(c, (i * (w + 10), 34))
        ImageDraw.Draw(sheet).text((i * (w + 10) + 8, 8), lab, fill=(240, 240, 240))
    sheet.resize((sheet.width // 2, sheet.height // 2), Image.Resampling.LANCZOS).save(WORK / "routeA_compare.jpg", quality=92)
    print("beta", round(BETA, 5), "house height ratio", round(BETA, 4))


if __name__ == "__main__":
    main()
