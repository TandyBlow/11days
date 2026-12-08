"""R43: compose island HD comparison sheets and sharpness metrics from _simshots/r43 captures."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
SHOTS = ROOT / "_simshots" / "r43"
OUT = ROOT / "ArtSource" / "R43Evidence"
VARIANTS = [
    ("A0", "A0"),
    ("A1_bilin_mip", "A1_bilin_mip"),
    ("A1_bilin_nomip", "A1_bilin_nomip"),
    ("A1_trilin_nomip", "A1_trilin_nomip"),
    ("A2x2", "A2x2"),
    ("A2x2_bc7", "A2x2_bc7"),
    ("A2_8192", "A2_8192"),
    ("A3_x4plus", "A3_x4plus"),
    ("A3_anime6b", "A3_anime6b"),
    ("A4_usdu", "A4_usdu"),
]
ROIS = ["flowers", "cliff", "beach", "trees"]


def sharpness(img: Image.Image):
    g = np.asarray(img.convert("L"), dtype=np.float32)
    lap = np.abs(4 * g[1:-1, 1:-1] - g[:-2, 1:-1] - g[2:, 1:-1] - g[1:-1, :-2] - g[1:-1, 2:])
    gx = np.abs(np.diff(g, axis=1)).mean()
    gy = np.abs(np.diff(g, axis=0)).mean()
    return {"lap_var": float(lap.var()), "grad_x": float(gx), "grad_y": float(gy),
            "mean": float(g.mean()), "std": float(g.std())}


def load(variant: str, view: str, time: str):
    p = SHOTS / f"{variant}_{view}_{time}.png"
    return Image.open(p) if p.exists() else None


def metrics():
    rows = {}
    for tag, key in VARIANTS:
        entry = {}
        for view, time in [("normal", "day"), ("island", "day")] + [(f"roi_{r}", "day") for r in ROIS]:
            img = load(key, view, time)
            if img is None:
                continue
            crop = img.crop(((img.width - 1080) // 2, 0, (img.width + 1080) // 2, 1080)) if view.startswith("roi_") else img
            entry[f"{view}_{time}"] = sharpness(crop)
        rows[tag] = entry
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "sharpness.json").write_text(json.dumps(rows, indent=1), encoding="utf-8")
    print(json.dumps({k: {kk: round(vv["lap_var"], 1) for kk, vv in v.items()} for k, v in rows.items()}, indent=1))


def sheet(views, times, name, cols=None):
    cols = cols or len(VARIANTS)
    cell = (320, 180)
    rows = len(views) * len(times)
    canvas = Image.new("RGB", (cell[0] * cols, (cell[1] + 18) * rows), (22, 22, 24))
    d = ImageDraw.Draw(canvas)
    r = 0
    for view in views:
        for time in times:
            for i, (tag, key) in enumerate(VARIANTS):
                img = load(key, view, time)
                if img is not None:
                    canvas.paste(img.resize(cell, Image.LANCZOS), (i * cell[0], r * (cell[1] + 18) + 18))
                d.text((i * cell[0] + 4, r * (cell[1] + 18) + 4), f"{tag} {view} {time}", fill=(255, 90, 90))
            r += 1
    OUT.mkdir(parents=True, exist_ok=True)
    canvas.save(OUT / name)
    print(name, canvas.size)


def roi_sheet(roi: str):
    cell = 540
    cols = 3
    rows = (len(VARIANTS) + cols - 1) // cols
    canvas = Image.new("RGB", (cell * cols, (cell + 16) * rows), (22, 22, 24))
    d = ImageDraw.Draw(canvas)
    for i, (tag, key) in enumerate(VARIANTS):
        img = load(key, f"roi_{roi}", "day")
        if img is None:
            continue
        x = (img.width - 1080) // 2
        crop = img.crop((x, 0, x + 1080, 1080)).resize((cell, cell), Image.LANCZOS)
        px, py = (i % cols) * cell, (i // cols) * (cell + 16)
        canvas.paste(crop, (px, py + 16))
        d.text((px + 4, py + 2), tag, fill=(255, 90, 90))
    OUT.mkdir(parents=True, exist_ok=True)
    canvas.save(OUT / f"roi_{roi}_compare.png")
    print("roi", roi, canvas.size)


if __name__ == "__main__":
    import sys
    cmd = sys.argv[1] if len(sys.argv) > 1 else "all"
    if cmd in ("all", "metrics"):
        metrics()
    if cmd in ("all", "sheets"):
        sheet(["normal"], ["day"], "compare_normal_day.png")
        sheet(["island"], ["day"], "compare_island_day.png")
        for r in ROIS:
            roi_sheet(r)
