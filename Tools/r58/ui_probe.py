# -*- coding: utf-8 -*-
"""Probe R58 freebuild UI layout via offscreen window capture (no focus stealing)."""
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r58 as m
import win_cap as wc

OUT = Path(r"D:/others/TapTapGameJam/11days_r58/_simshots/r58/record/probe")
OUT.mkdir(parents=True, exist_ok=True)
SAVE = OUT / "save"


def snap(hwnd, name):
    im = wc.capture_window_rect(hwnd)
    if im is None:
        print("capture None", name)
        return
    im.save(OUT / (name + ".jpg"), quality=88)
    print("snap", name, im.size)


def main():
    save = SAVE
    if not save.exists():
        save.mkdir(parents=True)
    proc, hwnd = m.launch(1536, 864, args=("-savedir", str(save), "-r58cam", "0.55,0.26", "-r58ortho", "4.4"),
                          log_name=str(OUT / "probe.log"))
    print("hwnd", hwnd)
    time.sleep(12.0)
    d = m.Driver(hwnd)
    snap(hwnd, "p0_initial")
    d.click(1180, 830)
    time.sleep(1.2)
    snap(hwnd, "p1_menu")
    d.click(638, 521)
    time.sleep(1.0)
    snap(hwnd, "p2_decor")
    for i in range(4):
        d.drag(1120, 620, 340, 620, dur=0.9)
        time.sleep(0.8)
        snap(hwnd, f"p3_swipe{i + 1}")
    d.drag(420, 620, 600, 620, dur=0.6)
    time.sleep(0.6)
    snap(hwnd, "p4_back")
    d.click(1150, 560, button="right")
    time.sleep(0.5)
    m.close_r58()
    print("done")


if __name__ == "__main__":
    main()
