# -*- coding: utf-8 -*-
"""Compose annotated frames from the automated FreeBuild interaction run and encode an mp4."""
from pathlib import Path
import subprocess
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = ROOT / "_simshots/r53/interact"
VDIR = SRC / "video"
VDIR.mkdir(parents=True, exist_ok=True)
OUT_MP4 = SRC / "R53_交互验证录屏.mp4"

STEPS = [
    ("00_start", 2.2, "起点：自由建造模式，草地上已放置一段道路"),
    ("01_preview_valid", 2.8, "选中「庭院住宅·网格修正 8×8」：悬停虚影 + 绿色可建格，入口小径朝向道路"),
    ("02_preview_blocked", 2.4, "悬停到道路占用区域：虚影变红，提示「这里已经有建筑」"),
    ("03_placed", 2.6, "点击确认放置 (42,38)：与网格对齐、入口衔接道路"),
    ("04_carry_pickup", 2.2, "移动模式：拾起住宅（半透明跟随）"),
    ("05_carry_preview", 2.4, "移动到新址：虚影与绿色落位格"),
    ("06_moved", 2.4, "放下确认：坐标更新为 (43,39)"),
    ("07_demolish_select", 2.4, "拆除模式：第一次点击选中（红色高亮，再点确认）"),
    ("08_demolished", 2.2, "再次点击确认拆除（道路保留）"),
    ("09_undo_restored", 2.4, "撤销：住宅与坐标恢复"),
    ("10_cleared", 2.0, "自由建造「清空岛屿」"),
    ("11_loaded", 2.8, "「读取保存的布局」：住宅按保存坐标恢复"),
]

END_LINES = [
    "交互校验结果（自动驱动真实接口，相机 RT 截帧，无 HUD）",
    "预览：绿格可建 (42,38) / 占用格拒绝并给出原因「这里已经有建筑」  ✓",
    "放置：r53_warp04_8x8 @ (42,38)  ✓",
    "移动：拾起 → 新址预览 → 提交 @ (43,39)  ✓",
    "拆除：第一次选中红高亮 → 第二次确认拆除  ✓",
    "撤销：住宅 @ (43,39) 恢复  ✓",
    "存读档：清空后读取保存布局，住宅 @ (43,39) 恢复  ✓",
    "说明：鼠标点击/按键由测试钩子替代，落位/高亮/存档/加载走游戏原有代码路径。",
]

FONT = r"C:/Windows/Fonts/msyh.ttc"
FONT_B = r"C:/Windows/Fonts/msyhbd.ttc"


def font(sz, bold=False):
    return ImageFont.truetype(FONT_B if bold else FONT, sz)


def annotate(src_png, idx, total, caption):
    im = Image.open(src_png).convert("RGB").resize((1280, 720), Image.Resampling.LANCZOS)
    d = ImageDraw.Draw(im, "RGBA")
    d.rectangle([0, 720 - 84, 1280, 720], fill=(16, 18, 16, 200))
    d.text((26, 720 - 70), f"{idx}/{total}", font=font(24, True), fill=(255, 214, 120, 255))
    d.text((96, 720 - 66), caption, font=font(26), fill=(248, 246, 238, 255))
    d.text((24, 14), "R53 庭院住宅 · 自由建造交互验证（相机 RT 截帧，无 HUD）", font=font(19), fill=(255, 255, 255, 220))
    return im


def end_card():
    im = Image.new("RGB", (1280, 720), (22, 26, 22))
    d = ImageDraw.Draw(im)
    d.text((64, 64), END_LINES[0], font=font(34, True), fill=(255, 214, 120))
    y = 140
    for line in END_LINES[1:-1]:
        d.text((66, y), line, font=font(25), fill=(238, 240, 232))
        y += 56
    y += 20
    for line in [END_LINES[-1][i:i + 46] for i in range(0, len(END_LINES[-1]), 46)]:
        d.text((66, y), line, font=font(20), fill=(176, 186, 176))
        y += 32
    return im


def main():
    for f in VDIR.glob("f_*.png"):
        f.unlink()
    lines = []
    n = len(STEPS)
    for i, (name, dur, cap) in enumerate(STEPS):
        im = annotate(SRC / (name + ".png"), i + 1, n, cap)
        p = VDIR / f"f_{i:02d}.png"
        im.save(p)
        lines.append(f"file '{p.as_posix()}'\nduration {dur}")
    p = VDIR / f"f_{n:02d}.png"
    end_card().save(p)
    lines.append(f"file '{p.as_posix()}'\nduration 4.5")
    lines.append(f"file '{p.as_posix()}'")
    lst = VDIR / "list.txt"
    lst.write_text("\n".join(lines) + "\n", encoding="utf-8")
    cmd = ["ffmpeg", "-y", "-f", "concat", "-safe", "0", "-i", str(lst),
           "-vf", "fps=25,format=yuv420p", "-c:v", "libx264", "-preset", "medium", "-crf", "23",
           "-movflags", "+faststart", str(OUT_MP4)]
    r = subprocess.run(cmd, capture_output=True, text=True)
    print("ffmpeg rc", r.returncode, OUT_MP4.stat().st_size if OUT_MP4.exists() else 0)
    if r.returncode != 0:
        print(r.stderr[-1200:])


if __name__ == "__main__":
    main()
