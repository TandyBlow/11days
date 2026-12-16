# -*- coding: utf-8 -*-
"""校准：按公式选 R59 卡片并在 5x7 槽位图放置。"""
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_r59"
OUT.mkdir(parents=True, exist_ok=True)
CAM = C.cell_corner_world(22, 47)
ORTHO = 8.0


def card_x(k, c):
    s = min(c, 12) * 8.0 / 3.0
    return int(round(394.5 + (k - 1 - s) * 173.3))


def pick(g, k, c, first=False):
    g.click(1178, 829, wait=1.3 if first else 0.9)
    g.click(353, 519, wait=0.8 if first else 0.55)
    g.wheel_n(120, 14, 750, 610, gap=0.04, wait=0.55)
    if c:
        g.wheel_n(-120, c, 750, 610, gap=0.05, wait=0.4)
    x = card_x(k, c)
    print("pick k", k, "c", c, "x", x, flush=True)
    g.click(x, 615, wait=0.7)


def main():
    save = OUT / "save_place"
    g = D.Game(save, OUT / "player_place.log",
               extra=("-r59cam", f"{CAM[0]:.3f},{CAM[1]:.3f}", "-r59ortho", str(ORTHO)))
    tests = [(16, 5, 4, 20, "r59_color_terrace"), (19, 6, 12, 20, "r59_fisher_cottage"),
             (23, 7, 20, 20, "r59_knight_manor"), (31, 10, 28, 20, "r59_wisteria_villa")]
    first = True
    for k, c, ax, ay, tag in tests:
        pick(g, k, c, first)
        first = False
        p = D.cell_screen(ax + 1, ay + 1, CAM[0], CAM[1], ortho=ORTHO)
        g.move(p[0], p[1], dur=0.35)
        time.sleep(0.5)
        g.snap(OUT / f"place_{k}_preview.jpg")
        g.click(p[0], p[1], wait=0.5)
        rows = D.read_layout(save) or []
        print(tag, "p", p, "last", rows[-1] if rows else None, flush=True)
        g.click(1150, 560, button="right", wait=0.35)
    g.close()


if __name__ == "__main__":
    main()
