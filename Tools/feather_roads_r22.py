"""Round 22: soften exposed road tile borders so the path melts into the grass."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Resources" / "Ground" / "Road"
BACKUP = ROOT / "ArtSource" / "Backup" / "r22_roads_pre"
BACKUP.mkdir(parents=True, exist_ok=True)


def main():
    for i in range(16):
        p = SRC / f"road_{i:02d}.png"
        im = Image.open(p).convert("RGBA")
        if not (BACKUP / p.name).exists():
            im.save(BACKUP / p.name)
        arr = np.asarray(im, np.float32)
        a = arr[..., 3] / 255.0
        vis = a > 0.02
        dist = ndimage.distance_transform_edt(vis)
        feather = np.clip(dist / 2.6, 0, 1)
        feather = feather * feather * (3 - 2 * feather)
        arr[..., 3] = np.clip(a * feather * 255, 0, 255)
        # mild tone pull toward the painted grass so the slab is not the brightest thing
        rgb = arr[..., :3]
        rgb *= np.array([0.95, 0.94, 0.90], np.float32)
        arr[..., :3] = np.clip(rgb, 0, 255)
        Image.fromarray(arr.astype(np.uint8), "RGBA").save(p)
    print("roads feathered")


if __name__ == "__main__":
    main()
