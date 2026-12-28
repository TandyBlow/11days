# -*- coding: utf-8 -*-
"""Run R12.1.4 Release build scenarios on isolated desktop/savedir and archive save snapshots."""
import argparse
import json
import os
import shutil
import subprocess
import sys
import threading
import time

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402


def snapshot_saves(save_dir, out_saves):
    seen = {}
    seq = 0
    if os.path.isdir(out_saves):
        for n in os.listdir(out_saves):
            if n.endswith(".json"):
                seq += 1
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
            import hashlib
            h = hashlib.sha256(raw).hexdigest()
            if h in seen:
                continue
            seen[h] = True
            seq += 1
            os.makedirs(out_saves, exist_ok=True)
            fn = "snap_%04d_%s_%s.json" % (seq, name.replace("savegame.json", "save").strip(".") or "save", h[:8])
            dst = os.path.join(out_saves, fn)
            with open(dst, "wb") as f:
                f.write(raw)
            info = L.save_summary(dst)
            info.update({"seq": seq, "file": fn, "source": name, "real_time": time.strftime("%Y-%m-%d %H:%M:%S")})
            rows.append(info)
        if STOP.is_set():
            break
        time.sleep(0.35)
    return rows


STOP = threading.Event()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--plan", default="")
    ap.add_argument("--scenario", default="r7_full9")
    ap.add_argument("--timeout", type=int, default=1900)
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--extra-arg", action="append", default=[])
    a = ap.parse_args()
    base = os.path.join(L.RAW, "real", a.name)
    out = os.path.join(base, "out")
    save = os.path.join(base, "save")
    out_saves = os.path.join(out, "save_snapshots")
    if os.path.isdir(base) and os.path.exists(os.path.join(base, "collect_manifest.json")):
        print(json.dumps({"error": "run exists", "base": base}, ensure_ascii=False))
        sys.exit(2)
    os.makedirs(base, exist_ok=True)
    real_before = L.real_save_hashes()
    cmd = [sys.executable, L.ISO, a.scenario, "--exe", L.EXE, "--out", out, "--save", save,
           "--fresh-save", "--width", str(a.width), "--height", str(a.height),
           "--timeout", str(a.timeout), "--no-mutex", "--"]
    extra = ["-r61formal", "1"] + list(a.extra_arg)
    if a.plan:
        extra = ["-r7plan", os.path.abspath(a.plan)] + extra
    cmd += extra
    t0 = time.time()
    proc = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                            encoding="utf-8", errors="replace")
    rows = []
    th = None
    def poll():
        global STOP
        rows.extend(snapshot_saves(save, out_saves))
    th = threading.Thread(target=poll, daemon=True)
    th.start()
    try:
        stdout, _ = proc.communicate(timeout=a.timeout + 180)
    except subprocess.TimeoutExpired:
        proc.kill()
        stdout, _ = proc.communicate()
    STOP.set()
    th.join(timeout=5)
    seen_final = {r.get("sha256") for r in rows}
    for name in ("savegame.json.bak", "savegame.json"):
        p = os.path.join(save, name)
        if os.path.isfile(p):
            h = L.sha256(p)
            if h not in seen_final:
                os.makedirs(out_saves, exist_ok=True)
                fn = "snap_%04d_final_%s.json" % (len(rows) + 1, h[:8])
                shutil.copy2(p, os.path.join(out_saves, fn))
                info = L.save_summary(os.path.join(out_saves, fn))
                info.update({"seq": len(rows) + 1, "file": fn, "source": name,
                             "real_time": time.strftime("%Y-%m-%d %H:%M:%S")})
                rows.append(info)
    rc = proc.returncode
    real_after = L.real_save_hashes()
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
    manifest = {
        "name": a.name, "scenario": a.scenario, "plan": os.path.abspath(a.plan) if a.plan else None,
        "plan_sha256": L.sha256(os.path.abspath(a.plan)) if a.plan else None,
        "exe": L.EXE, "exe_sha256": L.sha256(L.EXE), "cmd": cmd, "rc": rc,
        "seconds": round(time.time() - t0, 1), "started": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(t0)),
        "finished": time.strftime("%Y-%m-%d %H:%M:%S"),
        "real_save_unchanged": real_before == real_after,
        "real_save_before_sha": {k: v["sha256"] for k, v in real_before.items()},
        "real_save_after_sha": {k: v["sha256"] for k, v in real_after.items()},
        "run_manifest": {k: runj.get(k) for k in ("rc", "seconds", "result", "fails", "real_unchanged",
                                                   "focus_restores", "isolated_desktop", "args")},
        "result_pass_fail": {"pass": result.get("pass"), "fail": result.get("fail")} if result else None,
        "raw_summary": raw_summary,
        "snapshot_count": len(rows), "snapshots": rows,
        "stdout_tail": (stdout or "")[-1500:],
    }
    L.dump_json(os.path.join(base, "collect_manifest.json"), manifest)
    print(json.dumps({"name": a.name, "rc": rc, "seconds": manifest["seconds"],
                      "snapshots": len(rows), "real_unchanged": manifest["real_save_unchanged"],
                      "pass": (result or {}).get("pass"), "fail": (result or {}).get("fail")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
