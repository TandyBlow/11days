"""不再给标题做底板 —— 改成给整个画面打光。

理由：任何框在标题后面的东西，在 686 尺寸下都会读成"卡片"。
但光/暗只要笼罩整个画面，标题就自动"在光里"，不需要底板。
- 左上：从太阳位置放射的暖光（screen 混合）
- 右侧：冷暗渐晕
- 字：米白，左缘被阳光洗亮、右缘掉进冷暗
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
import gen_logo7 as L7
import gen_logo11 as L11
import gen_logo21 as L21
import gen_logo22 as G22

OUT = L7.OUT
CREAM = (245, 240, 226)
SUN = (255, 226, 168)
COOL = (16, 26, 52)


def radial(size, cx, cy, r, color, amt, power=1.8):
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h
    d = np.sqrt(((u - cx) * (w / h)) ** 2 + (v - cy) ** 2)
    m = np.clip(1 - (d / r), 0, 1) ** power * amt
    return np.dstack([np.full((h, w), color[0]), np.full((h, w), color[1]),
                      np.full((h, w), color[2]), m * 255]).astype(np.uint8)


def side_dark(size, x0=0.72, color=COOL, amt=0.26):
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = xx / w
    m = np.clip((u - x0) / (1 - x0), 0, 1) ** 1.6 * amt
    return np.dstack([np.full((h, w), color[0]), np.full((h, w), color[1]),
                      np.full((h, w), color[2]), m * 255]).astype(np.uint8)


def tinted_glyphs(a, sun_amt=0.45, cool_amt=0.45):
    t = L11.paint(a, CREAM, edge_dark=0.18, noise_amt=0.09, seed=5)
    arr = np.asarray(t).astype(np.float32)
    h, w = a.size[::-1]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h
    warm = np.clip(1.2 - (u * 1.1 + v * 0.9), 0, 1)[..., None] * sun_amt
    cool = np.clip((u * 1.05 + v * 0.55) - 0.45, 0, 1)[..., None] * cool_amt
    rgb = arr[..., :3]
    rgb = rgb * (1 - warm) + np.array(SUN, np.float32) * warm
    rgb = rgb * (1 - cool) + np.array(COOL, np.float32) * cool
    arr[..., :3] = rgb
    return Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")


def compose(glyph_w=250, h_ratio=0.46, sun_amt=0.22, dark_amt=0.26, out=(686, 386)):
    cg = Image.open(L7.CG).convert("RGBA")
    cw, ch = cg.size

    # 场景光
    cg.alpha_composite(Image.fromarray(radial((cw, ch), 0.34, 0.12, 0.62, SUN, sun_amt), "RGBA"))
    cg.alpha_composite(Image.fromarray(side_dark((cw, ch), 0.70, COOL, dark_amt), "RGBA"))

    body = L21.vertical(G22.REG, glyph_w, ["第", "十一", "日"], 0.30, [-6, 0, 8], 6, 1.6)
    t = tinted_glyphs(body.getchannel("A"))
    th = int(ch * h_ratio)
    tw = int(t.width * th / t.height)
    t = t.resize((tw, th), Image.LANCZOS)
    cg.alpha_composite(t, (cw - tw - int(cw * 0.055), int(ch * 0.06)))
    return cg.convert("RGB").resize(out, Image.LANCZOS)


V = [("S1 光轻", dict(sun_amt=0.16, dark_amt=0.20)),
     ("S2 光重", dict(sun_amt=0.28, dark_amt=0.34))]

rows = []
for label, kw in V:
    img = compose(**kw)
    bar = Image.new("RGB", (686, 20), (24, 26, 30))
    ImageDraw.Draw(bar).text((10, 3), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 13), fill=(235, 235, 235))
    row = Image.new("RGB", (686, 406), (24, 26, 30))
    row.paste(bar, (0, 0)); row.paste(img, (0, 20))
    rows.append(row)

sheet = Image.new("RGB", (686, 406 * len(rows)), (24, 26, 30))
for i, r in enumerate(rows):
    sheet.paste(r, (0, i * 406))
sheet.save(os.path.join(OUT, "_logo27_sheet.jpg"), quality=86, optimize=True)
print("ok", os.path.getsize(os.path.join(OUT, "_logo27_sheet.jpg")) // 1024, "KB")


def compose_dark(h_ratio=0.46, sun_amt=0.22, dark_amt=0.26, glyph_warm=0.30, glyph_cool=0.30):
    """深色字 + 整屏打光：保住辨识度，光暗交给场景。"""
    cg = Image.open(L7.CG).convert("RGBA")
    cw, ch = cg.size
    cg.alpha_composite(Image.fromarray(radial((cw, ch), 0.34, 0.12, 0.62, SUN, sun_amt), "RGBA"))
    cg.alpha_composite(Image.fromarray(side_dark((cw, ch), 0.70, COOL, dark_amt), "RGBA"))

    body = L21.vertical(G22.REG, 250, ["第", "十一", "日"], 0.30, [-6, 0, 8], 6, 1.6)
    t = L11.paint(body.getchannel("A"), (28, 44, 54), edge_dark=0.30, noise_amt=0.13, seed=11)
    arr = np.asarray(t).astype(np.float32)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h
    warm = np.clip(1.25 - (u * 1.15 + v * 0.95), 0, 1)[..., None] * glyph_warm
    cool = np.clip((u * 1.02 + v * 0.7) - 0.5, 0, 1)[..., None] * glyph_cool
    rgb = arr[..., :3]
    rgb = rgb * (1 - warm) + np.array((120, 96, 52), np.float32) * warm   # 墨里透出一点暖
    rgb = rgb * (1 - cool) + np.array((10, 18, 40), np.float32) * cool
    arr[..., :3] = rgb
    t = Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA")

    th = int(ch * h_ratio)
    tw = int(t.width * th / t.height)
    t = t.resize((tw, th), Image.LANCZOS)
    cg.alpha_composite(t, (cw - tw - int(cw * 0.055), int(ch * 0.06)))
    return cg.convert("RGB").resize((686, 386), Image.LANCZOS)


def export_glyph(path, glyph_warm=0.30, glyph_cool=0.30):
    body = L21.vertical(G22.REG, 250, ["第", "十一", "日"], 0.30, [-6, 0, 8], 6, 1.6)
    t = L11.paint(body.getchannel("A"), (28, 44, 54), edge_dark=0.30, noise_amt=0.13, seed=11)
    arr = np.asarray(t).astype(np.float32)
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u, v = xx / w, yy / h
    warm = np.clip(1.25 - (u * 1.15 + v * 0.95), 0, 1)[..., None] * glyph_warm
    cool = np.clip((u * 1.02 + v * 0.7) - 0.5, 0, 1)[..., None] * glyph_cool
    rgb = arr[..., :3]
    rgb = rgb * (1 - warm) + np.array((120, 96, 52), np.float32) * warm
    rgb = rgb * (1 - cool) + np.array((10, 18, 40), np.float32) * cool
    arr[..., :3] = rgb
    Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGBA").save(path)
    return Image.open(path).size


if __name__ == "__main__":
    print("glyph", export_glyph(os.path.join(OUT, "_logo27_glyph.png")))
    rows = []
    for label, kw in (("T1 深色字 + 光轻", dict(sun_amt=0.16, dark_amt=0.20)),
                      ("T2 深色字 + 光重", dict(sun_amt=0.30, dark_amt=0.36))):
        img = compose_dark(**kw)
        bar = Image.new("RGB", (686, 20), (24, 26, 30))
        ImageDraw.Draw(bar).text((10, 3), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 13), fill=(235, 235, 235))
        row = Image.new("RGB", (686, 406), (24, 26, 30))
        row.paste(bar, (0, 0)); row.paste(img, (0, 20))
        rows.append(row)
    sheet = Image.new("RGB", (686, 406 * len(rows)), (24, 26, 30))
    for i, r in enumerate(rows):
        sheet.paste(r, (0, i * 406))
    sheet.save(os.path.join(OUT, "_logo27b_sheet.jpg"), quality=86, optimize=True)
    print("ok", os.path.getsize(os.path.join(OUT, "_logo27b_sheet.jpg")) // 1024, "KB")
