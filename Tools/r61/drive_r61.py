# -*- coding: utf-8 -*-
"""R61 Windows 构建真实输入驱动：启动、前台、截图、存档读取、网格→屏幕映射。"""
import ctypes
import ctypes.wintypes as wt
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_r61")
BUILD = ROOT / "Builds/Windows_R61"
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(ROOT / "Tools/r60"))
sys.path.append(str(ROOT / "Tools/r57"))
import config as C
import mouse_r61 as m
import win_cap as wc
import real_input as ri

REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"


def real_hashes():
    return {f: sha(REAL_SAVE / f) for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}


def ensure_fg(hwnd):
    u, k = m.user32, m.k32
    fg = u.GetForegroundWindow()
    if fg != hwnd:
        fg_tid = u.GetWindowThreadProcessId(fg, None) if fg else 0
        gt = u.GetWindowThreadProcessId(hwnd, None)
        cur_tid = k.GetCurrentThreadId()
        if fg_tid:
            u.AttachThreadInput(cur_tid, fg_tid, True)
        if gt:
            u.AttachThreadInput(cur_tid, gt, True)
        u.keybd_event(0x12, 0, 0, 0)
        time.sleep(0.05)
        u.keybd_event(0x12, 0, 2, 0)
        u.ShowWindow(hwnd, 9)
        u.BringWindowToTop(hwnd)
        u.SetForegroundWindow(hwnd)
        u.SetFocus(hwnd)
        if gt:
            u.AttachThreadInput(cur_tid, gt, False)
        if fg_tid:
            u.AttachThreadInput(cur_tid, fg_tid, False)
        time.sleep(0.5)
    return u.GetForegroundWindow() == hwnd


def launch(save, log, extra=(), width=1536, height=864, wait=11.0, foreground=True, close_first=True):
    save = Path(save)
    if close_first:
        m.close_r61()
        time.sleep(0.3)
    cmd = [m.exe_path(), "-freebuild", "-r61", "-savedir", str(save),
           "-screen-width", str(width), "-screen-height", str(height), "-screen-fullscreen", "0",
           "-logFile", str(log)] + list(extra)
    proc = subprocess.Popen(cmd, cwd=str(BUILD))
    hwnd = None
    t0 = time.time()
    while time.time() - t0 < 45:
        wins = m.find_windows()
        if wins:
            hwnd = wins[0][0]
            if m.client_size(hwnd) == (width, height):
                break
        time.sleep(0.3)
    if hwnd and foreground:
        ensure_fg(hwnd)
    time.sleep(wait)
    if hwnd:
        ensure_fg(hwnd)
    return proc, hwnd


def close():
    m.close_r61()
    time.sleep(0.5)


def snap(hwnd, path, quality=90):
    im = wc.capture_window_rect(hwnd)
    if im is not None:
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        im.save(path, quality=quality)
    return im


def cell_screen(gx, gy, cam_wx, cam_wy, width=1536, height=864, ortho=4.4):
    # 单元格 (gx,gy) 的角点世界坐标 → 屏幕像素
    wx, wy = C.cell_corner_world(gx, gy)
    ppu = height / (2.0 * ortho)
    return int(round(width / 2.0 + (wx - cam_wx) * ppu)), int(round(height / 2.0 - (wy - cam_wy) * ppu))


def read_layout(save, fname="freebuild_layout.json"):
    p = Path(save) / fname
    if not p.exists():
        return None
    try:
        d = json.loads(p.read_text(encoding="utf-8"))
    except Exception:
        return None
    return [(b.get("buildingName"), b.get("gridX"), b.get("gridY"), b.get("rotation")) for b in d.get("buildings", [])]


class Game:
    def __init__(self, save, log, extra=(), fresh=True, wait=11.0):
        self.save = Path(save)
        self.log = Path(log)
        if fresh and self.save.exists():
            shutil.rmtree(self.save, ignore_errors=True)
        self.save.mkdir(parents=True, exist_ok=True)
        self.log.parent.mkdir(parents=True, exist_ok=True)
        self.proc, self.hwnd = launch(self.save, self.log, extra=extra, wait=wait)
        self.d = ri.RealDriver(self.hwnd)

    def fg(self):
        ensure_fg(self.hwnd)
        self.d.ensure_fg()

    def _retry(self, fn, *a, **k):
        for attempt in range(3):
            try:
                self.fg()
                return fn(*a, **k)
            except Exception as e:
                if "ForegroundLost" not in type(e).__name__ or attempt == 2:
                    raise
                time.sleep(0.35)

    def click(self, x, y, button="left", hold=0.07, pre=0.16, wait=0.25):
        self._retry(self.d.click, x, y, button=button, hold=hold, pre=pre)
        time.sleep(wait)

    def move(self, x, y, dur=0.22):
        self._retry(self.d.move, x, y, dur=dur)

    def drag(self, x0, y0, x1, y1, dur=0.7, hold=0.12, wait=0.35):
        self._retry(self.d.drag, x0, y0, x1, y1, dur=dur, hold=hold)
        time.sleep(wait)

    def key(self, vk, wait=0.3):
        self._retry(self.d.key, vk)
        time.sleep(wait)

    def wheel_n(self, delta, n, x, y, gap=0.03, wait=0.15):
        self.fg()
        self.d.move(x, y, dur=0.12)
        for _ in range(n):
            if m.user32.GetForegroundWindow() != self.hwnd:
                ensure_fg(self.hwnd)
            self.d.ensure_fg()
            m.user32.mouse_event(0x0800, 0, 0, int(delta), 0)
            time.sleep(gap)
        time.sleep(wait)

    def snap(self, path):
        return snap(self.hwnd, path)

    def close(self):
        try:
            m.close_r61()
        except Exception:
            pass
        time.sleep(0.4)
