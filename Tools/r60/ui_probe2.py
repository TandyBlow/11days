# -*- coding: utf-8 -*-
import sys, time, shutil, subprocess, ctypes
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m
import win_cap as wc
import real_input as ri

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/ui_probe2")
OUT.mkdir(parents=True, exist_ok=True)
save = OUT / "save"
shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
m.close_r60()
cmd = [m.exe_path(), "-freebuild", "-r60", "-savedir", str(save), "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0", "-logFile", str(OUT / "player.log")]
proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
hwnd = None
t0 = time.time()
while time.time() - t0 < 45:
    wins = m.find_windows()
    if wins:
        hwnd = wins[0][0]
        if m.client_size(hwnd) == (1536, 864): break
    time.sleep(0.3)
print("hwnd", hwnd, m.client_size(hwnd) if hwnd else None)
time.sleep(11)
import ctypes, ctypes.wintypes as wt
u = m.user32; k = m.k32
fg = u.GetForegroundWindow()
if fg != hwnd:
    fg_tid = u.GetWindowThreadProcessId(fg, ctypes.byref(wt.DWORD()))
    cur_tid = k.GetCurrentThreadId()
    u.AttachThreadInput(cur_tid, fg_tid, True)
    u.ShowWindow(hwnd, 9); u.BringWindowToTop(hwnd); u.SetForegroundWindow(hwnd); u.SetFocus(hwnd)
    u.AttachThreadInput(cur_tid, fg_tid, False)
    time.sleep(0.6)
print("fg ok", u.GetForegroundWindow() == hwnd)
d = ri.RealDriver(hwnd); d.ensure_fg()
def snap(name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.save(OUT / (name + ".jpg"), quality=88); print(name)
snap("00_start")
d.click(1192, 820); time.sleep(1.4); snap("01_menu")
d.click(638, 521); time.sleep(1.2); snap("02_commercial")
for i in range(3):
    d.click(638, 521)
    time.sleep(0.4)
    d.drag(1120, 600, 360, 600, dur=0.9)
    time.sleep(0.8)
    snap(f"03_commercial_scroll{i}")
d.click(735, 521); time.sleep(1.0); snap("04_decor")
for i in range(6):
    d.click(735, 521); time.sleep(0.3)
    d.drag(1120, 600, 360, 600, dur=0.9); time.sleep(0.6)
    snap(f"05_decor_scroll{i}")
d.click(1150, 300, button="right"); time.sleep(0.6); snap("06_closed")
m.close_r60(); time.sleep(1)
print("done")
