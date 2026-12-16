# -*- coding: utf-8 -*-
"""R57 build window helpers: only touch the Windows_R57 player process."""
import ctypes, ctypes.wintypes as wt, os, subprocess, time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
BUILD = ROOT / "Builds/Windows_R57"
OUT = ROOT / "_simshots/r57/interact"
OUT.mkdir(parents=True, exist_ok=True)

user32 = ctypes.windll.user32
k32 = ctypes.windll.kernel32
user32.SetProcessDPIAware()


def _pid_exe(pid):
    h = k32.OpenProcess(0x1000, False, pid)
    if not h:
        return ""
    buf = ctypes.create_unicode_buffer(1024)
    size = wt.DWORD(1024)
    ok = k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(size))
    k32.CloseHandle(h)
    return buf.value if ok else ""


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
            pid = wt.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            ex = _pid_exe(pid.value)
            if "windows_r57" in ex.lower():
                buf = ctypes.create_unicode_buffer(256)
                user32.GetWindowTextW(hwnd, buf, 256)
                res.append((hwnd, pid.value, buf.value))
        return True

    user32.EnumWindows(cb, 0)
    return exe, res


def window_rect(hwnd):
    r = wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(r))
    return r.left, r.top, r.right, r.bottom


def client_size(hwnd):
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    return r.right - r.left, r.bottom - r.top


def close_running():
    for hwnd, pid, title in find_game_window()[1]:
        user32.PostMessageW(hwnd, 0x0010, 0, 0)
    time.sleep(1.0)


def launch(width=1536, height=864, args=(), log_name="player.log"):
    close_running()
    exe, _ = find_game_window()
    log_path = OUT / log_name
    log_path.parent.mkdir(parents=True, exist_ok=True)
    cmd = [exe, "-freebuild", "-r57"] + list(args) + [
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
