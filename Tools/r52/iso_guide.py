# -*- coding: utf-8 -*-
"""2:1 isometric lineart/color/depth guide renderer for R52 watercolor building sprites.

Projection (grid units, 1 unit = 1 grid cell = 0.2 world):
  px = ax + (gx - gy) * k
  py = ay - (gx + gy) * k * 0.5 - gz * k * sqrt(2)
Footprint (cells x cells) bottom corner sits on (ax, ay); diamond width = 2*cells*k.
Canvas 1024x1024 matches the R51 sprite proportions (1200 canvas -> 1024 scale).
"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SS = 2  # supersample factor
DEFAULT_SIZE = 1024
ANCHOR = (512, 981.3)
BASE_W = 482.7  # 4x4 footprint diamond width in 1024 canvas (565.7 * 1024/1200)

PALETTE = {
    # walls
    "stucco_lit": (253, 240, 216), "stucco_shade": (228, 199, 184),
    "stucco2_lit": (247, 232, 205), "stucco2_shade": (214, 190, 178),
    "stone_lit": (214, 198, 174), "stone_shade": (172, 160, 150),
    "brick_lit": (226, 176, 144), "brick_shade": (186, 136, 120),
    "wood_lit": (196, 150, 104), "wood_shade": (154, 112, 78),
    # roofs
    "terracotta": (224, 118, 66), "terracotta_dark": (188, 86, 48), "terracotta_lit": (244, 150, 92),
    "slate": (104, 132, 164), "slate_dark": (76, 100, 132), "slate_lit": (140, 168, 196),
    "teal": (74, 142, 122), "teal_dark": (54, 112, 98), "teal_lit": (112, 176, 150),
    "rose": (214, 132, 138), "rose_dark": (178, 102, 110),
    "straw": (226, 190, 110), "straw_dark": (190, 152, 82),
    # details
    "frame": (126, 84, 52), "frame_light": (166, 116, 74), "glass": (92, 144, 182),
    "glass_dark": (64, 106, 146), "white": (252, 250, 242),
    "shutter_green": (104, 152, 128), "shutter_blue": (104, 140, 176), "shutter_red": (196, 104, 88),
    "lawn": (150, 198, 102), "lawn_dark": (118, 168, 86), "path": (226, 206, 170), "path_dark": (194, 170, 134),
    "leaf": (92, 156, 86), "leaf_dark": (60, 120, 72), "leaf_light": (142, 196, 98),
    "pink": (244, 150, 170), "yellow": (250, 216, 116), "orange": (244, 152, 74),
    "lantern": (255, 208, 122), "metal": (84, 74, 66), "soil": (176, 122, 86),
    "awning_red": (214, 104, 86), "awning_green": (96, 152, 124), "awning_blue": (96, 144, 188),
    "awning_yellow": (244, 206, 110), "cream": (250, 240, 216), "sign": (246, 232, 198),
}
LINE_COLOR = (58, 42, 34, 255)


class IsoGuide:
    def __init__(self, cells=4, size=DEFAULT_SIZE, anchor=ANCHOR):
        self.cells = cells
        self.size = size
        self.ax, self.ay = anchor
        self.k = BASE_W * (cells / 4.0) / (2.0 * cells)
        self.zs = self.k * math.sqrt(2.0)
        self.items = []  # (kind, pts2d_grid, color, line_w, depth)

    # ---- projection ----
    def P(self, gx, gy, gz=0.0):
        return (self.ax + (gx - gy) * self.k,
                self.ay - (gx + gy) * self.k * 0.5 - gz * self.zs)

    def _add(self, pts3, color, line_w=2.0, depth=None, tag=""):
        pts2 = [self.P(*p) for p in pts3]
        if depth is None:
            depth = sum(p[0] + p[1] for p in pts3) / len(pts3)
        self.items.append((tag, pts2, color, line_w, depth))

    def poly(self, pts3, color, line_w=2.0, depth=None, tag=""):
        self._add(pts3, color, line_w, depth, tag)

    # ---- primitives ----
    def lawn(self, margin=0.0):
        c = self.cells
        pts = [(margin, margin, 0), (c - margin, margin, 0), (c - margin, c - margin, 0), (margin, c - margin, 0)]
        self._add(pts, PALETTE["lawn"], 2.6, depth=0.0, tag="lawn")

    def box(self, gx0, gy0, gx1, gy1, z0, z1, col_lit=None, col_shade=None, line_w=2.4, top=None, tag="box"):
        col_lit = col_lit or PALETTE["stucco_lit"]
        col_shade = col_shade or PALETTE["stucco_shade"]
        # left visible face (gx = gx0), normal -x -> lit
        self._add([(gx0, gy1, z0), (gx0, gy0, z0), (gx0, gy0, z1), (gx0, gy1, z1)], col_lit, line_w,
                  depth=(gx0 * 2 + gy0 + gy1) / 4, tag=tag + ":left")
        # right visible face (gy = gy0), normal -y -> shade
        self._add([(gx0, gy0, z0), (gx1, gy0, z0), (gx1, gy0, z1), (gx0, gy0, z1)], col_shade, line_w,
                  depth=(gy0 * 2 + gx0 + gx1) / 4, tag=tag + ":right")
        if top is not None:
            self._add([(gx0, gy0, z1), (gx1, gy0, z1), (gx1, gy1, z1), (gx0, gy1, z1)], top, line_w,
                      depth=(gx0 + gx1 + gy0 + gy1) / 4, tag=tag + ":top")

    def gable_roof(self, gx0, gy0, gx1, gy1, z, rise=2.1, over=0.34, ridge="gx",
                   col=None, col_dark=None, col_gable=None, gable_window=True):
        """ridge='gx': ridge along gx, gable triangle on left (gx0) face, visible slope faces -y.
        ridge='gy': ridge along gy, gable triangle on right (gy0) face, visible slope faces -x."""
        col = col or PALETTE["terracotta"]
        col_dark = col_dark or PALETTE["terracotta_dark"]
        col_gable = col_gable or PALETTE["stucco_lit"]
        if ridge == "gx":
            gy_m = (gy0 + gy1) / 2.0
            A = (gx0 - over, gy0 - over, z)
            B = (gx1 + over, gy0 - over, z)
            C = (gx1 + over, gy_m, z + rise)
            D = (gx0 - over, gy_m, z + rise)
            self._add([A, B, C, D], col, 2.8, depth=(gy0 * 2 + gx0 + gx1) / 4, tag="roof:slope")
            # ridge cap line
            self._add([D, C, C, (C[0], C[1], C[2] + 0.06), (D[0], D[1], D[2] + 0.06)], col_dark, 2.2,
                      depth=(gy_m * 2 + gx0 + gx1) / 4, tag="roof:ridge")
            # gable triangle on gx = gx0
            self._add([(gx0, gy0, z), (gx0, gy1, z), (gx0, gy_m, z + rise * (1 - 0.02))], col_gable, 2.6,
                      depth=gx0 * 2 + gy_m, tag="roof:gable")
            if gable_window:
                self.window("left", gy_m - 0.35, gy_m + 0.35, z + 0.35, z + 1.05, shutters=False, box=False)
        else:
            gx_m = (gx0 + gx1) / 2.0
            A = (gx0 - over, gy0 - over, z)
            B = (gx0 - over, gy1 + over, z)
            C = (gx_m, gy1 + over, z + rise)
            D = (gx_m, gy0 - over, z + rise)
            self._add([A, B, C, D], col, 2.8, depth=(gx0 * 2 + gy0 + gy1) / 4, tag="roof:slope")
            self._add([D, C, C, (C[0], C[1], C[2] + 0.06), (D[0], D[1], D[2] + 0.06)], col_dark, 2.2, tag="roof:ridge")
            self._add([(gx0, gy0, z), (gx1, gy0, z), (gx_m, gy0, z + rise)], col_gable, 2.6,
                      depth=gy0 * 2 + gx_m, tag="roof:gable")
            if gable_window:
                self.window("right", gx_m - 0.35, gx_m + 0.35, z + 0.35, z + 1.05, shutters=False, box=False)

    def hip_roof(self, gx0, gy0, gx1, gy1, z, rise=1.9, over=0.34, inset=0.42,
                 col=None, col_dark=None):
        col = col or PALETTE["slate"]
        col_dark = col_dark or PALETTE["slate_dark"]
        x0, y0, x1, y1 = gx0 - over, gy0 - over, gx1 + over, gy1 + over
        gx_m, gy_m = (gx0 + gx1) / 2.0, (gy0 + gy1) / 2.0
        rx0, rx1 = gx0 + inset, gx1 - inset
        ry0, ry1 = gy0 + inset, gy1 - inset
        # ridge along gx (short)
        R0 = (rx0, gy_m, z + rise)
        R1 = (rx1, gy_m, z + rise)
        # visible front (-y) trapezoid
        self._add([(x0, y0, z), (x1, y0, z), R1, R0], col, 2.8, depth=100 + y0, tag="roof:front")
        # visible left (-x) trapezoid
        self._add([(x0, y0, z), (x0, y1, z), (gx_m, ry1, z + rise), (gx_m + (rx0 - gx_m), gy_m, z + rise)], col_dark, 2.8,
                  depth=100 + x0, tag="roof:left")
        self._add([R0, R1, R1, (R1[0], R1[1], R1[2] + 0.06), (R0[0], R0[1], R0[2] + 0.06)], col_dark, 2.2, tag="roof:ridge")

    def window(self, face, a0, a1, z0, z1, shutters=True, box=True, frame=None,
               glass=None, shutter_col=None, muntin=True, shut_w=0.34):
        """face='left' => plane gx, a = gy; face='right' => plane gy, a = gx."""
        frame = frame or PALETTE["frame"]
        glass = glass or PALETTE["glass"]
        shutter_col = shutter_col or PALETTE["shutter_green"]

        def Q(a, z, out=0.0, plane_off=0.0):
            if face == "left":
                gx = self.plane_left - plane_off
                gy = a
                return (gx, gy, z)
            gy = self.plane_right - plane_off
            gx = a
            return (gx, gy, z)

        f = 0.11
        self._add([Q(a0 - f, z0 - f), Q(a1 + f, z0 - f), Q(a1 + f, z1 + f), Q(a0 - f, z1 + f)], frame, 2.0, tag="win:frame")
        self._add([Q(a0, z0), Q(a1, z0), Q(a1, z1), Q(a0, z1)], glass, 1.8, tag="win:glass")
        if muntin:
            am, zm = (a0 + a1) / 2.0, (z0 + z1) / 2.0
            self._add([Q(am - 0.035, z0), Q(am + 0.035, z0), Q(am + 0.035, z1), Q(am - 0.035, z1)],
                      PALETTE["white"], 0.8, tag="win:muntin")
            self._add([Q(a0, zm - 0.035), Q(a1, zm - 0.035), Q(a1, zm + 0.035), Q(a0, zm + 0.035)],
                      PALETTE["white"], 0.8, tag="win:muntin")
        # sill
        self._add([Q(a0 - f - 0.06, z0 - f - 0.08), Q(a1 + f + 0.06, z0 - f - 0.08),
                   Q(a1 + f + 0.06, z0 - f), Q(a0 - f - 0.06, z0 - f)], PALETTE["frame_light"], 1.6, tag="win:sill")
        if shutters:
            self._add([Q(a0 - f - shut_w, z0), Q(a0 - f, z0), Q(a0 - f, z1), Q(a0 - f - shut_w, z1)],
                      shutter_col, 1.8, tag="win:shutter")
            self._add([Q(a1 + f, z0), Q(a1 + f + shut_w, z0), Q(a1 + f + shut_w, z1), Q(a1 + f, z1)],
                      shutter_col, 1.8, tag="win:shutter")
        if box:
            # flower box under sill with green/pink blobs
            zb = z0 - f - 0.24
            self._add([Q(a0 - 0.04, zb), Q(a1 + 0.04, zb), Q(a1 + 0.04, zb + 0.2), Q(a0 - 0.04, zb + 0.2)],
                      PALETTE["frame"], 1.8, tag="win:box")
            n = max(3, int(round((a1 - a0) / 0.22)))
            for i in range(n):
                a = a0 + 0.06 + (a1 - a0 - 0.12) * i / max(1, n - 1)
                col = [PALETTE["pink"], PALETTE["leaf"], PALETTE["yellow"], PALETTE["leaf_light"]][i % 4]
                self._blob_face(face, a, zb + 0.3, 0.13, col)

    def _blob_face(self, face, a, z, r, col):
        """Small rounded blob centered on a wall face (approximated as a quad/circle-ish polygon)."""
        if face == "left":
            gx = self.plane_left
            pts = [(gx, a + dx, z + dz) for dx, dz in [(-r, -r * 0.7), (0, -r), (r, -r * 0.7), (r, r * 0.7), (0, r), (-r, r * 0.7)]]
        else:
            gy = self.plane_right
            pts = [(a + dx, gy, z + dz) for dx, dz in [(-r, -r * 0.7), (0, -r), (r, -r * 0.7), (r, r * 0.7), (0, r), (-r, r * 0.7)]]
        self._add(pts, col, 1.4, tag="blob")

    def door(self, face, a0, a1, z0, z1, col=None, frame=None, steps=True, arch=False):
        col = col or PALETTE["wood_lit"] if face == "left" else (col or PALETTE["wood_shade"])
        frame = frame or PALETTE["frame"]

        def Q(a, z):
            if face == "left":
                return (self.plane_left, a, z)
            return (a, self.plane_right, z)

        f = 0.13
        self._add([Q(a0 - f, z0), Q(a1 + f, z0), Q(a1 + f, z1 + f), Q(a0 - f, z1 + f)], frame, 2.2, tag="door:frame")
        self._add([Q(a0, z0), Q(a1, z0), Q(a1, z1), Q(a0, z1)], col, 2.0, tag="door:leaf")
        # plank lines + knob
        for k in (0.33, 0.66):
            a = a0 + (a1 - a0) * k
            self._add([Q(a, z0 + 0.06), Q(a, z1 - 0.06)], PALETTE["frame"], 1.0, tag="door:plank")
        am, zm = (a0 + a1) / 2.0, z0 + (z1 - z0) * 0.52
        self._blob_face(face, am, zm, 0.07, PALETTE["lantern"])
        # little window in door
        self._add([Q(am - 0.22, z1 - 0.72), Q(am + 0.22, z1 - 0.72), Q(am + 0.22, z1 - 0.28), Q(am - 0.22, z1 - 0.28)],
                  PALETTE["glass"], 1.6, tag="door:glass")
        if steps:
            if face == "left":
                self.box(self.plane_left - 0.55, a0 - 0.2, self.plane_left - 0.02, a1 + 0.2, 0, 0.26,
                         PALETTE["stone_lit"], PALETTE["stone_shade"], 1.8, top=PALETTE["stone_lit"], tag="step")
            else:
                self.box(a0 - 0.2, self.plane_right - 0.55, a1 + 0.2, self.plane_right - 0.02, 0, 0.26,
                         PALETTE["stone_lit"], PALETTE["stone_shade"], 1.8, top=PALETTE["stone_lit"], tag="step")

    def chimney(self, gx, gy, z0, h=1.5, w=0.62, d=0.55, col_lit=None, col_shade=None):
        col_lit = col_lit or PALETTE["stone_lit"]
        col_shade = col_shade or PALETTE["stone_shade"]
        self.box(gx - w / 2, gy - d / 2, gx + w / 2, gy + d / 2, z0, z0 + h, col_lit, col_shade, 2.0,
                 top=PALETTE["stone_lit"], tag="chimney")
        # cap
        self.box(gx - w / 2 - 0.08, gy - d / 2 - 0.08, gx + w / 2 + 0.08, gy + d / 2 + 0.08, z0 + h, z0 + h + 0.18,
                 PALETTE["terracotta_lit"], PALETTE["terracotta_dark"], 1.8, top=PALETTE["terracotta"], tag="chimney:cap")

    def awning(self, face, a0, a1, z_top, drop=0.62, out=0.72, c1=None, c2=None, stripes=6, scallop=True):
        """Striped awning projecting from wall face."""
        c1 = c1 or PALETTE["awning_red"]
        c2 = c2 or PALETTE["cream"]
        if face == "left":
            gx = self.plane_left
            for i in range(stripes):
                t0, t1 = i / stripes, (i + 1) / stripes
                aa0 = a0 + (a1 - a0) * t0
                aa1 = a0 + (a1 - a0) * t1
                col = c1 if i % 2 == 0 else c2
                self._add([(gx, aa0, z_top), (gx, aa1, z_top), (gx - out, aa1, z_top - drop), (gx - out, aa0, z_top - drop)],
                          col, 2.0, depth=50 + gx, tag="awning")
                if scallop:
                    self._add([(gx - out, aa0, z_top - drop), (gx - out, (aa0 + aa1) / 2, z_top - drop - 0.2),
                               (gx - out, aa1, z_top - drop)], col, 1.8, tag="awning:scallop")
        else:
            gy = self.plane_right
            for i in range(stripes):
                t0, t1 = i / stripes, (i + 1) / stripes
                aa0 = a0 + (a1 - a0) * t0
                aa1 = a0 + (a1 - a0) * t1
                col = c1 if i % 2 == 0 else c2
                self._add([(aa0, gy, z_top), (aa1, gy, z_top), (aa1, gy - out, z_top - drop), (aa0, gy - out, z_top - drop)],
                          col, 2.0, depth=50 + gy, tag="awning")
                if scallop:
                    self._add([(aa0, gy - out, z_top - drop), ((aa0 + aa1) / 2, gy - out, z_top - drop - 0.2),
                               (aa1, gy - out, z_top - drop)], col, 1.8, tag="awning:scallop")

    def sign(self, face, a0, a1, z0, z1, col=None):
        col = col or PALETTE["sign"]

        def Q(a, z):
            if face == "left":
                return (self.plane_left - 0.06, a, z)
            return (a, self.plane_right - 0.06, z)

        self._add([Q(a0, z0), Q(a1, z0), Q(a1, z1), Q(a0, z1)], PALETTE["frame"], 2.2, tag="sign:frame")
        self._add([Q(a0 + 0.08, z0 + 0.08), Q(a1 - 0.08, z0 + 0.08), Q(a1 - 0.08, z1 - 0.08), Q(a0 + 0.08, z1 - 0.08)],
                  col, 1.6, tag="sign:board")

    def fence(self, edge, gap=None, col=None, h=0.72):
        """edge in {'back_left','back_right','front_left','front_right'}; gap=(t0,t1) normalized opening."""
        col = col or PALETTE["white"]
        c = self.cells
        m = 0.18
        if edge == "back_left":     # gy = c-m, gx from m..c-m (left corner -> top)
            A, B = (m, c - m), (c - m, c - m)
        elif edge == "back_right":  # gx = c-m, gy from c-m..m (top -> right)
            A, B = (c - m, c - m), (c - m, m)
        elif edge == "front_left":  # gx = m, gy from c-m..m (left -> bottom)
            A, B = (m, c - m), (m, m)
        else:                        # front_right: gy = m, gx from m..c-m (bottom -> right)
            A, B = (m, m), (c - m, m)
        length = math.hypot(B[0] - A[0], B[1] - A[1])
        n = max(4, int(round(length / 0.36)))
        depth = 200 + A[0] + A[1] + B[0] + B[1]
        for i in range(n + 1):
            t = i / n
            if gap and gap[0] <= t <= gap[1]:
                continue
            gx = A[0] + (B[0] - A[0]) * t
            gy = A[1] + (B[1] - A[1]) * t
            w = 0.07
            self._add([(gx - w, gy - w, 0), (gx + w, gy - w, 0), (gx + w, gy + w, 0), (gx - w, gy + w, 0)] +
                      [(gx - w, gy - w, h), (gx + w, gy - w, h), (gx + w, gy + w, h), (gx - w, gy + w, h)],
                      col, 1.5, depth=depth, tag="fence:post")
        # rails
        for z in (h * 0.35, h * 0.75):
            self._add([(A[0] - 0.04, A[1] - 0.04, z), (B[0] + 0.04, B[1] + 0.04, z)], col, 3.0, depth=depth, tag="fence:rail")

    def path_slabs(self, pts, width=0.62):
        """Irregular stone slabs along a polyline (grid coords) on the ground."""
        rng = np.random.RandomState(7)
        for (a, b) in zip(pts[:-1], pts[1:]):
            seg_len = math.hypot(b[0] - a[0], b[1] - a[1])
            n = max(2, int(round(seg_len / 0.48)))
            for i in range(n):
                t0, t1 = i / n, (i + 1) / n
                x0, y0 = a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0
                x1, y1 = a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1
                dx, dy = (x1 - x0), (y1 - y0)
                L = math.hypot(dx, dy) or 1
                nx, ny = -dy / L * width * 0.42, dx / L * width * 0.42
                j = rng.uniform(-0.05, 0.05, 4)
                quad = [(x0 - nx * (1 + j[0]), y0 - ny * (1 + j[0]), 0.01), (x1 - nx * (1 + j[1]), y1 - ny * (1 + j[1]), 0.01),
                        (x1 + nx * (1 + j[2]), y1 + ny * (1 + j[2]), 0.01), (x0 + nx * (1 + j[3]), y0 + ny * (1 + j[3]), 0.01)]
                self._add(quad, PALETTE["path"], 1.8, depth=-0.5, tag="path")

    def flower_bed(self, gx0, gy0, gx1, gy1, n=9, seed=3, z=0.02):
        rng = np.random.RandomState(seed)
        for i in range(n):
            gx = rng.uniform(gx0, gx1)
            gy = rng.uniform(gy0, gy1)
            r = rng.uniform(0.14, 0.26)
            col = [PALETTE["leaf"], PALETTE["leaf_dark"], PALETTE["leaf_light"]][i % 3]
            self._ground_blob(gx, gy, r, col, z)
            if i % 2 == 0:
                self._ground_blob(gx + rng.uniform(-0.1, 0.1), gy + rng.uniform(-0.1, 0.1), r * 0.55,
                                  [PALETTE["pink"], PALETTE["yellow"], PALETTE["white"]][i % 3], z + 0.03)

    def _ground_blob(self, gx, gy, r, col, z=0.0):
        pts = [(gx + math.cos(a) * r, gy + math.sin(a) * r, z) for a in np.linspace(0, 2 * math.pi, 9)[:-1]]
        self._add(pts, col, 1.4, depth=-0.2, tag="ground:blob")

    def bush(self, gx, gy, r=0.45, h=0.55, col=None):
        col = col or PALETTE["leaf"]
        col_l = PALETTE["leaf_light"]
        pts_top = [(gx, gy, h + r * 0.4)]
        pts_lo = [(gx + r * math.cos(a), gy + r * math.sin(a), h * 0.4) for a in np.linspace(0, 2 * math.pi, 10)[:-1]]
        for i in range(len(pts_lo)):
            a, b = pts_lo[i], pts_lo[(i + 1) % len(pts_lo)]
            self._add([a, b, pts_top[0]], col if i % 2 else col_l, 1.6, depth=300 + gx + gy, tag="bush")

    # ---- render ----
    def render(self, out_prefix, line_only=True):
        S = self.size
        W = S * SS
        color = Image.new("RGBA", (W, W), (255, 255, 255, 255))
        lines = Image.new("RGBA", (W, W), (255, 255, 255, 255))
        depth = Image.new("L", (W, W), 40)
        dc = ImageDraw.Draw(color)
        dl = ImageDraw.Draw(lines)
        dd = ImageDraw.Draw(depth)

        def sc(pts):
            return [(x * SS, y * SS) for x, y in pts]

        # sorts: depth larger = farther; draw far first? our append order already painter-ordered.
        for tag, pts, col, lw, dep in self.items:
            p = sc(pts)
            if len(p) >= 3:
                dc.polygon(p, fill=col + (255,) if len(col) == 3 else col)
                if not tag.startswith("path"):
                    dl.polygon(p, outline=LINE_COLOR)
                    if lw > 0:
                        dl.line(p + [p[0]], fill=LINE_COLOR, width=max(1, int(round(lw * SS))))
            elif len(p) == 2:
                dl.line(p, fill=LINE_COLOR, width=max(1, int(round(max(lw, 1.6) * SS))))
                dc.line(p, fill=col + (255,) if len(col) == 3 else col, width=max(1, int(round(max(lw, 1.6) * SS))))
            # depth value: far darker
            dval = int(max(25, min(238, 240 - max(0.0, min(1.0, dep / (2.0 * self.cells))) * 215)))
            if len(p) >= 3:
                dd.polygon(p, fill=dval)

        color = color.resize((S, S), Image.LANCZOS)
        lines = lines.resize((S, S), Image.LANCZOS)
        depth = depth.resize((S, S), Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.0))
        color.convert("RGB").save(out_prefix + "_color.png")
        lines.convert("RGB").save(out_prefix + "_line.png")
        depth.save(out_prefix + "_depth.png")
        return out_prefix

    def set_planes(self, plane_left, plane_right):
        self.plane_left = plane_left
        self.plane_right = plane_right
