# -*- coding: utf-8 -*-
import sys, time, shutil
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m
import win_cap as wc

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/ui_probe")
OUT.mkdir(parents=True, exist_ok=True)
save = OUT / "save"
shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
proc, hwnd = m.launch(args=("-savedir", str(save)), log_name=str(OUT / "player.log"))
time.sleep(11)
d = m.Driver(hwnd)
def snap(name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.save(OUT / (name + ".jpg"), quality=88)
        print(name, im.size)
snap("00_start")
d.click(1192, 820); time.sleep(1.2); snap("01_menu")
d.click(638, 521); time.sleep(1.0); snap("02_commercial")
d.drag(1120, 620, 340, 620, dur=1.0); time.sleep(0.8); snap("03_commercial_scrolled")
d.drag(1120, 620, 340, 620, dur=1.0); time.sleep(0.8); snap("04_commercial_scrolled2")
d.drag(1120, 620, 340, 620, dur=1.0); time.sleep(0.8); snap("05_commercial_scrolled3")
d.click(735, 521); time.sleep(1.0); snap("06_decor")
for i in range(5):
    d.drag(1120, 620, 340, 620, dur=0.9); time.sleep(0.6)
snap("07_decor_end")
for i in range(2):
    d.drag(1120, 620, 340, 620, dur=0.9); time.sleep(0.6)
snap("08_decor_end2")
m.close_r60(); time.sleep(1)
print("done")
