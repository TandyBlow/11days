# -*- coding: utf-8 -*-
"""R58 Windows build helpers: only touch the Windows_R58 player; window-message input, no focus stealing."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_r58")
BUILD = ROOT / "Builds/Windows_R58"
user32 = ctypes.windll.user32
k32 = ctypes.windll.kernel32
user32.SetProcessDPIAware()

WM_MOUSEMOVE = 0x0200
WM_LBUTTONDOWN = 0x0201
WM_LBUTTONUP = 0x0202
WM_RBUTTONDOWN = 0x0204
WM_RBUTTONUP = 0x0205
WM_MOUSEWHEEL = 0x020A
WM_KEYDOWN = 0x0100
WM_KEYUP = 0x0101


def _pid_exe(pid):
    h = k32.OpenProcess(0x1000, False, pid)
    if not h:
        return ""
    buf = ctypes.create_unicode_buffer(1024)
    size = wt.DWORD(1024)
    ok = k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(size))
    k32.CloseHandle(h)
    return buf.value if ok else ""


def find_windows():
    res = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lparam):
        if not user32.IsWindowVisible(hwnd):
            return True
        cls = ctypes.create_unicode_buffer(64)
        user32.GetClassNameW(hwnd, cls, 64)
        if cls.value.startswith("UnityWndClass"):
            pid = wt.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            ex = _pid_exe(pid.value)
            if "windows_r58" in ex.lower():
                buf = ctypes.create_unicode_buffer(256)
                user32.GetWindowTextW(hwnd, buf, 256)
                res.append((hwnd, pid.value, buf.value))
        return True

    user32.EnumWindows(cb, 0)
    return res


def exe_path():
    exes = [f for f in os.listdir(BUILD) if f.lower().endswith(".exe") and "unitycrash" not in f.lower()]
    return str(BUILD / exes[0])


def close_r58(timeout=8.0):
    for hwnd, pid, title in find_windows():
        user32.PostMessageW(hwnd, 0x0010, 0, 0)
    t0 = time.time()
    while time.time() - t0 < timeout:
        if not find_windows():
            return True
        time.sleep(0.3)
    return False


def client_size(hwnd):
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    return r.right - r.left, r.bottom - r.top


def park_window(hwnd, width, height):
    # move offscreen without resizing or activating so recording never disturbs the desktop
    SWP_NOSIZE = 0x0001
    SWP_NOZORDER = 0x0004
    SWP_NOACTIVATE = 0x0010
    user32.SetWindowPos(hwnd, 0, -width - 200, 40, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)


def launch(width=1536, height=864, args=(), log_name="player.log", offscreen=True):
    close_r58()
    exe = exe_path()
    cmd = [exe, "-freebuild", "-r58"] + list(args) + [
        "-screen-width", str(width), "-screen-height", str(height),
        "-screen-fullscreen", "0", "-logFile", str(log_name)]
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4  # SW_SHOWNOACTIVATE
    proc = subprocess.Popen(cmd, cwd=str(BUILD), startupinfo=si)
    t0 = time.time()
    hwnd = None
    while time.time() - t0 < 45:
        wins = find_windows()
        if wins:
            hwnd = wins[0][0]
            cw, ch = client_size(hwnd)
            if cw > 200 and ch > 200:
                break
        time.sleep(0.3)
    if hwnd and offscreen:
        park_window(hwnd, width, height)
    return proc, hwnd


class Driver:
    def __init__(self, hwnd):
        self.hwnd = hwnd
        self.cursor = [0, 0]
        self._down = {}

    def _lp(self, x, y):
        return ((int(y) & 0xFFFF) << 16) | (int(x) & 0xFFFF)

    def move(self, x, y, dur=0.25, steps=None):
        if steps is None:
            steps = max(4, int(dur / 0.016))
        x0, y0 = self.cursor
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x - x0) * i / steps))
            ny = int(round(y0 + (y - y0) * i / steps))
            self.cursor = [nx, ny]
            w = 0
            if self._down.get("left"):
                w |= 1
            if self._down.get("right"):
                w |= 2
            user32.PostMessageW(self.hwnd, WM_MOUSEMOVE, w, self._lp(nx, ny))
            time.sleep(dur / steps)

    def down(self, button="left"):
        x, y = self.cursor
        self._down[button] = True
        if button == "left":
            user32.PostMessageW(self.hwnd, WM_LBUTTONDOWN, 1, self._lp(x, y))
        else:
            user32.PostMessageW(self.hwnd, WM_RBUTTONDOWN, 2, self._lp(x, y))

    def up(self, button="left"):
        x, y = self.cursor
        self._down[button] = False
        if button == "left":
            user32.PostMessageW(self.hwnd, WM_LBUTTONUP, 0, self._lp(x, y))
        else:
            user32.PostMessageW(self.hwnd, WM_RBUTTONUP, 0, self._lp(x, y))

    def click(self, x, y, button="left", hold=0.07, pre=0.14):
        self.move(x, y, dur=pre)
        time.sleep(0.08)
        self.down(button)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.14)

    def drag(self, x0, y0, x1, y1, dur=0.9, hold=0.12, button="left", steps=None):
        self.move(x0, y0, dur=0.2)
        time.sleep(0.1)
        self.down(button)
        time.sleep(hold)
        if steps is None:
            steps = max(10, int(dur / 0.016))
        for i in range(1, steps + 1):
            nx = int(round(x0 + (x1 - x0) * i / steps))
            ny = int(round(y0 + (y1 - y0) * i / steps))
            self.cursor = [nx, ny]
            w = 1 if self._down.get("left") else 0
            user32.PostMessageW(self.hwnd, WM_MOUSEMOVE, w, self._lp(nx, ny))
            time.sleep(dur / steps)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.18)

    def wheel(self, delta, x=None, y=None):
        if x is not None:
            self.move(x, y, dur=0.1)
        p = wt.POINT(0, 0)
        user32.ClientToScreen(self.hwnd, ctypes.byref(p))
        sx, sy = p.x + self.cursor[0], p.y + self.cursor[1]
        user32.PostMessageW(self.hwnd, WM_MOUSEWHEEL, ((int(delta) & 0xFFFF) << 16), self._lp(sx, sy))
        time.sleep(0.18)

    def key_down(self, vk):
        scan = user32.MapVirtualKeyW(vk, 0)
        user32.PostMessageW(self.hwnd, WM_KEYDOWN, vk, 1 | (scan << 16))
        time.sleep(0.05)

    def key_up(self, vk):
        scan = user32.MapVirtualKeyW(vk, 0)
        user32.PostMessageW(self.hwnd, WM_KEYUP, vk, 1 | (scan << 16) | 0xC0000000)
        time.sleep(0.05)

    def key(self, vk, hold=0.07):
        self.key_down(vk)
        time.sleep(hold)
        self.key_up(vk)
        time.sleep(0.1)
