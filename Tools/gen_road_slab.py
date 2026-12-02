# -*- coding: utf-8 -*-
"""Clean large-flagstone road texture (cel shaded, low noise)."""
import os, random
from PIL import Image, ImageDraw, ImageFilter
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "ArtSource", "Day1", "textures", "road_slab.png")
W = H = 1024
random.seed(20261202)
img = Image.new("RGB", (W, H), (108, 96, 82))
d = ImageDraw.Draw(img)
# 两行错缝的大石板
row_h = 150
for row, y in enumerate(range(-40, H + row_h, row_h)):
    offset = (row % 2) * 90 + random.randint(-10, 10)
    x = -200 + offset
    while x < W + 200:
        w = random.randint(190, 250)
        h = row_h - 14
        tone = random.randint(150, 176)
        warm = random.randint(-4, 8)
        top = (tone + 16, tone + 10 + warm, tone + warm)
        bot = (tone - 18, tone - 22 + warm, tone - 30 + warm)
        yy0, yy1 = y + random.randint(-3, 3), y + h
        # 垂直渐变
        for yy in range(max(0, yy0), min(H, yy1)):
            t = (yy - yy0) / max(1, yy1 - yy0)
            c = tuple(int(top[i] * (1 - t) + bot[i] * t) for i in range(3))
            d.line([(max(0, x), yy), (min(W, x + w), yy)], fill=c)
        # 顶部高光、底部暗边
        d.line([(x + 8, yy0 + 2), (x + w - 8, yy0 + 2)], fill=(214, 202, 178), width=4)
        d.line([(x + 6, yy1 - 2), (x + w - 6, yy1 - 2)], fill=(86, 74, 60), width=5)
        # 左右竖缝
        d.line([(x, yy0 + 6), (x, yy1 - 6)], fill=(92, 80, 66), width=5)
        x += w + 12
# 轻微柔化接缝与噪点
img = img.filter(ImageFilter.GaussianBlur(0.6))
os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save(OUT)
print("wrote", OUT, img.size)
