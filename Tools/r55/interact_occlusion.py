# -*- coding: utf-8 -*-
"""R55 tree occlusion fade/restore real-mouse capture."""
import sys, time
from pathlib import Path
try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
except Exception:
    pass
sys.path.insert(0, str(Path(__file__).resolve().parent))
import mouse_lib as ml
from recorder import Recorder

OUT = ml.OUT
LAYOUT = "D:/others/TapTapGameJam/11days_2/_simshots/r55/layouts/occlusion_lab.json"


def run():
    for hwnd, pid, title in ml.find_game_window()[1]:
        ml.user32.PostMessageW(hwnd, 0x0010, 0, 0)
    time.sleep(1.5)
    proc = ml.launch(1600, 900, args=["-r55layout", LAYOUT, "-r55ortho", "2.4", "-r55cam", "4.75,1.51", "-r55clock", "0.25"], log_name="occlusion.log")
    hwnd = ml.wait_window(60)
    time.sleep(7.0)
    ml.focus(hwnd)
    rc = Recorder(hwnd, subdir="occ_video")
    rc.start()

    def wait(t):
        time.sleep(t)

    def snap(n):
        ml.grab(hwnd, str(OUT / n))

    rc.set_caption("① 常态：树冠完整遮挡后方住宅")
    rc.move(1020, 610, dur=0.5); wait(1.2); snap("occ_01_intact.png")
    rc.set_caption("② 指针移到被遮挡的住宅上：局部树冠平滑淡出")
    rc.move(815, 455, dur=0.8); wait(0.3)
    rc.move(790, 430, dur=0.5); wait(1.0); snap("occ_02_faded.png")
    rc.set_caption("③ 指针停留：仅遮挡处树冠保持半透明，树干与树根不动")
    wait(1.2)
    rc.set_caption("④ 指针移开：树冠平滑恢复完整")
    rc.move(1010, 590, dur=0.8); wait(1.3); snap("occ_03_restored.png")
    rc.set_caption("⑤ 再次遮挡：同一处住宅再次被指针指向时淡出")
    rc.move(790, 430, dur=0.7); wait(1.0); snap("occ_04_faded2.png")
    rc.set_caption("⑥ 移开恢复完整树冠")
    rc.move(1040, 600, dur=0.8); wait(1.2); snap("occ_05_restored2.png")
    wait(0.5)
    n, sec = rc.stop()
    print("frames", n, "sec", round(sec, 1), "fps", round(n / sec, 1), flush=True)
    try:
        proc.wait(timeout=2)
    except Exception:
        ml.close_running()


if __name__ == "__main__":
    run()
