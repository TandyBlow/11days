"""R43: island HD candidates. Split RGB/alpha, A2 Lanczos+unsharp, compose AI RGB with scaled alpha, install metas."""
from __future__ import annotations

import argparse
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Resources" / "IslandR21" / "island_hand.png"
WORK = ROOT / "ArtSource" / "IslandHd"
DEST = ROOT / "Assets" / "Resources" / "IslandHd"
WORLD_W, WORLD_H = 27.38, 23.70


def load():
    im = Image.open(SRC).convert("RGBA")
    rgb = im.convert("RGB")
    alpha = im.getchannel("A")
    return rgb, alpha


def split():
    WORK.mkdir(parents=True, exist_ok=True)
    rgb, alpha = load()
    rgb.save(WORK / "src_rgb.png")
    alpha.save(WORK / "src_alpha.png")
    print("src", rgb.size, alpha.size)


def target_size(scale: float | None, width: int | None):
    rgb, _ = load()
    if width:
        h = round(width * rgb.height / rgb.width)
        return width, h
    return round(rgb.width * scale), round(rgb.height * scale)


def a2(scale: float | None, width: int | None, tag: str):
    rgb, alpha = load()
    size = target_size(scale, width)
    up = rgb.resize(size, Image.LANCZOS)
    up = up.filter(ImageFilter.UnsharpMask(radius=1, percent=70, threshold=3))
    al = alpha.resize(size, Image.LANCZOS)
    WORK.mkdir(parents=True, exist_ok=True)
    up.save(WORK / f"{tag}_rgb.png")
    al.save(WORK / f"{tag}_alpha.png")
    print(tag, size)


def compose(rgb_path: str, alpha_path: str | None, out: str, width: int | None, scale: float | None):
    rgb = Image.open(rgb_path).convert("RGB")
    if width or scale:
        size = (width, round(width * rgb.height / rgb.width)) if width else (
            round(rgb.width * scale), round(rgb.height * scale))
        rgb = rgb.resize(size, Image.LANCZOS)
    if alpha_path:
        alpha = Image.open(alpha_path).convert("L").resize(rgb.size, Image.LANCZOS)
    else:
        alpha = load()[1].resize(rgb.size, Image.LANCZOS)
    out_path = Path(out)
    if not out_path.is_absolute():
        out_path = WORK / "out" / out
    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.merge("RGBA", (*rgb.split(), alpha)).save(out_path)
    print("composed", out_path, rgb.size)


def write_meta(path: Path, ppu: float, mips: bool, filter_mode: int, fmt: int, maxsize: int, aniso: int = 1):
    guid = hashlib.md5(path.name.encode()).hexdigest()
    sid = hashlib.md5((path.name + "-sprite").encode()).hexdigest()[:32]
    fmt_line = f"    textureFormat: {fmt}\n" if fmt >= 0 else "    textureFormat: -1\n"
    path.with_suffix(".png.meta").write_text(f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: {1 if mips else 0}
    sRGBTexture: 1
  isReadable: 0
  streamingMipmaps: 0
  grayScaleToAlpha: 0
  textureFormat: 1
  maxTextureSize: {maxsize}
  textureSettings:
    serializedVersion: 2
    filterMode: {filter_mode}
    aniso: {aniso}
    mipBias: 0
    wrapU: 1
    wrapV: 1
  nPOTScale: 0
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu:.4f}
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {maxsize}
    textureFormat: {fmt if fmt >= 0 else -1}
    textureCompression: {0 if fmt < 0 else 1}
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


def install(src: str, name: str, ppu: float | None = None, mips: bool = True, filter_mode: int = 2,
            fmt: int = -1, maxsize: int = 8192, aniso: int = 1):
    src_path = Path(src)
    if not src_path.is_absolute():
        src_path = WORK / "out" / src
    DEST.mkdir(parents=True, exist_ok=True)
    im = Image.open(src_path).convert("RGBA")
    if ppu is None:
        ppu = im.width / WORLD_W
    out = DEST / f"{name}.png"
    im.save(out)
    write_meta(out, ppu, mips, filter_mode, fmt, maxsize, aniso)
    print("installed", out, im.size, f"ppu={ppu:.3f}")


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("split")
    p = sub.add_parser("a2")
    p.add_argument("--scale", type=float, default=2.0)
    p.add_argument("--width", type=int)
    p.add_argument("--tag", required=True)
    c = sub.add_parser("compose")
    c.add_argument("--rgb", required=True)
    c.add_argument("--alpha", default=str(WORK / "src_alpha.png"))
    c.add_argument("--out", required=True)
    c.add_argument("--width", type=int)
    c.add_argument("--scale", type=float)
    i = sub.add_parser("install")
    i.add_argument("--src", required=True)
    i.add_argument("--name", required=True)
    i.add_argument("--ppu", type=float)
    i.add_argument("--no-mips", action="store_true")
    i.add_argument("--filter", type=int, default=2)
    i.add_argument("--fmt", type=int, default=-1)
    i.add_argument("--maxsize", type=int, default=8192)
    i.add_argument("--aniso", type=int, default=1)
    a = ap.parse_args()
    if a.cmd == "split":
        split()
    elif a.cmd == "a2":
        a2(a.scale, a.width, a.tag)
    elif a.cmd == "compose":
        compose(a.rgb, a.alpha, a.out, a.width, a.scale)
    elif a.cmd == "install":
        install(a.src, a.name, a.ppu, not a.no_mips, a.filter, a.fmt, a.maxsize, a.aniso)


if __name__ == "__main__":
    main()
