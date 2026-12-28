# -*- coding: utf-8 -*-
"""Run -r1212inspect -r1212inspecttest on an isolated Win32 desktop without touching the real save."""
import argparse, ctypes, ctypes.wintypes as wt, json, shutil, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r1162b"))
import iso_runner as I  # noqa: E402

EXE = ROOT / "Builds/Windows_Unity6/第十一日.exe"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--save", required=True)
    ap.add_argument("--exe", default=str(EXE))
    ap.add_argument("--timeout", type=int, default=240)
    a = ap.parse_args()
    out = Path(a.out).resolve()
    save = Path(a.save).resolve()
    if out.exists():
        shutil.rmtree(out)
    out.mkdir(parents=True)
    save.mkdir(parents=True, exist_ok=True)
    args = [str(Path(a.exe).resolve()), "-screen-fullscreen", "0", "-screen-width", "1600", "-screen-height", "900",
            "-savedir", str(save), "-logFile", str(out / "player.log"), "-r1212inspect", "-r1212inspecttest", str(out)]
    before = I.snapshot_real()
    cmdline = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in args)
    cmdbuf = ctypes.create_unicode_buffer(cmdline)
    t0 = time.time()
    desk = "u6inspect_%d_%d" % (time.time_ns() % 1000000, 1)
    hdesk = I.user32.CreateDesktopW(desk, None, None, 0, 0x10000000, None)
    si = I.STARTUPINFOW()
    si.cb = ctypes.sizeof(I.STARTUPINFOW)
    si.lpDesktop = desk
    si.dwFlags = I.STARTF_USESHOWWINDOW
    si.wShowWindow = I.SW_SHOWNOACTIVATE
    pi = I.PROCESS_INFORMATION()
    ok = I.kernel32.CreateProcessW(None, cmdbuf, None, None, False, I.CREATE_UNICODE_ENVIRONMENT, None,
                                   str(Path(a.exe).resolve().parent), ctypes.byref(si), ctypes.byref(pi)) if hdesk else 0
    if not ok:
        raise SystemExit("CreateProcessW failed %s" % ctypes.GetLastError())
    guard = I.FocusGuard(pi.dwProcessId)
    guard.start()
    rc = None
    while time.time() - t0 < a.timeout:
        if I.kernel32.WaitForSingleObject(pi.hProcess, 500) == 0:
            code = wt.DWORD()
            I.kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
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
    after = I.snapshot_real()
    fp = out / "inspect_selftest.json"
    res = json.loads(fp.read_text(encoding="utf-8-sig")) if fp.exists() else None
    manifest = {"scenario": "r1212inspecttest", "exe": str(Path(a.exe).resolve()), "rc": rc, "seconds": round(time.time() - t0, 1),
                "result": {"pass": res.get("pass"), "fail": res.get("fail")} if res else None,
                "fails": [c for c in (res or {}).get("checks", []) if str(c).startswith("FAIL")],
                "real_unchanged": before == after, "real_before": before, "real_after": after,
                "focus_restores": guard.restores, "isolated_desktop": True}
    (out / "_run.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({k: manifest[k] for k in ("rc", "seconds", "result", "fails", "real_unchanged", "focus_restores")}, ensure_ascii=False))
    sys.exit(0 if rc == 0 and res and res.get("fail") == 0 and manifest["real_unchanged"] else 1)


if __name__ == "__main__":
    main()
