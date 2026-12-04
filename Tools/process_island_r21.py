"""Cut the repainted island out of its rectangular matte and build matching ocean backdrops."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "ArtSource" / "Props" / "gen_r21"
OUT = ROOT / "Assets" / "Resources" / "IslandR21"
WATER = ROOT / "Assets" / "Resources" / "Ground" / "Water"
PREVIEW = ROOT / "_simshots"


def write_sprite_meta(path: Path, ppu: int = 100, border: int = 0, maxsize: int = 2048):
    import hashlib
    guid = hashlib.md5(path.name.encode()).hexdigest()
    sid = hashlib.md5((path.name + "-sprite").encode()).hexdigest()[:32]
    path.with_suffix(".png.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  streamingMipmaps: 0
  grayScaleToAlpha: 0
  textureFormat: 1
  maxTextureSize: {maxsize}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: {border}, y: {border}, z: {border}, w: {border}}}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {maxsize}
    textureFormat: -1
    textureCompression: 0
    overridden: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {sid}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
""", encoding="utf-8")


def make_ocean(style: str) -> Image.Image:
    n = 2048
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    rng = np.random.default_rng({"hand": 1, "cel": 2, "book": 3}[style])
    small = rng.normal(0, 1, (64, 64)).astype(np.float32)
    n1 = np.asarray(Image.fromarray(np.uint8(np.clip(small * 32 + 128, 0, 255)), "L").resize((n, n), Image.BICUBIC), np.float32) / 127.5 - 1
    small2 = rng.normal(0, 1, (256, 256)).astype(np.float32)
    n2 = np.asarray(Image.fromarray(np.uint8(np.clip(small2 * 32 + 128, 0, 255)), "L").resize((n, n), Image.BICUBIC), np.float32) / 127.5 - 1
    if style == "cel":
        base = np.array([0.35, 0.72, 0.78]); wave = np.sin(xx * 0.018 + n1 * 2.0) * 0.06
    elif style == "book":
        base = np.array([0.58, 0.78, 0.82]); wave = np.sin(xx * 0.012 + n1 * 1.5) * 0.045 + n2 * 0.02
    else:
        base = np.array([0.44, 0.72, 0.72]); wave = np.sin(xx * 0.015 + n1 * 2.5) * 0.07 + n2 * 0.035
    light = np.clip(0.5 + 0.5 * n1, 0, 1)
    arr = np.zeros((n, n, 3), np.float32)
    for c in range(3):
        arr[..., c] = base[c] * 255 * (0.86 + 0.16 * light + wave + 0.05 * n2)
    arr += np.array([10, 18, 20], np.float32) * np.clip(1 - yy / n, 0, 1)[..., None]
    arr = np.clip(arr, 0, 255)
    img = Image.fromarray(arr.astype(np.uint8), "RGB")
    if style == "hand":
        img = img.filter(ImageFilter.GaussianBlur(0.5))
    return img


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    WATER.mkdir(parents=True, exist_ok=True)
    palette = {}
    for style in ("hand", "cel", "book"):
        img = Image.open(SRC / f"island_{style}.png").convert("RGBA")
        rgb = np.asarray(img, dtype=np.float32)[..., :3]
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
        alpha = np.asarray(Image.fromarray(alpha, "L").filter(ImageFilter.GaussianBlur(18)), np.uint8)
        out = np.dstack([rgb.astype(np.uint8), alpha])
        Image.fromarray(out, "RGBA").save(OUT / f"island_{style}.png")
        water_px = rgb[water & (dist < 240)]
        med = np.median(water_px, axis=0) if len(water_px) else np.array([110, 180, 210])
        palette[style] = [int(v) for v in med]
        # preview on the ocean tint
        ocean = make_ocean(style).resize((1095, 1095), Image.LANCZOS)
        canvas = Image.new("RGB", (1095, 948), (90, 180, 190))
        # just show the cutout on neutral blue for review
        cut = Image.fromarray(out, "RGBA").resize((1095, 948), Image.LANCZOS)
        canvas.paste(cut, (0, 0), cut)
        canvas.save(PREVIEW / f"r21_{style}_cutout_preview.png")
        make_ocean(style).save(WATER / f"ocean_{style}.png")
        write_sprite_meta(WATER / f"ocean_{style}.png", ppu=100, maxsize=2048)
        print(style, "sea", palette[style], "alpha cover", float((alpha > 0).mean()))
    (SRC / "palette.json").write_text(json.dumps(palette, indent=2), encoding="utf-8")


if __name__ == "__main__":
    main()
