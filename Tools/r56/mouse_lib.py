# -*- coding: utf-8 -*-
"""Real OS mouse/keyboard driver + window capture for the R55 build."""
import ctypes, ctypes.wintypes as wt, os, subprocess, time
from pathlib import Path
from PIL import ImageGrab

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
BUILD = ROOT / "Builds/Windows_R56"
OUT = ROOT / "_simshots/r56/interact"
OUT.mkdir(parents=True, exist_ok=True)

user32 = ctypes.windll.user32
user32.SetProcessDPIAware()

SW_RESTORE = 9
INPUT_MOUSE = 0
INPUT_KEYBOARD = 1
MOUSEEVENTF_MOVE = 0x0001
MOUSEEVENTF_LEFTDOWN = 0x0002
MOUSEEVENTF_LEFTUP = 0x0004
MOUSEEVENTF_WHEEL = 0x0800
KEYEVENTF_KEYUP = 0x0002


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [("dx", wt.LONG), ("dy", wt.LONG), ("mouseData", wt.DWORD), ("dwFlags", wt.DWORD),
                ("time", wt.DWORD), ("dwExtraInfo", ctypes.POINTER(ctypes.c_ulong))]


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [("wVk", wt.WORD), ("wScan", wt.WORD), ("dwFlags", wt.DWORD), ("time", wt.DWORD),
                ("dwExtraInfo", ctypes.POINTER(ctypes.c_ulong))]


class _INPUTunion(ctypes.Union):
    _fields_ = [("mi", MOUSEINPUT), ("ki", KEYBDINPUT)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wt.DWORD), ("u", _INPUTunion)]


def find_game_window():
    exes = [f for f in os.listdir(BUILD) if f.lower().endswith(".exe") and "unitycrash" not in f.lower()]
    exe = str(BUILD / exes[0])
    res = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lparam):
        if not user32.IsWindowVisible(hwnd):
            return True
        cls = ctypes.create_unicode_buffer(64)
        user32.GetClassNameW(hwnd, cls, 64)
        if cls.value.startswith("UnityWndClass"):
            buf = ctypes.create_unicode_buffer(256)
            user32.GetWindowTextW(hwnd, buf, 256)
            pid = wt.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            res.append((hwnd, pid.value, buf.value))
        return True

    user32.EnumWindows(cb, 0)
    return exe, res


def window_rect(hwnd):
    r = wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom


def client_to_screen(hwnd, x, y):
    p = wt.POINT(x, y)
    user32.ClientToScreen(hwnd, ctypes.byref(p))
    return p.x, p.y


def client_size(hwnd):
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    return r.right - r.left, r.bottom - r.top


def focus(hwnd):
    user32.ShowWindow(hwnd, SW_RESTORE)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.25)


def move_mouse(x, y, steps=12, dt=0.012):
    p = wt.POINT()
    user32.GetCursorPos(ctypes.byref(p))
    px, py = p.x, p.y
    for i in range(1, steps + 1):
        nx = int(round(px + (x - px) * i / steps))
        ny = int(round(py + (y - py) * i / steps))
        user32.SetCursorPos(nx, ny)
        time.sleep(dt)


def click(x, y, button="left", hold=0.07):
    move_mouse(x, y)
    time.sleep(0.08)
    down = MOUSEEVENTF_LEFTDOWN if button == "left" else 0x0008
    up = MOUSEEVENTF_LEFTUP if button == "left" else 0x0010
    user32.mouse_event(down, 0, 0, 0, 0)
    time.sleep(hold)
    user32.mouse_event(up, 0, 0, 0, 0)
    time.sleep(0.12)


def drag(x0, y0, x1, y1, hold=0.1, steps=18):
    move_mouse(x0, y0)
    user32.mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0)
    time.sleep(hold)
    for i in range(1, steps + 1):
        user32.SetCursorPos(int(x0 + (x1 - x0) * i / steps), int(y0 + (y1 - y0) * i / steps))
        time.sleep(0.018)
    time.sleep(hold)
    user32.mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0)
    time.sleep(0.15)


def wheel(delta):
    user32.mouse_event(MOUSEEVENTF_WHEEL, 0, 0, int(delta), 0)
    time.sleep(0.12)


def key(vk, hold=0.05):
    user32.keybd_event(vk, 0, 0, 0)
    time.sleep(hold)
    user32.keybd_event(vk, 0, KEYEVENTF_KEYUP, 0)
    time.sleep(0.12)


def grab(hwnd, path=None):
    l, t, r, b = window_rect(hwnd)
    im = ImageGrab.grab(bbox=(l, t, r, b))
    if path:
        im.save(path)
    return im


def close_running():
    for hwnd, pid, title in find_game_window()[1]:
        user32.PostMessageW(hwnd, 0x0010, 0, 0)
    time.sleep(1.0)


def launch(width=1600, height=900, args=(), log_name="player.log"):
    close_running()
    exe, _ = find_game_window()
    log_path = OUT / log_name
    log_path.parent.mkdir(parents=True, exist_ok=True)
    cmd = [exe, "-freebuild", "-r56"] + list(args) + [
        "-screen-width", str(width), "-screen-height", str(height),
        "-screen-fullscreen", "0", "-logFile", str(log_path)]
    return subprocess.Popen(cmd, cwd=str(BUILD))


def wait_window(timeout=45):
    t0 = time.time()
    while time.time() - t0 < timeout:
        exe, wins = find_game_window()
        if wins:
            hwnd = wins[0][0]
            cw, ch = client_size(hwnd)
            if cw > 200 and ch > 200:
                return hwnd
        time.sleep(0.5)
    return None


if __name__ == "__main__":
    exe, wins = find_game_window()
    print("exe", exe.encode("unicode_escape", "ignore").decode("ascii", "ignore"))
    print("windows", [(h, p, t.encode("unicode_escape", "ignore").decode("ascii", "ignore")) for h, p, t in wins])
