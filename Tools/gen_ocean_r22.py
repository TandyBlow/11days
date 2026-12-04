"""Round 22: seamless hand-painted ocean tile + shore foam + island water shadow."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "Resources" / "Ground" / "Water"
ISLAND = ROOT / "Assets" / "Resources" / "IslandR21" / "island_hand.png"
PREVIEW = ROOT / "_simshots"


def periodic_noise(n: int, beta: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    white = rng.normal(0, 1, (n, n)).astype(np.float32)
    spec = np.fft.fft2(white)
    fy = np.fft.fftfreq(n)[:, None]
    fx = np.fft.fftfreq(n)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1e-6
    spec *= 1.0 / (f ** beta)
    out = np.real(np.fft.ifft2(spec)).astype(np.float32)
    out -= out.mean()
    out /= max(1e-6, out.std())
    return out


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def make_ocean(n: int = 1024) -> Image.Image:
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / n
    big = periodic_noise(n, 2.1, 11)
    med = periodic_noise(n, 1.55, 23)
    fine = periodic_noise(n, 1.05, 37)
    warp = 0.5 * med + 0.16 * fine
    # long, mostly horizontal bands: reads as ocean ripples from above
    wave = (
        np.sin(2 * np.pi * (xx * 0.55 + yy * 3.0) + warp * 1.5)
        + 0.6 * np.sin(2 * np.pi * (xx * 1.7 + yy * 6.0) + warp * 2.1 + 1.4)
        + 0.35 * np.sin(2 * np.pi * (xx * 2.8 + yy * 12.0) + warp * 2.8 + 2.6)
    )
    height = 0.5 + 0.15 * wave / 1.95 + 0.07 * big + 0.025 * fine

    deep = np.array([0.33, 0.60, 0.70], np.float32)      # 84,153,178
    mid = np.array([0.48, 0.70, 0.77], np.float32)       # 122,178,196
    light = np.array([0.63, 0.81, 0.83], np.float32)     # 161,207,212
    foam = np.array([0.84, 0.93, 0.92], np.float32)

    h = np.clip(height, 0, 1)
    t = smoothstep(0.30, 0.74, h)
    col = deep * (1 - t[..., None]) + mid * t[..., None]
    t2 = smoothstep(0.70, 0.92, h)
    col = col * (1 - t2[..., None]) + light * t2[..., None]

    # thin crest bands, broken by noise so they look painted rather than sinusoidal
    band = smoothstep(0.60, 0.70, h) * (1 - smoothstep(0.74, 0.85, h))
    crest = band * smoothstep(-0.5, 0.35, med) * 0.9
    col = col * (1 - 0.30 * crest[..., None]) + foam * (0.30 * crest[..., None])

    # sparse foam flecks near the crests, elongated horizontally
    fleck = (fine > 1.35) & (med > 0.3) & (band > 0.25)
    fleck = ndimage.binary_dilation(fleck, structure=np.ones((1, 3), bool))
    col[fleck] = col[fleck] * 0.55 + foam * 0.45

    grain = periodic_noise(n, 1.3, 53)
    col *= (1 + 0.03 * grain[..., None])

    shade = 0.945 + 0.055 * smoothstep(-1.2, 1.2, big)
    col *= shade[..., None]
    img = Image.fromarray(np.clip(col * 255, 0, 255).astype(np.uint8), "RGB")
    return img.filter(ImageFilter.GaussianBlur(0.3))


def write_meta(path: Path, maxsize: int = 1024, mips: int = 1, ppu: int = 100, alpha: int = 0):
    import hashlib
    guid = hashlib.md5(path.name.encode()).hexdigest()
    sid = hashlib.md5((path.name + "-sprite").encode()).hexdigest()[:32]
    path.with_suffix(".png.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: {mips}
    sRGBTexture: 1
  isReadable: 0
  streamingMipmaps: 0
  grayScaleToAlpha: 0
  textureFormat: 1
  maxTextureSize: {maxsize}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  alphaUsage: 1
  alphaIsTransparency: {alpha}
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {maxsize}
    textureFormat: -1
    textureCompression: 1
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
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
""", encoding="utf-8")


def make_foam_and_shadow():
    im = Image.open(ISLAND).convert("RGBA")
    a = np.asarray(im, np.float32)[..., 3] / 255.0
    h, w = a.shape
    vis = a > 0.02
    # a thin broken foam line just outside the painted coastline
    dist_out = ndimage.distance_transform_edt(~vis)
    band = ndimage.binary_dilation(vis, iterations=12) & ~vis
    ring = band
    noise = periodic_noise(512, 1.25, 71)
    noise = np.asarray(Image.fromarray(
        np.uint8(np.clip((noise * 0.5 + 0.5) * 255, 0, 255)), "L").resize((w, h), Image.BICUBIC), np.float32) / 255.0
    foam_alpha = ring * (0.20 + 0.80 * smoothstep(0.45, 0.82, noise))
    foam_alpha *= (1.0 - smoothstep(0.0, 12.0, dist_out))
    foam = np.zeros((h, w, 4), np.uint8)
    foam[..., 0] = 238; foam[..., 1] = 250; foam[..., 2] = 246
    foam[..., 3] = (np.clip(foam_alpha, 0, 1) * 255).astype(np.uint8)
    foam_img = Image.fromarray(foam, "RGBA").resize((w // 2, h // 2), Image.LANCZOS)
    foam_img.save(OUT / "island_foam_r22.png")

    shadow = np.zeros((h, w, 4), np.uint8)
    sh_alpha = ndimage.gaussian_filter(a, 10)
    sh_alpha = np.clip((sh_alpha - 0.15) * 0.65, 0, 0.42)
    shadow[..., 0] = 30; shadow[..., 1] = 66; shadow[..., 2] = 84
    shadow[..., 3] = (sh_alpha * 255).astype(np.uint8)
    shadow_img = Image.fromarray(shadow, "RGBA").resize((w // 2, h // 2), Image.LANCZOS)
    shadow_img.save(OUT / "island_water_shadow_r22.png")
    # preview on the ocean
    ocean = make_ocean(1024).resize((1095, 948), Image.LANCZOS).convert("RGBA")
    fo = foam_img.resize((1095, 948), Image.LANCZOS)
    ocean.alpha_composite(fo)
    cut = im.resize((1095, 948), Image.LANCZOS)
    ocean.alpha_composite(cut)
    ocean.convert("RGB").save(PREVIEW / "r22_ocean_preview.png")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    ocean = make_ocean(1024)
    ocean.save(OUT / "ocean_hand_r22.png")
    # 2x2 tiling check
    tile = ocean.resize((512, 512), Image.LANCZOS)
    sheet = Image.new("RGB", (1024, 1024))
    for y in range(2):
        for x in range(2):
            sheet.paste(tile, (x * 512, y * 512))
    sheet.save(PREVIEW / "r22_ocean_tiling_2x2.png")
    ocean.resize((1024, 1024), Image.LANCZOS).save(PREVIEW / "r22_ocean_tile.png")
    make_foam_and_shadow()
    print("ocean + foam + shadow written")


if __name__ == "__main__":
    main()
