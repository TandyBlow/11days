# -*- coding: utf-8 -*-
"""R43 P3: island/building color + texture reference board for the watercolor assets."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "R43Evidence" / "p3_reference_board.png"
ISLAND = ROOT / "Assets" / "Resources" / "IslandR21" / "island_hand.png"
HUT = ROOT / "Assets" / "Resources" / "R40Npr" / "hut_paint.png"
TOWER = ROOT / "Assets" / "Resources" / "R40Npr" / "tower_paint.png"
BUNGALOW = ROOT / "Assets" / "Resources" / "R40Npr" / "bungalow_paint.png"

SAMPLES = [
    ("grass", ISLAND, (1000, 1000, 300)),
    ("rock / cliff", ISLAND, (1650, 560, 240)),
    ("sand / beach", ISLAND, (620, 1420, 120)),
    ("roof / shingle", HUT, (700, 260, 220)),
    ("roof / tile", BUNGALOW, (700, 400, 180)),
    ("wood / plank", HUT, (380, 560, 160)),
    ("stone / wall", TOWER, (430, 760, 160)),
]


def main():
    cell, gap, label_h = 256, 16, 26
    cols = 3
    rows = (len(SAMPLES) + cols - 1) // cols
    canvas = Image.new("RGB", (cols * (cell + gap) + gap,
                               rows * (cell + gap + label_h) + gap), (26, 26, 28))
    d = ImageDraw.Draw(canvas)
    for i, (name, path, box) in enumerate(SAMPLES):
        img = Image.open(path).convert("RGB")
        x, y, s = box
        crop = img.crop((x, y, x + s, y + s)).resize((cell, cell), Image.LANCZOS)
        px, py = gap + (i % cols) * (cell + gap), gap + (i // cols) * (cell + gap + label_h)
        canvas.paste(crop, (px, py))
        arr = np.asarray(crop, dtype=np.float32).reshape(-1, 3)
        med = np.median(arr, axis=0).astype(int)
        sw = 44
        canvas.paste(Image.new("RGB", (sw, sw), tuple(med)), (px + cell - sw, py + cell - sw))
        d.text((px, py + cell + 6), f"{name}  median #{med[0]:02x}{med[1]:02x}{med[2]:02x}",
               fill=(240, 240, 240))
    OUT.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(OUT)
    print("wrote", OUT, canvas.size)


if __name__ == "__main__":
    main()
