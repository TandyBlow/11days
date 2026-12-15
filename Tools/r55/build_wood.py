# -*- coding: utf-8 -*-
"""R55 boardwalk: seamless watercolor wood-plank surface for R54/Road shader."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from config import RES, OUT, PREV
from common import make_noise, smoothstep, save_rgba

W, H = 849, 1359


def main():
    OUT.mkdir(parents=True, exist_ok=True); PREV.mkdir(parents=True, exist_ok=True); RES.mkdir(parents=True, exist_ok=True)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    n_big = make_noise(H, W, scales=(24, 60, 140), seed=11)
    n_fine = make_noise(H, W, scales=(2, 5, 11), seed=12)
    # vertical planks (long along grid y); about 10 across the 5-cell tile
    boards = 10
    bx = xx / W * boards
    bi = np.floor(bx).astype(np.int32)
    bf = bx - bi
    rng = np.random.default_rng(5)
    tone = rng.uniform(-1, 1, boards).astype(np.float32)[bi % boards]
    hue = rng.uniform(-1, 1, boards).astype(np.float32)[bi % boards]
    # plank seam gap
    seam = np.clip(np.minimum(bf, 1 - bf) / 0.045, 0, 1)
    seam = smoothstep(seam)
    # grain: warped vertical streaks
    warp = make_noise(H, W, scales=(30, 80), seed=13) * 14.0
    grain = np.sin((xx + warp) * 0.22 + bi * 1.7) * 0.5 + 0.5
    grain = grain * 0.55 + n_fine * 0.45
    # occasional plank ends (cross seams)
    rng2 = np.random.default_rng(9)
    ends = rng2.uniform(0, 1, boards).astype(np.float32)[bi % boards]
    cy = (yy / H + ends) % 0.34
    end_gap = np.clip(np.minimum(cy, 0.34 - cy) / 0.012, 0, 1)
    end_gap = smoothstep(end_gap)
    # base palette warm weathered wood
    base = np.array([176.0, 136.0, 92.0], np.float32)
    dark = np.array([98.0, 72.0, 48.0], np.float32)
    light = np.array([208.0, 172.0, 126.0], np.float32)
    col = base[None, None, :] + (n_big[..., None] - 0.5) * 34.0
    col += tone[..., None] * np.array([16.0, 12.0, 9.0], np.float32)
    col += hue[..., None] * np.array([10.0, 4.0, -4.0], np.float32)
    col += (grain[..., None] - 0.5) * 22.0
    # lighter worn center of each plank, darker edges
    edge_dark = (1.0 - smoothstep(np.clip(np.minimum(bf, 1 - bf) / 0.12, 0, 1))) * 0.35
    col = col * (1.0 - edge_dark[..., None]) + dark[None, None, :] * edge_dark[..., None]
    # seams dark
    gap = np.minimum(seam, end_gap)
    col = col * gap[..., None] + dark[None, None, :] * (1 - gap[..., None]) * 0.72
    # watercolor pigment blooms
    bloom = make_noise(H, W, scales=(40, 90, 180), seed=15)
    col = col * (0.90 + 0.20 * bloom[..., None]) + (bloom[..., None] - 0.5) * 14.0
    col = np.clip(col, 0, 255)
    # slight highlight on plank centers
    hl = smoothstep(np.clip((bf - 0.25) / 0.5, 0, 1)) * (1 - smoothstep(np.clip((bf - 0.55) / 0.45, 0, 1)))
    col = np.clip(col + hl[..., None] * (light[None, None, :] - base[None, None, :]) * 0.12, 0, 255)
    out = np.dstack([col, np.full((H, W), 255, np.float32)]).round().astype(np.uint8)
    Image.fromarray(out[..., :3], "RGB").save(RES / "road_wood.png")
    # preview 2x2 tiled
    small = cv2.resize(out[..., :3], (W // 2, H // 2), interpolation=cv2.INTER_AREA)
    tile = np.tile(small, (2, 2, 1))
    Image.fromarray(tile).save(PREV / "road_wood_preview.jpg", quality=90)
    print("wood", W, H)


if __name__ == "__main__":
    main()
