# -*- coding: utf-8 -*-
"""Run a full9 scenario on the worktree B1 build in an isolated desktop/savedir and archive evidence."""
import argparse
import hashlib
import json
import os
import platform
import shutil
import subprocess
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

STOP = threading.Event()


def snapshot_saves(save_dir, out_saves, stop):
    seen = {}
    seq = 0
    rows = []
    while True:
        for name in ("savegame.json.bak", "savegame.json"):
            p = os.path.join(save_dir, name)
            if not os.path.isfile(p):
                continue
            try:
                raw = open(p, "rb").read()
            except OSError:
                continue
            h = hashlib.sha256(raw).hexdigest()
            if h in seen:
                continue
            seen[h] = True
            seq += 1
            fn = "snap_%04d_%s_%s.json" % (seq, name.replace("savegame.json", "save").strip(".") or "save", h[:8])
            try:
                os.makedirs(out_saves, exist_ok=True)
                dst = os.path.join(out_saves, fn)
                with open(dst, "wb") as f:
                    f.write(raw)
                info = L.save_summary(dst)
            except OSError:
                continue
            info.update({"seq": seq, "file": fn, "source": name, "real_time": time.strftime("%Y-%m-%d %H:%M:%S")})
            rows.append(info)
        if stop.is_set():
            break
        time.sleep(0.35)
    return rows


def disk_free_gb(path):
    return round(shutil.disk_usage(path).free / (1024 ** 3), 2)


def default_build():
    p = os.path.join(L.DOCS, "build", "build_info.json")
    if os.path.isfile(p):
        b = L.load_json(p)
        return b.get("game_dll_sha256"), b.get("build_commit")
    return "", ""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--plan", default="")
    ap.add_argument("--scenario", default="r7_full9")
    ap.add_argument("--timeout", type=int, default=2400)
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--build-sha", default="")
    ap.add_argument("--git-head", default="")
    ap.add_argument("--extra-arg", action="append", default=[])
    a = ap.parse_args()
    d_sha, d_head = default_build()
    build_sha = a.build_sha or d_sha
    git_head = a.git_head or d_head
    base = os.path.join(L.RAW, "real", a.name)
    out = os.path.join(base, "out")
    save = os.path.join(base, "save")
    out_saves = os.path.join(base, "save_snapshots")
    if os.path.isdir(base) and os.path.exists(os.path.join(base, "collect_manifest.json")):
        print(json.dumps({"error": "run exists", "base": base}, ensure_ascii=False))
        sys.exit(2)
    os.makedirs(base, exist_ok=True)
    real_before = L.real_save_info()
    disk_before = disk_free_gb(L.WT)
    cmd = [sys.executable, L.ISO, a.scenario, "--exe", L.EXE, "--out", out, "--save", save,
           "--fresh-save", "--width", str(a.width), "--height", str(a.height),
           "--timeout", str(a.timeout), "--no-mutex", "--"]
    extra = ["-r61formal", "1", "-r1222runid", a.name, "-r1222buildsha", build_sha, "-r1222githead", git_head]
    if a.plan:
        extra = ["-r7plan", os.path.abspath(a.plan)] + extra
    extra += list(a.extra_arg)
    cmd += extra
    t0 = time.time()
    proc = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                            encoding="utf-8", errors="replace")
    rows = []
    stop = threading.Event()

    def poll():
        try:
            rows.extend(snapshot_saves(save, out_saves, stop))
        except Exception as e:
            print("poll error:", repr(e), file=sys.stderr)
    th = threading.Thread(target=poll, daemon=True)
    th.start()
    try:
        stdout, _ = proc.communicate(timeout=a.timeout + 300)
    except subprocess.TimeoutExpired:
        proc.kill()
        stdout, _ = proc.communicate()
    stop.set()
    th.join(timeout=5)
    seen = {r.get("sha256") for r in rows}
    for name in ("savegame.json.bak", "savegame.json"):
        p = os.path.join(save, name)
        if os.path.isfile(p):
            h = L.sha256(p)
            if h not in seen:
                fn = "snap_%04d_final_%s.json" % (len(rows) + 1, h[:8])
                shutil.copy2(p, os.path.join(out_saves, fn))
                info = L.save_summary(os.path.join(out_saves, fn))
                info.update({"seq": len(rows) + 1, "file": fn, "source": name,
                             "real_time": time.strftime("%Y-%m-%d %H:%M:%S")})
                rows.append(info)
                seen.add(h)
    rc = proc.returncode
    real_after = L.real_save_info()
    disk_after = disk_free_gb(L.WT)
    runj = L.load_json(os.path.join(out, "_run.json")) if os.path.exists(os.path.join(out, "_run.json")) else {}
    result = None
    rp = os.path.join(out, "result_%s.json" % a.scenario)
    if os.path.exists(rp):
        try:
            result = L.load_json(rp)
        except Exception:
            result = None
    raw_path = os.path.join(out, "r7_raw_natural_full9.json")
    raw_summary = None
    if os.path.exists(raw_path):
        try:
            rw = L.load_json(raw_path)
            raw_summary = {"keys": sorted(rw.keys()), "summary": rw.get("summary"), "meta": rw.get("meta"),
                           "daily_n": len(rw.get("daily") or []), "engine_keys": sorted((rw.get("engine") or {}).keys())}
        except Exception as e:
            raw_summary = {"error": str(e)}
    b1_dir = os.path.join(out, "r1222b1")
    b1_files = []
    if os.path.isdir(b1_dir):
        for n in sorted(os.listdir(b1_dir)):
            p = os.path.join(b1_dir, n)
            if os.path.isfile(p):
                b1_files.append({"file": n, "bytes": os.path.getsize(p), "sha256": L.sha256(p)})
    prov_path = L.PROV
    manifest = {
        "name": a.name, "scenario": a.scenario,
        "plan": os.path.abspath(a.plan) if a.plan else None,
        "plan_sha256": L.sha256(os.path.abspath(a.plan)) if a.plan else None,
        "exe": L.EXE, "exe_sha256": L.sha256(L.EXE),
        "game_dll": os.path.join(os.path.dirname(L.EXE), "第十一日_Data", "Managed", "Game.dll"),
        "game_dll_sha256": L.sha256(os.path.join(os.path.dirname(L.EXE), "第十一日_Data", "Managed", "Game.dll")),
        "build_sha_arg": build_sha, "git_head_arg": git_head,
        "provenance_sha256": L.sha256(prov_path),
        "cmd": cmd, "rc": rc, "seconds": round(time.time() - t0, 1),
        "started": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(t0)),
        "finished": time.strftime("%Y-%m-%d %H:%M:%S"),
        "real_save_before": real_before, "real_save_after": real_after,
        "real_save_unchanged": real_before == real_after,
        "disk_free_gb_before": disk_before, "disk_free_gb_after": disk_after,
        "env": {"os": platform.platform(), "python": sys.version.split()[0], "unity": "6000.3.31f1",
                "width": a.width, "height": a.height, "isolated_desktop": True, "fresh_save": True},
        "run_manifest": {k: runj.get(k) for k in ("rc", "seconds", "result", "fails", "real_unchanged",
                                                   "focus_restores", "isolated_desktop", "args")},
        "result_pass_fail": {"pass": result.get("pass"), "fail": result.get("fail")} if result else None,
        "raw_summary": raw_summary,
        "snapshot_count": len(rows), "snapshots": rows,
        "b1_files": b1_files,
        "stdout_tail": (stdout or "")[-1500:],
    }
    L.dump_json(os.path.join(base, "collect_manifest.json"), manifest)
    print(json.dumps({"name": a.name, "rc": rc, "seconds": manifest["seconds"],
                      "snapshots": len(rows), "b1_files": len(b1_files),
                      "real_unchanged": manifest["real_save_unchanged"],
                      "pass": (result or {}).get("pass"), "fail": (result or {}).get("fail")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
