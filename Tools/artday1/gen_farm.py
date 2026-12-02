from PIL import Image, ImageDraw, ImageFilter, ImageChops
import os
import random

S = 4
W, H = 566, 281
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1"
os.makedirs(OUT, exist_ok=True)

WOOD_HI = (196, 140, 90, 255)
WOOD = (160, 106, 66, 255)
WOOD_DK = (112, 70, 42, 255)
SOIL_HI = (140, 96, 60, 255)
SOIL = (108, 70, 44, 255)
SOIL_DK = (74, 46, 30, 255)
GREEN = (108, 156, 76, 255)
GREEN_HI = (172, 204, 112, 255)
GOLD = (222, 174, 86, 255)


def P(points):
    return [(int(x * S), int(y * S)) for x, y in points]


def poly(d, points, fill):
    d.polygon(P(points), fill=fill)


def line(d, points, fill, width=2):
    d.line(P(points), fill=fill, width=max(1, int(width * S)), joint="curve")


def grad_poly(im, points, top, bottom):
    mask = Image.new("L", im.size, 0)
    ImageDraw.Draw(mask).polygon(P(points), fill=255)
    grad = Image.new("RGBA", im.size, (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    ys = [p[1] for p in points]
    y0, y1 = min(ys), max(ys)
    for y in range(int(y0 * S), int(y1 * S) + 1):
        t = 0 if y1 == y0 else (y / S - y0) / (y1 - y0)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(4))
        gd.line([(0, y), (im.size[0], y)], fill=c)
    im.paste(grad, (0, 0), mask)
    return mask


def draw_farm(stage, filename):
    im = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    L, T, R, B = (8, 140), (283, 8), (558, 140), (283, 272)
    inner = [(36, 140), (283, 44), (530, 140), (283, 236)]

    # 外框与侧壁，给农田一点厚度
    poly(d, [L, T, R, B], WOOD_DK)
    poly(d, [(16, 140), (283, 20), (550, 140), (283, 260)], WOOD)
    poly(d, [(36, 140), (283, 44), (530, 140), (283, 236)], WOOD_HI)
    # 前侧壁
    poly(d, [(36, 140), (283, 236), (283, 250), (36, 154)], WOOD_DK)
    poly(d, [(283, 236), (530, 140), (530, 154), (283, 250)], (94, 58, 36, 255))
    d.line(P([(36, 154), (283, 250), (530, 154)]), fill=(70, 44, 30, 255), width=int(2 * S), joint="curve")

    # 土壤
    soil_mask = grad_poly(im, inner, SOIL_HI, SOIL_DK)
    d.line(P(inner + [inner[0]]), fill=(66, 42, 28, 255), width=int(2 * S), joint="curve")

    # 垄沟：平行于等距长轴，裁切在内菱形里
    furrow = Image.new("RGBA", im.size, (0, 0, 0, 0))
    fd = ImageDraw.Draw(furrow)
    for i in range(7):
        y = 70 + i * 24
        fd.line(P([(50, y + 40), (516, y - 40)]), fill=(66, 42, 28, 120), width=int(3 * S))
        fd.line(P([(50, y + 44), (516, y - 36)]), fill=(158, 112, 70, 90), width=int(1.4 * S))
    furrow.putalpha(ImageChops.multiply(furrow.getchannel("A"), soil_mask))
    im.alpha_composite(furrow)

    rnd = random.Random(7)
    for i in range(30):
        x = rnd.randint(70, 500)
        y = rnd.randint(64, 224)
        if abs(x - 283) / 245 + abs(y - 140) / 94 > 1:
            continue
        r = rnd.randint(2, 5)
        d.ellipse([(x - r) * S, (y - r * 0.55) * S, (x + r) * S, (y + r * 0.55) * S],
                  fill=(62, 40, 26, 90))

    # 作物沿垄沟排布
    rows = 5
    for row in range(rows):
        y = 84 + row * 30
        for i in range(10):
            x = 92 + i * 40 + (row % 2) * 8
            if abs(x - 283) / 238 + abs(y - 140) / 88 > 1:
                continue
            if stage == 0:
                d.ellipse([(x - 6) * S, (y - 10) * S, (x + 6) * S, (y + 2) * S], fill=GREEN)
                d.ellipse([(x - 3) * S, (y - 14) * S, (x + 3) * S, (y - 5) * S], fill=GREEN_HI)
            elif stage == 1:
                line(d, [(x, y + 2), (x, y - 13)], (68, 104, 50, 255), 2)
                for k in range(3):
                    d.ellipse([(x - 12 + k * 8) * S, (y - 20 + (k % 2) * 5) * S,
                               (x + 1 + k * 8) * S, (y - 5) * S], fill=GREEN if k != 1 else GREEN_HI)
            else:
                line(d, [(x, y + 2), (x, y - 18)], (150, 112, 60, 255), 2)
                for k in range(4):
                    d.ellipse([(x - 9 + k * 4) * S, (y - 24 - (k % 2) * 4) * S,
                               (x - 2 + k * 4) * S, (y - 13 - (k % 2) * 4) * S], fill=GOLD)
                d.ellipse([(x - 9) * S, (y - 5) * S, (x + 9) * S, (y + 5) * S], fill=(142, 96, 52, 255))

    # 边缘光/阴影
    d.line(P([(16, 140), (283, 20), (550, 140)]), fill=(255, 236, 196, 95), width=int(2 * S), joint="curve")
    d.line(P([(36, 140), (283, 236), (530, 140)]), fill=(56, 36, 24, 110), width=int(2 * S), joint="curve")

    im = im.resize((W, H), Image.LANCZOS)
    im.save(os.path.join(OUT, filename))
    print(filename)


draw_farm(0, "farm_stage0.png")
draw_farm(1, "farm_stage1.png")
draw_farm(2, "farm_stage2.png")
