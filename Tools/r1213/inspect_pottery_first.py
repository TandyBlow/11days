from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
import cv2

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213/ext_day10"
AR = ROOT / "Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE"
OUT = ROOT / "_r1213/audit/pottery"


def comp(im):
    return Image.alpha_composite(Image.new("RGBA", im.size, (245, 245, 240, 255)), im).convert("RGB")


def overlay(a, b):
    ma = np.array(a)[:, :, 3] >= 128
    mb = np.array(b)[:, :, 3] >= 128
    ov = np.zeros(ma.shape + (3,), dtype=np.uint8)
    ov[ma] = (220, 50, 50); ov[mb] = (40, 190, 210); ov[ma & mb] = (240, 236, 220)
    return Image.fromarray(ov)


def heat(a, b):
    da = np.abs(np.array(comp(a)).astype(np.int16) - np.array(comp(b)).astype(np.int16)).max(axis=2).astype(np.float32)
    return Image.fromarray(cv2.cvtColor(cv2.applyColorMap(np.clip(da * 2, 0, 255).astype(np.uint8), cv2.COLORMAP_INFERNO), cv2.COLOR_BGR2RGB))


new1 = Image.open(EXT / "animation/0001.png").convert("RGBA")
opt = Image.open(EXT / "Optional/0011.png").convert("RGBA")
a1 = Image.open(AR / "0011.png").convert("RGBA")
a2 = Image.open(AR / "0014.png").convert("RGBA")
tiles = [("new1 (formal damaged)", comp(new1)), ("opt0011", comp(opt)), ("A1 old second", comp(a1)), ("A2 third", comp(a2)),
         ("alpha new1(red) vs opt(cyan)", overlay(new1, opt)), ("diff new1 vs opt", heat(new1, opt)),
         ("alpha opt vs A2", overlay(opt, a2)), ("diff opt vs A2", heat(opt, a2))]
W, H = 520, 520
sheet = Image.new("RGB", (W * 4, H * 2), (240, 240, 235))
dr = ImageDraw.Draw(sheet)
for i, (label, im) in enumerate(tiles):
    t = im.resize((W, H), Image.LANCZOS)
    x, y = (i % 4) * W, (i // 4) * H
    sheet.paste(t, (x, y))
    dr.rectangle([x + 4, y + 4, x + 300, y + 28], fill=(20, 20, 20))
    dr.text((x + 10, y + 9), label, fill=(255, 255, 255))
sheet.save(OUT / "pottery_first_compare.png")
print("saved")
