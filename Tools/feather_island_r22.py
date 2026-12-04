"""Round 22: widen the hand island's outer alpha feather so sea and coast blend."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Resources" / "IslandR21" / "island_hand.png"
BACKUP = ROOT / "ArtSource" / "Backup" / "r22_island_pre"
BACKUP.mkdir(parents=True, exist_ok=True)


def main():
    img = Image.open(SRC).convert("RGBA")
    if not (BACKUP / "island_hand.png").exists():
        img.save(BACKUP / "island_hand.png")
    rgb = np.asarray(img, np.float32)[..., :3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    purple = (b > g + 22) & (b > r + 30) & (b > 150)
    water = (b > r + 15) & ~purple
    land = ~(water | purple)
    lbl, n = ndimage.label(land)
    if n:
        sizes = ndimage.sum(land, lbl, range(1, n + 1))
        land = lbl == (int(np.argmax(sizes)) + 1)
    land = ndimage.binary_fill_holes(land)
    dist = ndimage.distance_transform_edt(~land)
    keep = land | ((dist < 170) & ~purple)
    alpha = (keep * 255).astype(np.uint8)
    alpha = np.asarray(Image.fromarray(alpha, "L").filter(ImageFilter.GaussianBlur(55)), np.uint8)
    out = np.dstack([rgb.astype(np.uint8), alpha])
    Image.fromarray(out, "RGBA").save(SRC)
    print("feathered; alpha>0.02 cover", float((alpha > 5).mean()))


if __name__ == "__main__":
    main()
