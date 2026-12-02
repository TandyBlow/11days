from PIL import Image, ImageDraw, ImageFilter
import math
import os

OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\ui"
os.makedirs(OUT, exist_ok=True)
S = 2

GOLD = (196, 158, 92, 255)
GOLD_HI = (232, 202, 142, 255)
INK = (58, 47, 40, 255)
TEAL = (47, 127, 120, 255)
TERRA = (184, 95, 74, 255)
PAPER_TOP = (252, 244, 228, 255)
PAPER_BOT = (238, 222, 198, 255)


def canvas(w, h):
    return Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))


def rr(draw, box, radius, fill):
    draw.rounded_rectangle([int(v * S) for v in box], radius=int(radius * S), fill=fill)


def gradient_panel(w, h, radius, top, bottom, border=3, shadow=True):
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    if shadow:
        sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
        sd = ImageDraw.Draw(sh)
        sd.rounded_rectangle([8 * S, 10 * S, (w - 8) * S, (h - 2) * S], radius=radius * S, fill=(46, 36, 28, 46))
        im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(6 * S)))
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([4 * S, 4 * S, (w - 4) * S, (h - 10) * S], radius=radius * S, fill=255)
    grad = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    for y in range(im.size[1]):
        t = y / max(1, im.size[1] - 1)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(4))
        gd.line([(0, y), (im.size[0], y)], fill=c)
    im.paste(grad, (0, 0), mask)
    # 金色内框
    d.rounded_rectangle([4 * S, 4 * S, (w - 4) * S, (h - 10) * S], radius=radius * S,
                        outline=GOLD, width=int(border * S))
    # 顶部柔光
    hi = Image.new("RGBA", im.size, (0, 0, 0, 0))
    hd = ImageDraw.Draw(hi)
    hd.rounded_rectangle([12 * S, 10 * S, (w - 12) * S, 40 * S], radius=radius * S, fill=(255, 252, 240, 42))
    im.alpha_composite(hi)
    return im


def finish(im, name, w, h):
    im = im.resize((w, h), Image.LANCZOS)
    im.save(os.path.join(OUT, name))
    print(name, im.size)


# 主面板（建造菜单/通用大面板）
finish(gradient_panel(900, 290, 20, PAPER_TOP, PAPER_BOT, 3), "ui_panel.png", 900, 290)

# 建筑卡片
finish(gradient_panel(170, 190, 14, (255, 249, 236, 255), (238, 224, 202, 255), 2), "ui_item_card.png", 170, 190)

# 标签
im = gradient_panel(150, 56, 22, (252, 244, 228, 255), (232, 214, 188, 255), 2)
finish(im, "ui_tab.png", 150, 56)

# 通用按钮
im = gradient_panel(420, 110, 42, (255, 248, 232, 255), (236, 218, 190, 255), 3)
finish(im, "ui_button.png", 420, 110)

# 日期牌：纸面 + 金角（紧凑版，去掉大片空白）
im = gradient_panel(320, 220, 18, (253, 246, 231, 255), (240, 224, 198, 255), 3)
d = ImageDraw.Draw(im)
# 左上角太阳标记
d.ellipse([22 * S, 22 * S, 52 * S, 52 * S], outline=GOLD, width=int(2.2 * S))
d.ellipse([31 * S, 31 * S, 43 * S, 43 * S], fill=(226, 186, 108, 255))
# 底部一条淡金线
d.line([(24 * S, 160 * S), (296 * S, 160 * S)], fill=(210, 178, 116, 150), width=int(1.6 * S))
finish(im, "ui_day_badge.png", 320, 220)

# 建造/拆除圆钮
def circle_button(name, ring, w=256, h=256):
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([18 * S, 22 * S, 238 * S, 242 * S], fill=(46, 36, 28, 55))
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(7 * S)))
    d.ellipse([16 * S, 14 * S, 240 * S, 238 * S], fill=(252, 243, 226, 255), outline=ring, width=int(5 * S))
    d.arc([28 * S, 26 * S, 228 * S, 226 * S], 200, 320, fill=(255, 252, 240, 180), width=int(5 * S))
    d.ellipse([46 * S, 44 * S, 210 * S, 208 * S], outline=(232, 206, 158, 120), width=int(1.6 * S))
    finish(im, name, w, h)

circle_button("ui_btn_build.png", TEAL)
circle_button("ui_btn_demolish.png", TERRA)

# 琪拉便签：纸面 + 顶部回形针/金色小钉
w, h = 520, 340
im = canvas(w, h)
d = ImageDraw.Draw(im)
sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
ImageDraw.Draw(sh).rounded_rectangle([14 * S, 18 * S, (w - 10) * S, (h - 4) * S], radius=10 * S, fill=(42, 32, 24, 62))
im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(8 * S)))
d.rounded_rectangle([10 * S, 10 * S, (w - 14) * S, (h - 12) * S], radius=10 * S,
                    fill=(252, 246, 232, 255), outline=(204, 174, 120, 255), width=int(2 * S))
# 纸纹
for i in range(18):
    y = 26 + i * 16
    d.line([(26 * S, y * S), ((w - 30) * S, y * S)], fill=(120, 96, 72, 12), width=int(1 * S))
# 顶部小钉
d.ellipse([(w // 2 - 10) * S, 2 * S, (w // 2 + 10) * S, 22 * S], fill=(224, 180, 104, 255), outline=(150, 112, 62, 255), width=int(1.4 * S))
d.ellipse([(w // 2 - 4) * S, 6 * S, (w // 2 + 2) * S, 12 * S], fill=(255, 240, 200, 220))
# 左上角引号
d.text((28 * S, 18 * S), "“", fill=(196, 158, 92, 150))
finish(im, "suggestion_note.png", w, h)
