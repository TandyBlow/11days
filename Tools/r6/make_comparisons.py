# -*- coding: utf-8 -*-
"""Build labeled side-by-side R5/R59/R6 comparison images."""
import os
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r6verify" / "compare_r6"
OUT.mkdir(parents=True, exist_ok=True)
R5 = Path(r"D:/others/TapTapGameJam/11days_mobile_ui_r5/_r5verify")
R59 = Path(r"D:/others/TapTapGameJam/11days_r59/_simshots/r59/shots/core")
V = ROOT / "_r6verify"
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def side(title, left, right, llabel, rlabel, name, height=540):
    if not (Path(left).exists() and Path(right).exists()):
        print("missing", name, Path(left).exists(), Path(right).exists())
        return
    ims = []
    for p in (left, right):
        im = Image.open(p).convert("RGB")
        w = int(im.width * height / max(1, im.height))
        ims.append(im.resize((w, height), Image.LANCZOS))
    gap = 12
    top = 74
    W = ims[0].width + ims[1].width + gap
    sheet = Image.new("RGB", (W, top + height + 18), (246, 243, 235))
    d = ImageDraw.Draw(sheet)
    d.text((16, 8), title, fill=(38, 45, 40), font=font(27))
    d.text((16, 44), llabel, fill=(47, 111, 106), font=font(18))
    d.text((ims[0].width + gap + 16, 44), rlabel, fill=(47, 111, 106), font=font(18))
    sheet.paste(ims[0], (0, top))
    sheet.paste(ims[1], (ims[0].width + gap, top))
    sheet.save(OUT / (name + ".jpg"), quality=86)
    print("saved", name, sheet.size)


def main():
    pairs = [
        ("水线主菜单：R5 基线 vs R6 整合", R5 / "rel_entry/full9_00_menu.png", V / "r5_entry_r6/full9_00_menu.png",
         "R5 发行版 e30afc0（同一菜单）", "R6 发行版 当前提交（同一菜单）", "cmp_r5_r6_menu"),
        ("序章牵手 CG：R5 基线 vs R6 整合", R5 / "rel_entry/full9_01_prologue_hand.png", V / "r5_entry_r6/full9_01_prologue_hand.png",
         "R5 发行版", "R6 发行版", "cmp_r5_r6_prologue"),
        ("日常经营界面 A：R5 基线 vs R6 整合", R5 / "rel_ref/ref_A_daily.png", V / "r5_ref_r6/ref_A_daily.png",
         "R5 发行版 r5_ref（2340×1080 RT）", "R6 发行版 r5_ref（同机位同分辨率）", "cmp_r5_r6_daily"),
        ("建造菜单 B：R5 基线 vs R6 整合", R5 / "rel_ref/ref_B_catalog.png", V / "r5_ref_r6/ref_B_catalog.png",
         "R5 发行版 r5_ref", "R6 发行版 r5_ref", "cmp_r5_r6_catalog"),
        ("放置预览 D：R5 基线 vs R6 整合", R5 / "rel_ref/ref_D_placement.png", V / "r5_ref_r6/ref_D_placement.png",
         "R5 发行版 r5_ref", "R6 发行版 r5_ref", "cmp_r5_r6_placement"),
        ("触控图鉴首页：R5 基线 vs R6 整合（同一操作步骤；R59/R60 新卡在后续页）", R5 / "rel_touch/touch_catalog.png", V / "r5_touch_r6/touch_catalog.png",
         "R5 发行版 r5_touch", "R6 发行版 r5_touch（同一操作步骤）", "cmp_r5_r6_touch_catalog"),
        ("R59 住宅画廊 16 栋：R59 基线 vs R6 实验室同机位", R59 / "gallery_16_o0.png", V / "perf/r6_gallery_out/gallery_16_o0.png",
         "R59 发行版 r59plan core", "R6 发行版 -r59 同一 plan 机位", "cmp_r59_r6_gallery16"),
        ("R59/R60 混合 118 栋：R59 基线 vs R6 整合", V / "perf/r59_out/perf_118.png", V / "perf/r6_out/perf_118.png",
         "R59 发行版 plan（118 栋合法布局）", "R6 发行版 -r59 同一 plan（同机位）", "cmp_r59_r6_perf118"),
    ]
    for title, l, r, ll, rl, name in pairs:
        side(title, l, r, ll, rl, name)


if __name__ == "__main__":
    main()
