"""换字形方向：现在的马善政太锋利，试更软的楷书手写体。
G1 霞鹜文楷 Light / G2 霞鹜文楷 + 更软边缘 / G3 马善政 + 柔化（对照）
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7

FT = r"C:/Users/26494/AppData/Local/Temp/fonts"
WENKAI = os.path.join(FT, "LXGWWenKaiLite-Light.ttf")
BRUSH = L7.BRUSH
OUT = L7.OUT


def soften(img, blur=0.8, gain=1.45, grow=1):
    """柔化边缘但不掏空笔画：先胀一圈让笔画有肉，再模糊，最后把 alpha 拉回来。"""
    if grow > 0:
        a = img.getchannel("A").filter(ImageFilter.MaxFilter(grow * 2 + 1))
        img.putalpha(a)
    b = img.filter(ImageFilter.GaussianBlur(blur))
    a = b.getchannel("A").point(lambda v: min(255, int(v * gain)))
    b.putalpha(a)
    return b


def build(font_path, ink, size=300, tracking=10, blur=0.8, gain=1.45, grow=1):
    t = L7.draw_title(L7.TITLE, size, ink, tracking, font_path=font_path)
    t = t.crop(t.getbbox())
    if blur > 0:
        t = soften(t, blur, gain, grow)
    ref = L7.reflection(t, opacity=0.66, blur=2.0, decay=2.0, sharp=0.5)
    body = Image.new("RGBA", (t.width, t.height + ref.height + 6), (0, 0, 0, 0))
    body.alpha_composite(t, (0, 0))
    body.alpha_composite(ref, (0, t.height + 4))
    body.alpha_composite(L7.waterline(t.width - 40), (20, t.height + 1))
    return body


def mock(body, size_ratio=0.33, top_ratio=0.075, right_ratio=0.055, cw=1920, ch=1080):
    cg = Image.open(L7.CG).convert("RGBA")
    tw = int(cw * size_ratio)
    body = body.resize((tw, int(body.height * tw / body.width)), Image.LANCZOS)
    cg.alpha_composite(body, (cw - tw - int(cw * right_ratio), int(ch * top_ratio)))
    return cg.convert("RGB")


INK = (12, 45, 62, 246)
V = [
    ("G1 文楷 Light", dict(font_path=WENKAI, ink=INK, blur=0.8, gain=1.45, tracking=10)),
    ("G2 文楷 更软", dict(font_path=WENKAI, ink=INK, blur=1.3, gain=1.6, tracking=14, size=310)),
    ("G3 马善政 柔化", dict(font_path=BRUSH, ink=INK, blur=1.1, gain=1.35, tracking=10)),
]

FINAL = dict(font_path=WENKAI, ink=INK, blur=1.3, gain=1.6, tracking=14, size=310, grow=1)
build(**FINAL).save(os.path.join(OUT, "_logo10_asset.png"))
print("final", Image.open(os.path.join(OUT, "_logo10_asset.png")).size)

rows = []
for label, kw in V:
    img = mock(build(**kw))
    s = img.resize((600, 338), Image.LANCZOS)
    bar = Image.new("RGB", (600, 22), (24, 26, 30))
    ImageDraw.Draw(bar).text((10, 4), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 14), fill=(235, 235, 235))
    row = Image.new("RGB", (600, 360), (24, 26, 30))
    row.paste(bar, (0, 0)); row.paste(s, (0, 22))
    rows.append(row)
    img.crop((int(img.width * 0.55), 0, img.width, int(img.height * 0.30))).resize((760, 324), Image.LANCZOS)\
        .save(os.path.join(OUT, "_logo9_%s.jpg" % label[:2]), quality=88, optimize=True)

sheet = Image.new("RGB", (600, 360 * len(rows)), (24, 26, 30))
for i, r in enumerate(rows):
    sheet.paste(r, (0, i * 360))
sheet.save(os.path.join(OUT, "_logo9_sheet.jpg"), quality=82, optimize=True)
print("ok", os.path.getsize(os.path.join(OUT, "_logo9_sheet.jpg")) // 1024, "KB")
