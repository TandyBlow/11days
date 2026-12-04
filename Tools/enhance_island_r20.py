"""Round 20 island painter: grass/cliff/beach detail, silhouette untouched."""
from __future__ import annotations

import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "island_final_final.png"
OUT = ROOT / "ArtSource" / "Props" / "gen_r20"
PREVIEW = ROOT / "_simshots"


def smooth_noise(h: int, w: int, scale: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    small = rng.normal(0, 1, (max(2, h // scale + 2), max(2, w // scale + 2))).astype(np.float32)
    img = Image.fromarray(np.uint8(np.clip(small * 32 + 128, 0, 255)), "L").resize((w, h), Image.BICUBIC)
    a = np.asarray(img, dtype=np.float32) / 127.5 - 1.0
    a -= a.mean()
    return a / max(0.001, a.std())


def masks(rgb: np.ndarray):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(2)
    mn = rgb.min(2)
    sat = (mx - mn) / np.maximum(mx, 1.0)
    water = (b > r + 18) & (b > g - 6)
    beach = (r > g + 8) & (g > b + 16) & (r > 160) & (sat > 0.10) & (sat < 0.48) & ~water
    grass = (g > r + 8) & (g > b + 20) & (g > 110) & (r > 60) & ~water
    lbl, n = ndimage.label(grass)
    if n:
        sizes = ndimage.sum(grass, lbl, range(1, n + 1))
        grass = lbl == (int(np.argmax(sizes)) + 1)
    grass = ndimage.binary_fill_holes(grass)
    land = ~water
    lbl, n = ndimage.label(land)
    if n:
        sizes = ndimage.sum(land, lbl, range(1, n + 1))
        land = lbl == (int(np.argmax(sizes)) + 1)
    grass_core = ndimage.binary_erosion(grass, iterations=7)
    grass_soft = np.asarray(Image.fromarray((grass_core * 255).astype(np.uint8), "L").filter(
        ImageFilter.GaussianBlur(3)), dtype=np.float32) / 255.0
    plant = (g > r + 12) & (g > b + 12) & (sat > 0.22)
    rock = land & ~ndimage.binary_dilation(grass_core, iterations=8) & ~beach & ~water & (sat < 0.52) & (mx > 62) & ~plant
    rock = ndimage.binary_opening(rock, iterations=2)
    rock = ndimage.binary_erosion(rock, iterations=4)
    rock_soft = np.asarray(Image.fromarray((rock * 255).astype(np.uint8), "L").filter(
        ImageFilter.GaussianBlur(2)), dtype=np.float32) / 255.0
    beach_core = ndimage.binary_erosion(beach, iterations=3)
    return grass_core, grass_soft, rock, rock_soft, beach_core


def paint():
    src = Image.open(SRC).convert("RGBA")
    rgb = np.asarray(src, dtype=np.float32)[..., :3]
    alpha = np.asarray(src, dtype=np.uint8)[..., 3].copy()
    h, w = rgb.shape[:2]
    grass, grass_soft, rock, rock_soft, beach = masks(rgb)
    out = rgb.copy()

    n1 = smooth_noise(h, w, 220, 11)
    n2 = smooth_noise(h, w, 70, 12)
    n3 = smooth_noise(h, w, 18, 13)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)

    # grass: keep the painted base, add fine tonal grain and a soft light bias
    tone = 1.0 + 0.006 * n3 + 0.003 * n2
    g = rgb * tone[..., None]
    g[..., 0] += 0.8 * n3
    g[..., 1] += 0.5 * n3
    g[..., 2] -= 0.6 * n3
    sun = (1.006 - 0.014 * ((xx / w) * 0.55 + (yy / h) * 0.45))[..., None]
    g *= sun
    out = out * (1 - grass_soft[..., None]) + g * grass_soft[..., None]

    # rock: soften the old vertical striations, then repaint broad stone planes
    rys, rxs = np.nonzero(rock)
    r = rgb.copy()
    if len(rxs) > 32:
        n1p = n1[rock]
        n2p = n2[rock]
        n3p = n3[rock]
        band = np.sin((rxs * 0.005 + rys * 0.011) + n1p * 2.5)
        smooth = np.asarray(Image.fromarray(rgb.astype(np.uint8)).filter(ImageFilter.GaussianBlur(3.4)), np.float32)
        base = smooth[rock] * np.array([1.03, 1.0, 0.955], np.float32)
        base += (6.0 * n1p + 5.0 * n2p + 4.0 * band)[:, None]
        base *= (1.025 - 0.045 * ((rxs / w) * 0.5 + (rys / h) * 0.5))[:, None]
        base *= (1.0 + 0.02 * n3p)[:, None]
        r[rock] = base
    dist = ndimage.distance_transform_edt(~grass)
    moss_n = np.clip(0.5 + 0.5 * n2, 0, 1)
    moss = np.clip(np.exp(-dist / 14.0) * moss_n, 0, 1)
    r = r * (1 - 0.18 * moss[..., None]) + np.array([98, 126, 76], np.float32) * (0.18 * moss[..., None])
    out = out * (1 - rock_soft[..., None]) + r * rock_soft[..., None]

    # beach grain
    bmask = beach.astype(np.float32)
    b = rgb * (1.0 + 0.035 * n2[..., None]) + np.array([3, 1, -2], np.float32)
    out = out * (1 - bmask[..., None]) + b * bmask[..., None]

    # painterly strokes / tufts / flowers on a separate layer
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    rng = random.Random(2020)
    ys, xs = np.nonzero(grass)
    pts = np.stack([xs, ys], 1)
    for _ in range(12000):
        x, y = pts[rng.randrange(len(pts))]
        ang = rng.uniform(-0.55, 0.55)
        ln = rng.uniform(3, 9)
        col = (178, 198, 112, rng.randint(12, 30)) if rng.random() < 0.40 else (98, 128, 62, rng.randint(12, 30))
        d.line([(x, y), (x + math.cos(ang) * ln, y + math.sin(ang) * ln)], fill=col, width=1)
    for _ in range(3000):
        x, y = pts[rng.randrange(len(pts))]
        col = (86, 118, 55, rng.randint(12, 32))
        d.line([(x, y), (x - 1, y - rng.uniform(2, 4))], fill=col, width=1)
        d.line([(x, y), (x + 1, y - rng.uniform(2, 4))], fill=col, width=1)
    for _ in range(260):
        x, y = pts[rng.randrange(len(pts))]
        col = rng.choice([(244, 235, 198), (242, 211, 118), (226, 163, 154), (214, 199, 226)])
        rr = rng.uniform(0.7, 1.5)
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col + (rng.randint(80, 140),))
    # broad rock brushwork then cracks
    rys, rxs = np.nonzero(rock)
    if len(rxs):
        rpts = np.stack([rxs, rys], 1)
        for _ in range(2400):
            x, y = rpts[rng.randrange(len(rpts))]
            ang = rng.uniform(-0.45, 0.45) + (0.25 if rng.random() < 0.5 else -0.25)
            ln = rng.uniform(12, 46)
            col = (196, 188, 172, rng.randint(8, 22)) if rng.random() < 0.4 else (104, 99, 91, rng.randint(8, 20))
            d.line([(x, y), (x + math.cos(ang) * ln, y + math.sin(ang) * ln)], fill=col, width=rng.choice([1, 1, 2]))
        for _ in range(240):
            x, y = rpts[rng.randrange(len(rpts))]
            ang = rng.uniform(-0.9, 0.9) + (0.6 if rng.random() < 0.5 else -0.6)
            ln = rng.uniform(6, 30)
            pts2 = [(x, y)]
            for k in range(4):
                x += math.cos(ang) * ln / 4 + rng.uniform(-1.5, 1.5)
                y += math.sin(ang) * ln / 4 + rng.uniform(-1.0, 1.0)
                pts2.append((x, y))
            d.line(pts2, fill=(70, 62, 55, rng.randint(20, 55)), width=1)
    # limit strokes to their masks
    la = np.asarray(layer, dtype=np.uint8).copy()
    mask = (grass | rock).astype(np.uint8) * 255
    la[..., 3] = (la[..., 3].astype(np.uint16) * mask.astype(np.uint16) // 255).astype(np.uint8)
    layer = Image.fromarray(la, "RGBA")
    base_arr = np.dstack([np.clip(out, 0, 255).astype(np.uint8), alpha])
    out_img = Image.alpha_composite(Image.fromarray(base_arr, "RGBA"), layer)
    out_arr = np.asarray(out_img, dtype=np.uint8)[..., :3]

    # keep only the three masks changed; everything else byte-identical
    change = (grass_soft > 0.01) | (rock_soft > 0.01) | (bmask > 0.01)
    final = rgb.astype(np.uint8).copy()
    final[change] = out_arr[change]
    Image.fromarray(np.dstack([final, alpha]), "RGBA").save(OUT / "island_after.png")

    # previews
    crop = (780, 780, 1980, 1455)
    before = Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA").crop(crop)
    after = Image.fromarray(np.dstack([final, alpha]), "RGBA").crop(crop)
    pair = Image.new("RGB", (1200, 675 * 2 + 8), (24, 24, 24))
    pair.paste(before.convert("RGB"), (0, 0))
    pair.paste(after.convert("RGB"), (0, 683))
    pair.save(PREVIEW / "r20_island_ab_crop.jpg", quality=92)
    full = Image.fromarray(np.dstack([final, alpha]), "RGBA")
    full.resize((1095, 948), Image.LANCZOS).save(PREVIEW / "r20_island_after_full.png")
    # mask proof
    proof = np.zeros((h, w, 3), np.uint8)
    proof[grass] = [60, 210, 80]
    proof[rock] = [220, 80, 70]
    proof[beach] = [235, 210, 80]
    Image.fromarray(proof).resize((1095, 948), Image.LANCZOS).save(PREVIEW / "r20_island_after_masks.png")
    print("saved", OUT / "island_after.png", "changed", float(change.mean()),
          "grass", int(grass.sum()), "rock", int(rock.sum()), "beach", int(beach.sum()))


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    PREVIEW.mkdir(parents=True, exist_ok=True)
    paint()
