"""Round 20: ground the full ending CGs (halo removal, contact shadow, rim, grade)."""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

sys.path.insert(0, str(Path(__file__).resolve().parent))
from inpaint_ending_rough_r20 import POSES, draw_rough

ROOT = Path(__file__).resolve().parent.parent
IN = ROOT / "ArtSource" / "Props" / "gen_r20" / "endings"
ENV = ROOT / "ArtSource" / "Props" / "gen_r19" / "cg"
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "endings" / "final"
PREVIEW = ROOT / "_simshots"
OUT.mkdir(parents=True, exist_ok=True)
W, H = 1344, 768


def pil(mask):
    return Image.fromarray((mask * 255).astype(np.uint8), "L")


def blur(mask, r):
    return np.asarray(pil(mask).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


def adjust(rgb, mul, contrast, sat=1.0, lift=0.0):
    out = rgb * np.array(mul, np.float32)
    out = (out - 128.0) * contrast + 128.0
    lum = out @ np.array([0.299, 0.587, 0.114], np.float32)
    out = lum[..., None] + (out - lum[..., None]) * sat
    out = out + lift * (255.0 - out)
    return np.clip(out, 0, 255)


def shadow_and_rim(rgb, mask, kind):
    h, w = mask.shape
    m = mask > 0.55
    shifted = np.zeros_like(m)
    dy = 12 if kind != "bad" else 4
    shifted[dy:, :] = m[:-dy, :] if dy else m
    sh = blur(shifted, 18) * (1.0 - blur(m, 4))
    sh = np.clip(sh * 0.52, 0, 0.52)
    tone = np.array([0.12, 0.09, 0.12], np.float32) if kind != "true" else np.array([0.10, 0.16, 0.20], np.float32)
    out = rgb * (1 - sh[..., None]) + tone * 255.0 * sh[..., None]

    edge = np.clip(ndimage.binary_dilation(m, iterations=7).astype(np.float32) - m.astype(np.float32), 0, 1)
    edge = blur(edge, 2.4)
    rim = np.array([1.0, 0.80, 0.56], np.float32) if kind != "bad" else np.array([0.55, 0.72, 0.95], np.float32)
    out = out + rim * (edge * (68.0 if kind != "bad" else 46.0))[..., None]
    return np.clip(out, 0, 255)


def finish_character(kind):
    src = Image.open(IN / f"rough_{kind}_v1.png").convert("RGB")
    env = Image.open(ENV / ("env_good2_r20.png" if kind == "good" else "env_true_r20.png")).convert("RGB")
    offset = (220, 0) if kind == "good" else (0, 0)
    pts = {k: (v[0] + offset[0], v[1] + offset[1]) for k, v in POSES[kind].items()}
    raw = np.asarray(draw_rough(pts, kind).getchannel("A"), np.float32) / 255.0 > 0.5
    gen = np.asarray(src, np.float32)
    enva = np.asarray(env, np.float32)
    r, g, b = gen[..., 0], gen[..., 1], gen[..., 2]
    sat = (gen.max(2) - gen.min(2)) / np.maximum(gen.max(2), 1)
    blue = (b > r + 12) & (b > g - 12) & (b > 120) & (sat > 0.10)
    skin = (r > g + 7) & (g > b + 3) & (r > 155) & (sat > 0.10)
    seed = (blue | skin) & ndimage.binary_erosion(raw, iterations=3)
    seed = ndimage.binary_closing(seed, iterations=5)
    seed = ndimage.binary_fill_holes(seed)
    lbl, n = ndimage.label(seed)
    if n:
        sizes = ndimage.sum(seed, lbl, range(1, n + 1))
        seed = lbl == (int(np.argmax(sizes)) + 1)
    m = ndimage.binary_dilation(seed, iterations=5) & ndimage.binary_dilation(raw, iterations=12)
    char = blur(m, 1.6)
    out = enva * (1 - char[..., None]) + gen * char[..., None]
    m = char > 0.45

    soft = blur(m, 2.0)
    graded = adjust(out, (1.03, 1.0, 0.97) if kind == "good" else (1.04, 0.99, 0.96), 1.035, 1.01)
    out = out * (1 - soft[..., None]) + graded * soft[..., None]
    out = shadow_and_rim(out, m, kind)
    return out


def finish_good_portrait():
    env = Image.open(ENV / "env_good2_r20.png").convert("RGBA")
    kira = Image.open(ROOT / "Assets" / "Resources" / "Kira" / "ExprFull_relieved.png").convert("RGBA")
    scale = 540.0 / kira.height
    kira = kira.resize((int(kira.width * scale), 540), Image.LANCZOS)
    a = kira.getchannel("A").filter(ImageFilter.MinFilter(11)).point(lambda v: 255 if v >= 24 else 0)
    a = a.filter(ImageFilter.GaussianBlur(0.7))
    kira.putalpha(a)
    rgb = np.asarray(kira, np.float32)[..., :3]
    rgb = adjust(rgb, (1.055, 1.005, 0.945), 1.035, 1.02)
    rgb = np.clip(rgb + np.array([5, 1, -3], np.float32), 0, 255)
    kira = Image.fromarray(np.dstack([rgb.astype(np.uint8), np.asarray(a)]), "RGBA")
    x = 650 - kira.width // 2
    y = 720 - kira.height

    # soft cast shadow and contact patch behind the feet
    sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    s = a.filter(ImageFilter.GaussianBlur(16))
    sh.paste(Image.new("RGBA", s.size, (30, 18, 12, 118)), (x - 34, y + 20), s)
    d = ImageDraw.Draw(sh)
    d.ellipse([x + 20, y + kira.height - 26, x + kira.width - 12, y + kira.height + 18],
              fill=(26, 16, 12, 120))
    sh = sh.filter(ImageFilter.GaussianBlur(9))
    out = Image.alpha_composite(env, sh)
    out.alpha_composite(kira, (x, y))

    # warm rim on the sun side
    full_a = Image.new("L", (W, H), 0)
    full_a.paste(a, (x, y))
    shifted = Image.new("L", (W, H), 0)
    shifted.paste(a, (x - 4, y + 4))
    ea = np.asarray(full_a, np.float32) - np.asarray(shifted, np.float32)
    edge_arr = np.clip(ea, 0, 255).astype(np.uint8)
    edge_img = Image.fromarray(edge_arr, "L").filter(ImageFilter.GaussianBlur(2.0))
    rim = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rim.paste(Image.new("RGBA", (W, H), (255, 206, 152, 150)), (0, 0), edge_img)
    out = Image.alpha_composite(out, rim)

    arr = np.asarray(out.convert("RGB"), np.float32)
    arr = adjust(arr, (1.025, 1.0, 0.975), 1.035, 1.03)
    return arr


def finish_bad():
    src = Image.open(IN / "ending_bad_v1.png").convert("RGB")
    a = np.asarray(src, np.float32)
    # cool shadows, warm highlights, gentle contrast
    a = adjust(a, (0.96, 1.0, 1.06), 1.05, 0.88, 0.01)
    lum = a @ np.array([0.299, 0.587, 0.114], np.float32)
    warm = np.clip((lum - 105.0) / 120.0, 0, 1)
    a = a + np.array([18, 5, -8], np.float32) * warm[..., None]
    return np.clip(a, 0, 255)


def vignette_and_grain(a, kind):
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2)
    v = np.clip((d - 0.55) / 0.75, 0, 1) ** 1.4
    a = a * (1 - 0.30 * v[..., None])
    rng = np.random.default_rng(2021 if kind != "bad" else 2022)
    a = a + rng.normal(0, 4.0, a.shape)
    return np.clip(a, 0, 255)


def make(kind):
    a = finish_bad() if kind == "bad" else (
        finish_good_portrait() if kind == "good" else finish_character(kind))
    a = vignette_and_grain(a, kind)
    img = Image.fromarray(a.astype(np.uint8), "RGB")
    img = img.resize((1920, 1080), Image.LANCZOS)
    img = img.filter(ImageFilter.UnsharpMask(radius=1.6, percent=55, threshold=2))
    img.save(OUT / f"ending_{kind}_full.png")
    img.save(PREVIEW / f"r20_ending_{kind}_full.png")
    print("saved", OUT / f"ending_{kind}_full.png")


if __name__ == "__main__":
    for kind in ("good", "bad", "true"):
        make(kind)
