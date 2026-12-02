from PIL import Image, ImageDraw, ImageFilter
import os

S = 4
W, H = 566, 594
OUT = r"D:\others\TapTapGameJam\11days_2\ArtSource\Day1\house_sample.png"
os.makedirs(os.path.dirname(OUT), exist_ok=True)

INK = (62, 42, 32, 255)
INK_SOFT = (92, 62, 44, 255)
CREAM_HI = (250, 238, 215, 255)
CREAM = (238, 220, 192, 255)
CREAM_SH = (214, 190, 160, 255)
WOOD = (150, 97, 62, 255)
WOOD_DK = (108, 65, 42, 255)
ROOF_HI = (210, 122, 86, 255)
ROOF = (188, 96, 66, 255)
ROOF_DK = (150, 70, 52, 255)
ROOF_BACK = (128, 58, 46, 255)
STONE = (182, 168, 148, 255)
STONE_DK = (142, 128, 110, 255)
GLOW = (255, 214, 138, 255)

img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)


def P(points):
    return [(int(x * S), int(y * S)) for x, y in points]


def poly(points, fill):
    d.polygon(P(points), fill=fill)


def outline(points, color=INK, width=2.4):
    pts = P(points + [points[0]])
    d.line(pts, fill=color, width=max(1, int(width * S)), joint="curve")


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


def soft_shadow(center, size, color=(52, 62, 40, 90)):
    cx, cy = center
    w, h = size
    sh = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.ellipse([(cx - w / 2) * S, (cy - h / 2) * S, (cx + w / 2) * S, (cy + h / 2) * S], fill=color)
    sh = sh.filter(ImageFilter.GaussianBlur(10 * S))
    img.alpha_composite(sh)


# 地面软阴影，略偏右下
soft_shadow((305, 558), (500, 92), (44, 52, 34, 105))

# 建筑基座菱形
L = (22, 452)
T = (283, 322)
R = (544, 452)
B = (283, 582)
WALL_H = 196

Lt = (L[0], L[1] - WALL_H)
Tt = (T[0], T[1] - WALL_H)
Rt = (R[0], R[1] - WALL_H)
Bt = (B[0], B[1] - WALL_H)

# 墙体：左面受光、右面背光
grad_poly([L, B, Bt, Lt], (252, 238, 216, 255), (226, 205, 178, 255))
grad_poly([B, R, Rt, Bt], (214, 190, 164, 255), (186, 160, 136, 255))
outline([L, B, Bt, Lt], INK, 2.2)
outline([B, R, Rt, Bt], INK, 2.2)

# 石砌墙脚
base = 26
grad_poly([(L[0], L[1] - base), (B[0], B[1] - base), B, L], (196, 182, 164, 255), (166, 148, 128, 255))
grad_poly([(B[0], B[1] - base), (R[0], R[1] - base), R, B], (170, 154, 136, 255), (142, 126, 108, 255))
for i in range(9):
    t = i / 8
    x1 = L[0] + (B[0] - L[0]) * t
    y1 = L[1] - base + (B[1] - L[1]) * t - base * (1 - t) * 0
    d.line(P([(x1, y1 + 2), (x1, y1 + base - 2)]), fill=(120, 105, 90, 130), width=S)

# 木构架：立柱与横梁
beam = 13
for x, y, dx, dy in [
    (L[0] + 10, L[1] - base, 0, -WALL_H + base + 10),
    (B[0], B[1] - base, 0, -WALL_H + base + 10),
    (R[0] - 10, R[1] - base, 0, -WALL_H + base + 10),
    (B[0] + 4, B[1] - 116, 0, 0),
]:
    pass

# 左面立柱
d.line(P([(L[0] + 8, L[1] - base), (Lt[0] + 8, Lt[1] + 8)]), fill=WOOD_DK, width=int(11 * S))
d.line(P([(Bt[0] - 4, Bt[1] + 8), (Bt[0] - 4, Bt[1] + 8)]), fill=WOOD_DK, width=int(11 * S))
d.line(P([(B[0] - 2, B[1] - base), (Bt[0] - 2, Bt[1] + 6)]), fill=WOOD_DK, width=int(11 * S))
# 右面立柱
d.line(P([(R[0] - 8, R[1] - base), (Rt[0] - 8, Rt[1] + 8)]), fill=WOOD_DK, width=int(11 * S))
# 横梁
d.line(P([(L[0] + 4, L[1] - 58), (B[0], B[1] - 58)]), fill=WOOD, width=int(8 * S))
d.line(P([(B[0], B[1] - 58), (R[0] - 4, R[1] - 58)]), fill=WOOD_DK, width=int(8 * S))
d.line(P([(L[0] + 4, L[1] - 150), (B[0], B[1] - 150)]), fill=WOOD, width=int(7 * S))

# 门：左面中部，拱形
door_cx = 138
door_base = 500
door_w = 58
door_h = 112
d.rounded_rectangle([(door_cx - door_w / 2) * S, (door_base - door_h) * S,
                     (door_cx + door_w / 2) * S, door_base * S],
                    radius=24 * S, fill=(121, 74, 48, 255), outline=INK, width=int(3 * S))
d.rounded_rectangle([(door_cx - door_w / 2 + 7) * S, (door_base - door_h + 8) * S,
                     (door_cx + door_w / 2 - 7) * S, (door_base - 5) * S],
                    radius=18 * S, fill=(151, 96, 60, 255), outline=(90, 57, 38, 255), width=int(1.6 * S))
d.ellipse([(door_cx + 13) * S, (door_base - 56) * S, (door_cx + 20) * S, (door_base - 49) * S], fill=(238, 190, 96, 255))
# 门前台阶
d.polygon(P([(door_cx - 48, door_base + 2), (door_cx + 48, door_base + 2), (door_cx + 34, door_base + 18), (door_cx - 34, door_base + 18)]), fill=(176, 154, 128, 255), outline=INK)
d.line(P([(door_cx - 48, door_base + 2), (door_cx + 48, door_base + 2)]), fill=(220, 196, 164, 255), width=int(2 * S))

# 窗户：左面两扇，右面两扇
def window(cx, cy, w, h, skew=0):
    pts = [(cx - w / 2 + skew, cy - h / 2), (cx + w / 2 + skew, cy - h / 2),
           (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)]
    poly(pts, (255, 218, 150, 255))
    outline(pts, INK, 2.2)
    # 窗框十字
    d.line(P([(cx, cy - h / 2), (cx, cy + h / 2)]), fill=WOOD_DK, width=int(4 * S))
    d.line(P([(cx - w / 2, cy), (cx + w / 2, cy)]), fill=WOOD_DK, width=int(4 * S))
    # 高光
    d.line(P([(cx - w / 2 + 5, cy - h / 2 + 4), (cx - w / 2 + 5, cy + h / 2 - 4)]), fill=(255, 242, 200, 170), width=int(2 * S))
    # 花箱
    d.rectangle([(cx - w / 2 - 5) * S, (cy + h / 2 + 2) * S, (cx + w / 2 + 5) * S, (cy + h / 2 + 15) * S], fill=(126, 78, 48, 255), outline=INK, width=int(2 * S))
    for i in range(4):
        fx = cx - w / 2 + 8 + i * (w - 16) / 3
        d.ellipse([(fx - 6) * S, (cy + h / 2 - 2) * S, (fx + 6) * S, (cy + h / 2 + 8) * S], fill=(116, 160, 88, 255))
        d.ellipse([(fx - 3) * S, (cy + h / 2 - 5) * S, (fx + 3) * S, (cy + h / 2 + 1) * S], fill=(242, 158, 150, 255))

window(232, 398, 46, 52, 0)
window(232, 300, 40, 42, 0)
window(390, 392, 44, 50, 4)
window(440, 344, 38, 42, 3)

# 屋顶基座（墙顶菱形）
roofL = (L[0] + 4, Lt[1] + 2)
roofT = (T[0], Tt[1] + 2)
roofR = (R[0] - 4, Rt[1] + 2)
roofB = (B[0], Bt[1] + 2)

# 前后屋面：脊线 216..350, y=188
ridgeA = (216, 188)
ridgeB = (350, 188)
# 先铺满屋顶底，避免山墙缺口透出画布
poly([roofL, roofT, roofR, roofB], (118, 58, 46, 255))
front_roof = [roofL, roofB, ridgeB, ridgeA]
back_roof = [ridgeA, ridgeB, roofR, roofT]

grad_poly(front_roof, (224, 132, 94, 255), (172, 82, 58, 255))
outline(front_roof, INK, 2.6)
grad_poly(back_roof, (158, 78, 58, 255), (120, 56, 44, 255))
outline(back_roof, INK, 2.6)

# 瓦片：前坡沿脊线向下画弧
def clip_line(points, color, width):
    mask = Image.new("L", (W * S, H * S), 0)
    md = ImageDraw.Draw(mask)
    md.polygon(P(front_roof), fill=255)
    layer = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    ld.line(P(points), fill=color, width=int(width * S), joint="curve")
    from PIL import ImageChops
    layer.putalpha(ImageChops.multiply(layer.getchannel("A"), mask))
    img.alpha_composite(layer)

for i in range(7):
    t = (i + 1) / 8
    y = ridgeA[1] + (roofL[1] - ridgeA[1]) * t
    x1 = ridgeA[0] + (roofL[0] - ridgeA[0]) * t * 0.85
    x2 = ridgeB[0] + (roofR[0] - ridgeB[0]) * t * 0.85
    clip_line([(x1, y + 14), (x2, y + 14)], (124, 54, 42, 90), 2.2)
    clip_line([(x1, y + 20), (x2, y + 20)], (240, 160, 112, 70), 1.4)

# 瓦片竖向分割
for i in range(9):
    t = i / 8
    x = ridgeA[0] + (ridgeB[0] - ridgeA[0]) * t
    clip_line([(x, 194), (x + (roofL[0] - ridgeA[0]) * 0.55, roofL[1] - 4)], (126, 58, 44, 60), 1.5)

# 屋脊
d.line(P([(216, 188), (350, 188)]), fill=(244, 196, 150, 255), width=int(7 * S))
d.line(P([(216, 188), (350, 188)]), fill=(118, 55, 42, 255), width=int(2 * S))
outline([front_roof[0], front_roof[1]], INK, 2.8)

# 烟囱
chim = [(392, 154), (424, 136), (424, 214), (392, 232)]
poly(chim, (166, 154, 136, 255))
outline(chim, INK, 2.0)
d.polygon(P([(392, 154), (424, 136), (410, 128), (378, 146)]), fill=(196, 186, 170, 255))
d.line(P([(392, 154), (424, 136)]), fill=INK, width=int(2 * S))
for y in (172, 194, 216):
    d.line(P([(392, y), (424, y - 18)]), fill=(128, 114, 100, 150), width=int(2 * S))

# 屋顶边缘高光（左上受光）
d.line(P([roofL, ridgeA]), fill=(255, 228, 184, 180), width=int(3 * S), joint="curve")
d.line(P([ridgeA, roofT]), fill=(255, 228, 184, 120), width=int(2 * S), joint="curve")
d.line(P([roofL, roofB]), fill=(255, 228, 184, 160), width=int(2.5 * S), joint="curve")

# 墙面顶部檐下阴影
shade = [(L[0] + 6, Lt[1] + 16), (B[0] - 2, Bt[1] + 20), (B[0] - 2, Bt[1] + 40), (L[0] + 6, Lt[1] + 36)]
poly(shade, (92, 62, 46, 55))

# 小招牌
sign = [(92, 350), (128, 350), (128, 386), (92, 386)]
poly(sign, (206, 180, 146, 255))
outline(sign, INK, 2.0)
d.line(P([(102, 360), (118, 360)]), fill=(120, 80, 54, 220), width=int(2 * S))
d.line(P([(102, 368), (120, 368)]), fill=(120, 80, 54, 160), width=int(2 * S))

# 外轮廓补一遍：只保留建筑主体，不描阴影
outline([L, Lt, Tt, Rt, Bt, B], (78, 50, 36, 255), 2.8)

img = img.resize((W, H), Image.LANCZOS)
img.save(OUT)
print(OUT, img.size)
