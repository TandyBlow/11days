# -*- coding: utf-8 -*-
"""Sumi-e 复现：对照拼图（原材质/普通材质/跨资产）。"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "_simshots", "sumi_e_3d")
CAP = os.path.join(BASE, "captures")
CROSS = os.path.join(BASE, "cross")
VID = os.path.join(BASE, "video_first")
OUT = os.path.join(BASE, "sheets")
PANE = (960, 540)
BAR = 46
FONT = "C:/Windows/Fonts/msyh.ttc"


def pane(path, label):
    img = Image.new("RGB", (PANE[0], PANE[1] + BAR), (245, 245, 245))
    if os.path.exists(path):
        im = Image.open(path).convert("RGB").resize(PANE, Image.LANCZOS)
        img.paste(im, (0, 0))
    d = ImageDraw.Draw(img)
    f = ImageFont.truetype(FONT, 24)
    d.text((14, PANE[1] + 10), label, font=f, fill=(20, 20, 20))
    return img


def sheet(items, cols, name):
    rows = (len(items) + cols - 1) // cols
    w = cols * PANE[0]
    h = rows * (PANE[1] + BAR)
    out = Image.new("RGB", (w, h), (245, 245, 245))
    for i, (path, label) in enumerate(items):
        r, c = divmod(i, cols)
        out.paste(pane(path, label), (c * PANE[0], r * (PANE[1] + BAR)))
    os.makedirs(OUT, exist_ok=True)
    p = os.path.join(OUT, name)
    out.save(p)
    print("saved", p, out.size)


sheet([
    (os.path.join(CAP, "second_approach_original.png"),
     "Second Approach 原材质（随工程发布，红色中线为调试开关）"),
    (os.path.join(CAP, "second_approach_noline.png"),
     "Second Approach 关闭调试中线（目标观感）"),
    (os.path.join(CAP, "second_approach_lit.png"),
     "同一场景替换为 URP Lit（普通材质对照）"),
], 1 if "--onecol" in sys.argv else 3, "sheet_second_approach.png")

sheet([
    (os.path.join(CAP, "first_approach_original.png"),
     "First Approach 原材质（Blinn-Phong + Voronoi + 色阶）"),
    (os.path.join(CAP, "first_approach_lit.png"),
     "同一场景替换为 URP Lit（普通材质对照）"),
], 2, "sheet_first_approach.png")

sheet([
    (os.path.join(VID, "frame_0000.png"), "First Approach 运行 第 0 帧（方向光起始角度）"),
    (os.path.join(VID, "frame_0050.png"), "First Approach 运行 第 50 帧（光源旋转 5 秒后）"),
], 2, "sheet_light_rotation.png")

cross = [
    ("boat_attack_baseline.png", "Boat Attack FishermansBay 原始画面（URP Lit）"),
    ("sumi_selected_object.png", "Sumi-e 仅替换相机 60m 内较近网格（对象空间）"),
    ("sumi_all_object.png", "Sumi-e 替换全部不透明物体（对象空间）"),
    ("sumi_all_world.png", "Sumi-e 替换全部不透明物体（世界空间）"),
]
if os.path.exists(os.path.join(CROSS, "boat_attack_baseline.png")):
    sheet([(os.path.join(CROSS, f), l) for f, l in cross], 2, "sheet_cross_boat_attack.png")
else:
    print("cross captures not ready")
