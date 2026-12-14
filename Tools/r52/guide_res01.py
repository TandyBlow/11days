# -*- coding: utf-8 -*-
"""Guide for R52 sample: red-tile white-wall cottage (Resident_01 slot), 4x4 footprint."""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import iso_guide as ig

OUT = Path(r"D:/others/TapTapGameJam/11days_2/_simshots/r52/guides")


def build_res01():
    g = ig.IsoGuide(cells=4)
    g.lawn()
    # house body 3.0 x 2.6 cells centered inside 4x4 plot
    x0, y0, x1, y1 = 0.42, 0.62, 3.58, 3.42
    g.set_planes(x0, y0)
    # path from door (left-front face) to bottom-left plot edge
    g.path_slabs([(x0 - 0.25, 1.35), (0.30, 0.72), (0.06, 0.12)], width=0.62)
    # flower beds along front-right and back edges
    g.flower_bed(2.9, 0.22, 3.82, 0.72, n=7, seed=4)
    g.flower_bed(0.25, 3.28, 1.7, 3.8, n=7, seed=9)
    g.bush(3.55, 3.5, r=0.44, h=0.6)
    # back fences
    g.fence("back_left")
    g.fence("back_right")
    # house walls: 1 story + attic? Use 1.5 story: wall 4.1 units high, roof rise 2.1
    H = 3.15
    g.box(x0, y0, x1, y1, 0.0, H, ig.PALETTE["stucco_lit"], ig.PALETTE["stucco_shade"], line_w=2.6, tag="wall")
    # stone plinth band
    g.box(x0 - 0.04, y0 - 0.04, x1 + 0.04, y1 + 0.04, 0.0, 0.55, ig.PALETTE["stone_lit"], ig.PALETTE["stone_shade"], line_w=2.0, tag="plinth")
    # door + windows on left (lit) face
    g.door("left", 1.02, 1.66, 0.0, 2.05)
    g.window("left", 2.40, 3.10, 0.98, 2.00, shutters=True, box=True, shutter_col=ig.PALETTE["shutter_blue"])
    # right (shaded) face windows
    g.window("right", 0.92, 1.60, 0.98, 2.00, shutters=True, box=True, shutter_col=ig.PALETTE["shutter_blue"])
    g.window("right", 2.42, 3.10, 0.98, 2.00, shutters=True, box=False, shutter_col=ig.PALETTE["shutter_blue"])
    # small attic window in gable drawn by roof
    g.gable_roof(x0, y0, x1, y1, H, rise=1.95, over=0.42, ridge="gx",
                 col=ig.PALETTE["terracotta_lit"], col_dark=ig.PALETTE["terracotta_dark"],
                 col_gable=ig.PALETTE["stucco_lit"], gable_window=True)
    # roof tile courses (line accents on visible slope)
    gy_m = (y0 + y1) / 2.0
    for t in (0.25, 0.5, 0.75):
        zz = H + 1.95 * t
        gy = (y0 - 0.42) + (gy_m - (y0 - 0.42)) * t
        g._add([(x0 - 0.42, gy, zz), (x1 + 0.42, gy, zz)], ig.PALETTE["terracotta_dark"], 1.2, tag="roof:tile")
    g.chimney(2.85, 2.45, H + 0.65, h=1.05, w=0.55, d=0.5)
    # front fence low with opening at path
    g.fence("front_left", gap=(0.0, 0.32), h=0.6)
    # small lamp post near door on left-front edge
    return g


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    g = build_res01()
    g.render(str(OUT / "res01"))
    print("rendered res01 guide")
