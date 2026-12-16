# -*- coding: utf-8 -*-
"""验证快速滚轮节奏下卡片位置是否符合 s=n*8/3。"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_r59"
OUT.mkdir(parents=True, exist_ok=True)
CAM = C.cell_corner_world(40, 45)


def main():
    g = D.Game(OUT / "save5", OUT / "player5.log",
               extra=("-r59cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r59ortho", "5.0"))
    g.click(1178, 829, wait=1.4)
    g.click(353, 519, wait=0.9)
    g.wheel_n(-120, 5, 750, 610, gap=0.05, wait=0.35)
    g.snap(OUT / "fast_m5.jpg")
    g.wheel_n(-120, 3, 750, 610, gap=0.05, wait=0.4)
    g.snap(OUT / "fast_m8.jpg")
    g.wheel_n(120, 14, 750, 610, gap=0.04, wait=0.6)
    g.snap(OUT / "fast_reset.jpg")
    g.wheel_n(-120, 4, 750, 610, gap=0.05, wait=0.35)
    g.snap(OUT / "fast_n4.jpg")
    g.close()
    print("done")


if __name__ == "__main__":
    main()
