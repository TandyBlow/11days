"""粗一点、但保持"手绘插画世界"的调性：换真正有分量的中文标题字。
Y1 站酷庆科黄油体（粗、圆润）
Y2 站酷快乐体（更童趣）
Y3 得意黑 + 左上暖光边（对照：把光照对上去会不会更融）
"""
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo11 as L11
import gen_logo13 as L13

FT = r"C:/Users/26494/AppData/Local/Temp/fonts"
SMILEY = os.path.join(FT, "smiley/SmileySans-Oblique.ttf")
HUANGYOU = os.path.join(FT, "ZCOOLQingKeHuangYou.ttf")
KUAILE = os.path.join(FT, "ZCOOLKuaiLe.ttf")
OUT = L7.OUT
INK = (12, 45, 62)


def warm_rim(t):
    """左上边缘加一层暖光，和画里左上的太阳对上。"""
    a = t.getchannel("A")
    soft = a.filter(ImageFilter.GaussianBlur(3))
    import numpy as np
    sa = np.asarray(soft, np.float32) / 255.0
    aa = np.asarray(a, np.float32) / 255.0
    ring = np.clip(sa - aa, 0, 1)
    dx = np.roll(aa, 2, axis=1)
    lit = np.clip(ring * (1.0 - dx), 0, 1) * 0.55
    glow = Image.fromarray((lit * 255).astype("uint8"), "L").filter(ImageFilter.GaussianBlur(1.2))
    layer = Image.new("RGBA", t.size, (255, 226, 180, 0))
    layer.putalpha(glow)
    out = t.copy()
    out.alpha_composite(layer)
    return out


def make(font, size, tracking, rim=False, printed=0.0):
    a = L13.glyph(font, size, tracking, bold_radius=0.0, blur=1.0)
    t = L11.paint(a, INK, edge_dark=0.22, noise_amt=0.10)
    if rim:
        t = warm_rim(t)
    if printed > 0:
        sh = t.getchannel("A").point(lambda v: int(v * printed)).filter(ImageFilter.GaussianBlur(2.5))
        base = Image.new("RGBA", (t.width + 8, t.height + 10), (0, 0, 0, 0))
        shadow = Image.new("RGBA", base.size, (0, 0, 0, 0))
        shadow.paste(Image.merge("RGBA", (Image.new("L", t.size, 6), Image.new("L", t.size, 24),
                                          Image.new("L", t.size, 32), sh)), (5, 7))
        base.alpha_composite(shadow); base.alpha_composite(t, (1, 1)); t = base
    ref = L7.reflection(t, opacity=0.66, blur=2.0, decay=2.0, sharp=0.5)
    body = Image.new("RGBA", (t.width, t.height + ref.height + 6), (0, 0, 0, 0))
    body.alpha_composite(t, (0, 0))
    body.alpha_composite(ref, (0, t.height + 4))
    body.alpha_composite(L7.waterline(t.width - 40), (20, t.height + 1))
    return body


V = [
    ("Y1 庆科黄油体", make(HUANGYOU, 250, 4)),
    ("Y2 站酷快乐体", make(KUAILE, 250, 4)),
    ("Y3 得意黑 + 暖光边", make(SMILEY, 300, 6, rim=True, printed=0.45)),
]

rows = []
for label, body in V:
    img = L11.mock(body).resize((686, 386), Image.LANCZOS)
    bar = Image.new("RGB", (686, 20), (24, 26, 30))
    ImageDraw.Draw(bar).text((10, 3), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 13), fill=(235, 235, 235))
    row = Image.new("RGB", (686, 406), (24, 26, 30))
    row.paste(bar, (0, 0)); row.paste(img, (0, 20))
    rows.append(row)

sheet = Image.new("RGB", (686, 406 * len(rows)), (24, 26, 30))
for i, r in enumerate(rows):
    sheet.paste(r, (0, i * 406))
sheet.save(os.path.join(OUT, "_logo14_sheet.jpg"), quality=84, optimize=True)
print("ok", os.path.getsize(os.path.join(OUT, "_logo14_sheet.jpg")) // 1024, "KB")
