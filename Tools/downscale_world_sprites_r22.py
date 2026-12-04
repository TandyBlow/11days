"""Round 22: downscale world sprites while preserving their world size via PPU.

Uncompressed NPOT sprites dominate the build. Most are displayed far below
their source resolution; halving the pixel count is invisible at gameplay
zoom if spritePixelsToUnits is adjusted by the same ratio.
"""
from pathlib import Path

import re
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SPRITES = ROOT / "Assets" / "Sprites"
WATER = ROOT / "Assets" / "Resources" / "Ground" / "Water"

TARGETS = [
    (SPRITES / "Shinning_01.png", 1440),
    (SPRITES / "Shinning_02.png", 1440),
    (SPRITES / "Shinning_03.png", 1440),
    (SPRITES / "Decoration_02.png", 900),
    (SPRITES / "Decoration_03.png", 900),
    (SPRITES / "Decoration_01.png", 512),
    (SPRITES / "Monster.png", 420),
    (SPRITES / "Ruin.png", 420),
    (WATER / "island_foam_r22.png", 512),
    (WATER / "island_water_shadow_r22.png", 512),
]
TARGETS += [(SPRITES / f"Shop_{i}.png", 512) for i in range(1, 7)]
TARGETS += [(SPRITES / f"Resident_0{i}_final.png", 512) for i in range(1, 6)]
TARGETS += [(SPRITES / "Resident_07_final.png", 512)]
TARGETS += [(SPRITES / "Farmland_00_final.png", 512)]


def main():
    for path, max_dim in TARGETS:
        if not path.exists():
            continue
        meta = path.with_suffix(".png.meta")
        text = meta.read_text(encoding="utf-8")
        m = re.search(r"spritePixelsToUnits: ([\d.]+)", text)
        max_m = re.search(r"^  maxTextureSize: (\d+)", text, re.M)
        if not m:
            print("skip (no ppu)", path.name)
            continue
        ppu = float(m.group(1))
        max_size = int(max_m.group(1)) if max_m else 2048
        im = Image.open(path).convert("RGBA")
        w, h = im.size
        scale = min(1.0, max_size / max(w, h))
        eff_w = w * scale
        if eff_w <= max_dim:
            continue
        new_w = max_dim
        new_h = max(1, round(h * new_w / w))
        eff_h = h * scale
        new_ppu = ppu * new_w / eff_w
        im.resize((new_w, new_h), Image.LANCZOS).save(path)
        text = re.sub(r"spritePixelsToUnits: [\d.]+", f"spritePixelsToUnits: {new_ppu:.4f}", text)
        meta.write_text(text, encoding="utf-8")
        print(f"{path.name}: {w}x{h} -> {new_w}x{new_h}, ppu {ppu} -> {new_ppu:.2f}")


if __name__ == "__main__":
    main()
