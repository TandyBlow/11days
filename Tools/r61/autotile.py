# -*- coding: utf-8 -*-
"""07 白栅栏 / 16 石墙：按一格长度拆端柱+连接段，校正底边斜率，合成 16 掩码 + 孤立双向。"""
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from artlib import clean_alpha, solve_field, warp_vertical, resize_rgba_premultiplied, make_icon
from config import ANCHOR, ASSETS, HALF_CELL_PX, ICONS, OUT, PREV, SRC_CLEAN, SPR, src_path

FONT = "C:/Windows/Fonts/msyhbd.ttc"
CELL_C = (ANCHOR[0], ANCHOR[1] - HALF_CELL_PX * 0.5)  # (600, 1114.645)
ARM_X = (HALF_CELL_PX * 0.5, HALF_CELL_PX * 0.25)     # (35.355, 17.678)
PAD_TOP = 340
PAD_X = 40

TILES = {
    "07": {
        "tag": "r61_fence_white", "short": "攀藤白栅栏",
        "p0": (197.0, 1137.0), "p1": (1056.0, 823.0),
        "post": {"x0": 128, "x1": 270, "xc": 197, "top": 392},
        "conn": {"x0": 426, "x1": 771, "top": 150},
    },
    "16": {
        "tag": "r61_stone_wall", "short": "石砌矮墙",
        "p0": (250.0, 1010.0), "p1": (1000.0, 707.0),
        "post": {"x0": 138, "x1": 372, "xc": 250, "top": 460},
        "conn": {"x0": 372, "x1": 662, "top": 300},
    },
}


def warp_tile(clean, cfg):
    H0, W0 = clean.shape[:2]
    W, H = W0 + PAD_X * 2, H0 + PAD_TOP + 40
    arr = np.zeros((H, W, 4), np.uint8)
    arr[PAD_TOP:PAD_TOP + H0, PAD_X:PAD_X + W0] = clean
    alpha = arr[..., 3]
    p0 = (cfg["p0"][0] + PAD_X, cfg["p0"][1] + PAD_TOP)
    p1 = (cfg["p1"][0] + PAD_X, cfg["p1"][1] + PAD_TOP)
    slope = (p1[1] - p0[1]) / (p1[0] - p0[0])
    xs = np.arange(W, dtype=np.float64)
    yy = np.arange(H, dtype=np.float64)[:, None]
    y_old = p0[1] + slope * (xs - p0[0])
    y_tgt = p0[1] - 0.5 * (xs - p0[0])
    d = y_tgt - y_old
    db = np.broadcast_to(d[None, :], (H, W))
    xr = (xs >= p0[0] - 30) & (xs <= p1[0] + 30)
    band = (np.abs(yy - y_old[None, :]) <= 24) & xr[None, :]
    rigid = (alpha >= 40) & (yy <= (y_old[None, :] - 16))
    D = solve_field(W, H, [{"mask": rigid, "val": db}, {"mask": band, "val": db}])
    warped = warp_vertical(arr, D)
    return warped, p0, slope, d


def crop_piece(warped, cfg, which, p0, d, slope):
    c = cfg[which]
    x0, x1 = c["x0"] + PAD_X, c["x1"] + PAD_X
    yb_l = p0[1] - 0.5 * (x0 - p0[0])
    yb_r = p0[1] - 0.5 * (x1 - p0[0])
    if which == "post":
        yb = p0[1]
        top = int(c["top"] + PAD_TOP + d[int(c["xc"] + PAD_X)])
        bottom = int(max(yb_l, yb_r, yb) + 34)
    else:
        top = int(c["top"] + PAD_TOP - 0.5 * (x0 - p0[0]) * 0.0)
        bottom = int(max(yb_l, yb_r) + 46)
    piece = warped[top:bottom, x0:x1].copy()
    return piece, int(top), int(x0)


def main():
    meta = {}
    for key, cfg in TILES.items():
        im = Image.open(src_path(key)).convert("RGBA")
        cleaned, cstats = clean_alpha(im)
        Image.fromarray(cleaned, "RGBA").save(SRC_CLEAN / f"{key}_clean.png")
        warped, p0, slope, d = warp_tile(cleaned, cfg)
        Image.fromarray(warped, "RGBA").save(SRC_CLEAN / f"{key}_warped.png")
        tag = cfg["tag"]
        conn, ctop, cx0 = crop_piece(warped, cfg, "conn", p0, d, slope)
        post, ptop, px0 = crop_piece(warped, cfg, "post", p0, d, slope)
        conn = Image.fromarray(conn, "RGBA")
        post = Image.fromarray(post, "RGBA")
        cw_src = cfg["conn"]["x1"] - cfg["conn"]["x0"]
        s = (2 * ARM_X[0]) / float(cw_src)
        conn_img = resize_rgba_premultiplied(conn, (max(1, round(conn.width * s)), max(1, round(conn.height * s))))
        s_c = conn_img.width / float(cw_src)
        post_img = resize_rgba_premultiplied(post, (max(1, round(post.width * s)), max(1, round(post.height * s))))
        s_p = post_img.width / float(post.width)
        # 基线在 piece 内的 y
        cxL = PAD_X + cfg["conn"]["x0"]
        ybL_w = p0[1] - 0.5 * (cxL - p0[0])
        conn_v_low = (ybL_w - ctop) * s_c
        conn_v_left = conn_v_low
        conn_v_right = conn_v_low - conn_img.width * 0.5
        pcx = PAD_X + cfg["post"]["xc"]
        post_fx = (pcx - px0) * s_p
        post_fy = (p0[1] - ptop) * s_p

        def put(canvas, im_piece, ox, oy):
            canvas.alpha_composite(im_piece, (int(round(ox)), int(round(oy))))

        def put_x(canvas):
            # 左低端对齐 C-ARM_X
            put(canvas, conn_img, CELL_C[0] - ARM_X[0], CELL_C[1] + ARM_X[1] - conn_v_left)

        def put_y(canvas):
            mir = conn_img.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            # 右低端对齐 C+ARM_X
            put(canvas, mir, CELL_C[0] + ARM_X[0] - mir.width, CELL_C[1] + ARM_X[1] - conn_v_low)

        def put_post(canvas, tx, ty):
            put(canvas, post_img, tx - post_fx, ty - post_fy)

        def compose(mask):
            canvas = Image.new("RGBA", (1200, 1200), (0, 0, 0, 0))
            px, py, nx, ny = 1, 2, 4, 8
            hx = bool(mask & (px | 4)); ny = bool(mask & (py | 8))
            c = CELL_C
            if mask == 0:
                put_x(canvas)
                put_post(canvas, c[0] - ARM_X[0], c[1] + ARM_X[1])
                put_post(canvas, c[0] + ARM_X[0], c[1] - ARM_X[1])
                return canvas
            if hx:
                put_x(canvas)
            if ny:
                put_y(canvas)
            deg = bin(mask).count("1")
            if deg >= 3:
                put_post(canvas, c[0], c[1])
            elif deg == 2 and hx and ny:
                put_post(canvas, c[0], c[1])
            elif deg == 2:
                pass
            else:
                # 端点：柱子在外端
                if mask == px:
                    put_post(canvas, c[0] - ARM_X[0], c[1] + ARM_X[1])
                elif mask == 4:
                    put_post(canvas, c[0] + ARM_X[0], c[1] - ARM_X[1])
                elif mask == py:
                    put_post(canvas, c[0] + ARM_X[0], c[1] + ARM_X[1])
                elif mask == 8:
                    put_post(canvas, c[0] - ARM_X[0], c[1] - ARM_X[1])
            return canvas

        for mask in range(16):
            spr = compose(mask)
            spr.save(SPR / f"{tag}_m{mask}.png")
        # 孤立 y 向（沿 y 轴）：x 向整体水平镜像
        m0 = Image.open(SPR / f"{tag}_m0.png").convert("RGBA")
        m0y = m0.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        m0y.save(SPR / f"{tag}_m0_y.png")
        make_icon(Image.open(SPR / f"{tag}_m3.png").convert("RGBA"), ICONS / f"{tag}.png")
        meta[key] = {
            "key": key, "tag": tag, "short": cfg["short"], "cells": [1, 1], "swap": False,
            "kind": ASSETS[key]["kind"], "group": ASSETS[key]["group"],
            "measure_mode": "autotile", "reason": "按一格长度拆端柱与连接段，合成 16 掩码 + 孤立双向",
            "clean": cstats, "line": {"p0": cfg["p0"], "p1": cfg["p1"], "slope": round(slope, 4),
                                      "target_slope": -0.5, "err_deg_before": round(math.degrees(math.atan(-slope)) - 26.565051177, 3)},
            "scale": round(s, 5), "post_px": list(post_img.size), "conn_px": list(conn_img.size),
            "cell_center": [round(CELL_C[0], 2), round(CELL_C[1], 2)],
        }
        print(key, tag, "slope", round(slope, 4), "scale", round(s, 4), "post", post_img.size, "conn", conn_img.size)
    (OUT / "r61_tiles.json").write_text(json.dumps(meta, ensure_ascii=False, indent=1), encoding="utf-8")
    make_sheets(meta)


def make_sheets(meta):
    font = ImageFont.truetype(FONT, 18)
    for key, m in meta.items():
        tag = m["tag"]
        # 16 掩码总览（每格 240x240 取画布 480..800 x 780..1180 区域）
        sh = Image.new("RGB", (4 * 280, 4 * 270), (92, 126, 68))
        d = ImageDraw.Draw(sh)
        for mask in range(16):
            im = Image.open(SPR / f"{tag}_m{mask}.png").convert("RGBA")
            bg = Image.new("RGBA", (1200, 1200), (104, 138, 76, 255))
            comp = Image.alpha_composite(bg, im).convert("RGB")
            crop = comp.crop((360, 760, 840, 1220)).resize((260, 250), Image.Resampling.LANCZOS)
            x, y = (mask % 4) * 280 + 10, (mask // 4) * 270 + 20
            sh.paste(crop, (x, y))
            d.text((x, y - 20), f"mask {mask:04b} ({mask})", font=font, fill=(255, 255, 255))
        sh.save(PREV / f"tile_{key}_masks.jpg", quality=88)
        # 连线演示：x 向 4 格、y 向 4 格、L 角、T 字、十字
        demo = Image.new("RGB", (1200, 700), (104, 138, 76))
        for row, (name, seq) in enumerate([
            ("x-run 4", [(0, 0, 0), (1, 0, 1), (2, 0, 5), (3, 0, 4)]),
            ("y-run 4", [(0, 0, 8), (0, 1, 2), (0, 2, 10), (0, 3, 1)]),
            ("corner", [(0, 0, 2), (1, 0, 4), (0, 1, 8), (1, 1, 1)]),
            ("T", [(0, 0, 2), (1, 0, 5), (2, 0, 4), (1, 1, 1)]),
        ]):
            cx0, cy0 = 300, 170 + row * 140
            for gx, gy, mask in seq:
                im = Image.open(SPR / f"{tag}_m{mask}.png").convert("RGBA")
                ccx = cx0 + (gx - gy) * 70.71
                ccy = cy0 - (gx + gy) * 35.36
                ox = int(round(ccx - 600))
                oy = int(round(ccy - 1114.645))
                demo.paste(im, (ox, oy), im)
            d.text((100, 170 + row * 140 - 30), name, font=font, fill=(0, 0, 0))
        demo.save(PREV / f"tile_{key}_demo.jpg", quality=88)


if __name__ == "__main__":
    main()
