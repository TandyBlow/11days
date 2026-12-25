# -*- coding: utf-8 -*-
"""Unity 6 玩家场景运行器：独立 Win32 桌面启动（窗口不进入用户桌面、不抢焦点、正常渲染），并校验真实存档不变。"""
import argparse, contextlib, ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, subprocess, sys, threading, time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
TOOLS = os.path.join(ROOT, "Tools", "r6fix")
sys.path.insert(0, TOOLS)
from mutex_run import NamedMutex

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")

CREATE_UNICODE_ENVIRONMENT = 0x00000400
STARTF_USESHOWWINDOW = 0x00000001
SW_SHOWNOACTIVATE = 4


class STARTUPINFOW(ctypes.Structure):
    _fields_ = [
        ("cb", wt.DWORD), ("lpReserved", wt.LPWSTR), ("lpDesktop", wt.LPWSTR), ("lpTitle", wt.LPWSTR),
        ("dwX", wt.DWORD), ("dwY", wt.DWORD), ("dwXSize", wt.DWORD), ("dwYSize", wt.DWORD),
        ("dwXCountChars", wt.DWORD), ("dwYCountChars", wt.DWORD), ("dwFillAttribute", wt.DWORD),
        ("dwFlags", wt.DWORD), ("wShowWindow", wt.WORD), ("cbReserved2", wt.WORD),
        ("lpReserved2", ctypes.c_void_p), ("hStdInput", wt.HANDLE), ("hStdOutput", wt.HANDLE), ("hStdError", wt.HANDLE),
    ]


class PROCESS_INFORMATION(ctypes.Structure):
    _fields_ = [("hProcess", wt.HANDLE), ("hThread", wt.HANDLE), ("dwProcessId", wt.DWORD), ("dwThreadId", wt.DWORD)]


user32.CreateDesktopW.argtypes = [wt.LPCWSTR, wt.LPCWSTR, ctypes.c_void_p, wt.DWORD, wt.DWORD, ctypes.c_void_p]
user32.CreateDesktopW.restype = wt.HANDLE
user32.CloseDesktop.argtypes = [wt.HANDLE]
kernel32.CreateProcessW.argtypes = [wt.LPCWSTR, wt.LPWSTR, ctypes.c_void_p, ctypes.c_void_p, wt.BOOL, wt.DWORD,
                                    ctypes.c_void_p, wt.LPCWSTR, ctypes.POINTER(STARTUPINFOW), ctypes.POINTER(PROCESS_INFORMATION)]
kernel32.CreateProcessW.restype = wt.BOOL
kernel32.WaitForSingleObject.argtypes = [wt.HANDLE, wt.DWORD]
kernel32.GetExitCodeProcess.argtypes = [wt.HANDLE, ctypes.POINTER(wt.DWORD)]
kernel32.TerminateProcess.argtypes = [wt.HANDLE, wt.UINT]
kernel32.CloseHandle.argtypes = [wt.HANDLE]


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


class FocusGuard(threading.Thread):
    def __init__(self, pid):
        super().__init__(daemon=True)
        self.pid = pid
        self.stop_event = threading.Event()
        self.old_fg = user32.GetForegroundWindow()
        self.restores = 0

    def run(self):
        while not self.stop_event.is_set():
            fg = user32.GetForegroundWindow()
            if fg and fg != self.old_fg and user32.IsWindow(fg):
                p = ctypes.c_ulong()
                user32.GetWindowThreadProcessId(fg, ctypes.byref(p))
                if p.value == self.pid:
                    user32.SetForegroundWindow(self.old_fg)
                    self.restores += 1
            time.sleep(0.005)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("scenario")
    ap.add_argument("--exe", required=True)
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
    save = os.path.abspath(a.save) if a.save else os.path.join(ROOT, "_r1162b", "saves", os.path.basename(out))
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
    cmdline = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in args)
    cmdbuf = ctypes.create_unicode_buffer(cmdline)
    with (contextlib.nullcontext() if a.no_mutex else NamedMutex()):
        t0 = time.time()
        desk_name = "u6verify_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
        hdesk = user32.CreateDesktopW(desk_name, None, None, 0, 0x10000000, None)
        si = STARTUPINFOW()
        si.cb = ctypes.sizeof(STARTUPINFOW)
        si.lpDesktop = desk_name
        si.dwFlags = STARTF_USESHOWWINDOW
        si.wShowWindow = SW_SHOWNOACTIVATE
        pi = PROCESS_INFORMATION()
        ok = kernel32.CreateProcessW(None, cmdbuf, None, None, False, CREATE_UNICODE_ENVIRONMENT, None,
                                     os.path.dirname(exe), ctypes.byref(si), ctypes.byref(pi)) if hdesk else 0
        if not ok:
            print(json.dumps({"error": "CreateProcessW/desktop failed", "err": ctypes.GetLastError()}))
            sys.exit(1)
        pid = pi.dwProcessId
        guard = FocusGuard(pid)
        guard.start()
        rc = None
        while time.time() - t0 < a.timeout:
            r = kernel32.WaitForSingleObject(pi.hProcess, 500)
            if r == 0:
                code = wt.DWORD()
                kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
                rc = code.value
                break
        if rc is None:
            kernel32.TerminateProcess(pi.hProcess, 9)
            rc = -9
        guard.stop_event.set()
        guard.join(timeout=2)
        kernel32.CloseHandle(pi.hThread)
        kernel32.CloseHandle(pi.hProcess)
        user32.CloseDesktop(hdesk)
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
                "focus_restores": guard.restores,
                "isolated_desktop": True,
                "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_run.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("scenario", "rc", "seconds", "result", "fails", "real_unchanged", "focus_restores")}, ensure_ascii=False, indent=1))
    ok = rc == 0 and result is not None and result.get("fail") == 0 and manifest["real_unchanged"]
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
