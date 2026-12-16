# -*- coding: utf-8 -*-
import sys, time
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_wheel"
OUT.mkdir(parents=True, exist_ok=True)
cam_w = C.cell_corner_world(40, 40)
g = D.Game(OUT / "save", OUT / "player.log",
           extra=("-r60cam", f"{cam_w[0]:.3f},{cam_w[1]:.3f}", "-r60ortho", "5.0"))
d = g.d
names = []


def sn(name):
    g.snap(OUT / (name + ".jpg"))
    names.append(name)


sn("00_start")
g.click(1178, 829, wait=1.0)
g.click(543, 519, wait=0.8)
sn("c_00")
for i in range(1, 15):
    g.wheel(-120, 750, 610, wait=0.25)
    sn(f"c_{i:02d}")
g.click(638, 519, wait=0.8)
sn("d_00")
for i in range(1, 15):
    g.wheel(-120, 750, 610, wait=0.25)
    sn(f"d_{i:02d}")
g.close()
font = ImageFont.truetype("C:/Windows/Fonts/msyhbd.ttc", 20)
cols = 4
tw, th = 768, 432
rows = (len(names) + cols - 1) // cols
sh = Image.new("RGB", (cols * tw, rows * th), (0, 0, 0))
dr = ImageDraw.Draw(sh)
for i, n in enumerate(names):
    im = Image.open(OUT / (n + ".jpg")).convert("RGB").resize((tw, th))
    x, y = (i % cols) * tw, (i // cols) * th
    sh.paste(im, (x, y))
    dr.rectangle([x, y, x + 80, y + 26], fill=(0, 0, 0))
    dr.text((x + 4, y + 2), n, font=font, fill=(255, 255, 0))
sh.save(OUT / "sheet.jpg", quality=85)
print("frames", len(names))
