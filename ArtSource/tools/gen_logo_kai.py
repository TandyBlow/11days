"""楷书常规字重 + 适度叠墨：找"有分量但不工业"的那个点。
C1 常规+叠墨1.6 高44% / C2 同上 高48% / C3 Light+叠墨3.2 高44%（对照）
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo21 as L21

FT = r"C:/Users/26494/AppData/Local/Temp/fonts"
REG = os.path.join(FT, "LXGWWenKaiLite-Regular.ttf")
LIGHT = os.path.join(FT, "LXGWWenKaiLite-Light.ttf")
OUT = L7.OUT


def build(font_path, bold_radius, track=6, gap_ratio=0.30):
    return L21.vertical(font_path, 250, ["第", "十一", "日"], gap_ratio, [-6, 0, 8], track, bold_radius)


V = [
    ("C1 常规 + 叠墨1.6 / 44%", REG, 1.6, 0.44),
    ("C2 常规 + 叠墨1.6 / 48%", REG, 1.6, 0.48),
    ("C3 Light + 叠墨3.2 / 44%", LIGHT, 3.2, 0.44),
]

rows = []
for label, font, rad, hr in V:
    body = build(font, rad)
    body.save(os.path.join(OUT, "_logo22_%s.png" % label[2]))
    print(label, body.size)
    img = L21.mock(body, hr)
    bar = Image.new("RGB", (686, 20), (24, 26, 30))
    ImageDraw.Draw(bar).text((10, 3), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 13), fill=(235, 235, 235))
    row = Image.new("RGB", (686, 406), (24, 26, 30))
    row.paste(bar, (0, 0)); row.paste(img, (0, 20))
    rows.append(row)

sheet = Image.new("RGB", (686, 406 * len(rows)), (24, 26, 30))
for i, r in enumerate(rows):
    sheet.paste(r, (0, i * 406))
sheet.save(os.path.join(OUT, "_logo22_sheet.jpg"), quality=86, optimize=True)
print("ok", os.path.getsize(os.path.join(OUT, "_logo22_sheet.jpg")) // 1024, "KB")
