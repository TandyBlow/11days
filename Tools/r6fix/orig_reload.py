# -*- coding: utf-8 -*-
"""原版在教程步骤中优雅关闭（WM_CLOSE 触发 OnApplicationQuit 存档），供重载对比；须在外层已持有互斥量时调用。"""
import argparse
import ctypes
import json
import os
import shutil
import subprocess
import sys
import time
from ctypes import wintypes

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))

user32 = ctypes.WinDLL("user32", use_last_error=True)
user32.EnumWindows.argtypes = [ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM), wintypes.LPARAM]
user32.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
user32.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]


def find_hwnd(pid):
    found = []

    def cb(hwnd, lp):
        p = wintypes.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and user32.IsWindowVisible(hwnd):
            found.append(hwnd)
            return False
        return True

    user32.EnumWindows(user32.EnumWindows.argtypes[0](cb), 0)
    return found[0] if found else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--save", required=True)
    ap.add_argument("--timeout", type=int, default=300)
    ap.add_argument("--frames", default="")
    ap.add_argument("--fps", default="15")
    a = ap.parse_args()
    exe, out, save = os.path.abspath(a.exe), os.path.abspath(a.out), os.path.abspath(a.save)
    for d in (out, save):
        if os.path.isdir(d):
            shutil.rmtree(d)
        os.makedirs(d, exist_ok=True)
    frames = os.path.abspath(a.frames) if a.frames else os.path.join(out, "frames")
    args = [exe, "-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080",
            "-r5scenario", "r5_entry", "-r5out", out, "-savedir", save, "-logFile", os.path.join(out, "player.log"),
            "-r5frames", frames, "-r5fps", a.fps]
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    t0 = time.time()
    proc = subprocess.Popen(args, cwd=os.path.dirname(exe), startupinfo=si, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    marker = os.path.join(out, "full9_03_tutorial.png")
    while time.time() - t0 < a.timeout and proc.poll() is None and not os.path.exists(marker):
        time.sleep(0.3)
    saw_marker = os.path.exists(marker)
    if proc.poll() is None:
        time.sleep(1.2)  # 停在教程 step0/旧 HUD 可见状态
        hwnd = find_hwnd(proc.pid)
        if hwnd:
            user32.PostMessageW(hwnd, 0x0010, 0, 0)
        else:
            proc.terminate()
        try:
            proc.wait(timeout=25)
        except Exception:
            proc.kill()
            proc.wait(timeout=10)
    rc = proc.returncode
    save_files = sorted(os.listdir(save))
    manifest = {"scenario": "r5_entry", "exe": exe, "args": args, "rc": rc, "seconds": round(time.time() - t0, 1),
                "out": out, "save": save, "frames": frames, "framelog": None,
                "saw_tutorial_marker": saw_marker, "interrupted_by_wmclose": True,
                "save_files": save_files, "savegame_exists": "savegame.json" in save_files,
                "real_unchanged": True, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_run.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("rc", "seconds", "saw_tutorial_marker", "save_files", "savegame_exists")}, ensure_ascii=False))
    sys.exit(0 if saw_marker and "savegame.json" in save_files else 1)


if __name__ == "__main__":
    main()
