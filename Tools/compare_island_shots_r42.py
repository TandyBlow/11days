# -*- coding: utf-8 -*-
"""R42 P0：同机位岛面对照，按岛面 alpha 统计差异并输出对照图。"""
from __future__ import annotations

import json
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "R42Evidence", "P0-island")
R34_IMG = os.path.join(OUT, "r34_day_025.png")
NEW_IMG = os.path.join(OUT, "restored_day_025.png")
TEX = os.path.join(ROOT, "Assets", "Resources", "IslandR21", "island_hand.png")
CAM = (2.92, 0.69)
SIZE = 12.5
TEX_PIVOT = (1369.0, 1185.0)
PPU = 100.0
ROI = (553, 349, 786, 677)  # R37 texture ROI projected to 1920x1080


def island_mask(w: int, h: int) -> np.ndarray:
    tex = np.asarray(Image.open(TEX).convert("RGBA"))
    th, tw = tex.shape[:2]
    ppw = h / (2.0 * SIZE)
    sx = (np.arange(w) + 0.5 - w / 2.0) / ppw + CAM[0]
    sy = (h / 2.0 - (np.arange(h) + 0.5)) / ppw + CAM[1]
    tx = np.rint(TEX_PIVOT[0] + (sx - CAM[0]) * PPU).astype(int)
    ty = np.rint(TEX_PIVOT[1] - (sy - CAM[1]) * PPU).astype(int)
    ok_x = np.nonzero((tx >= 0) & (tx < tw))[0]
    ok_y = np.nonzero((ty >= 0) & (ty < th))[0]
    alpha = np.zeros((h, w), np.uint8)
    alpha[np.ix_(ok_y, ok_x)] = tex[ty[ok_y][:, None], tx[ok_x][None, :], 3]
    return alpha > 127



def panel(imgs: list[Image.Image], labels: list[str]) -> Image.Image:
    header = 44
    out = Image.new("RGB", (sum(i.width for i in imgs), imgs[0].height + header), (20, 20, 20))
    font = ImageFont.load_default(28)
    x = 0
    d = ImageDraw.Draw(out)
    for im, label in zip(imgs, labels):
        out.paste(im, (x, header))
        d.text((x + 10, 8), label, fill=(255, 255, 255), font=font)
        x += im.width
    return out


def main() -> None:
    a = np.asarray(Image.open(R34_IMG).convert("RGB")).astype(np.int16)
    b = np.asarray(Image.open(NEW_IMG).convert("RGB")).astype(np.int16)
    assert a.shape == b.shape, f"size mismatch {a.shape} vs {b.shape}"
    h, w = a.shape[:2]
    assert (w, h) == (1920, 1080), (w, h)

    mask = island_mask(w, h)
    d = np.abs(a - b).max(axis=2)
    dm = d[mask]
    x0, y0, x1, y1 = ROI
    yy, xx = np.mgrid[0:h, 0:w]
    roi = (xx >= x0) & (xx <= x1) & (yy >= y0) & (yy <= y1)
    near = (xx >= x0 - 100) & (xx <= x1 + 100) & (yy >= y0 - 100) & (yy <= y1 + 100)

    changed = (d > 8) & mask
    ys, xs = np.nonzero(changed)
    stats = {
        "images": [os.path.basename(R34_IMG), os.path.basename(NEW_IMG)],
        "size": [w, h],
        "island_mask_pixels": int(mask.sum()),
        "diff_mean_inside_island": float(dm.mean()),
        "diff_p95_inside_island": float(np.percentile(dm, 95)),
        "diff_p99_inside_island": float(np.percentile(dm, 99)),
        "diff_max_inside_island": int(dm.max()),
        "changed_pixels_gt8": int(changed.sum()),
        "changed_pixels_gt16": int(((d > 16) & mask).sum()),
        "changed_pixels_gt32": int(((d > 32) & mask).sum()),
        "changed_bbox_xyxy": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())] if len(xs) else None,
        "projected_r37_roi_xyxy": list(ROI),
        "changed_inside_roi_gt8": int(((d > 8) & mask & roi).sum()),
        "changed_outside_roi_gt8": int(((d > 8) & mask & ~roi).sum()),
        "changed_outside_roi_gt32": int(((d > 32) & mask & ~roi).sum()),
        "changed_outside_roi_plus_100_gt32": int(((d > 32) & mask & ~near).sum()),
        "outside_roi_plus_100_gt32_pixels": [
            [int(x), int(y), int(d[y, x])] for y, x in zip(*np.nonzero((d > 32) & mask & ~near))
        ][:16],
        "ocean_diff_mean_outside_island": float(d[~mask].mean()),
    }
    os.makedirs(OUT, exist_ok=True)
    diff_rgb = np.clip(d * 8, 0, 255).astype(np.uint8)[..., None].repeat(3, axis=2)
    land_rgb = diff_rgb * mask[..., None].astype(np.uint8)
    Image.fromarray(land_rgb).save(os.path.join(OUT, "diff_land_amplified_x8.png"))
    Image.fromarray(diff_rgb).save(os.path.join(OUT, "diff_full_amplified_x8.png"))

    half_a = Image.fromarray(a.astype(np.uint8)).resize((960, 540), Image.LANCZOS)
    half_b = Image.fromarray(b.astype(np.uint8)).resize((960, 540), Image.LANCZOS)
    half_d = Image.fromarray(land_rgb).resize((960, 540), Image.LANCZOS)
    panel([half_a, half_b, half_d], ["R34", "restored", "diff x8 land"]).save(
        os.path.join(OUT, "compare_side_by_side.png"))

    crop_a = Image.fromarray(a.astype(np.uint8)).crop((x0, y0, x1 + 1, y1 + 1))
    crop_b = Image.fromarray(b.astype(np.uint8)).crop((x0, y0, x1 + 1, y1 + 1))
    crop_d = Image.fromarray(land_rgb).crop((x0, y0, x1 + 1, y1 + 1))
    clip = panel([crop_a, crop_b, crop_d], ["R34 cliff", "restored", "diff x8"])
    clip.resize((clip.width * 2, clip.height * 2), Image.LANCZOS).save(
        os.path.join(OUT, "cliff_roi_compare_x2.png"))

    with open(os.path.join(OUT, "shot_compare.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=2)
    print(json.dumps(stats, ensure_ascii=False, indent=2))

    assert stats["island_mask_pixels"] > 100000
    assert stats["changed_inside_roi_gt8"] > 1000, "R37 repaint not visible in capture"
    # 允许零星高差像素：软阴影/flower 抗锯齿，非结构边
    assert stats["changed_outside_roi_plus_100_gt32"] <= 8, "unexpected structural diff outside cliff ROI"


if __name__ == "__main__":
    main()
