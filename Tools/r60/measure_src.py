# -*- coding: utf-8 -*-
"""量测 16 张原画：清理透明边缘 + 拟合底面外底边（前角/两轴角度/左右端点）。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from artlib import clean_alpha, measure_base
from config import ART_DIR, ASSETS, OUT, PREV, SRC, WORK

FIT_OVERRIDES = {
    # 02 左底边原画略弯/花盆干扰，整段放宽 6px；右端点 1118（x>1120 为外伸物）
    "02": {"fit_left": [(90, 560)], "fit_right": [(640, 1116)], "fit_tol": 6.0, "ext_override": (86, 1118)},
}

FONT = "C:/Windows/Fonts/msyhbd.ttc"


def main():
    grid = json.load(open(SRC.parent / "R60_grid.json", encoding="utf-8"))
    rows = {r["file"][:2]: r for r in grid["rows"]}
    clean_dir = WORK / "clean"
    clean_dir.mkdir(parents=True, exist_ok=True)
    out = {}
    for key in sorted(ASSETS):
        a = ASSETS[key]
        im = Image.open(SRC / a["src"]).convert("RGBA")
        cleaned, clean_stats = clean_alpha(im)
        Image.fromarray(cleaned, "RGBA").save(clean_dir / f"{key}_clean.png")
        row = rows[key]
        ov = FIT_OVERRIDES.get(key, {})
        fl = ov.get("fit_left") or [(row["front_px"][0] - 540, row["front_px"][0] - 80)]
        fr = ov.get("fit_right") or [(row["front_px"][0] + 80, row["front_px"][0] + 540)]
        g = measure_base(cleaned[..., 3], row, fit_left=fl, fit_right=fr,
                         fit_tol=ov.get("fit_tol", 2.5), ext_override=ov.get("ext_override"))
        out[key] = dict(file=a["src"], clean=clean_stats, **{k: (round(v, 3) if isinstance(v, float) else v) for k, v in g.items()})
        print(key, a["short"], f"ax={g['ax']:.2f} ay={g['ay']:.2f} L={g['angL']:.2f} R={g['angR']:.2f} ext={g['lx']}-{g['rx']} ({g['left_ext']:.0f}/{g['right_ext']:.0f}) ratio={g['left_ext']/g['right_ext']:.3f} inl={g['inl']}")
        # overlay
        H, W = cleaned.shape[:2]
        bg = Image.new("RGBA", (W, H), (150, 165, 140, 255))
        comp = Image.alpha_composite(bg, Image.fromarray(cleaned, "RGBA")).convert("RGB")
        d = ImageDraw.Draw(comp)
        xs = range(max(0, g["lx"] - 30), min(W, g["rx"] + 30))
        d.line([(x, g["kl"] * x + g["bl"]) for x in xs], fill=(0, 220, 80), width=3)
        d.line([(x, g["kr"] * x + g["br"]) for x in xs], fill=(0, 220, 80), width=3)
        ax = g["ax"]
        d.line([(g["lx"], g["ay"] - 0.5 * (ax - g["lx"])), (ax, g["ay"]), (g["rx"], g["ay"] - 0.5 * (g["rx"] - ax))], fill=(0, 120, 255), width=2)
        d.ellipse([ax - 8, g["ay"] - 8, ax + 8, g["ay"] + 8], outline=(255, 0, 255), width=3)
        for cx in (g["lx"], g["rx"]):
            cy = g["kl"] * cx + g["bl"] if cx <= ax else g["kr"] * cx + g["br"]
            d.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], outline=(255, 230, 0), width=3)
        font = ImageFont.truetype(FONT, 22)
        d.rectangle([0, 0, 720, 34], fill=(0, 0, 0))
        d.text((8, 4), f"{key} {a['short']} L={g['angL']:.2f} R={g['angR']:.2f} anchor=({g['ax']:.1f},{g['ay']:.1f}) ext={g['lx']}..{g['rx']}", font=font, fill=(255, 255, 255))
        comp.crop((0, 560, W, H)).save(PREV / f"base_{key}.jpg", quality=86)
    (OUT / "base_src.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
