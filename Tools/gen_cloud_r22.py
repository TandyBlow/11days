"""Round 22: seamless soft cloud-shadow tile for drifting ground/sea shade."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets" / "Resources" / "Ground" / "Clouds"
PREVIEW = ROOT / "_simshots"


def periodic(n: int, beta: float, seed: int) -> np.ndarray:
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


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    n = 512
    a = periodic(n, 1.8, 101)
    b = periodic(n, 1.2, 202)
    field = 0.68 * a + 0.32 * b
    field = np.asarray(Image.fromarray(
        np.uint8(np.clip((field * 0.5 + 0.5) * 255, 0, 255)), "L").filter(ImageFilter.GaussianBlur(10)), np.float32)
    t = np.clip((field - 150) / 55, 0, 1)
    alpha = (t * t * (3 - 2 * t) * 255).astype(np.uint8)
    rgba = np.zeros((n, n, 4), np.uint8)
    rgba[..., :3] = 255
    rgba[..., 3] = alpha
    img = Image.fromarray(rgba, "RGBA")
    img.save(OUT / "cloud_shadow_r22.png")
    # meta: seamless, no sprite needed, repeat
    import hashlib
    guid = hashlib.md5(b"cloud_shadow_r22.png").hexdigest()
    (OUT / "cloud_shadow_r22.png.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  serializedVersion: 12
  mipmaps:
    enableMipMap: 1
    sRGBTexture: 0
  isReadable: 0
  streamingMipmaps: 0
  grayScaleToAlpha: 0
  textureFormat: 1
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
  spriteMode: 0
  textureType: 0
  textureShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    textureFormat: -1
    textureCompression: 1
    overridden: 0
""", encoding="utf-8")
    sheet = Image.new("RGB", (n * 2, n * 2))
    tile = img.convert("RGB")
    for y in range(2):
        for x in range(2):
            sheet.paste(tile, (x * n, y * n))
    sheet.save(PREVIEW / "r22_cloud_tiling.png")
    print("cloud written")


if __name__ == "__main__":
    main()
