# -*- coding: utf-8 -*-
"""Launch R12.4.3 launchers on an isolated Win32 desktop and verify profile isolation + spawned game."""
import csv, ctypes, ctypes.wintypes as wt, io, json, os, shutil, subprocess, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
ROOT = r"D:\others\TapTapGameJam\11days_r1243"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
OUTROOT = os.path.join(ROOT, "_r1243verify", "bats")
PROFILE = os.path.join(BUILD, "R1243试玩存档", "试玩主存档")
BACKUP = os.path.join(ROOT, "_r1243verify", "seeds", "r1243_profile_savegame.json")
BATS = [
    ("continue", os.path.join(BUILD, "01_继续试玩_R1243.bat")),
    ("from_start", os.path.join(BUILD, "00_从头试玩_R1243.bat")),
    ("root", os.path.join(ROOT, "点击试玩第十一日_R1243.bat")),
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


def restore_profile():
    src = BACKUP if os.path.exists(BACKUP) else os.path.join(BUILD, "R1243试玩存档", "试玩主存档", "savegame.json")
    if os.path.exists(src):
        shutil.copyfile(src, os.path.join(PROFILE, "savegame.json"))
    for extra in ("savegame.prev.bak", "savegame.prev2.bak", "save_trace.jsonl"):
        p = os.path.join(PROFILE, extra)
        if os.path.exists(p):
            try:
                os.remove(p)
            except Exception:
                pass


def main():
    os.makedirs(OUTROOT, exist_ok=True)
    os.makedirs(os.path.dirname(BACKUP), exist_ok=True)
    if not os.path.exists(BACKUP):
        shutil.copyfile(os.path.join(PROFILE, "savegame.json"), BACKUP)
    results = []
    for tag, bat in BATS:
        restore_profile()
        out = os.path.join(OUTROOT, tag)
        os.makedirs(out, exist_ok=True)
        log = os.path.join(out, "player.log")
        if os.path.exists(log):
            os.remove(log)
        before = game_pids()
        desk = "r1243bat_%s_%d" % (tag, int(time.time() * 1000) % 1000000)
        hdesk = user32.CreateDesktopW(desk, None, None, 0, 0x10000000, None)
        si = STARTUPINFOW()
        si.cb = ctypes.sizeof(STARTUPINFOW)
        si.lpDesktop = desk
        pi = PROCESS_INFORMATION()
        cmd = '"%s" /c ""%s" -logFile "%s""' % (os.environ.get("COMSPEC", r"C:\Windows\System32\cmd.exe"), bat, log)
        ok = kernel32.CreateProcessW(None, ctypes.create_unicode_buffer(cmd), None, None, False, 0, None,
                                     os.path.dirname(bat), ctypes.byref(si), ctypes.byref(pi))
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
        iso = [l.strip() for l in text.splitlines() if "存档隔离" in l or "SaveIsolation" in l or "isolation" in l.lower()]
        results.append({"launcher": tag, "bat": bat, "created": bool(ok), "spawned_pids": sorted(spawned),
                        "log_bytes": len(text), "isolation_line": iso[-1] if iso else "",
                        "profile": PROFILE, "savedir_in_log": PROFILE.lower() in text.lower()})
        print(json.dumps(results[-1], ensure_ascii=False))
    restore_profile()
    io.open(os.path.join(OUTROOT, "bats_verify.json"), "w", encoding="utf-8").write(json.dumps(results, ensure_ascii=False, indent=1))
    print("remaining", sorted(game_pids()))


if __name__ == "__main__":
    main()
