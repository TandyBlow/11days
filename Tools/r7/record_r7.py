# -*- coding: utf-8 -*-
"""Record an R7 Release player run (window frames via PrintWindow, isolated save)."""
import argparse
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

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools" / "r56"))
from post_recorder import PostRecorder

REAL_DIR = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))
user32 = ctypes.windll.user32
try:
    user32.SetProcessDPIAware()
except Exception:
    pass


def sha(p):
    if not Path(p).exists():
        return None
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_snapshot():
    return {n: sha(REAL_DIR / n) for n in ("savegame.json", "freebuild_layout.json")}


def find_hwnd(pid, timeout=45.0):
    t0 = time.time()
    while time.time() - t0 < timeout:
        found = []

        @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
        def cb(hwnd, lparam):
            if not user32.IsWindowVisible(hwnd):
                return True
            cls = ctypes.create_unicode_buffer(64)
            user32.GetClassNameW(hwnd, cls, 64)
            if not cls.value.startswith("UnityWndClass"):
                return True
            p = wt.DWORD()
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
            if p.value == pid:
                found.append(hwnd)
            return True

        user32.EnumWindows(cb, 0)
        if found:
            return found[0]
        time.sleep(0.3)
    return None


def client_size(hwnd):
    r = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(r))
    return r.right - r.left, r.bottom - r.top


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=str(ROOT / "Builds" / "Windows_R7" / "第十一日.exe"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--save", default="")
    ap.add_argument("--width", type=int, default=1280)
    ap.add_argument("--height", type=int, default=720)
    ap.add_argument("--fps", type=float, default=20)
    ap.add_argument("--click-demo", action="store_true")
    ap.add_argument("--timeout", type=int, default=400)
    ap.add_argument("--audio-device", default="")
    ap.add_argument("--ffmpeg", default="")
    ap.add_argument("extra", nargs=argparse.REMAINDER)
    a = ap.parse_args()
    extra = list(a.extra)
    if extra and extra[0] == "--":
        extra = extra[1:]
    out = Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)
    save = Path(a.save).resolve() if a.save else out / "save"
    if save.exists():
        shutil.rmtree(save)
    save.mkdir(parents=True)
    real_before = real_snapshot()
    cmd = [a.exe, "-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.height),
           "-savedir", str(save), "-r5out", str(out), "-logFile", str(out / "player.log")] + extra
    proc = subprocess.Popen(cmd)
    hwnd = find_hwnd(proc.pid)
    if hwnd is None:
        print(json.dumps({"error": "no window", "pid": proc.pid}))
        proc.kill()
        sys.exit(1)
    t0 = time.time()
    client = None
    while time.time() - t0 < 6:
        cw, ch = client_size(hwnd)
        client = [cw, ch]
        if cw == a.width and ch == a.height:
            break
        time.sleep(0.2)
    class DummyDriver:
        cursor = [0, 0]

    dd = DummyDriver()
    audio_proc = None
    audio_wav = out / "audio.wav"
    if a.audio_device and a.ffmpeg:
        audio_proc = subprocess.Popen(
            [a.ffmpeg, "-hide_banner", "-loglevel", "error", "-f", "dshow", "-i", "audio=" + a.audio_device,
             "-ac", "2", "-ar", "48000", "-y", str(audio_wav)],
            stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        time.sleep(0.6)
    rec = PostRecorder(hwnd, dd, str(out / "video"), fps=a.fps)
    rec.set_caption("R7 第十日喷泉保卫战 · 实机运行")
    rec.start()
    t1 = time.time()
    demo_log = []
    try:
        if a.click_demo:
            # pause / speed buttons on the bottom HUD bar (normalized from 1920x1080 captures)
            bx = lambda nx: int(round(nx * a.width))
            by = lambda ny: int(round(ny * a.height))
            pause = (bx(0.404), by(0.939))
            spd2 = (bx(0.523), by(0.939))
            spd3 = (bx(0.577), by(0.939))
            time.sleep(9.0)
            dd.cursor = list(pause)
            rec.set_caption("真实输入：点击暂停（模拟固定步长冻结）")
            user32.PostMessageW(hwnd, 0x0200, 0, (pause[1] << 16) | pause[0])
            time.sleep(0.1)
            user32.PostMessageW(hwnd, 0x0201, 1, (pause[1] << 16) | pause[0])
            time.sleep(0.08)
            user32.PostMessageW(hwnd, 0x0202, 0, (pause[1] << 16) | pause[0])
            time.sleep(2.4)
            rec.set_caption("再次点击暂停恢复")
            user32.PostMessageW(hwnd, 0x0201, 1, (pause[1] << 16) | pause[0])
            time.sleep(0.08)
            user32.PostMessageW(hwnd, 0x0202, 0, (pause[1] << 16) | pause[0])
            time.sleep(5.0)
            dd.cursor = list(spd2)
            rec.set_caption("真实输入：切换到 2× 速度（仅表现播放，模拟步长固定）")
            user32.PostMessageW(hwnd, 0x0200, 0, (spd2[1] << 16) | spd2[0])
            time.sleep(0.1)
            user32.PostMessageW(hwnd, 0x0201, 1, (spd2[1] << 16) | spd2[0])
            time.sleep(0.08)
            user32.PostMessageW(hwnd, 0x0202, 0, (spd2[1] << 16) | spd2[0])
            time.sleep(7.0)
            rec.set_caption("战斗结束：结局标题")
        deadline = time.time() + a.timeout
        while time.time() < deadline and proc.poll() is None:
            time.sleep(0.5)
    finally:
        n, elapsed = rec.stop()
        if audio_proc is not None:
            try:
                audio_proc.stdin.write(b"q\n")
                audio_proc.stdin.flush()
                audio_proc.wait(15)
            except Exception:
                try:
                    audio_proc.kill()
                except Exception:
                    pass
        if proc.poll() is None:
            proc.kill()
            try:
                proc.wait(10)
            except Exception:
                pass
    real_after = real_snapshot()
    meta = {"cmd": cmd, "fps_target": a.fps, "frames": n, "record_seconds": round(elapsed, 2),
            "actual_fps": round(n / elapsed, 2) if elapsed else 0,
            "width": a.width, "height": a.height, "client_size": client,
            "real_before": real_before, "real_after": real_after,
            "real_unchanged": real_before == real_after, "demo_log": demo_log,
            "audio_device": a.audio_device, "audio_bytes": audio_wav.stat().st_size if audio_wav.exists() else 0}
    json.dump(meta, open(out / "record_meta.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps(meta, ensure_ascii=False))


if __name__ == "__main__":
    main()
