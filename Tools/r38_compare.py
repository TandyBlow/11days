# -*- coding: utf-8 -*-
"""Round 38 四栋试点对照图：同一张连续等距地格上并排 灰模 / 原素材 / 重绘稿 / 游戏内。

- 地格：2:1 菱形，1 格 = 141.5px 宽（4 格占地 = 566px，与 500px/单位一致）
- 每张图按前景最低点（底座前角）锚定到各自地块的前角
- 原素材与重绘稿叠加 measure_edges 实测线段及角度标注（红=等距轴，蓝=竖直，橙=2-15°偏轴，品红=低角）
用法：python Tools/r38_compare.py
输出：ArtSource/R38Compare/pilot_compare.png
"""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import measure_edges  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GREY = os.path.join(ROOT, "ArtSource", "R38Greybox")
OUTDIR = os.path.join(ROOT, "ArtSource", "R38Out")
INGAME = os.path.join(ROOT, "ArtSource", "R38Ingame")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
DEST = os.path.join(ROOT, "ArtSource", "R38Compare", "pilot_compare.png")
FONT = os.path.join(ROOT, "Assets", "MaoKenZhuYuanTi-MaokenZhuyuanTi-2.ttf")

PAPER = (245, 238, 225)
GRID = (214, 200, 180)
PLOT = (176, 158, 132)
INK = (52, 47, 40)

CELL_W = 141.5
CELL_H = CELL_W / 2
INGAME_W, INGAME_H = 760, 1200  # 游戏内截图尺寸（相机会把底角放在截图底边中点）
INGAME_CROP = (60, 700)  # 居中裁到 640 宽，避免相邻列重叠
PLOT_W = 4 * CELL_W
PLOT_H = 4 * CELL_H

PILOTS = [
    ("Resident_01_final", "平房"),
    ("Resident_02_final", "高脚屋"),
    ("Resident_04_final", "塔楼"),
    ("Shop_4", "鱼店"),
]
ROWS = [
    ("greybox", "灰模（参考）"),
    ("original", "原素材"),
    ("redraw", "重绘稿"),
    ("ingame", "游戏内"),
]

COLORS = {"iso": (210, 40, 40), "vert": (30, 90, 220), "near_iso": (230, 140, 20),
          "near_horiz": (200, 40, 160), "other": (150, 150, 150)}


def font(size):
    return ImageFont.truetype(FONT, size)


def load_rgba(path):
    return Image.open(path).convert("RGBA")


def fg_mask(a, sil_path=None):
    alpha = a[..., 3]
    if int(alpha.max()) - int(alpha.min()) > 8:
        return alpha > 128
    if sil_path and os.path.exists(sil_path):
        return np.asarray(Image.open(sil_path).convert("L")) > 128
    g = (0.299 * a[..., 0] + 0.587 * a[..., 1] + 0.114 * a[..., 2]) / 255.0
    return g > 0.12


def anchor(im, mask):
    """前景最低点（底座前角）在画布中的坐标。"""
    ys, xs = np.nonzero(mask)
    vy = int(ys.max())
    row = np.nonzero(mask[vy])[0]
    vx = int((row.min() + row.max()) / 2)
    return vx, vy


def draw_edges(d, im, path, offset=(0, 0), scale=1.0, label_min=70):
    """把实测线段画到图 d 上（坐标加 offset、按 scale 缩放）。"""
    if not os.path.exists(path):
        return
    ox, oy = offset
    r = measure_edges.measure(path)
    for s in r["segments"]:
        p = (ox + s["p"][0] * scale, oy + s["p"][1] * scale)
        q = (ox + s["q"][0] * scale, oy + s["q"][1] * scale)
        c = COLORS[s["class"]]
        d.line([p, q], fill=c + (255,), width=2)
        if s["class"] in ("iso", "vert") and s["len"] >= label_min:
            mx, my = (p[0] + q[0]) / 2, (p[1] + q[1]) / 2
            d.text((mx + 3, my - 12), "%.1f" % s["angle"], font=font(15), fill=c + (255,))


def row_image(row, name):
    if row == "greybox":
        return os.path.join(GREY, name + "_flat.png")
    if row == "original":
        return os.path.join(SPRITES, name + ".png")
    if row == "redraw":
        return os.path.join(OUTDIR, name + ".png")
    return os.path.join(INGAME, name + ".png")


def sil_for(row, name):
    return os.path.join(GREY, name + "_sil.png") if row == "greybox" else None


def main():
    gap = 130
    left = 210
    top = 160
    width = int(left + len(PILOTS) * (PLOT_W + gap) + 80)
    row_heights = {}
    anchors = {}
    for row, _ in ROWS:
        hmax = 320
        for name, _ in PILOTS:
            p = row_image(row, name)
            if os.path.exists(p):
                if row == "ingame":
                    hmax = max(hmax, INGAME_H)
                    continue
                im = load_rgba(p)
                m = fg_mask(np.asarray(im), sil_for(row, name))
                vx, vy = anchor(im, m)
                anchors[(row, name)] = (vx, vy)
                hmax = max(hmax, vy + 40)
        row_heights[row] = int(hmax)
    height = int(top + sum(row_heights.values()) + 120)

    img = Image.new("RGBA", (width, height), PAPER + (255,))
    d = ImageDraw.Draw(img)

    # 连续等距地格
    for k in range(-height, width + height, int(CELL_H)):
        d.line([(0, k), (width, k + 0.5 * width)], fill=GRID + (255,), width=1)
        d.line([(0, k), (width, k - 0.5 * width)], fill=GRID + (255,), width=1)

    d.text((40, 30), "Round 38 四栋试点：同一连续等距地格（1 格 = 141.5px，4×4 占地 = 566px）",
           font=font(30), fill=INK + (255,))
    d.text((40, 74), "红=等距轴实测边（标角度） 蓝=竖直实测边 橙=偏轴 2–15° 品红=低角边（屋面斜脊/装饰）",
           font=font(19), fill=(110, 100, 88, 255))

    for i, (name, cn) in enumerate(PILOTS):
        cx = left + i * (PLOT_W + gap) + PLOT_W // 2
        d.text((cx - 40, 100), cn, font=font(28), fill=INK + (255,))

    y = top
    for row, row_label in ROWS:
        rh = row_heights[row]
        yb = y + rh - 20
        d.text((40, y + 14), row_label, font=font(26), fill=INK + (255,))
        for i, (name, cn) in enumerate(PILOTS):
            cx = left + i * (PLOT_W + gap) + PLOT_W // 2
            diamond = [(cx, yb), (cx - PLOT_W // 2, yb - PLOT_H // 2),
                       (cx, yb - PLOT_H), (cx + PLOT_W // 2, yb - PLOT_H // 2)]
            d.polygon(diamond, outline=PLOT + (255,), width=2)
            p = row_image(row, name)
            if not os.path.exists(p):
                d.text((cx - 60, yb - 220), "待生成" if row == "redraw" else "待截图",
                       font=font(26), fill=(150, 130, 110, 255))
                continue
            if row == "ingame":
                im = load_rgba(p).crop((INGAME_CROP[0], 0, INGAME_CROP[1], INGAME_H))
                ox, oy = int(cx - im.width / 2), int(yb - INGAME_H)
                img.alpha_composite(im, (ox, oy))
                d.rectangle([ox, oy, ox + im.width - 1, oy + im.height - 1], outline=(120, 108, 92, 255), width=2)
                continue
            im = load_rgba(p)
            if row == "greybox":
                a = np.asarray(im).copy()
                a[..., 3] = np.where(fg_mask(a, sil_for(row, name)), 255, 0)
                im = Image.fromarray(a, "RGBA")
            vx, vy = anchors[(row, name)]
            ox, oy = int(cx - vx), int(yb - vy)
            img.alpha_composite(im, (ox, oy))
            if row in ("original", "redraw"):
                draw_edges(d, im, p, offset=(ox, oy))
        y += rh

    os.makedirs(os.path.dirname(DEST), exist_ok=True)
    img.convert("RGB").save(DEST)
    print("saved", os.path.relpath(DEST, ROOT), img.size)


if __name__ == "__main__":
    main()
