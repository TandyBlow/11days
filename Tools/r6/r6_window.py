# -*- coding: utf-8 -*-
"""R6 Windows player helpers: message-level mouse/key input, window snapshot, no focus stealing."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RELEASE_BUILD = ROOT / "Builds" / "Windows_R6"
DEBUG_BUILD = ROOT / "Builds" / "Windows_R6_Debug"
user32 = ctypes.windll.user32
gdi32 = ctypes.windll.gdi32
k32 = ctypes.windll.kernel32
user32.SetProcessDPIAware()

WM_CLOSE = 0x0010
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


def find_windows(debug=False):
    want_dir = "windows_r6_debug" if debug else "windows_r6"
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
            if os.path.dirname(ex).lower().endswith("\\" + want_dir):
                buf = ctypes.create_unicode_buffer(256)
                user32.GetWindowTextW(hwnd, buf, 256)
                res.append((hwnd, pid.value, buf.value))
        return True

    user32.EnumWindows(cb, 0)
    return res


def exe_path(debug=False):
    build = DEBUG_BUILD if debug else RELEASE_BUILD
    exes = [f for f in os.listdir(build) if f.lower().endswith(".exe") and "unitycrash" not in f.lower()]
    return str(build / exes[0])


def close_player(debug=False, timeout=8.0):
    for hwnd, pid, title in find_windows(debug):
        user32.PostMessageW(hwnd, WM_CLOSE, 0, 0)
    t0 = time.time()
    while time.time() - t0 < timeout:
        if not find_windows(debug):
            return True
        time.sleep(0.25)
    return False


def client_size(hwnd):
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    return r.right - r.left, r.bottom - r.top


def park_window(hwnd, width, height):
    user32.SetWindowPos(hwnd, 0, 0, 0, 0, 0, 0x0001 | 0x0004 | 0x0010)


def launch(save, log, extra=(), width=1536, height=864, debug=False, close_first=True, wait=0.0):
    save = Path(save).resolve()
    log = Path(log).resolve()
    if close_first:
        close_player(debug)
        time.sleep(0.3)
    save.mkdir(parents=True, exist_ok=True)
    log.parent.mkdir(parents=True, exist_ok=True)
    cmd = [exe_path(debug), "-freebuild", "-savedir", str(save),
           "-screen-width", str(width), "-screen-height", str(height), "-screen-fullscreen", "0",
           "-logFile", str(log)] + list(extra)
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    proc = subprocess.Popen(cmd, cwd=str(Path(exe_path(debug)).parent), startupinfo=si,
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    hwnd = None
    t0 = time.time()
    while time.time() - t0 < 45:
        wins = find_windows(debug)
        if wins:
            hwnd = wins[0][0]
            cw, ch = client_size(hwnd)
            if cw == width and ch == height:
                break
        time.sleep(0.25)
    if hwnd:
        park_window(hwnd, width, height)
    if wait > 0:
        time.sleep(wait)
    return proc, hwnd


class _BMI(ctypes.Structure):
    _fields_ = [("biSize", wt.DWORD), ("biWidth", wt.LONG), ("biHeight", wt.LONG), ("biPlanes", wt.WORD),
                ("biBitCount", wt.WORD), ("biCompression", wt.DWORD), ("biSizeImage", wt.DWORD),
                ("biXPelsPerMeter", wt.LONG), ("biYPelsPerMeter", wt.LONG), ("biClrUsed", wt.DWORD),
                ("biClrImportant", wt.DWORD)]


def snap(hwnd, path=None):
    l, t, r, b = wt.RECT(), wt.RECT(), wt.RECT(), wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(l))
    user32.GetClientRect(hwnd, ctypes.byref(r))
    cp = wt.POINT(0, 0)
    user32.ClientToScreen(hwnd, ctypes.byref(cp))
    ox, oy = cp.x - l.left, cp.y - l.top
    w, h = l.right - l.left, l.bottom - l.top
    if w <= 0 or h <= 0:
        return None
    hdc = user32.GetWindowDC(hwnd)
    mdc = gdi32.CreateCompatibleDC(hdc)
    bmp = gdi32.CreateCompatibleBitmap(hdc, w, h)
    gdi32.SelectObject(mdc, bmp)
    ok = user32.PrintWindow(hwnd, mdc, 2)
    bi = _BMI()
    bi.biSize = ctypes.sizeof(_BMI)
    bi.biWidth = w
    bi.biHeight = -h
    bi.biPlanes = 1
    bi.biBitCount = 32
    bi.biCompression = 0
    buf = ctypes.create_string_buffer(w * h * 4)
    gdi32.GetDIBits(mdc, bmp, 0, h, buf, ctypes.byref(bi), 0)
    gdi32.DeleteObject(bmp)
    gdi32.DeleteDC(mdc)
    user32.ReleaseDC(hwnd, hdc)
    if not ok:
        return None
    im = Image.frombuffer("RGBA", (w, h), buf, "raw", "BGRA", 0, 1).convert("RGB")
    cw, ch = r.right - r.left, r.bottom - r.top
    if 0 <= ox <= w and 0 <= oy <= h and ox + cw <= w and oy + ch <= h:
        im = im.crop((ox, oy, ox + cw, oy + ch))
    if path is not None:
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        im.save(path, quality=90)
    return im


class ForegroundLost(RuntimeError):
    pass


class RealDriver:
    """OS mouse/keyboard input for the foreground game window only; never steals focus."""
    def __init__(self, hwnd):
        self.hwnd = hwnd
        self.cursor = [0, 0]
        self.origin = (0, 0)

    def is_fg(self):
        return user32.GetForegroundWindow() == self.hwnd

    def check(self):
        if not self.is_fg():
            raise ForegroundLost(f"foreground={user32.GetForegroundWindow()} != game={self.hwnd}")
        p = wt.POINT(0, 0)
        user32.ClientToScreen(self.hwnd, ctypes.byref(p))
        self.origin = (p.x, p.y)

    def _set(self, x, y):
        self.cursor = [int(x), int(y)]
        user32.SetCursorPos(self.origin[0] + int(x), self.origin[1] + int(y))

    def move(self, x, y, dur=0.25, steps=None):
        self.check()
        if steps is None:
            steps = max(4, int(dur / 0.016))
        x0, y0 = self.cursor
        for i in range(1, steps + 1):
            self._set(round(x0 + (x - x0) * i / steps), round(y0 + (y - y0) * i / steps))
            time.sleep(dur / steps)

    def down(self, button="left"):
        self.check()
        user32.mouse_event(0x0002 if button == "left" else 0x0008, 0, 0, 0, 0)

    def up(self, button="left"):
        user32.mouse_event(0x0004 if button == "left" else 0x0010, 0, 0, 0, 0)

    def click(self, x, y, button="left", hold=0.07, pre=0.16):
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
            self._set(round(x0 + (x1 - x0) * i / steps), round(y0 + (y1 - y0) * i / steps))
            time.sleep(dur / steps)
        time.sleep(hold)
        self.up(button)
        time.sleep(0.18)

    def wheel(self, delta, x=None, y=None):
        if x is not None:
            self.move(x, y, dur=0.12)
        self.check()
        user32.mouse_event(0x0800, 0, 0, int(delta), 0)
        time.sleep(0.18)

    def key(self, vk, hold=0.06, wait=0.12):
        self.check()
        user32.keybd_event(vk, 0, 0, 0)
        time.sleep(hold)
        user32.keybd_event(vk, 0, 0x0002, 0)
        time.sleep(wait)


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
            w = (1 if self._down.get("left") else 0) | (2 if self._down.get("right") else 0)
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
            w = 1 if self._down.get("left") else (2 if self._down.get("right") else 0)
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

    def key(self, vk, hold=0.07, wait=0.15):
        self.key_down(vk)
        time.sleep(hold)
        self.key_up(vk)
        time.sleep(wait)
