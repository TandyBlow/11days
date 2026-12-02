from PIL import Image, ImageDraw, ImageFilter
import os

S = 4
W, H = 566, 594
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\tree_sample.png"
os.makedirs(os.path.dirname(OUT), exist_ok=True)

INK = (40, 56, 36, 255)
TRUNK = (132, 86, 56, 255)
TRUNK_DK = (96, 60, 40, 255)
TRUNK_HI = (182, 128, 84, 255)
LEAF_HI = (176, 210, 120, 255)
LEAF = (126, 172, 86, 255)
LEAF_DK = (82, 126, 66, 255)
LEAF_SH = (54, 94, 56, 255)

img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)


def P(points):
    return [(int(x * S), int(y * S)) for x, y in points]


def poly(points, fill):
    d.polygon(P(points), fill=fill)


def outline(points, color=INK, width=2.2):
    d.line(P(points + [points[0]]), fill=color, width=max(1, int(width * S)), joint="curve")


def ellipse_grad(box, top, bottom):
    x0, y0, x1, y1 = [int(v * S) for v in box]
    mask = Image.new("L", (W * S, H * S), 0)
    ImageDraw.Draw(mask).ellipse([x0, y0, x1, y1], fill=255)
    grad = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    h = max(1, y1 - y0)
    for y in range(y0, y1 + 1):
        t = (y - y0) / h
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(4))
        gd.line([(x0, y), (x1, y)], fill=c)
    from PIL import ImageChops
    grad.putalpha(ImageChops.multiply(grad.getchannel("A"), mask))
    img.alpha_composite(grad)


def soft_ellipse(center, size, color, blur=28):
    cx, cy = center
    w, h = size
    sh = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([(cx - w / 2) * S, (cy - h / 2) * S,
                               (cx + w / 2) * S, (cy + h / 2) * S], fill=color)
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(blur)))


soft_ellipse((304, 566), (420, 70), (38, 52, 30, 62), 24)

# 树干：底部粗、顶部收
trunk = [(256, 586), (296, 586), (304, 476), (316, 388), (292, 378),
         (282, 446), (272, 446), (262, 388), (236, 390), (250, 476)]
poly(trunk, TRUNK)
outline(trunk, INK, 2.2)
for i in range(5):
    x = 262 + i * 7
    d.line(P([(x, 574), (x + 2, 480)]), fill=TRUNK_DK, width=int(2 * S))
d.line(P([(266, 570), (270, 490)]), fill=TRUNK_HI, width=int(2 * S))
poly([(242, 586), (258, 574), (294, 574), (310, 586), (292, 591), (260, 591)], TRUNK_DK)
outline([(242, 586), (258, 574), (294, 574), (310, 586)], INK, 1.6)

# 树枝在树冠后面
for a, b in [((276, 446), (206, 356)), ((288, 438), (352, 344)),
             ((282, 420), (244, 326)), ((292, 424), (334, 302))]:
    d.line(P([a, b]), fill=TRUNK, width=int(8 * S))
    d.line(P([a, b]), fill=TRUNK_HI, width=int(2.2 * S))

# 树冠：后层深、前层亮；先画深色底盘再画亮面，避免内部黑线
clusters = [
    (286, 232, 196, 170, LEAF_DK, LEAF_SH),
    (198, 280, 150, 130, LEAF_DK, LEAF_SH),
    (370, 278, 154, 132, LEAF_DK, LEAF_SH),
    (232, 190, 132, 112, LEAF, LEAF_DK),
    (342, 196, 128, 110, LEAF, LEAF_DK),
    (160, 228, 104, 92, LEAF, LEAF_DK),
    (408, 232, 106, 94, LEAF, LEAF_DK),
    (260, 300, 150, 116, LEAF_HI, LEAF),
    (346, 302, 126, 104, LEAF_HI, LEAF),
    (206, 320, 104, 82, LEAF, LEAF_DK),
]

for cx, cy, w, h, top, bot in clusters:
    # 深色外缘：只在露出的外轮廓形成描边，重叠处被后画的叶团盖住
    ellipse_grad((cx - w / 2 - 3, cy - h / 2 - 3, cx + w / 2 + 3, cy + h / 2 + 3),
                 (44, 76, 42, 255), (34, 62, 38, 255))
    ellipse_grad((cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), top, bot)

# 叶脉/叶簇：短弧线，不画圆点
for cx, cy, w, h, _, _ in clusters[3:]:
    for k in range(5):
        x = cx - w * 0.30 + (k % 3) * w * 0.26
        y = cy - h * 0.18 + (k // 3) * h * 0.28
        d.arc([(x - 18) * S, (y - 8) * S, (x + 18) * S, (y + 10) * S],
              200, 340, fill=(212, 232, 150, 110), width=int(1.6 * S))

# 顶部受光边
for cx, cy, w, h, _, _ in clusters[3:7]:
    d.arc([(cx - w / 2 + 3) * S, (cy - h / 2 + 3) * S,
           (cx + w / 2 - 3) * S, (cy + h / 2 - 3) * S],
          200, 325, fill=(238, 246, 180, 150), width=int(2.4 * S))

# 少量花
for x, y in [(226, 204), (318, 182), (392, 240), (172, 268), (286, 288), (330, 322)]:
    for dx, dy in [(-4, 0), (4, 0), (0, -4), (0, 4)]:
        d.ellipse([(x + dx - 3) * S, (y + dy - 3) * S, (x + dx + 3) * S, (y + dy + 3) * S], fill=(248, 218, 186, 235))
    d.ellipse([(x - 2) * S, (y - 2) * S, (x + 2) * S, (y + 2) * S], fill=(222, 156, 78, 255))

img = img.resize((W, H), Image.LANCZOS)
img.save(OUT)
print(OUT, img.size)
