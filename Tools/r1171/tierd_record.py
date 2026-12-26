# -*- coding: utf-8 -*-
"""Tier D: real OS mouse/keyboard session on the Windows Release Player with continuous capture.
Refuses to run unless the user desktop has been idle >= MIN_IDLE seconds."""
import argparse, ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
REAL = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))
sys.path.insert(0, str(ROOT / "Tools/r57"))
import real_input as ri
from post_recorder import PostRecorder
import win_cap as wc

user32 = ctypes.windll.user32
user32.SetProcessDPIAware()
MIN_IDLE = 60.0


def idle_seconds():
    class LII(ctypes.Structure):
        _fields_ = [("cbSize", wt.DWORD), ("dwTime", wt.DWORD)]
    i = LII()
    i.cbSize = ctypes.sizeof(LII)
    user32.GetLastInputInfo(ctypes.byref(i))
    tick = ctypes.windll.kernel32.GetTickCount()
    return ((tick - i.dwTime) & 0xFFFFFFFF) / 1000.0


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_hashes():
    if not REAL.exists():
        return {}
    return {p.name: (p.stat().st_size, sha(p)) for p in sorted(REAL.glob("*")) if p.is_file()}


def find_game_hwnd():
    res = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lp):
        if not user32.IsWindowVisible(hwnd):
            return True
        cls = ctypes.create_unicode_buffer(64)
        user32.GetClassNameW(hwnd, cls, 64)
        if cls.value.startswith("UnityWndClass"):
            pid = wt.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            r = wt.RECT()
            user32.GetClientRect(hwnd, ctypes.byref(r))
            if r.right - r.left > 400 and r.bottom - r.top > 300:
                res.append(hwnd)
        return True

    user32.EnumWindows(cb, 0)
    return res[0] if res else None


def focus(hwnd):
    user32.ShowWindow(hwnd, 9)
    user32.BringWindowToTop(hwnd)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.4)
    if int(user32.GetForegroundWindow()) != int(hwnd):
        user32.keybd_event(0x12, 0, 0, 0)
        user32.keybd_event(0x12, 0, 2, 0)
        user32.SetForegroundWindow(hwnd)
        time.sleep(0.4)
    if int(user32.GetForegroundWindow()) != int(hwnd):
        l, t, r, b = wt.RECT(), wt.RECT(), wt.RECT(), wt.RECT()
        user32.GetWindowRect(hwnd, ctypes.byref(l))
        cx, cy = (l.left + l.right) // 2, (l.top + l.bottom) // 2
        user32.SetCursorPos(cx, cy)
        time.sleep(0.15)
        user32.mouse_event(0x0002, 0, 0, 0, 0)
        time.sleep(0.08)
        user32.mouse_event(0x0004, 0, 0, 0, 0)
        time.sleep(0.5)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / "_r1171/tierd"))
    ap.add_argument("--bat", default="试玩R11.7全新存档.bat")
    ap.add_argument("--profile", default="R11.7试玩存档/R11.7_全新存档")
    ap.add_argument("--min-idle", type=float, default=MIN_IDLE)
    ap.add_argument("--steps", default="basic")
    a = ap.parse_args()
    OUT = Path(a.out)
    idle0 = idle_seconds()
    if idle0 < a.min_idle:
        print(json.dumps({"aborted": "user desktop active", "idle_seconds": round(idle0, 1)}))
        sys.exit(3)
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    prev_fg = user32.GetForegroundWindow()
    rb = real_hashes()
    prof = BUILD / a.profile
    log = OUT / "player.log"
    args = ["-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0", "-logFile", str(log)]
    subprocess.Popen(["cmd", "/c", str(BUILD / a.bat)] + args, cwd=str(BUILD))
    hwnd = None
    t0 = time.time()
    while time.time() - t0 < 45:
        hwnd = find_game_hwnd()
        if hwnd:
            break
        time.sleep(0.5)
    if not hwnd:
        raise SystemExit("no game window")
    time.sleep(7.5)
    focus(hwnd)
    d = ri.RealDriver(hwnd)
    d.ensure_fg()
    rec = PostRecorder(hwnd, d, str(OUT / "rec"), fps=12)
    steps = []

    def cap(t):
        rec.set_caption(t)

    def snap(name):
        im = wc.capture_window_rect(hwnd)
        if im is not None:
            im.save(OUT / (name + ".png"))
        steps.append({"name": name, "t": round(time.time() - t0, 2), "hwnd_fg": int(user32.GetForegroundWindow()) == int(hwnd)})

    cap("R11.7 基线 真实鼠标：全新存档入口 → 主菜单")
    rec.start()
    time.sleep(1.5)
    snap("d01_menu")
    cap("真实左键点击「新的一天」")
    d.click(640, 490)
    time.sleep(2.5)
    snap("d02_after_new")
    cap("序章：点击画面推进对话")
    for i in range(6):
        d.click(640, 520)
        time.sleep(0.75)
    snap("d03_prologue")
    cap("序章右上角「跳过」")
    d.click(1176, 48)
    time.sleep(2.5)
    snap("d04_after_skip")
    for i in range(4):
        d.click(640, 520)
        time.sleep(0.8)
    snap("d05_after_advance")
    cap("点击右下角建造按钮")
    d.click(1120, 628)
    time.sleep(1.6)
    snap("d06_after_build")
    cap("点击道路卡片（真实左键）")
    d.click(264, 632)
    time.sleep(1.6)
    snap("d07_after_road_card")
    cap("移动鼠标到地图预览道路，再按右键取消")
    d.move(640, 520, dur=0.5)
    time.sleep(0.8)
    d.click(640, 520)
    time.sleep(1.0)
    snap("d08_road_click")
    d.click(640, 520, button="right")
    time.sleep(0.8)
    snap("d09_cancelled")
    n, dur = rec.stop()
    ra = real_hashes()
    meta = {"instructions": "real OS SetCursorPos + mouse_event + keybd_event; game window verified foreground before each action",
            "window": "1280x720", "frames": n, "seconds": round(dur, 1), "steps": steps,
            "idle_before_start_s": round(idle0, 1),
            "real_before": rb, "real_after": ra, "real_unchanged": rb == ra,
            "profile_path": str(prof), "has_profile_file": (prof / "savegame.json").exists(),
            "screenshot_count": len([p for p in OUT.glob("d*.png")])}
    json.dump(meta, open(OUT / "tierd_meta.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    try:
        user32.PostMessageW(hwnd, 0x0010, 0, 0)
    except Exception:
        pass
    time.sleep(3)
    if prev_fg:
        try:
            user32.ShowWindow(prev_fg, 9)
            user32.SetForegroundWindow(prev_fg)
        except Exception:
            pass
    print("tierd frames", n, "sec", round(dur, 1), "real_unchanged", rb == ra, "profile", (prof / "savegame.json").exists())


if __name__ == "__main__":
    main()
