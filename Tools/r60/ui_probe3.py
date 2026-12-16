# -*- coding: utf-8 -*-
import sys, time, shutil, subprocess, ctypes, ctypes.wintypes as wt
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m, win_cap as wc, real_input as ri

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/ui_probe3")
OUT.mkdir(parents=True, exist_ok=True)
save = OUT / "save"
shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
m.close_r60()
cmd = [m.exe_path(), "-freebuild", "-r60", "-savedir", str(save), "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0", "-logFile", str(OUT / "player.log")]
proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
hwnd = None; t0 = time.time()
while time.time() - t0 < 45:
    wins = m.find_windows()
    if wins:
        hwnd = wins[0][0]
        if m.client_size(hwnd) == (1536, 864): break
    time.sleep(0.3)
time.sleep(11)
u = m.user32; k = m.k32
fg = u.GetForegroundWindow()
if fg != hwnd:
    fg_tid = u.GetWindowThreadProcessId(fg, ctypes.byref(wt.DWORD()))
    cur_tid = k.GetCurrentThreadId()
    u.AttachThreadInput(cur_tid, fg_tid, True)
    u.ShowWindow(hwnd, 9); u.BringWindowToTop(hwnd); u.SetForegroundWindow(hwnd); u.SetFocus(hwnd)
    u.AttachThreadInput(cur_tid, fg_tid, False)
    time.sleep(0.6)
d = ri.RealDriver(hwnd); d.ensure_fg()
def snap(name):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        im.save(OUT / (name + ".jpg"), quality=88); print(name)
d.click(1192, 820); time.sleep(1.2)
d.click(543, 519); time.sleep(1.0); snap("c0_commercial_open")
for i in range(8):
    d.drag(1120, 600, 360, 600, dur=0.8); time.sleep(0.55)
    snap(f"c1_scroll{i}")
# move onto last cards
d.move(1090, 630, dur=0.3); time.sleep(0.6); snap("c2_hover_last")
d.click(1085, 630); time.sleep(1.0); snap("c3_selected")
# preview near center
d.move(760, 360, dur=0.4); time.sleep(0.9); snap("c4_preview")
d.key(ord('R')); time.sleep(0.8); snap("c5_preview_R")
d.click(1150, 300, button="right"); time.sleep(0.5)
d.click(638, 519); time.sleep(1.0); snap("d0_decor_open")
for i in range(4):
    d.drag(1120, 600, 360, 600, dur=0.8); time.sleep(0.55)
    snap(f"d1_scroll{i}")
m.close_r60(); time.sleep(1)
print("done")
