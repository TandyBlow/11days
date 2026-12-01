"""标题对比方案：只改对比策略，不改造型。

A 深青墨 / B 暖褐 / C 深青墨+更大+更清透的倒影
在同一张 CG 上按真实缩放（1920 画布 → 686 实拍宽）叠出来对比。
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

BASE = r"D:/others/TapTapGameJam/11days_2"
CG = os.path.join(BASE, "Library/_cg_clean.png")
OUT = os.path.join(BASE, "Library")
FT = r"C:/Users/26494/AppData/Local/Temp/fonts"
BRUSH = os.path.join(FT, "MaShanZheng-Regular.ttf")

TITLE = "第十一日"
SIZE = 300
TRACK = 10
PAD = 120


def draw_title(text, size, color, tracking=TRACK):
    font = ImageFont.truetype(BRUSH, size)
    probe = ImageDraw.Draw(Image.new("RGBA", (8, 8)))
    adv = [probe.textlength(c, font=font) for c in text]
    bb = probe.textbbox((0, 0), text, font=font, anchor="la")
    w = int(sum(adv) + tracking * (len(text) - 1)) + PAD * 2
    h = int(bb[3] - bb[1]) + PAD * 2
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    x = PAD
    for c, a in zip(text, adv):
        d.text((x, PAD - bb[1]), c, font=font, fill=color, anchor="la")
        x += a + tracking
    return img


def wave(img, amp=8.0, cycles=2.6, phase=0.4):
    w, h = img.size
    out = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    for y in range(h):
        t = y / max(1, h - 1)
        shift = amp * (t ** 1.4) * np.sin(2 * np.pi * cycles * t + phase)
        out.paste(img.crop((0, y, w, y + 1)), (int(round(shift)), y))
    return out


def reflection(img, squash=0.60, opacity=0.60, blur=2.2, decay=1.8, rust=(150, 62, 46), rust_amt=0.75, sharp=0.35):
    w, h = img.size
    ref = img.transpose(Image.FLIP_TOP_BOTTOM).resize((w, max(1, int(h * squash))), Image.LANCZOS)
    ref = wave(ref, amp=8.0, cycles=2.6)
    arr = np.asarray(ref).astype(np.float32)
    rows = arr.shape[0]
    yy = np.linspace(0, 1, rows)[:, None, None]
    xx = np.linspace(0, 1, arr.shape[1])[None, :, None]

    # 锈红只渗进最右那个字的倒影，且集中在贴水线处
    vy = np.clip(1.0 - yy / 0.5, 0, 1) ** 0.8
    vx = np.clip((xx - 0.74) / 0.26, 0, 1)
    mix = vy * vx * rust_amt
    arr[:, :, :3] = arr[:, :, :3] * (1 - mix) + np.array(rust, np.float32) * mix

    fade = np.clip(1 - yy[:, :, 0], 0, 1) ** decay * opacity
    arr[:, :, 3] *= fade
    out = Image.fromarray(arr.clip(0, 255).astype(np.uint8))

    # 两条通道叠加：上面一小段清晰，整体一层散开的
    crisp = out.filter(ImageFilter.GaussianBlur(blur * 0.55))
    soft = out.filter(ImageFilter.GaussianBlur(blur * 1.9))
    merged = Image.new("RGBA", out.size, (0, 0, 0, 0))
    merged.alpha_composite(soft)
    cap = out.crop((0, 0, out.width, int(out.height * 0.45)))
    cap = cap.filter(ImageFilter.GaussianBlur(blur * 0.55))
    cap.putalpha(cap.getchannel("A").point(lambda v: int(v * sharp)))
    merged.alpha_composite(cap)
    return merged


def waterline(w, alpha=60):
    layer = Image.new("RGBA", (w, 4), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for i, a in enumerate([0, alpha, alpha, 0]):
        d.line((0, i, w, i), fill=(230, 249, 255, a))
    return layer


def compose(ink, size_ratio, top_ratio, right_ratio, ref_kw, cw=1920, ch=1080):
    title = draw_title(TITLE, SIZE, ink)
    title = title.crop(title.getbbox())
    ref = reflection(title, **ref_kw)

    body = Image.new("RGBA", (title.width, title.height + ref.height + 6), (0, 0, 0, 0))
    body.alpha_composite(title, (0, 0))
    body.alpha_composite(ref, (0, title.height + 4))
    body.alpha_composite(waterline(title.width - 40), (20, title.height + 1))

    cg = Image.open(CG).convert("RGBA")
    tw = int(cw * size_ratio)
    body = body.resize((tw, int(body.height * tw / body.width)), Image.LANCZOS)
    cg.alpha_composite(body, (cw - tw - int(cw * right_ratio), int(ch * top_ratio)))
    return cg.convert("RGB")


VARIANTS = [
    ("A  深青墨", dict(ink=(12, 45, 62, 246), size_ratio=0.33, top_ratio=0.075, right_ratio=0.055,
                    ref_kw=dict(opacity=0.62, blur=2.4, decay=1.9, sharp=0.4))),
    ("B  暖褐", dict(ink=(78, 50, 32, 246), size_ratio=0.33, top_ratio=0.075, right_ratio=0.055,
                  ref_kw=dict(opacity=0.62, blur=2.4, decay=1.9, sharp=0.4, rust=(150, 62, 46), rust_amt=0.55))),
    ("C  大一号 + 清透倒影", dict(ink=(12, 45, 62, 246), size_ratio=0.365, top_ratio=0.06, right_ratio=0.045,
                            ref_kw=dict(opacity=0.75, blur=1.7, decay=2.3, sharp=0.62))),
]

def export_final(path):
    title = draw_title(TITLE, SIZE, (12, 45, 62, 246))
    title = title.crop(title.getbbox())
    ref = reflection(title, opacity=0.66, blur=2.0, decay=2.0, sharp=0.5)
    body = Image.new("RGBA", (title.width, title.height + ref.height + 6), (0, 0, 0, 0))
    body.alpha_composite(title, (0, 0))
    body.alpha_composite(ref, (0, title.height + 4))
    body.alpha_composite(waterline(title.width - 40), (20, title.height + 1))
    body.save(path)
    return body.size


if __name__ == "__main__":
    print("final", export_final(os.path.join(OUT, "_logo8_asset.png")))
    rows = []
    for label, kw in VARIANTS:
        img = compose(**kw)
        small = img.resize((600, 338), Image.LANCZOS)
        bar = Image.new("RGB", (600, 22), (24, 26, 30))
        ImageDraw.Draw(bar).text((10, 4), label, font=ImageFont.truetype(r"C:/Windows/Fonts/msyh.ttc", 14),
                                 fill=(235, 235, 235))
        row = Image.new("RGB", (600, 360), (24, 26, 30))
        row.paste(bar, (0, 0))
        row.paste(small, (0, 22))
        rows.append(row)
        img.resize((900, 506), Image.LANCZOS).save(os.path.join(OUT, "_logo7_%s.jpg" % label[0]), quality=84, optimize=True)

    sheet = Image.new("RGB", (600, 360 * len(rows)), (24, 26, 30))
    for i, r in enumerate(rows):
        sheet.paste(r, (0, i * 360))
    sheet.save(os.path.join(OUT, "_logo7_sheet.jpg"), quality=82, optimize=True)
    print("ok", os.path.getsize(os.path.join(OUT, "_logo7_sheet.jpg")) // 1024, "KB")
