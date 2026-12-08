# -*- coding: utf-8 -*-
"""R42 P2: validate the four sprite pass sets, derive silhouette/shadow masks, build a sheet."""
import json, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R42Sprites")
NAMES = ["bungalow", "hut", "shop", "tower"]
DATA_ANCHORS = {
    "bungalow": [(0.33, 0.26), (0.64, 0.26)],
    "hut": [(0.38, 0.38), (0.73, 0.35)],
    "shop": [(0.50, 0.33)],
    "tower": [],
}
W, H = 640, 752
FOOT = 0.8 * (2 ** 0.5) * 500.0


def bbox(im):
    a = np.asarray(im)
    m = a[..., 3] > 127
    ys, xs = np.nonzero(m)
    return [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())]


def main():
    font = ImageFont.load_default(24)
    rows, report = [], {}
    for name in NAMES:
        d = os.path.join(BASE, name)
        meta = json.load(open(os.path.join(d, "anchors.json"), encoding="utf-8"))
        color = Image.open(os.path.join(d, "color.png")).convert("RGBA")
        normal = Image.open(os.path.join(d, "normal.png")).convert("RGBA")
        ao = Image.open(os.path.join(d, "ao.png")).convert("RGBA")
        glass = Image.open(os.path.join(d, "glass.png")).convert("RGBA")
        depth = Image.open(os.path.join(d, "depth.png"))
        raw = np.asarray(Image.open(os.path.join(d, "shadow_raw.png")).convert("RGB")).astype(np.float32) / 255.0
        cb, nb, ab = bbox(color), bbox(normal), bbox(ao)
        assert color.size == (W, H) and normal.size == (W, H)
        assert abs(cb[0] - nb[0]) <= 1 and abs(cb[1] - nb[1]) <= 1 and abs(cb[2] - nb[2]) <= 1 and abs(cb[3] - nb[3]) <= 1
        assert cb[0] > 0 and cb[1] > 0 and cb[2] < W - 1 and cb[3] < H - 1, (name, cb)
        assert abs(meta["footprint_width_px"] - FOOT) < 0.1
        assert meta["canvas"] == [W, H]

        sil = Image.new("RGBA", (W, H), (255, 255, 255, 0))
        alpha = np.asarray(color)[..., 3]
        sil.putalpha(Image.fromarray(alpha))
        sil.save(os.path.join(d, "silhouette.png"))

        lum = 0.2126 * raw[..., 0] + 0.7152 * raw[..., 1] + 0.0722 * raw[..., 2]
        base = 0.68
        sa = np.clip((base - lum) * 4.0, 0.0, 1.0)
        sa[lum >= base] = 0.0
        sa = np.asarray(Image.fromarray((sa * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6)), np.float32) / 255.0 * 0.40
        shadow = np.zeros((H, W, 4), np.uint8)
        shadow[..., 3] = (sa * 255).astype(np.uint8)
        Image.fromarray(shadow, "RGBA").save(os.path.join(d, "shadow.png"))

        da = np.asarray(depth).astype(np.float32)
        lo, hi = float(da.min()), float(da.max())
        prev = np.clip((da - lo) / max(1e-6, hi - lo) * 255.0, 0, 255).astype(np.uint8)
        Image.fromarray(prev).save(os.path.join(d, "depth_preview.png"))

        data_px = [[round(x * W, 2), round((1 - y) * H, 2)] for x, y in DATA_ANCHORS[name]]
        meta["data_window_anchors_px"] = data_px
        json.dump(meta, open(os.path.join(d, "anchors.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
        report[name] = {
            "canvas": [W, H],
            "footprint_width_px": meta["footprint_width_px"],
            "visible_bbox_color": cb,
            "visible_bbox_normal": nb,
            "visible_bbox_ao": ab,
            "alpha_bbox_match_color_normal": True,
            "ground_anchor_px": meta["ground_anchor_px"],
            "pivot_unity": meta["pivot_unity"],
            "window_anchors": meta["window_anchors"],
            "data_window_anchors_px": data_px,
            "animation_anchors": meta["animation_anchors"],
            "depth_range": meta["depth_range"],
            "shadow_alpha_px": int((sa > 0.1).sum()),
            "top_margin_px": cb[1],
            "side_margins_px": [cb[0], W - 1 - cb[2]],
        }
        rows.append((color, normal, ao, Image.fromarray(prev).convert("RGB"), glass, Image.open(os.path.join(d, "shadow.png")).convert("RGBA")))

    # 4 columns, 5 rows (color / normal / AO / glass / shadow), 320x376 each.
    cell = (320, 376)
    sheet = Image.new("RGB", (4 * cell[0], 6 * (cell[1] + 30) + 10), (24, 24, 24))
    d = ImageDraw.Draw(sheet)
    for r in range(6):
        for c, name in enumerate(NAMES):
            im = rows[c][r]
            if im.mode == "RGBA":
                bg = Image.new("RGBA", im.size, (236, 232, 220, 255))
                bg.alpha_composite(im)
                im = bg.convert("RGB")
            im = im.convert("RGB").resize(cell, Image.LANCZOS)
            x, y = c * cell[0], r * (cell[1] + 30) + 30
            sheet.paste(im, (x, y))
            d.text((x + 6, y - 26), f"{name} · {['color','normal','AO','depth','glass mask','shadow'][r]}", fill=(240, 240, 240), font=font)
    sheet.save(os.path.join(BASE, "sheet.png"))

    json.dump(report, open(os.path.join(BASE, "validation.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
