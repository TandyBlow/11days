"""
45 度等距建筑贴图生成器（对齐游戏地面：地砖菱形宽高 = 1:1，边 45°）

坐标系：地面坐标 (u, v) ∈ [-1,1]，竖直 z 向上。
  screen_x = cx + (u - v) * K
  screen_y = gy - (u + v) * K - z
  K = 半对角线 / 2
这样 (u,v) 增长方向正好是屏幕 ±45°，和地砖完全一致。
"""
import os
import cairosvg

OUT_PNG = r"D:/others/TapTapGameJam/11days_2/Assets/Sprites"
OUT_SVG = r"D:/others/TapTapGameJam/11days_2/ArtSource/Buildings"

THATCH_L = "#EFC483"; THATCH = "#DFA962"; THATCH_D = "#B57F3F"; THATCH_XD = "#8A5A29"
WOOD_L = "#C9945A"; WOOD = "#AA7239"; WOOD_D = "#7C4C24"; WOOD_XD = "#5C381A"
STONE_L = "#D6C4A8"; STONE = "#C1AB8C"; STONE_D = "#9A8467"; STONE_XD = "#75624B"
FRUIT_R = "#DE5340"; FRUIT_O = "#EFA23C"; FRUIT_Y = "#EFCE70"; FRUIT_G = "#8FC24B"
INK = "#4E3419"


class Iso:
    def __init__(self, w, h, cx, gy, half_diag):
        self.w, self.h = w, h
        self.cx, self.gy = cx, gy
        self.K = half_diag / 2.0

    def s(self, u, v, z=0.0):
        return (self.cx + (u - v) * self.K, self.gy - (u + v) * self.K - z)

    def quad(self, pts, fill, stroke=INK, sw=2.0, opacity=1.0):
        d = "M " + " L ".join(f"{x:.1f} {y:.1f}" for x, y in pts) + " Z"
        return (f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" '
                f'opacity="{opacity}"/>')

    def tri(self, pts, fill, stroke=INK, sw=2.0):
        return self.quad(pts, fill, stroke, sw)

    def box(self, u0, v0, u1, v1, z0, z1, top, left, right, stroke=INK, sw=2.0):
        """轴对齐方盒；返回 (svg, 顶面四点)"""
        # 8 corners
        A = self.s(u0, v0, z1); B = self.s(u1, v0, z1); C = self.s(u1, v1, z1); D = self.s(u0, v1, z1)
        a = self.s(u0, v0, z0); b = self.s(u1, v0, z0); c = self.s(u1, v1, z0); d = self.s(u0, v1, z0)
        svg = ""
        # 可见侧面：v=v1（朝前）与 u=u1（朝右）
        svg += self.quad([D, C, c, d], left, stroke, sw)
        svg += self.quad([C, B, b, c], right, stroke, sw)
        svg += self.quad([A, B, C, D], top, stroke, sw)
        return svg, (A, B, C, D)


def fruit(cx, cy, r, c):
    return (f'<circle cx="{cx:.1f}" cy="{cy:.1f}" r="{r:.1f}" fill="{c}" '
            f'stroke="{INK}" stroke-width="1.3"/>')


def crate(iso, u, v, half, h, top_y):
    """一个 45° 木箱，u,v 是中心"""
    svg, top = iso.box(u - half, v - half, u + half, v + half, 0, h, WOOD_L, WOOD, WOOD_D)
    # 顶面木条
    extra = ""
    for k in (-0.4, 0.2):
        p0 = iso.s(u - half, v + k, h)
        p1 = iso.s(u + half, v + k, h)
        extra += (f'<path d="M {p0[0]:.1f} {p0[1]:.1f} L {p1[0]:.1f} {p1[1]:.1f}" '
                  f'stroke="{WOOD_XD}" stroke-width="1.4" opacity="0.45"/>')
    return svg + extra


def shop1():
    W, H = 590, 789
    iso = Iso(W, H, cx=295, gy=772, half_diag=232)   # 脚印半对角线 232 → 464 宽的菱形

    s = []

    # --- 石台 ---
    svg, _ = iso.box(-1, -1, 1, 1, 0, 26, STONE_L, STONE, STONE_D)
    s.append(svg)

    # --- 木台面 ---
    svg, _ = iso.box(-0.94, -0.94, 0.94, 0.94, 26, 62, WOOD_L, WOOD, WOOD_D)
    s.append(svg)
    # 台面板缝
    for k in (-0.45, 0.1):
        p0 = iso.s(-0.94, k, 62); p1 = iso.s(0.94, k, 62)
        s.append(f'<path d="M {p0[0]:.1f} {p0[1]:.1f} L {p1[0]:.1f} {p1[1]:.1f}" stroke="{WOOD_XD}" stroke-width="1.4" opacity="0.5"/>')

    # --- 果箱（在台面上，先画，屋顶最后盖）---
    s.append(crate(iso, -0.42, 0.26, 0.30, 62, 62))
    s.append(crate(iso,  0.30, 0.30, 0.30, 62, 62))
    s.append(crate(iso, -0.10, -0.34, 0.28, 56, 62))
    # 箱口露出的果子
    for (u, v, cols) in [(-0.42, 0.26, [FRUIT_G, FRUIT_O]),
                         (0.30, 0.30, [FRUIT_R, FRUIT_Y]),
                         (-0.10, -0.34, [FRUIT_O])]:
        base = iso.s(u, v, 62 + 62)
        for i, c in enumerate(cols):
            s.append(fruit(base[0] - 16 + i * 26, base[1] - 4 + (i % 2) * 7, 12, c))
    # 台面前沿摆一排
    for i, c in enumerate([FRUIT_R, FRUIT_O, FRUIT_Y, FRUIT_G, FRUIT_O]):
        p0 = iso.s(-0.75 + i * 0.36, 0.86, 62)
        s.append(fruit(p0[0], p0[1] - 12, 13, c))

    # --- 四根柱子 ---
    post_h = 150
    for (u, v) in [(-0.94, -0.94), (0.94, -0.94), (0.94, 0.94), (-0.94, 0.94)]:
        p_top = iso.s(u, v, 62 + post_h)
        p_bot = iso.s(u, v, 62)
        w = 9
        s.append(f'<rect x="{p_top[0]-w:.1f}" y="{p_top[1]:.1f}" width="{w*2}" height="{p_bot[1]-p_top[1]:.1f}" '
                 f'fill="{WOOD}" stroke="{WOOD_XD}" stroke-width="2"/>')
        s.append(f'<rect x="{p_top[0]-w:.1f}" y="{p_top[1]:.1f}" width="{w*0.7:.1f}" height="{p_bot[1]-p_top[1]:.1f}" '
                 f'fill="{WOOD_L}" opacity="0.8"/>')

    # --- 茅草顶：屋脊沿 u 轴，只画朝向镜头的那一面 + 右山墙 ---
    z_eave = 62 + post_h + 34
    z_ridge = z_eave + 74
    a = 1.05            # 屋檐比台面稍大
    eave_near_l = iso.s(-a, a, z_eave)
    eave_near_r = iso.s(a, a, z_eave)
    ridge_l = iso.s(-a, 0.0, z_ridge)
    ridge_r = iso.s(a, 0.0, z_ridge)
    # 远端屋檐（露出一点厚度）
    eave_far_l = iso.s(-a, -a, z_eave - 4)
    eave_far_r = iso.s(a, -a, z_eave - 4)

    # 屋顶厚度（近侧檐口）
    thick = 16
    s.append(iso.quad([
        eave_near_l, eave_near_r,
        (eave_near_r[0], eave_near_r[1] + thick), (eave_near_l[0], eave_near_l[1] + thick)
    ], THATCH_XD, INK, 2))

    # 远端坡面（从背面看到的一条）
    s.append(iso.quad([ridge_l, ridge_r, eave_far_r, eave_far_l], THATCH_D, INK, 2))
    # 主坡面
    s.append(iso.quad([ridge_l, ridge_r, eave_near_r, eave_near_l], THATCH, INK, 2))
    # 右山墙
    s.append(iso.tri([ridge_r, eave_near_r, iso.s(a, -a, z_eave - 4)], THATCH_D, INK, 2))
    # 屋脊高光
    s.append(f'<path d="M {ridge_l[0]:.1f} {ridge_l[1]:.1f} L {ridge_r[0]:.1f} {ridge_r[1]:.1f}" '
             f'stroke="{THATCH_L}" stroke-width="5" stroke-linecap="round" opacity="0.85"/>')

    # 草纹：沿坡向的细线
    for k in range(1, 9):
        t = k / 9.0
        p0 = (ridge_l[0] + (eave_near_l[0] - ridge_l[0]) * t, ridge_l[1] + (eave_near_l[1] - ridge_l[1]) * t)
        p1 = (ridge_r[0] + (eave_near_r[0] - ridge_r[0]) * t, ridge_r[1] + (eave_near_r[1] - ridge_r[1]) * t)
        s.append(f'<path d="M {p0[0]:.1f} {p0[1]:.1f} L {p1[0]:.1f} {p1[1]:.1f}" stroke="{THATCH_D}" '
                 f'stroke-width="1.6" opacity="0.30"/>')

    # 檐口草须
    n = 22
    for i in range(n):
        t = (i + 0.5) / n
        x = eave_near_l[0] + (eave_near_r[0] - eave_near_l[0]) * t
        y = eave_near_l[1] + (eave_near_r[1] - eave_near_l[1]) * t + thick
        s.append(f'<path d="M {x:.1f} {y:.1f} l {(-2 if i % 2 else 3)} {11 + (i % 3) * 5}" '
                 f'stroke="{THATCH_D}" stroke-width="4" stroke-linecap="round" opacity="0.9"/>')

    body = "".join(s)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" '
            f'viewBox="0 0 {W} {H}">{body}</svg>'), W, H


def emit(name, spec):
    svg, w, h = spec
    os.makedirs(OUT_SVG, exist_ok=True)
    os.makedirs(OUT_PNG, exist_ok=True)
    sp = os.path.join(OUT_SVG, name + ".svg")
    open(sp, "w", encoding="utf-8").write(svg)
    cairosvg.svg2png(url=sp, write_to=os.path.join(OUT_PNG, name + ".png"),
                     output_width=w, output_height=h)
    print("emitted", name, w, h)


if __name__ == "__main__":
    emit("Shop_1_iso45", shop1())
