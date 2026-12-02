from PIL import Image, ImageDraw, ImageFilter
import math
import os
import random

S = 4
W, H = 283, 142
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\roads"
os.makedirs(OUT, exist_ok=True)

GRASS_HI = (150, 190, 106, 255)
GRASS = (112, 158, 82, 255)
GRASS_DK = (78, 122, 66, 255)
DIRT_HI = (196, 150, 102, 255)
DIRT = (170, 124, 82, 255)
DIRT_DK = (128, 88, 58, 255)
STONE = (160, 146, 124, 255)

# 顶点：上、右、下、左
T, R, B, L = (141.5, 0), (283, 71), (141.5, 142), (0, 71)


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


def toward_center(p, dist):
    cx, cy = 141.5, 71
    dx, dy = cx - p[0], cy - p[1]
    l = math.hypot(dx, dy) or 1
    return (p[0] + dx / l * dist, p[1] + dy / l * dist)


def grass_edge(d, a, b, width, seed):
    rnd = random.Random(seed)
    n = 9
    inner = []
    for i in range(n + 1):
        t = i / n
        x = a[0] + (b[0] - a[0]) * t
        y = a[1] + (b[1] - a[1]) * t
        p = toward_center((x, y), width + math.sin(t * math.pi * 3 + seed) * 3)
        inner.append(p)
    pts = [a] + inner + [b]
    poly(d, pts, GRASS)
    # 草叶
    for i in range(2, n):
        x, y = inner[i]
        d.line(P([(x, y), (x + rnd.randint(-4, 4), y - rnd.randint(5, 10))]),
               fill=GRASS_DK, width=int(1.6 * S))
    # 内侧暗边
    d.line(P(inner), fill=(64, 100, 54, 130), width=int(1.6 * S), joint="curve")


def draw_road(mask, filename):
    im = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    poly(d, [T, R, B, L], (70, 102, 58, 255))
    grad_poly(im, [T, R, B, L], DIRT_HI, DIRT_DK)
    d.line(P([T, R, B, L, T]), fill=(114, 78, 52, 255), width=int(2 * S), joint="curve")

    # 草边：bit1=+x, bit2=+y, bit4=-x, bit8=-y
    if not (mask & 2):
        grass_edge(d, T, R, 12, 3)
    if not (mask & 1):
        grass_edge(d, R, B, 12, 7)
    if not (mask & 8):
        grass_edge(d, B, L, 12, 11)
    if not (mask & 4):
        grass_edge(d, L, T, 12, 17)

    # 车辙
    rnd = random.Random(100 + mask)
    for off in (-13, 8):
        pts = []
        for i in range(9):
            t = i / 8
            x = 26 + t * 231
            y = 71 + off + math.sin(t * math.pi) * 6
            pts.append((x, y))
        d.line(P(pts), fill=(120, 82, 54, 85), width=int(3 * S), joint="curve")
    # 碎石/土粒
    for i in range(22):
        x = rnd.randint(18, 265)
        y = rnd.randint(12, 130)
        # 内缩，避免压到草边
        if abs(x - 141.5) / 118 + abs(y - 71) / 52 > 1:
            continue
        r = rnd.randint(1, 4)
        d.ellipse([(x - r) * S, (y - r * 0.55) * S, (x + r) * S, (y + r * 0.55) * S],
                  fill=STONE if i % 4 == 0 else (120, 84, 56, 90))
    # 边缘高光
    d.line(P([L, T, R]), fill=(232, 198, 148, 55), width=int(1.6 * S), joint="curve")

    im = im.resize((W, H), Image.LANCZOS)
    im.save(os.path.join(OUT, filename))
    print(filename)


for mask in range(16):
    draw_road(mask, f"road_{mask:02d}.png")

# 初始道路（未刷新前使用），按全连接画
draw_road(15, "Road_01_final.png")
