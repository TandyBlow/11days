# -*- coding: utf-8 -*-
import sys, time
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_dec"
OUT.mkdir(parents=True, exist_ok=True)
cam_w = C.cell_corner_world(40, 45)
g = D.Game(OUT / "save", OUT / "player.log",
           extra=("-r60cam", f"{cam_w[0]:.3f},{cam_w[1]:.3f}", "-r60ortho", "5.0"))
names = []


def sn(name):
    g.snap(OUT / (name + ".jpg"))
    names.append(name)


g.click(1178, 829, wait=1.0)
g.click(638, 519, wait=0.8)
g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.4)
sn("d_start")
for i in range(1, 15):
    g.wheel_n(-120, 1, 750, 610, gap=0.03, wait=0.25)
    sn(f"d_{i:02d}")
# 回到起点验证
g.wheel_n(120, 13, 750, 610, gap=0.03, wait=0.4)
sn("d_back")
g.close()
font = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", 20)
cols = 4
tw, th = 1000, 300
rows = (len(names) + cols - 1) // cols
crop = (285, 450, 1265, 760)
sh = Image.new("RGB", (cols * tw, rows * (th + 26)), (0, 0, 0))
dr = ImageDraw.Draw(sh)
for i, n in enumerate(names):
    im = Image.open(OUT / (n + ".jpg")).convert("RGB").crop(crop).resize((tw, th))
    x, y = (i % cols) * tw, (i // cols) * (th + 26)
    dr.text((x + 4, y + 2), n, font=font, fill=(255, 255, 0))
    sh.paste(im, (x, y + 26))
sh.save(OUT / "sheet.jpg", quality=86)
print("frames", len(names))
