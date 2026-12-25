# -*- coding: utf-8 -*-
"""Run a cmd/bat inside an isolated Win32 desktop so launcher verification does not steal foreground."""
import argparse, ctypes, ctypes.wintypes as wt, os, sys, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
CREATE_UNICODE_ENVIRONMENT = 0x00000400
STARTF_USESHOWWINDOW = 0x00000001
SW_SHOWNOACTIVATE = 4


class STARTUPINFOW(ctypes.Structure):
    _fields_ = [("cb", wt.DWORD), ("lpReserved", wt.LPWSTR), ("lpDesktop", wt.LPWSTR), ("lpTitle", wt.LPWSTR),
                ("dwX", wt.DWORD), ("dwY", wt.DWORD), ("dwXSize", wt.DWORD), ("dwYSize", wt.DWORD),
                ("dwXCountChars", wt.DWORD), ("dwYCountChars", wt.DWORD), ("dwFillAttribute", wt.DWORD),
                ("dwFlags", wt.DWORD), ("wShowWindow", wt.WORD), ("cbReserved2", wt.WORD),
                ("lpReserved2", ctypes.c_void_p), ("hStdInput", wt.HANDLE), ("hStdOutput", wt.HANDLE), ("hStdError", wt.HANDLE)]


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


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--cwd", default="")
    ap.add_argument("--timeout", type=int, default=30)
    ap.add_argument("cmdline")
    a = ap.parse_args()
    desk_name = "u6bat_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
    hdesk = user32.CreateDesktopW(desk_name, None, None, 0, 0x10000000, None)
    si = STARTUPINFOW()
    si.cb = ctypes.sizeof(STARTUPINFOW)
    si.lpDesktop = desk_name
    si.dwFlags = STARTF_USESHOWWINDOW
    si.wShowWindow = SW_SHOWNOACTIVATE
    pi = PROCESS_INFORMATION()
    buf = ctypes.create_unicode_buffer(a.cmdline)
    ok = kernel32.CreateProcessW(None, buf, None, None, False, CREATE_UNICODE_ENVIRONMENT, None,
                                 a.cwd or None, ctypes.byref(si), ctypes.byref(pi)) if hdesk else 0
    if not ok:
        print("CreateProcessW failed", ctypes.GetLastError())
        sys.exit(1)
    t0 = time.time()
    rc = None
    while time.time() - t0 < a.timeout:
        if kernel32.WaitForSingleObject(pi.hProcess, 200) == 0:
            code = wt.DWORD()
            kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
            rc = code.value
            break
    if rc is None:
        kernel32.TerminateProcess(pi.hProcess, 9)
        rc = -9
    kernel32.CloseHandle(pi.hThread)
    kernel32.CloseHandle(pi.hProcess)
    if hdesk:
        user32.CloseDesktop(hdesk)
    sys.exit(rc)


if __name__ == "__main__":
    main()
