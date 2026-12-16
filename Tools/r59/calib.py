# -*- coding: utf-8 -*-
import sys, time, shutil, subprocess, ctypes, ctypes.wintypes as wt
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m, real_input as ri

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/calib")
OUT.mkdir(parents=True, exist_ok=True)
save = OUT / "save"; shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
logp = OUT / "player.log"
m.close_r60()
cmd = [m.exe_path(), "-freebuild", "-r60", "-savedir", str(save), "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0", "-logFile", str(logp)]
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
    fg_tid = u.GetWindowThreadProcessId(fg, ctypes.byref(wt.DWORD())); cur_tid = k.GetCurrentThreadId()
    u.AttachThreadInput(cur_tid, fg_tid, True)
    u.ShowWindow(hwnd, 9); u.BringWindowToTop(hwnd); u.SetForegroundWindow(hwnd); u.SetFocus(hwnd)
    u.AttachThreadInput(cur_tid, fg_tid, False); time.sleep(0.6)
d = ri.RealDriver(hwnd); d.ensure_fg()
pos = [0]
def lognew():
    txt = logp.read_text(encoding="utf-8", errors="ignore")
    new = txt[pos[0]:]; pos[0] = len(txt)
    return [l for l in new.splitlines() if "换选建筑" in l or "进入建造" in l or "退出建造" in l]
pos[0] = len(logp.read_text(encoding="utf-8", errors="ignore"))
def try_click(tabx, drags, x, label):
    d.click(1178, 829); time.sleep(1.1)
    d.click(tabx, 519); time.sleep(0.9)
    for _ in range(drags):
        d.drag(1100, 600, 380, 600, dur=0.7); time.sleep(0.55)
    d.click(x, 600); time.sleep(0.9)
    lines = lognew()
    print(label, "drags", drags, "x", x, "->", lines)
    d.click(1150, 300, button="right"); time.sleep(0.5)
try_click(543, 2, 745, "com2x745")
try_click(543, 2, 910, "com2x910")
try_click(543, 3, 415, "com3x415")
try_click(543, 4, 580, "com4x580")
try_click(638, 10, 415, "dec10x415")
try_click(638, 10, 745, "dec10x745")
m.close_r60(); time.sleep(1)
