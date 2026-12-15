# -*- coding: utf-8 -*-
"""Clean reference 04 alpha halo and edge colour contamination without changing structure."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as ndi

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "_simshots/r53_work/ref04.png"
OUT = ROOT / "_simshots/r53_work"


def clean_alpha(im):
    a = np.asarray(im).astype(np.float32)
    rgb = a[..., :3]
    al = a[..., 3]
    mask = al >= 128.0
    # drop tiny disconnected specks
    lab, n = ndi.label(mask)
    sizes = np.bincount(lab.ravel())
    keep = sizes >= 6
    keep[0] = False
    mask = keep[lab]
    # keep only components within main region? all object pieces
    print("alpha components", n, "kept pixels", int(mask.sum()), "dropped", int((al >= 128).sum() - mask.sum()))
    # clean alpha: remove low-alpha halo, keep anti-aliased transition, normalise opaque interior to 255
    a_clean = np.where(mask, np.clip(al / 250.0, 0.0, 1.0), 0.0)
    # core colours for decontamination
    core = al >= 245.0
    # restrict core to kept mask to avoid stray opaque specks
    core &= mask
    # nearest core index for every pixel
    ind = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    rgb_fill = rgb[ind[0], ind[1]]
    # use clean edge colour everywhere outside core (prevents coloured fringe + safe RGB bleed)
    out_rgb = np.where(core[..., None], rgb, rgb_fill)
    out = np.dstack([np.clip(out_rgb, 0, 255), np.clip(a_clean * 255.0, 0, 255)]).round().astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def main():
    im = Image.open(SRC).convert("RGBA")
    out = clean_alpha(im)
    out.save(OUT / "ref04_clean_alpha.png")
    # preview on grass and checker
    for name, col in [("grass", (139, 174, 66)), ("dark", (38, 42, 36)), ("light", (242, 238, 225))]:
        bg = Image.new("RGBA", out.size, col + (255,))
        Image.alpha_composite(bg, out).convert("RGB").save(OUT / f"ref04_clean_on_{name}.jpg", quality=94)
    # zoom boundary
    for nm, box in [("top", (300, 110, 1050, 470)), ("bottom", (260, 760, 1060, 1180))]:
        Image.open(OUT / "ref04_clean_on_grass.jpg").crop(box).resize(((box[2]-box[0])*2, (box[3]-box[1])*2), Image.Resampling.LANCZOS).save(OUT / f"ref04_clean_zoom_{nm}.jpg", quality=94)
    # stats
    arr = np.asarray(out); al = arr[..., 3]
    print("clean alpha stats: max", int(al.max()), "full ratio", float((al == 255).mean()), "partial", float(((al > 0) & (al < 255)).mean()), "zero", float((al == 0).mean()))
    ys, xs = np.where(al > 8)
    print("bbox", int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max()))


if __name__ == "__main__":
    main()
