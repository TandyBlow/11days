"""竖排第二稿：上一版太小、且「十一」并排挤成一坨。
这版按"占画面高度的比例"定尺寸，并且多试一种四行竖排（第/十/一/日）。
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo18 as L18

FT = r"C:/Users/26494/AppData/Local/Temp/fonts"
HUANGYOU = os.path.join(FT, "ZCOOLQingKeHuangYou.ttf")
OUT = L7.OUT


def mock_h(body, h_ratio=0.5, top=0.07, right=0.06, out=(686, 386)):
    cg = Image.open(L7.CG).convert("RGBA")
    cw, ch = cg.size
    th = int(ch * h_ratio)
    tw = int(body.width * th / body.height)
    b = body.resize((tw, th), Image.LANCZOS)
    cg.alpha_composite(b, (cw - tw - int(cw * right), int(ch * top)))
    return cg.convert("RGB").resize(out, Image.LANCZOS)


V = [
    ("W1 三行（第/十一/日）", L18.vertical(HUANGYOU, 250, ["第", "十一", "日"], 14, [-10, 0, 10]), 0.50),
    ("W2 四行（第/十/一/日）", L18.vertical(HUANGYOU, 250, ["第", "十", "一", "日"], 2, [0, 0, 0, 0]), 0.55),
    ("W3 四行 一收窄", L18.vertical(HUANGYOU, 250, ["第", "十", "一", "日"], 2, [0, 8, 0, -8]), 0.55),
]

rows = []
for label, body, hr in V:
    print(label, body.size)
    img = mock_h(body, h_ratio=hr)
    bar = Image.new("RGB", (686, 20), (24, 26, 30))
    ImageDraw.Draw(bar).text((10, 3), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 13), fill=(235, 235, 235))
    row = Image.new("RGB", (686, 406), (24, 26, 30))
    row.paste(bar, (0, 0)); row.paste(img, (0, 20))
    rows.append(row)

sheet = Image.new("RGB", (686, 406 * len(rows)), (24, 26, 30))
for i, r in enumerate(rows):
    sheet.paste(r, (0, i * 406))
sheet.save(os.path.join(OUT, "_logo19_sheet.jpg"), quality=86, optimize=True)
print("ok", os.path.getsize(os.path.join(OUT, "_logo19_sheet.jpg")) // 1024, "KB")
