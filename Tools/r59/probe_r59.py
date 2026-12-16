# -*- coding: utf-8 -*-
"""探测 R59 住宅图鉴页签与卡片位置（真实输入）。"""
import json
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_r59"
OUT.mkdir(parents=True, exist_ok=True)
CAM = C.cell_corner_world(40, 45)
ORTHO = 5.0


def main():
    g = D.Game(OUT / "save", OUT / "player.log",
               extra=("-r59cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r59ortho", str(ORTHO)))
    g.click(1178, 829, wait=1.4)
    g.snap(OUT / "menu_open.jpg")
    # 依次点四个页签并拍图
    for i, x in enumerate((353, 448, 543, 638)):
        g.click(x, 519, wait=0.8)
        g.snap(OUT / f"tab_{i}_{x}.jpg")
    g.close()
    print("done", list(OUT.glob("*.jpg")))


if __name__ == "__main__":
    main()
