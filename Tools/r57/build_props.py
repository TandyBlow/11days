# -*- coding: utf-8 -*-
"""Pack buildable R57 props (hedge straight x/y, hedge corner, stone planter) into 1200px building sprites."""
import sys, json, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
import cv2
from PIL import Image
from config import SRC_WORK, OUT, PREV, SPR, ICONS, SRC_CLOUD

CANVAS = 1200
ANCHOR = (600.0, 1150.0)
CELL_H = 70.710678  # canvas px per grid cell base edge (horizontal)


def load(name):
    return np.asarray(Image.open(SRC_WORK / name).convert("RGBA")).astype(np.float32) / 255.0


def ground_line(alpha):
    ys, xs = np.where(alpha > 0.15)
    pts = []
    for x in range(xs.min(), xs.max() + 1):
        yy = np.where(alpha[:, x] > 0.15)[0]
        if len(yy):
            pts.append((x, yy.max()))
    pts = np.array(pts)
    x0, x1 = xs.min(), xs.max()
    w = x1 - x0
    m = (pts[:, 0] > x0 + 0.15 * w) & (pts[:, 0] < x0 + 0.85 * w)
    p = np.polyfit(pts[m, 0], pts[m, 1], 1)
    return float(p[0]), float(p[1]), int(x0), int(x1)


def warp_to_canvas(src, s, ref_x, line_a, line_b, dest_fn, alpha_mul=None):
    """Sample source into 1200x1200 canvas via inverse map provided by dest_fn."""
    h, w = src.shape[:2]
    yy, xx = np.mgrid[0:CANVAS, 0:CANVAS].astype(np.float32)
    sx, sy = dest_fn(xx, yy, s, ref_x, line_a, line_b)  # source coords for each dest pixel
    out = cv2.remap(src, sx.astype(np.float32), sy.astype(np.float32), cv2.INTER_LINEAR,
                    borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    if alpha_mul is not None:
        out[..., 3] *= alpha_mul(sx, sy)
    return out


def composite(dst, src):
    da = dst[..., 3:4]
    sa = src[..., 3:4]
    oa = sa + da * (1 - sa)
    rgb = (src[..., :3] * sa + dst[..., :3] * da * (1 - sa)) / np.maximum(oa, 1e-5)
    return np.concatenate([rgb, oa], axis=-1)


def to_png(arr, path):
    Image.fromarray(np.clip(arr * 255.0, 0, 255).round().astype(np.uint8), "RGBA").save(path)


def smoothstep(t):
    t = np.clip(t, 0.0, 1.0)
    return t * t * (3 - 2 * t)


def build_hedge():
    h = load("hedge_grid.png")
    a = h[..., 3]
    a_fit, b_fit, x0, x1 = ground_line(a)
    # use a robust ground line slope (grid gx = -0.5); intercept from contour fit
    slope = -0.5
    vals = []
    for xx in range(x0 + 120, x1 - 120, 4):
        yy = np.where(a[:, xx] > 0.15)[0]
        if len(yy):
            vals.append(yy.max() - slope * xx)
    b = float(np.median(vals))
    ref_x = float(x0) + 4.0
    span = (x1 - x0)
    s = (4.0 * CELL_H) / span
    print("hedge ground", a_fit, b_fit, "slope used", slope, "b", round(b, 1), "span", span, "scale", round(s, 4))

    def straight_map(xx, yy, s, ref_x, la, lb):
        sx = (xx - ANCHOR[0]) / s + ref_x
        sy = (yy - ANCHOR[1]) / s + (la * ref_x + lb)
        return sx, sy

    straight = warp_to_canvas(h, s, ref_x, slope, b, straight_map)
    to_png(straight, SPR / "r57_hedge_x_4x1.png")
    to_png(straight[:, ::-1].copy(), SPR / "r57_hedge_y_1x4.png")

    # corner: arm A along +gx (source left window), arm B along +gy (right window, mirrored)
    cut_a = ref_x + 2.0 * CELL_H / s
    cut_b = ref_x + span - 2.0 * CELL_H / s

    def arm_a_map(xx, yy, s, ref_x, la, lb):
        sx = (xx - ANCHOR[0]) / s + ref_x
        sy = (yy - ANCHOR[1]) / s + (la * ref_x + lb)
        return sx, sy

    def arm_a_alpha(sx, sy):
        return 1.0 - smoothstep((sx - (cut_a - 80.0)) / 90.0)

    armA = warp_to_canvas(h, s, ref_x, slope, b, arm_a_map, arm_a_alpha)

    def arm_b_map(xx, yy, s, ref_x, la, lb):
        # dest = anchor + (-(x - cut_b)*s, (y - line(x))*s)
        sx = cut_b - (xx - ANCHOR[0]) / s
        sy = (yy - ANCHOR[1]) / s + (la * cut_b + lb)
        return sx, sy

    def arm_b_alpha(sx, sy):
        return smoothstep((sx - cut_b) / 90.0)

    armB = warp_to_canvas(h, s, ref_x, slope, b, arm_b_map, arm_b_alpha)
    corner = composite(armA, armB)
    to_png(corner, SPR / "r57_hedge_corner_2x2.png")
    return {"scale": s, "ground_slope": slope, "ground_intercept": b, "span": int(span), "ref_x": ref_x,
            "sprite_size": [CANVAS, CANVAS], "anchor": list(ANCHOR), "straight_cells": 4, "corner_cells": 2}


def build_planter():
    p = np.asarray(Image.open(SRC_CLOUD / "06_石雕花箱.png").convert("RGBA")).astype(np.float32) / 255.0
    ys, xs = np.where(p[..., 3] > 0.15)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    crop = p[y0:y1 + 1, x0:x1 + 1]
    target_w = 122.0
    s = target_w / crop.shape[1]
    new_w = int(round(crop.shape[1] * s)); new_h = int(round(crop.shape[0] * s))
    res = cv2.resize(crop, (new_w, new_h), interpolation=cv2.INTER_AREA)
    canvas = np.zeros((CANVAS, CANVAS, 4), np.float32)
    px = int(round(ANCHOR[0] - new_w / 2))
    py = int(round(ANCHOR[1] - new_h - 6))
    canvas[py:py + new_h, px:px + new_w] = res
    to_png(canvas, SPR / "r57_planter_1x1.png")
    return {"scale": s, "size": [new_w, new_h], "canvas_xy": [px, py]}


def make_icons():
    ICONS.mkdir(parents=True, exist_ok=True)
    for tag in ["hedge_x_4x1", "hedge_y_1x4", "hedge_corner_2x2", "planter_1x1"]:
        im = Image.open(SPR / f"r57_{tag}.png").convert("RGBA")
        bb = im.getbbox()
        crop = im.crop(bb)
        side = max(crop.width, crop.height)
        pad = int(side * 0.08)
        canvas = Image.new("RGBA", (side + 2 * pad, side + 2 * pad), (0, 0, 0, 0))
        canvas.alpha_composite(crop, ((canvas.width - crop.width) // 2, (canvas.height - crop.height) // 2))
        canvas.resize((256, 256), Image.LANCZOS).save(ICONS / f"r57_{tag}.png")


def preview_sheet():
    bg = Image.new("RGBA", (1800, 620), (146, 172, 64, 255))
    items = [("r57_hedge_x_4x1.png", 0), ("r57_hedge_y_1x4.png", 600), ("r57_hedge_corner_2x2.png", 1200)]
    for name, x in items:
        im = Image.open(SPR / name).convert("RGBA").crop((300, 900, 900, 1200)).resize((600, 300), Image.LANCZOS)
        bg.alpha_composite(im, (x, 160))
    im = Image.open(SPR / "r57_planter_1x1.png").convert("RGBA").crop((500, 960, 700, 1160)).resize((200, 200), Image.LANCZOS)
    bg.alpha_composite(im, (800, 20))
    bg.convert("RGB").save(PREV / "props_sheet.jpg", quality=90)


def main():
    SPR.mkdir(parents=True, exist_ok=True)
    meta = {"hedge": build_hedge(), "planter": build_planter()}
    make_icons()
    preview_sheet()
    (OUT / "props_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print("props done", meta)


if __name__ == "__main__":
    main()
