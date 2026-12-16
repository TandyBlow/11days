# -*- coding: utf-8 -*-
import sys, time, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import drive_r60 as D
import config as C

OUT = C.EVAL / "probe_select"
OUT.mkdir(parents=True, exist_ok=True)
cam_w = C.cell_corner_world(40, 45)
g = D.Game(OUT / "save", OUT / "player.log",
           extra=("-r60cam", f"{cam_w[0]:.3f},{cam_w[1]:.3f}", "-r60ortho", "5.0"))


def cs(gx, gy):
    return D.cell_screen(gx, gy, cam_w[0], cam_w[1], ortho=5.0)


def pick(tab_x, wheel_n, slot_x):
    g.click(1178, 829, wait=0.9)
    g.click(tab_x, 519, wait=0.7)
    g.wheel(2400, 750, 610, wait=0.2)
    if wheel_n:
        for _ in range(wheel_n):
            g.wheel(-120, 750, 610, wait=0.18)
    g.click(slot_x, 620, wait=0.8)


def cancel():
    g.click(1150, 610, button="right", wait=0.4)


def lay(tag):
    rows = D.read_layout(g.save)
    print(tag, "n=", None if rows is None else len(rows), rows)
    return rows


# 1) 04 甜品屋 commercial n=5 slot 910 at (26,48)
pick(543, 5, 910)
g.snap(OUT / "s1_selected.jpg")
p = cs(26, 48)
g.move(p[0], p[1], dur=0.4)
time.sleep(0.5)
g.snap(OUT / "s1_preview.jpg")
g.click(p[0], p[1], wait=0.6)
g.snap(OUT / "s1_placed.jpg")
lay("after04")
cancel()

# 2) 02 冰淇淋店 n=8 slot 415, R toggled at (34,48)
pick(543, 8, 415)
p = cs(34, 48)
g.move(p[0], p[1], dur=0.4)
time.sleep(0.45)
g.snap(OUT / "s2_preview0.jpg")
g.key(0x52)
time.sleep(0.45)
g.snap(OUT / "s2_preview1.jpg")
g.click(p[0], p[1], wait=0.6)
lay("after02")
cancel()

# 3) 13 柠檬汽水车 decoration n=0 slot 745 at (30,40)
pick(638, 0, 745)
p = cs(30, 40)
g.move(p[0], p[1], dur=0.4)
time.sleep(0.45)
g.snap(OUT / "s3_preview.jpg")
g.click(p[0], p[1], wait=0.6)
g.snap(OUT / "s3_placed.jpg")
lay("after13")
cancel()

# 4) 14 鲜花推车 decoration n=0 slot 580 R at (34,40)
pick(638, 0, 580)
p = cs(34, 40)
g.move(p[0], p[1], dur=0.4)
time.sleep(0.45)
g.key(0x52)
time.sleep(0.4)
g.click(p[0], p[1], wait=0.6)
lay("after14")
cancel()

# 5) 01 海鲜餐厅 n=8 slot 910 at (46,48) big 6x6
pick(543, 8, 910)
p = cs(46, 48)
g.move(p[0], p[1], dur=0.4)
time.sleep(0.45)
g.click(p[0], p[1], wait=0.6)
lay("after01")
cancel()
g.close()
print("done")
