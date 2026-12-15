# -*- coding: utf-8 -*-
"""Generate R56 commercial street paving surface (tileable) and building icons."""
import sys, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi
from config import ROOT, PREV, RES, ICONS, SHOPS, SPR

S = 2048  # supersampled tile
TILE_U, TILE_V = 4.0, 4.0  # grid cells per repeat
COLS, ROWS = 6, 12        # stone 0.67 x 0.33 cell


def periodic_noise(size, sigma, seed):
    rng = np.random.default_rng(seed)
    n = rng.standard_normal((size, size)).astype(np.float32)
    n = ndi.gaussian_filter(n, sigma, mode="wrap")
    n = (n - n.mean()) / (n.std() + 1e-6)
    return n


def make_paving():
    rng = np.random.default_rng(5661)
    palette = [
        (146, 150, 146), (166, 155, 138), (200, 188, 163), (170, 136, 116),
        (154, 153, 138), (128, 133, 131), (180, 162, 132), (154, 155, 148),
    ]
    weights = np.array([0.22, 0.20, 0.22, 0.08, 0.09, 0.06, 0.06, 0.07])
    grout = (128, 116, 98)
    img = Image.new("RGB", (S, S), grout)
    d = ImageDraw.Draw(img)
    cw, ch = S / COLS, S / ROWS
    for r in range(ROWS):
        off = 0.5 if (r % 2) else 0.0
        for c in range(-1, COLS + 1):
            x0 = (c + off) * cw
            y0 = r * ch
            # jitter for hand-laid stones (kept below half the grout width)
            jx = rng.uniform(-2.2, 2.2)
            jy = rng.uniform(-1.4, 1.4)
            gap = rng.uniform(3.2, 5.2) * S / 2048.0
            col = palette[int(rng.choice(len(palette), p=weights))]
            tint = rng.uniform(-6, 6)
            col = tuple(int(np.clip(c + tint + rng.uniform(-3, 3), 0, 255)) for c in col)
            box = [x0 + gap + jx, y0 + gap + jy, x0 + cw - gap + jx, y0 + ch - gap + jy]
            rad = rng.uniform(6, 12) * S / 2048.0
            # wrap copies for seamless edges
            for dx in (-S, 0, S):
                for dy in (-S, 0, S):
                    b = [box[0] + dx, box[1] + dy, box[2] + dx, box[3] + dy]
                    if b[2] < -20 or b[0] > S + 20 or b[3] < -20 or b[1] > S + 20:
                        continue
                    d.rounded_rectangle(b, radius=rad, fill=col)
    arr = np.asarray(img).astype(np.float32) / 255.0
    # watercolor pigment mottling (periodic)
    n_low = periodic_noise(S, 38, 11)
    n_mid = periodic_noise(S, 12, 12)
    n_fine = periodic_noise(S, 2.2, 13)
    lum = 1.0 + 0.065 * n_low + 0.045 * n_mid + 0.022 * n_fine
    # slight cool/warm drift across tile
    arr[..., 0] *= lum * (1.0 + 0.025 * periodic_noise(S, 60, 21))
    arr[..., 1] *= lum
    arr[..., 2] *= lum * (1.0 - 0.02 * periodic_noise(S, 60, 22))
    # muted watercolor palette
    grey = arr.mean(axis=2, keepdims=True)
    arr = (grey + (arr - grey) * 0.55) * 1.03
    # paper grain + soft pigment edge
    grain = periodic_noise(S, 0.8, 31) * 0.012
    arr = np.clip(arr + grain[..., None], 0, 1)
    out = Image.fromarray((arr * 255).round().astype(np.uint8), "RGB")
    out = out.filter(ImageFilter.GaussianBlur(0.5))
    out = out.resize((1024, 1024), Image.Resampling.LANCZOS)
    dst = RES / "commercial_paving_surface.png"
    dst.parent.mkdir(parents=True, exist_ok=True)
    out.save(dst)
    # preview tiled 2x2
    tile = out.resize((512, 512), Image.Resampling.LANCZOS)
    pv = Image.new("RGB", (1024, 1024))
    for i in range(2):
        for j in range(2):
            pv.paste(tile, (i * 512, j * 512))
    pv.save(PREV / "commercial_paving_preview.jpg", quality=90)
    print("paving", dst, out.size)


def make_icons():
    ICONS.mkdir(parents=True, exist_ok=True)
    for key, cfg in SHOPS.items():
        im = Image.open(SPR / f"{cfg['tag']}_v0_o0.png").convert("RGBA")
        bb = im.getbbox()
        crop = im.crop(bb)
        side = max(crop.width, crop.height)
        pad = int(side * 0.08)
        canvas = Image.new("RGBA", (side + 2 * pad, side + 2 * pad), (0, 0, 0, 0))
        canvas.alpha_composite(crop, ((canvas.width - crop.width) // 2, (canvas.height - crop.height) // 2))
        icon = canvas.resize((256, 256), Image.Resampling.LANCZOS)
        icon.save(ICONS / f"{cfg['tag']}.png")
    print("icons", len(SHOPS))


if __name__ == "__main__":
    make_paving()
    make_icons()
