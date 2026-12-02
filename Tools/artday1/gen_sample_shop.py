from PIL import Image, ImageDraw, ImageFilter
import os

S = 4
W, H = 590, 648
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\shop_sample.png"
os.makedirs(os.path.dirname(OUT), exist_ok=True)

INK = (58, 40, 32, 255)
CREAM_HI = (252, 242, 222, 255)
CREAM = (240, 226, 202, 255)
CREAM_SH = (214, 196, 170, 255)
WOOD = (156, 102, 66, 255)
WOOD_DK = (110, 68, 44, 255)
TEAL_HI = (108, 178, 166, 255)
TEAL = (74, 142, 136, 255)
TEAL_DK = (48, 106, 104, 255)
ROOF_HI = (128, 190, 178, 255)
ROOF = (86, 150, 144, 255)
ROOF_DK = (58, 112, 110, 255)
ROOF_BACK = (46, 92, 92, 255)
STONE = (186, 172, 152, 255)
GLOW = (255, 214, 138, 255)
CORAL = (222, 128, 98, 255)
CORAL_HI = (246, 164, 128, 255)

img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)


def P(points):
    return [(int(x * S), int(y * S)) for x, y in points]


def poly(points, fill):
    d.polygon(P(points), fill=fill)


def outline(points, color=INK, width=2.4):
    d.line(P(points + [points[0]]), fill=color, width=max(1, int(width * S)), joint="curve")


def grad_poly(points, top, bottom):
    mask = Image.new("L", (W * S, H * S), 0)
    ImageDraw.Draw(mask).polygon(P(points), fill=255)
    grad = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grad)
    ys = [p[1] for p in points]
    y0, y1 = min(ys), max(ys)
    for y in range(int(y0 * S), int(y1 * S) + 1):
        t = 0 if y1 == y0 else (y / S - y0) / (y1 - y0)
        c = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(4))
        gd.line([(0, y), (W * S, y)], fill=c)
    img.paste(grad, (0, 0), mask)


def soft_shadow(center, size, color=(42, 54, 36, 95)):
    cx, cy = center
    w, h = size
    sh = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse([(cx - w / 2) * S, (cy - h / 2) * S,
                               (cx + w / 2) * S, (cy + h / 2) * S], fill=color)
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10 * S)))


soft_shadow((315, 508), (520, 88), (40, 52, 34, 108))

# 基座
L = (30, 400)
T = (295, 270)
R = (560, 400)
B = (295, 530)
WALL_H = 158
Lt = (L[0], L[1] - WALL_H)
Tt = (T[0], T[1] - WALL_H)
Rt = (R[0], R[1] - WALL_H)
Bt = (B[0], B[1] - WALL_H)

grad_poly([L, B, Bt, Lt], (252, 238, 216, 255), (228, 208, 182, 255))
grad_poly([B, R, Rt, Bt], (218, 196, 170, 255), (188, 164, 140, 255))
outline([L, B, Bt, Lt], INK, 2.2)
outline([B, R, Rt, Bt], INK, 2.2)

base = 24
grad_poly([(L[0], L[1] - base), (B[0], B[1] - base), B, L], (198, 184, 166, 255), (168, 150, 130, 255))
grad_poly([(B[0], B[1] - base), (R[0], R[1] - base), R, B], (172, 156, 138, 255), (144, 128, 110, 255))
for i in range(10):
    t = i / 9
    x1 = L[0] + (B[0] - L[0]) * t
    y1 = L[1] - base + (B[1] - L[1]) * t
    d.line(P([(x1, y1 + 2), (x1, y1 + base - 2)]), fill=(124, 108, 92, 120), width=S)

# 木柱与横梁
for p0, p1 in [((L[0] + 8, L[1] - base), (Lt[0] + 8, Lt[1] + 10)),
               ((B[0] - 2, B[1] - base), (Bt[0] - 2, Bt[1] + 8)),
               ((R[0] - 10, R[1] - base), (Rt[0] - 10, Rt[1] + 10))]:
    d.line(P([p0, p1]), fill=WOOD_DK, width=int(12 * S))
    d.line(P([p0, p1]), fill=WOOD, width=int(5 * S))
d.line(P([(L[0] + 6, L[1] - 60), (B[0], B[1] - 60)]), fill=WOOD_DK, width=int(9 * S))
d.line(P([(B[0], B[1] - 60), (R[0] - 5, R[1] - 60)]), fill=WOOD_DK, width=int(9 * S))

# 大展示窗（左面）
win = [(70, 330), (250, 330), (250, 430), (70, 430)]
poly(win, (255, 220, 150, 255))
outline(win, INK, 2.6)
for x in (110, 160, 205):
    d.line(P([(x, 336), (x, 424)]), fill=WOOD_DK, width=int(4 * S))
d.line(P([(74, 380), (246, 380)]), fill=WOOD_DK, width=int(4 * S))
# 窗内货品
for i in range(5):
    x = 92 + i * 28
    d.ellipse([(x - 9) * S, (404 - 4) * S, (x + 9) * S, (404 + 12) * S], fill=(128, 172, 92, 255))
    d.ellipse([(x - 5) * S, (400 - 6) * S, (x + 3) * S, (400 + 2) * S], fill=(246, 206, 150, 255))
d.line(P([(76, 340), (76, 424)]), fill=(255, 246, 210, 150), width=int(3 * S))

# 门（右面）
door = [(392, 388), (470, 388), (470, 508), (392, 508)]
d.rounded_rectangle([392 * S, 388 * S, 470 * S, 508 * S], radius=10 * S, fill=(126, 78, 50, 255), outline=INK, width=int(2.6 * S))
d.rectangle([401 * S, 400 * S, 461 * S, 500 * S], fill=(156, 104, 66, 255), outline=(92, 58, 38, 255), width=int(1.6 * S))
d.ellipse([448 * S, 450 * S, 455 * S, 457 * S], fill=(238, 190, 96, 255))
d.line(P([(392, 388), (470, 388)]), fill=(210, 180, 140, 255), width=int(4 * S))

# 遮阳棚：从墙面斜出
awn_top = [(54, 300), (300, 300), (332, 356), (78, 356)]
grad_poly(awn_top, CORAL_HI, CORAL)
outline(awn_top, INK, 2.4)
for i in range(7):
    x = 68 + i * 36
    d.line(P([(x, 304), (x + 18, 352)]), fill=(250, 224, 190, 210), width=int(15 * S))
# 扇形边
for i in range(7):
    x = 78 + i * 36
    d.arc([(x - 18) * S, 338 * S, (x + 18) * S, 372 * S], 0, 180, fill=CORAL, width=int(10 * S))
outline([(54, 300), (300, 300), (332, 356), (78, 356)], INK, 2.2)

# 招牌
sign = [(90, 246), (258, 246), (258, 292), (90, 292)]
grad_poly(sign, (250, 236, 210, 255), (222, 202, 174, 255))
outline(sign, INK, 2.4)
d.line(P([(104, 258), (160, 258)]), fill=(92, 70, 52, 255), width=int(5 * S))
d.line(P([(104, 268), (142, 268)]), fill=(92, 70, 52, 180), width=int(3 * S))
d.ellipse([222 * S, 258 * S, 240 * S, 276 * S], fill=TEAL)
d.ellipse([228 * S, 264 * S, 234 * S, 270 * S], fill=CREAM_HI)

# 屋顶
roofL = (L[0] + 4, Lt[1] + 2)
roofT = (T[0], Tt[1] + 2)
roofR = (R[0] - 4, Rt[1] + 2)
roofB = (B[0], Bt[1] + 2)
ridgeA = (224, 178)
ridgeB = (366, 178)
poly([roofL, roofT, roofR, roofB], (38, 80, 80, 255))
front_roof = [roofL, roofB, ridgeB, ridgeA]
back_roof = [ridgeA, ridgeB, roofR, roofT]
grad_poly(front_roof, ROOF_HI, ROOF_DK)
outline(front_roof, INK, 2.6)
grad_poly(back_roof, ROOF, ROOF_BACK)
outline(back_roof, INK, 2.6)

# 瓦线（前坡）
mask = Image.new("L", (W * S, H * S), 0)
ImageDraw.Draw(mask).polygon(P(front_roof), fill=255)
for i in range(6):
    t = (i + 1) / 7
    y = ridgeA[1] + (roofL[1] - ridgeA[1]) * t
    x1 = ridgeA[0] + (roofL[0] - ridgeA[0]) * t * 0.82
    x2 = ridgeB[0] + (roofR[0] - ridgeB[0]) * t * 0.82
    layer = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.line(P([(x1, y + 12), (x2, y + 12)]), fill=(206, 240, 226, 120), width=int(2.4 * S))
    from PIL import ImageChops
    layer.putalpha(ImageChops.multiply(layer.getchannel("A"), mask))
    img.alpha_composite(layer)
# 屋脊
d.line(P([ridgeA, ridgeB]), fill=(236, 244, 220, 255), width=int(7 * S))
d.line(P([ridgeA, ridgeB]), fill=(52, 96, 94, 255), width=int(2 * S))
d.line(P([roofL, ridgeA]), fill=(236, 248, 220, 180), width=int(3 * S))

# 屋顶烟囱/通风口
vent = [(430, 210), (458, 196), (458, 248), (430, 262)]
poly(vent, (170, 184, 168, 255))
outline(vent, INK, 2.0)
d.polygon(P([(430, 210), (458, 196), (446, 190), (418, 204)]), fill=(206, 222, 202, 255))
d.line(P([(430, 210), (458, 196)]), fill=INK, width=int(2 * S))

# 货箱与南瓜
def crate(x, y, w, h, color=(176, 122, 76, 255)):
    d.rectangle([x * S, y * S, (x + w) * S, (y + h) * S], fill=color, outline=INK, width=int(2 * S))
    d.line(P([(x, y + h * 0.35), (x + w, y + h * 0.35)]), fill=(120, 76, 48, 220), width=int(2 * S))
    d.line(P([(x + w * 0.5, y), (x + w * 0.5, y + h)]), fill=(120, 76, 48, 180), width=int(2 * S))
    for i in range(3):
        d.ellipse([(x + 6 + i * (w - 14) / 2.5) * S, (y - 6) * S,
                   (x + 16 + i * (w - 14) / 2.5) * S, (y + 6) * S], fill=(230, 160, 90, 255))

crate(60, 470, 54, 42)
crate(120, 486, 46, 36, (160, 110, 72, 255))
d.ellipse([512 * S, 470 * S, 548 * S, 500 * S], fill=(226, 156, 86, 255), outline=INK)
d.line(P([(530, 470), (530, 458)]), fill=(94, 120, 62, 255), width=int(3 * S))
d.ellipse([516 * S, 476 * S, 540 * S, 492 * S], fill=(246, 190, 110, 255))

# 轮廓/受光边
outline([L, Lt, Tt, Rt, Bt, B], (76, 48, 36, 255), 2.8)
d.line(P([roofL, roofB]), fill=(250, 238, 200, 150), width=int(2.4 * S))

img = img.resize((W, H), Image.LANCZOS)
img.save(OUT)
print(OUT, img.size)
