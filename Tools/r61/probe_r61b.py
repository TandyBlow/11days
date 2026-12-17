# -*- coding: utf-8 -*-
"""窗口消息探针 2：按当前 R5 移动 UI 坐标探测 建造/拆除/移动/更多 按钮。"""
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import mouse_r61 as m
sys.path.append(str(HERE.parent / "r57"))
import win_cap as wc

OUT = HERE.parents[1] / "_simshots/r61/probe"
OUT.mkdir(parents=True, exist_ok=True)
CAM = "2.4907,0.2398"


def snap(hwnd, name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.convert("RGB").resize((1100, 619)).save(OUT / (name + ".jpg"), quality=82)


def main():
    proc, hwnd = m.launch(args=["-r59", "-r59cam", CAM, "-r59ortho", "1.2"],
                          log_name=str(OUT / "probe2.log"), extra_flags=("-freebuild", "-r61"),
                          width=1536, height=864)
    try:
        time.sleep(10.0)
        d = m.Driver(hwnd)
        d.click(1394, 746)
        time.sleep(1.2)
        snap(hwnd, "q1_build")
        # 点击底部标签栏各候选位置（若已打开图鉴）
        d.click(1029, 764)
        time.sleep(0.9)
        snap(hwnd, "q2_shovel")
        d.click(1159, 764)
        time.sleep(0.9)
        snap(hwnd, "q3_move")
        d.click(279, 810)
        time.sleep(0.9)
        snap(hwnd, "q4_dots")
    finally:
        m.close_r61()


if __name__ == "__main__":
    main()
