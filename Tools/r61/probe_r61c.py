# -*- coding: utf-8 -*-
"""窗口消息探针 3：景观页签、选卡、地面放置/确认、连续建造开关。"""
import json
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
SAVE = OUT / "save3"


def snap(hwnd, name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.convert("RGB").resize((1100, 619)).save(OUT / (name + ".jpg"), quality=82)


def layout():
    p = SAVE / "freebuild_layout.json"
    if not p.exists():
        return None
    try:
        return [(b["buildingName"], b["gridX"], b["gridY"], b["rotation"]) for b in json.loads(p.read_text(encoding="utf-8"))["buildings"]]
    except Exception:
        return None


def main():
    SAVE.mkdir(parents=True, exist_ok=True)
    proc, hwnd = m.launch(args=["-r59", "-r59cam", "2.4907,0.2398", "-r59ortho", "1.2", "-savedir", str(SAVE)],
                          log_name=str(OUT / "probe3.log"), extra_flags=("-freebuild", "-r61"),
                          width=1536, height=864)
    try:
        time.sleep(10.0)
        d = m.Driver(hwnd)
        d.click(1394, 746)
        time.sleep(1.0)
        d.click(999, 507)
        time.sleep(0.9)
        snap(hwnd, "r1_scenery")
        d.click(310, 650)
        time.sleep(0.9)
        snap(hwnd, "r2_card1")
        print("after card layout", layout())
        d.click(760, 400)
        time.sleep(0.8)
        snap(hwnd, "r3_tap_ground")
        print("after tap layout", layout())
        d.click(840, 765)
        time.sleep(0.8)
        snap(hwnd, "r4_confirm")
        print("after confirm layout", layout())
    finally:
        m.close_r61()


if __name__ == "__main__":
    main()
