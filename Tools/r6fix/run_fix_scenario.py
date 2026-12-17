# -*- coding: utf-8 -*-
"""互斥量下运行 R6Fix/R6 的 -r5scenario，隔离存档并校验真实存档哈希不变。"""
import argparse
import contextlib
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
from mutex_run import NamedMutex

REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")


def sha(path):
    if not os.path.exists(path):
        return None
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def snapshot_real():
    out = {}
    for name in ("savegame.json", "freebuild_layout.json"):
        p = os.path.join(REAL_DIR, name)
        out[name] = {"sha256": sha(p), "mtime": os.path.getmtime(p) if os.path.exists(p) else None}
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("scenario")
    ap.add_argument("--exe", default=os.path.join(ROOT, "Builds", "Windows_R6Fix", "第十一日.exe"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--save", default="")
    ap.add_argument("--fresh-save", action="store_true")
    ap.add_argument("--no-clean-out", action="store_true")
    ap.add_argument("--width", type=int, default=1920)
    ap.add_argument("--height", type=int, default=1080)
    ap.add_argument("--timeout", type=int, default=300)
    ap.add_argument("--frames", default="")
    ap.add_argument("--fps", default="")
    ap.add_argument("--framelog", default="")
    ap.add_argument("--no-mutex", action="store_true")
    ap.add_argument("extra", nargs="*")
    a, unknown = ap.parse_known_args()
    if unknown and unknown[0] == "--":
        unknown = unknown[1:]
    a.extra = list(a.extra) + unknown
    exe = os.path.abspath(a.exe)
    out = os.path.abspath(a.out)
    save = os.path.abspath(a.save) if a.save else os.path.join(ROOT, "_r6verify", "r6fix_saves", os.path.basename(out))
    if not os.path.exists(exe):
        print(json.dumps({"error": "exe missing", "exe": exe}))
        sys.exit(1)
    if os.path.isdir(out) and not a.no_clean_out:
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    if a.fresh_save and os.path.isdir(save):
        shutil.rmtree(save)
    os.makedirs(save, exist_ok=True)
    args = [exe, "-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.height),
            "-r5scenario", a.scenario, "-r5out", out, "-savedir", save,
            "-logFile", os.path.join(out, "player.log")]
    if a.frames:
        args += ["-r5frames", os.path.abspath(a.frames)]
    if a.fps:
        args += ["-r5fps", a.fps]
    if a.framelog:
        args += ["-r5framelog", os.path.abspath(a.framelog)]
    args += a.extra
    real_before = snapshot_real()
    si = subprocess.STARTUPINFO()
    si.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    si.wShowWindow = 4
    with (contextlib.nullcontext() if a.no_mutex else NamedMutex()):
        t0 = time.time()
        proc = subprocess.Popen(args, cwd=os.path.dirname(exe), startupinfo=si,
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        rc = None
        while time.time() - t0 < a.timeout:
            rc = proc.poll()
            if rc is not None:
                break
            time.sleep(0.5)
        if rc is None:
            proc.kill()
            rc = -9
        try:
            proc.wait(timeout=10)
        except Exception:
            proc.kill()
    real_after = snapshot_real()
    res_path = os.path.join(out, "result_%s.json" % a.scenario)
    result = json.load(open(res_path, encoding="utf-8-sig")) if os.path.exists(res_path) else None
    manifest = {"scenario": a.scenario, "exe": exe, "exe_sha256": sha(exe), "args": args,
                "rc": rc, "seconds": round(time.time() - t0, 1), "out": out, "save": save,
                "frames": os.path.abspath(a.frames) if a.frames else None,
                "framelog": os.path.abspath(a.framelog) if a.framelog else None,
                "result": {k: result.get(k) for k in ("pass", "fail", "elapsed_seconds")} if result else None,
                "fails": [c for c in (result or {}).get("checks", []) if c.startswith("FAIL")],
                "real_before": real_before, "real_after": real_after,
                "real_unchanged": real_before == real_after,
                "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_run.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("scenario", "rc", "seconds", "result", "fails", "real_unchanged")}, ensure_ascii=False, indent=1))
    ok = rc == 0 and result is not None and result.get("fail") == 0 and manifest["real_unchanged"]
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
