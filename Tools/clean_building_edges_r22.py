"""Round 22: pull the pale baked rim on buildings toward their local colour.

The generated sprite sheets carry a 1-3 px cream/white edge that reads as a
sticker outline in game. We only repaint thin, light bands near the silhouette,
using the nearest solid interior colour, so plaster walls and water keep their
value.
"""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SPRITES = ROOT / "Assets" / "Sprites"
BACKUP = ROOT / "ArtSource" / "Backup" / "r22_sprites_pre"
BACKUP.mkdir(parents=True, exist_ok=True)

FILES = (
    [f"Shop_{i}.png" for i in range(1, 7)]
    + [f"Resident_0{i}_final.png" for i in range(1, 6)]
    + ["Resident_07_final.png"]
    + [f"Decoration_0{i}.png" for i in range(1, 4)]
    + ["Farmland_00_final.png", "Farmland_02_final.png", "Farmland_03_final.png"]
)


def recolor(im, band, thin, darken, warm_only=False):
    rgb = im[..., :3].astype(np.float32)
    a = im[..., 3] / 255.0
    vis = a > 0.02
    near = (rgb.min(axis=2) > 185) & vis
    if warm_only:
        near &= (rgb[..., 0] - rgb[..., 2] > 10)
    dist = ndimage.distance_transform_edt(vis)
    thick = ndimage.distance_transform_edt(near)
    target = near & (dist <= band) & (thick <= thin)
    solid = (a > 0.9) & ~near
    if target.sum() == 0 or solid.sum() < 10:
        return im, 0
    ind = ndimage.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    src = rgb[ind[0], ind[1]]
    out = rgb.copy()
    out[target] = np.clip(src[target] * darken, 0, 255)
    res = im.copy()
    res[..., :3] = out.astype(np.uint8)
    return res, int(target.sum())


def main():
    total = 0
    for name in FILES:
        p = SPRITES / name
        if not p.exists():
            continue
        im = Image.open(p).convert("RGBA")
        if not (BACKUP / name).exists():
            im.save(BACKUP / name)
        arr = np.asarray(im)
        if name == "Decoration_02.png":
            out, n = recolor(arr, 12, 8, 0.82, warm_only=True)
        else:
            out, n = recolor(arr, 14, 8, 0.62)
        if n:
            Image.fromarray(out, "RGBA").save(p)
        total += n
        print(name, n)
    print("total repainted", total)


if __name__ == "__main__":
    main()
