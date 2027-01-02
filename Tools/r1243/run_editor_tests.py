# -*- coding: utf-8 -*-
"""Run EditMode/PlayMode suites on a fresh editor and a reused editor; save Pipeline detail logs."""
import argparse, json, os, re, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
OUT = os.path.join(ROOT, "_r1243verify")
UNITY = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "bin", "unity.exe")


def cli(args, timeout=1800):
    p = subprocess.run([UNITY] + args, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
    return p.returncode, p.stdout + p.stderr


def status_json(tag):
    rc, out = cli(["status", "--project-path", ROOT, "--format", "json"], timeout=60)
    path = os.path.join(OUT, "editor_status_%s.json" % tag)
    open(path, "w", encoding="utf-8").write(out)
    return out


def close_editor():
    cli(["close", ROOT, "--force", "--timeout", "60", "--format", "json"], timeout=90)
    for _ in range(20):
        rc, out = cli(["command", "--project-path", ROOT, "editor", "status"], timeout=20)
        if rc != 0:
            return
        time.sleep(1.0)


def open_editor(tag):
    rc, out = cli(["open", ROOT, "--batchmode", "--until-ready", "--timeout", "600", "--format", "json"], timeout=720)
    open(os.path.join(OUT, "editor_open_%s.txt" % tag), "w", encoding="utf-8").write(out)
    status_json(tag)
    if rc != 0:
        print("open failed", tag, rc, out[-500:], flush=True)
    else:
        print("editor ready", tag, flush=True)


def auto_tick(on):
    cli(["command", "--project-path", ROOT, "editor", "set_auto_tick", "--", "--enabled", "true" if on else "false",
         "--interval-ms", "16"], timeout=30)


def run_suite(mode, tag):
    try:
        if os.path.exists(os.path.join(OUT, "r1243_%s.txt" % tag)):
            os.remove(os.path.join(OUT, "r1243_%s.txt" % tag))
    except Exception:
        pass
    auto_tick(True)
    rc, out = cli(["command", "--project-path", ROOT, "test", "run", "--", "--mode", mode, "--async-tests", "true",
                   "--timeout", "1500"], timeout=60)
    open(os.path.join(OUT, "test_start_%s.txt" % tag), "w", encoding="utf-8").write(out)
    m = re.search(r'"id"\s*:\s*"([0-9a-f]{32})"', out)
    if not m:
        print("no test id", tag, out[:500], flush=True)
        return None
    tid = m.group(1)
    print("started", tag, mode, tid, flush=True)
    deadline = time.time() + 1800
    state = "unknown"
    while time.time() < deadline:
        time.sleep(3)
        if mode.lower() == "playmode":
            rc2, es = cli(["command", "--project-path", ROOT, "editor", "status"], timeout=20)
            if re.search(r"playMode:\s*playing", es) and (re.search(r"playerLoopTicking:\s*false", es) or re.search(r"frameCount:\s*1\b", es)):
                auto_tick(True)
        rc, st = cli(["command", "--project-path", ROOT, "test", "status", "--", "--id", tid], timeout=30)
        mm = re.search(r"(?m)^status:\s*(\w+)", st)
        if mm:
            state = mm.group(1)
            if state not in ("running", "queued", "pending"):
                break
    rc, detail = cli(["command", "--project-path", ROOT, "test", "status", "--", "--id", tid, "--detail", "full"], timeout=120)
    path = os.path.join(OUT, "r1243_%s.txt" % tag)
    open(path, "w", encoding="utf-8").write(detail)
    status_json(tag + "_after")
    print("done", tag, state, "len", len(detail), flush=True)
    if mode.lower() == "playmode":
        cli(["command", "--project-path", ROOT, "editor.playmode", "stop"], timeout=30)
        for _ in range(30):
            rc3, es = cli(["command", "--project-path", ROOT, "editor", "status"], timeout=20)
            if not re.search(r"playMode:\s*playing", es):
                break
            time.sleep(2)
        time.sleep(1.5)
        auto_tick(False)
    return path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    if not a.only or a.only == "editmode":
        close_editor()
        open_editor("edit_clean")
        run_suite("editmode", "editmode_clean")
        run_suite("editmode", "editmode_reuse")
        close_editor()
    if not a.only or a.only == "playmode":
        close_editor()
        open_editor("play_clean")
        run_suite("playmode", "playmode_clean")
        run_suite("playmode", "playmode_reuse")
        close_editor()
    print("ALL DONE", flush=True)


if __name__ == "__main__":
    main()
