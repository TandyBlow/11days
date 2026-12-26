# -*- coding: utf-8 -*-
"""R12.1: real OS mouse/keyboard validation on Release Player via a R12.1 launcher (foreground + idle guarded)."""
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
MIN_IDLE = 20.0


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


k32 = ctypes.windll.kernel32
k32.OpenProcess.restype = wt.HANDLE
k32.QueryFullProcessImageNameW.argtypes = [wt.HANDLE, wt.DWORD, wt.LPWSTR, ctypes.POINTER(wt.DWORD)]
k32.CloseHandle.argtypes = [wt.HANDLE]


def pid_image(pid):
    h = k32.OpenProcess(0x1000, False, pid)
    if not h:
        return ""
    try:
        buf = ctypes.create_unicode_buffer(1024)
        n = wt.DWORD(1024)
        return buf.value if k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(n)) else ""
    finally:
        k32.CloseHandle(h)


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
            if not pid_image(pid.value).endswith("第十一日.exe"):
                return True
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


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / "_r121_staging/tierd_r121"))
    ap.add_argument("--bat", default="试玩R12.1建筑组合.bat")
    ap.add_argument("--profile", default="R12.1试玩存档/R12.1_建筑组合")
    ap.add_argument("--width", type=int, default=1280)
    ap.add_argument("--height", type=int, default=720)
    ap.add_argument("--min-idle", type=float, default=MIN_IDLE)
    ap.add_argument("--script", default=str(ROOT / "Tools/r121/actions_r121.json"))
    ap.add_argument("--caption", default="R12.1 真实鼠标键盘验证")
    ap.add_argument("--fps", type=int, default=10)
    a = ap.parse_args()
    OUT = Path(a.out)
    idle0 = idle_seconds()
    if idle0 < a.min_idle:
        print(json.dumps({"aborted": "user desktop active", "idle_seconds": round(idle0, 1)}))
        sys.exit(3)
    actions = json.loads(Path(a.script).read_text(encoding="utf-8"))
    sx = a.width / 1280.0
    sy = a.height / 720.0
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    prev_fg = user32.GetForegroundWindow()
    rb = real_hashes()
    prof = BUILD / a.profile
    log = OUT / "player.log"
    args = ["-screen-width", str(a.width), "-screen-height", str(a.height), "-screen-fullscreen", "0", "-logFile", str(log)]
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
    time.sleep(8.5)
    focus(hwnd)
    d = ri.RealDriver(hwnd)
    d.ensure_fg()
    rec = PostRecorder(hwnd, d, str(OUT / "rec"), fps=a.fps)
    steps = []

    def snap(name):
        im = wc.capture_window_rect(hwnd)
        if im is not None:
            im.save(OUT / (name + ".png"))
        steps.append({"name": name, "t": round(time.time() - t0, 2), "hwnd_fg": int(user32.GetForegroundWindow()) == int(hwnd),
                      "size": list(im.size) if im is not None else None})

    rec.set_caption(a.caption)
    rec.start()
    time.sleep(1.0)
    snap("e00_menu")
    for act in actions:
        kind = act.get("do", "click")
        cap = act.get("cap")
        if cap:
            rec.set_caption(cap)
        if kind == "click":
            d.click(round(act["x"] * sx), round(act["y"] * sy), button=act.get("button", "left"))
        elif kind == "move":
            d.move(round(act["x"] * sx), round(act["y"] * sy), dur=act.get("dur", 0.4))
        elif kind == "drag":
            d.drag(round(act["x0"] * sx), round(act["y0"] * sy), round(act["x1"] * sx), round(act["y1"] * sy), dur=act.get("dur", 0.9))
        elif kind == "key":
            d.key(act["vk"], act.get("hold", 0.06))
        elif kind == "dense":
            for k in range(act.get("n", 12)):
                d.click(round(act["x"] * sx), round(act["y"] * sy), hold=0.03, pre=0.02)
                time.sleep(0.05)
        elif kind == "wheel":
            d.wheel(act.get("delta", 1), round(act["x"] * sx) if "x" in act else None, round(act["y"] * sy) if "y" in act else None)
        time.sleep(act.get("wait", 1.0))
        if act.get("snap"):
            snap(act["snap"])
    n, dur = rec.stop()
    ra = real_hashes()
    meta = {"instructions": "real OS SetCursorPos + mouse_event + keybd_event; game window foreground verified",
            "window": "%dx%d" % (a.width, a.height), "frames": n, "seconds": round(dur, 1),
            "actions": actions, "steps": steps, "idle_before_start_s": round(idle0, 1),
            "real_before": rb, "real_after": ra, "real_unchanged": rb == ra,
            "profile_path": str(prof), "has_profile_file": (prof / "savegame.json").exists(),
            "screenshot_count": len([p for p in OUT.glob("e*.png")])}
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
    print("real_input frames", n, "sec", round(dur, 1), "real_unchanged", rb == ra, "snaps", meta["screenshot_count"])


if __name__ == "__main__":
    main()
