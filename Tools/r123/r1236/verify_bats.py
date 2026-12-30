# -*- coding: utf-8 -*-
"""Launch each R12.3.6 .bat on an isolated Win32 desktop, keep the desktop alive, confirm profile isolation in player log, then stop the spawned game."""
import csv
import ctypes
import ctypes.wintypes as wt
import io
import json
import os
import subprocess
import time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
BUILD = r"C:\11days_R1236\Windows_Unity6"
OUTROOT = r"C:\UnityLibs\r123\r1236final\bats"
BATS = [
    ("00", os.path.join(BUILD, "00_从头试玩_R1236.bat")),
    ("01", os.path.join(BUILD, "01_继续试玩_R1236.bat")),
    ("02", os.path.join(BUILD, "02_主菜单与序章_R1236.bat")),
    ("03", os.path.join(BUILD, "03_建筑与道路放置_R1236.bat")),
    ("04", os.path.join(BUILD, "04_施工动画与直接点击_R1236.bat")),
    ("05", os.path.join(BUILD, "05_密集街区与状态图标_R1236.bat")),
    ("root", r"D:\others\TapTapGameJam\11days_r123\点击试玩第十一日_R1236.bat"),
]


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
kernel32.TerminateProcess.argtypes = [wt.HANDLE, wt.UINT]
kernel32.CloseHandle.argtypes = [wt.HANDLE]


def game_pids():
    out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq 第十一日.exe", "/FO", "CSV", "/NH"], text=True, encoding="gbk", errors="replace")
    pids = set()
    for row in csv.reader(io.StringIO(out)):
        if len(row) > 1 and row[0] == "第十一日.exe":
            try:
                pids.add(int(row[1]))
            except ValueError:
                pass
    return pids


def main():
    base = game_pids()
    results = []
    for tag, bat in BATS:
        out = os.path.join(OUTROOT, tag)
        os.makedirs(out, exist_ok=True)
        log = os.path.join(out, "player.log")
        if os.path.exists(log):
            os.remove(log)
        before = game_pids()
        desk = "r1236bat_%s_%d" % (tag, int(time.time() * 1000) % 1000000)
        hdesk = user32.CreateDesktopW(desk, None, None, 0, 0x10000000, None)
        si = STARTUPINFOW()
        si.cb = ctypes.sizeof(STARTUPINFOW)
        si.lpDesktop = desk
        pi = PROCESS_INFORMATION()
        cmd = '"%s" /c ""%s" -logFile "%s""' % (os.environ.get("COMSPEC", r"C:\Windows\System32\cmd.exe"), bat, log)
        cmdbuf = ctypes.create_unicode_buffer(cmd)
        ok = kernel32.CreateProcessW(None, cmdbuf, None, None, False, 0, None, os.path.dirname(bat), ctypes.byref(si), ctypes.byref(pi))
        spawned = set()
        t0 = time.time()
        while time.time() - t0 < 15.0:
            time.sleep(0.5)
            spawned |= (game_pids() - before)
        text = io.open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
        for pid in spawned:
            subprocess.run(["taskkill", "/PID", str(pid), "/F"], capture_output=True)
        kernel32.CloseHandle(pi.hThread)
        kernel32.CloseHandle(pi.hProcess)
        if hdesk:
            user32.CloseDesktop(hdesk)
        iso = [l.strip() for l in text.splitlines() if "存档隔离" in l or "SaveIsolation" in l]
        splash = [l.strip() for l in text.splitlines() if "[Splash]" in l]
        results.append({"launcher": tag, "bat": bat, "created": bool(ok), "spawned_pids": sorted(spawned), "log_bytes": len(text),
                        "isolation_line": iso[-1] if iso else "", "splash_lines": len(splash), "splash_activate": [l for l in splash if "activate" in l][:1]})
        print(json.dumps(results[-1], ensure_ascii=False))
    io.open(os.path.join(OUTROOT, "bats_verify.json"), "w", encoding="utf-8").write(json.dumps(results, ensure_ascii=False, indent=1))
    print("base pids", sorted(base), "remaining", sorted(game_pids()))


if __name__ == "__main__":
    main()
