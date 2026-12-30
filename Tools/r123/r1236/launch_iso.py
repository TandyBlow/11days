# -*- coding: utf-8 -*-
"""Launch a Unity player on a separate Win32 desktop with arbitrary args (no focus stealing).
Usage: python launch_iso.py <out_dir> <timeout_s> --exe <exe> [--] <game args...>
Writes <out_dir>/_launch.json with real-save hash check and exit code.
"""
import argparse, contextlib, ctypes, ctypes.wintypes as wt, hashlib, json, os, sys, threading, time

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
        self.restores = 0

    def run(self):
        fg = user32.GetForegroundWindow()
        while not self.stop_event.is_set():
            if self.restores > 0:
                break
            time.sleep(0.2)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("timeout", type=int)
    ap.add_argument("--exe", required=True)
    ap.add_argument("args", nargs=argparse.REMAINDER)
    a = ap.parse_args()
    extra = list(a.args)
    if extra and extra[0] == "--":
        extra = extra[1:]
    exe = os.path.abspath(a.exe)
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)
    args = [exe] + extra
    real_before = snapshot_real()
    cmdline = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in args)
    cmdbuf = ctypes.create_unicode_buffer(cmdline)
    t0 = time.time()
    desk_name = "r1236iso_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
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
        print(json.dumps({"error": "CreateProcessW failed", "err": ctypes.GetLastError()}))
        sys.exit(1)
    pid = pi.dwProcessId
    rc = None
    killed = False
    while time.time() - t0 < a.timeout:
        r = kernel32.WaitForSingleObject(pi.hProcess, 300)
        if r == 0:
            code = wt.DWORD()
            kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
            rc = code.value
            break
    if rc is None:
        kernel32.TerminateProcess(pi.hProcess, 9)
        rc = -9
        killed = True
    kernel32.CloseHandle(pi.hThread)
    kernel32.CloseHandle(pi.hProcess)
    if hdesk:
        user32.CloseDesktop(hdesk)
    real_after = snapshot_real()
    manifest = {"args": args, "pid": pid, "rc": rc, "killed": killed, "seconds": round(time.time() - t0, 1),
                "real_before": real_before, "real_after": real_after, "real_unchanged": real_before == real_after,
                "isolated_desktop": True, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_launch.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("pid", "rc", "killed", "seconds", "real_unchanged")}))


if __name__ == "__main__":
    main()
