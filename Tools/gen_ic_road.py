"""重绘建造菜单"道路"标签图标：加粗白色剪影 + 镂空中线虚线，与其余 ic_* 图标同一风格。"""
import math
from PIL import Image, ImageDraw

S = 128
WHITE = (240, 240, 240, 255)
CLEAR = (0, 0, 0, 0)
WIDTH = 26

pts = [(30, 106), (60, 72), (72, 58), (100, 18)]

img = Image.new("RGBA", (S, S), CLEAR)
d = ImageDraw.Draw(img)
d.line(pts, fill=WHITE, width=WIDTH, joint="curve")
r = WIDTH // 2 - 1
for x, y in (pts[0], pts[-1]):
    d.ellipse((x - r, y - r, x + r, y + r), fill=WHITE)

# 沿折线放 3 段镂空虚线
segs = list(zip(pts[:-1], pts[1:]))
lengths = [math.dist(a, b) for a, b in segs]
total = sum(lengths)
for target in (0.22, 0.5, 0.78):
    dist = total * target
    for (a, b), L in zip(segs, lengths):
        if dist <= L:
            t = dist / L
            cx, cy = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
            dx, dy = (b[0] - a[0]) / L, (b[1] - a[1]) / L
            half = 6
            d.line([(cx - dx * half, cy - dy * half), (cx + dx * half, cy + dy * half)],
                   fill=CLEAR, width=9)
            break
        dist -= L

img.save("Assets/Resources/UI19/ic_road.png")

# 32px 预览：纸底上检查识别度
paper = Image.new("RGBA", (32, 32), (232, 224, 206, 255))
small = img.resize((26, 26), Image.LANCZOS)
tinted = Image.new("RGBA", small.size, (52, 44, 34, 255))
tinted.putalpha(small.getchannel("A"))
paper.alpha_composite(tinted, (3, 3))
paper.resize((256, 256), Image.NEAREST).save("_simshots/r34_720build/ic_road_preview32.png")
print("saved ic_road.png and preview")
