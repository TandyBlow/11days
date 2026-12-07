# -*- coding: utf-8 -*-
"""Compose the R41 sign-off contact sheets from _simshots/r41.

Run with: python -I Tools/r41_signoff_sheets.py
"""
from __future__ import annotations

import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SHOTS = os.path.join(ROOT, "_simshots", "r41")
OUT = os.path.join(ROOT, "ArtSource", "R41Evidence")
CELL_W = 640
LABEL_H = 34
PAD = 10
BG = (28, 26, 24)
INK = (232, 226, 212)


def label(text: str) -> Image.Image:
    im = Image.new("RGB", (CELL_W, LABEL_H), BG)
    d = ImageDraw.Draw(im)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    except Exception:
        font = ImageFont.load_default()
    d.text((8, 6), text, fill=INK, font=font)
    return im


def cell(name: str, text: str) -> Image.Image:
    path = os.path.join(SHOTS, name + ".png")
    im = Image.open(path).convert("RGB")
    h = round(im.height * CELL_W / im.width)
    im = im.resize((CELL_W, h), Image.LANCZOS)
    frame = Image.new("RGB", (CELL_W, h + LABEL_H), BG)
    frame.paste(im, (0, LABEL_H))
    d = ImageDraw.Draw(frame)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    except Exception:
        font = ImageFont.load_default()
    d.text((8, 7), text, fill=INK, font=font)
    return frame


def grid(rows: list[list[tuple[str, str]]], title: str, out_name: str) -> None:
    cells = [[cell(n, t) for n, t in row] for row in rows]
    col_w = max(c.width for row in cells for c in row)
    row_hs = [max(c.height for c in row) for row in cells]
    total_w = col_w * max(len(row) for row in cells) + PAD * (max(len(row) for row in cells) + 1)
    total_h = sum(row_hs) + PAD * (len(cells) + 1) + 54
    sheet = Image.new("RGB", (total_w, total_h), BG)
    d = ImageDraw.Draw(sheet)
    try:
        big = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 26)
    except Exception:
        big = ImageFont.load_default()
    d.text((PAD, 16), title, fill=INK, font=big)
    y = 54 + PAD
    for row, rh in zip(cells, row_hs):
        x = PAD
        for c in row:
            sheet.paste(c, (x, y))
            x += col_w + PAD
        y += rh + PAD
    path = os.path.join(OUT, out_name)
    os.makedirs(OUT, exist_ok=True)
    sheet.save(path)
    print("wrote", path, sheet.size)


def main() -> None:
    grid([
        [("R41_p3n_initial_island_day_warp", "空岛 第1日 白天"), ("R41_p3n_initial_island_dusk_warp", "空岛 第1日 黄昏"), ("R41_p3n_initial_island_night_warp", "空岛 第1日 夜晚")],
        [("R41_stage_early_dense_day", "初期 第2日 280人 白天"), ("R41_stage_early_dense_dusk", "初期 第2日 黄昏"), ("R41_stage_early_dense_night", "初期 第2日 夜晚")],
        [("R41_p4_dense_island_day", "密集 第9日 白天"), ("R41_p4_dense_island_dusk", "密集 第9日 黄昏"), ("R41_p4_dense_island_night", "密集 第9日 夜晚")],
    ], "R41 签核 · 三阶段 × 昼昏夜（同机位 3.75）", "R41_SIGNOFF_STAGES.png")

    grid([
        [("R41_p2r_oldplaza_day", "旧道路砖（规则）"), ("R41_p2t_plaza_day_glowfix", "新水彩石板（当前）")],
        [("R41_p2s_plaza_night_warm", "夜光修复前：屋顶光斑"), ("R41_p2t_plaza_night_glowfix", "夜光修复后：锚点窗光")],
        [("R41_p3j_townedge_day_softshadow", "硬剪影阴影"), ("R41_p3k_townedge_day_tufts", "柔化阴影 + 草簇变化")],
        [("R41_p3m_initial_island_day", "草地条带（域扭曲前）"), ("R41_p3n_initial_island_day_warp", "域扭曲后（当前）")],
    ], "R41 签核 · 改动前后同机位对照", "R41_SIGNOFF_BEFORE_AFTER.png")

    grid([
        [("R41_p4_end_seq_00", "第十日 战斗"), ("finale_frames/end1_160", "坏结局 CG"), ("finale_frames/end2_95", "坏结局 统计（建筑 0/46）")],
        [("good1080b/r25_defense_r41good1080b_s0_ending", "好结局 记忆镜头"), ("true/r25_defense_r41true_s0_ending", "真结局 CG"), ("true1080b/r25_defense_r41true1080b_s0_stats", "真结局 统计 1080p")],
    ], "R41 签核 · 第十日与三种结局", "R41_SIGNOFF_ENDING.png")


if __name__ == "__main__":
    main()
