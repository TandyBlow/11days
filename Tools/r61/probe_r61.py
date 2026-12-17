# -*- coding: utf-8 -*-
"""窗口消息探针：打开装饰页签，逐格滚动截图，确认 R61 卡片位置与滚动步进。"""
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import mouse_r61 as m
sys.path.append(str(HERE.parents[1] / "Tools/r57"))
import win_cap as wc

OUT = HERE.parents[2] / "_simshots/r61/probe"
OUT.mkdir(parents=True, exist_ok=True)
CAM = "2.4907,0.2398"


def snap(hwnd, name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.save(OUT / name)


def main():
    proc, hwnd = m.launch(args=["-r59", "-r59cam", CAM, "-r59ortho", "1.2"],
                          log_name=str(OUT / "probe.log"), extra_flags=("-freebuild", "-r61"),
                          width=1536, height=864)
    print("hwnd", hwnd)
    try:
        time.sleep(10.0)
        d = m.Driver(hwnd)
        snap(hwnd, "p0_start.png")
        d.click(1178, 829)
        time.sleep(1.2)
        snap(hwnd, "p1_catalog.png")
        d.click(638, 519)
        time.sleep(0.9)
        snap(hwnd, "p2_scenery.png")
        for _ in range(15):
            d.wheel(120, 750, 610, wait=0.05)
        time.sleep(0.5)
        snap(hwnd, "p3_reset.png")
        for i in range(1, 15):
            d.wheel(-120, 750, 610, wait=0.25)
            snap(hwnd, "p4_w%02d.png" % i)
    finally:
        m.close_r61()


if __name__ == "__main__":
    main()
