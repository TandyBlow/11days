# -*- coding: utf-8 -*-
"""Launch the Release player on an isolated desktop for -r1212inspect runs."""
import argparse, json, os, shutil, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "Tools/r1162b"))
import iso_runner as I  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", default=str(ROOT / "Builds/Windows_Unity6/第十一日.exe"))
    ap.add_argument("--out", required=True)
    ap.add_argument("--save", required=True)
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--timeout", type=int, default=300)
    ap.add_argument("--args", nargs=argparse.REMAINDER, default=[])
    a = ap.parse_args()
    exe = os.path.abspath(a.exe)
    out = os.path.abspath(a.out)
    save = os.path.abspath(a.save)
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    os.makedirs(save, exist_ok=True)
    args = [exe, "-screen-fullscreen", "0", "-screen-width", str(a.width), "-screen-height", str(a.height),
            "-savedir", save, "-logFile", os.path.join(out, "player.log")] + [x for x in a.args if x != "--"]
    real_before = I.snapshot_real()
    cmdline = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in args)
    cmdbuf = I.ctypes.create_unicode_buffer(cmdline)
    t0 = time.time()
    desk = "r1212inspect_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
    hdesk = I.user32.CreateDesktopW(desk, None, None, 0, 0x10000000, None)
    si = I.STARTUPINFOW()
    si.cb = I.ctypes.sizeof(I.STARTUPINFOW)
    si.lpDesktop = desk
    si.dwFlags = I.STARTF_USESHOWWINDOW
    si.wShowWindow = I.SW_SHOWNOACTIVATE
    pi = I.PROCESS_INFORMATION()
    ok = I.kernel32.CreateProcessW(None, cmdbuf, None, None, False, 0x400, None,
                                   os.path.dirname(exe), I.ctypes.byref(si), I.ctypes.byref(pi)) if hdesk else 0
    if not ok:
        print(json.dumps({"error": "CreateProcessW/desktop failed", "err": I.ctypes.GetLastError()}))
        sys.exit(1)
    guard = I.FocusGuard(pi.dwProcessId)
    guard.start()
    rc = None
    while time.time() - t0 < a.timeout:
        if I.kernel32.WaitForSingleObject(pi.hProcess, 500) == 0:
            code = I.wt.DWORD()
            I.kernel32.GetExitCodeProcess(pi.hProcess, I.ctypes.byref(code))
            rc = code.value
            break
    if rc is None:
        I.kernel32.TerminateProcess(pi.hProcess, 9)
        rc = -9
    guard.stop_event.set()
    guard.join(timeout=2)
    I.kernel32.CloseHandle(pi.hThread)
    I.kernel32.CloseHandle(pi.hProcess)
    I.user32.CloseDesktop(hdesk)
    real_after = I.snapshot_real()
    st_path = Path(out) / "inspect_selftest.json"
    st = json.load(open(st_path, encoding="utf-8-sig")) if st_path.exists() else None
    manifest = {"args": args, "rc": rc, "seconds": round(time.time() - t0, 1), "out": out, "save": save,
                "selftest": {"pass": st.get("pass"), "fail": st.get("fail"), "entries": st.get("entries")} if st else None,
                "fails": [c for c in (st or {}).get("checks", []) if c.startswith("FAIL")],
                "real_before": real_before, "real_after": real_after,
                "real_unchanged": real_before == real_after, "focus_restores": guard.restores,
                "isolated_desktop": True, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    (Path(out) / "_run.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: manifest[k] for k in ("rc", "seconds", "selftest", "fails", "real_unchanged", "focus_restores")}, ensure_ascii=False, indent=1))
    sys.exit(0 if rc == 0 and st and st.get("fail") == 0 and manifest["real_unchanged"] else 1)


if __name__ == "__main__":
    main()
