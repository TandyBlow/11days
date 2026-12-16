# -*- coding: utf-8 -*-
import sys, time, shutil, subprocess, ctypes, ctypes.wintypes as wt
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "r57"))
import mouse_r60 as m, real_input as ri

OUT = Path(r"D:/others/TapTapGameJam/11days_r60/_simshots/r60/eval/calib2")
OUT.mkdir(parents=True, exist_ok=True)
res = []
def trial(label, tabx, drags, x, y=630):
    save = OUT / ("save_" + label); shutil.rmtree(save, ignore_errors=True); save.mkdir(parents=True)
    logp = OUT / (label + ".log")
    m.close_r60(); time.sleep(0.3)
    cmd = [m.exe_path(), "-freebuild", "-r60", "-savedir", str(save), "-screen-width", "1536", "-screen-height", "864", "-screen-fullscreen", "0", "-logFile", str(logp)]
    proc = subprocess.Popen(cmd, cwd=str(m.BUILD))
    hwnd = None; t0 = time.time()
    while time.time() - t0 < 45:
        wins = m.find_windows()
        if wins:
            hwnd = wins[0][0]
            if m.client_size(hwnd) == (1536, 864): break
        time.sleep(0.3)
    time.sleep(10.5)
    u = m.user32; k = m.k32
    fg = u.GetForegroundWindow()
    if fg != hwnd:
        fg_tid = u.GetWindowThreadProcessId(fg, ctypes.byref(wt.DWORD())); cur_tid = k.GetCurrentThreadId()
        u.AttachThreadInput(cur_tid, fg_tid, True)
        u.ShowWindow(hwnd, 9); u.BringWindowToTop(hwnd); u.SetForegroundWindow(hwnd); u.SetFocus(hwnd)
        u.AttachThreadInput(cur_tid, fg_tid, False); time.sleep(0.5)
    d = ri.RealDriver(hwnd); d.ensure_fg()
    d.click(1178, 829); time.sleep(1.2)
    d.click(tabx, 519); time.sleep(0.9)
    for _ in range(drags):
        d.drag(1100, 600, 380, 600, dur=0.7); time.sleep(0.55)
    before = logp.stat().st_size
    d.click(x, y); time.sleep(1.0)
    new = logp.read_text(encoding="utf-8", errors="replace")[before:]
    hit = [l.split("换选建筑:")[-1].strip() if "换选建筑:" in l else l.strip() for l in new.splitlines() if ("r60_" in l or "进入建造" in l or "换选建筑" in l)]
    res.append((label, tabx, drags, x, y, hit))
    m.close_r60(); time.sleep(0.4)
trial("c2_745", 543, 2, 745, 630)
trial("c2_910", 543, 2, 910, 630)
trial("c3_415", 543, 3, 415, 630)
trial("c4_580", 543, 4, 580, 630)
trial("d10_415", 638, 10, 415, 630)
trial("d10_745", 638, 10, 745, 630)
trial("d8_750", 638, 8, 750, 630)
for r in res: print(r)
