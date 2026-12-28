# -*- coding: utf-8 -*-
"""R12.1.4: real OS mouse/keyboard acceptance with isolated savedir and profile-state capture."""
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


def alt_f4():
    user32.keybd_event(0x12, 0, 0, 0)
    time.sleep(0.05)
    user32.keybd_event(0x73, 0, 0, 0)
    time.sleep(0.05)
    user32.keybd_event(0x73, 0, 2, 0)
    user32.keybd_event(0x12, 0, 2, 0)


def copy_seed(src, dst):
    dst.mkdir(parents=True, exist_ok=True)
    for n in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
        if (src / n).exists():
            shutil.copy2(src / n, dst / n)


def profile_summary(prof):
    p = prof / "savegame.json"
    if not p.exists():
        return {"exists": False}
    try:
        d = json.loads(p.read_text(encoding="utf-8-sig"))
        er = json.loads(d.get("economyR3State", "{}"))
        eng = er.get("engine", {})
        r12 = eng.get("r12", {})
        return {"exists": True, "size": p.stat().st_size, "sha256": sha(p), "day": d.get("day"), "money": d.get("money"),
                "funds": round(eng.get("funds", 0), 2), "buildings": len(eng.get("buildings", [])),
                "moves_today": r12.get("moves_today"), "moves_total": r12.get("moves_total"),
                "move_fee_total": r12.get("move_fee_total"), "combo_rebated_combos": r12.get("combo_rebated_combos"),
                "combo_discovered": eng.get("combo_discovered", d.get("combo_discovered"))}
    except Exception as e:
        return {"exists": True, "error": str(e)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--bat", default="")
    ap.add_argument("--profile-dir", default="")
    ap.add_argument("--seed-src", default="")
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--base-w", type=float, default=1600.0)
    ap.add_argument("--base-h", type=float, default=900.0)
    ap.add_argument("--min-idle", type=float, default=MIN_IDLE)
    ap.add_argument("--script", required=True)
    ap.add_argument("--caption", default="R12.1.4 真实鼠标键盘验收")
    ap.add_argument("--fps", type=int, default=10)
    ap.add_argument("--startup-wait", type=float, default=8.5)
    ap.add_argument("--extra", default="")
    ap.add_argument("--alt-f4", action="store_true")
    a = ap.parse_args()
    OUT = Path(a.out)
    idle0 = idle_seconds()
    if idle0 < a.min_idle:
        print(json.dumps({"aborted": "user desktop active", "idle_seconds": round(idle0, 1)}))
        sys.exit(3)
    script = json.loads(Path(a.script).read_text(encoding="utf-8"))
    actions = script.get("actions") if isinstance(script, dict) else script
    if isinstance(script, dict) and "base" in script:
        a.base_w, a.base_h = script["base"]
    sx = a.width / a.base_w
    sy = a.height / a.base_h
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    prev_fg = user32.GetForegroundWindow()
    rb = real_hashes()
    prof = Path(a.profile_dir).resolve() if a.profile_dir else None
    if prof is not None and a.seed_src:
        copy_seed(Path(a.seed_src).resolve(), prof)
    prof_before = profile_summary(prof) if prof is not None else {}
    log = OUT / "player.log"
    args = ["-screen-width", str(a.width), "-screen-height", str(a.height), "-screen-fullscreen", "0", "-logFile", str(log)]
    if prof is not None:
        args = ["-savedir", str(prof)] + args
    if a.extra:
        args += a.extra.split()
    if a.bat:
        cmd = ["cmd", "/c", str(BUILD / a.bat)] + args
        cwd = str(BUILD)
    else:
        cmd = [str(BUILD / "第十一日.exe")] + args
        cwd = str(BUILD)
    p = subprocess.Popen(cmd, cwd=cwd)
    hwnd = None
    t0 = time.time()
    while time.time() - t0 < 45:
        hwnd = find_game_hwnd()
        if hwnd:
            break
        time.sleep(0.5)
    if not hwnd:
        raise SystemExit("no game window")
    time.sleep(a.startup_wait)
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
        elif kind == "wait":
            pass
        time.sleep(act.get("wait", 1.0))
        if act.get("snap"):
            snap(act["snap"])
    n, dur = rec.stop()
    if a.alt_f4:
        alt_f4()
        tw = time.time()
        while time.time() - tw < 12 and find_game_hwnd():
            time.sleep(0.25)
    else:
        try:
            user32.PostMessageW(hwnd, 0x0010, 0, 0)
        except Exception:
            pass
        time.sleep(3)
    ra = real_hashes()
    prof_after = profile_summary(prof) if prof is not None else {}
    meta = {"instructions": "real OS SetCursorPos + mouse_event + keybd_event; game window foreground verified",
            "window": "%dx%d" % (a.width, a.height), "base": [a.base_w, a.base_h],
            "frames": n, "seconds": round(dur, 1), "actions": actions, "steps": steps,
            "idle_before_start_s": round(idle0, 1), "real_before": rb, "real_after": ra, "real_unchanged": rb == ra,
            "profile_dir": str(prof) if prof is not None else "", "profile_before": prof_before, "profile_after": prof_after,
            "screenshot_count": len([p for p in OUT.glob("e*.png")])}
    json.dump(meta, open(OUT / "tierd_meta.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    if prev_fg:
        try:
            user32.ShowWindow(prev_fg, 9)
            user32.SetForegroundWindow(prev_fg)
        except Exception:
            pass
    print("real_input", OUT.name, "frames", n, "sec", round(dur, 1), "real_unchanged", rb == ra, "snaps", meta["screenshot_count"],
          "prof_changed", prof_before != prof_after)


if __name__ == "__main__":
    main()
