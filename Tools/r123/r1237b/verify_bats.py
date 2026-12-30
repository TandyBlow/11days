# -*- coding: utf-8 -*-
"""Verify R12.3.7-B launchers: start on isolated desktop, confirm -savedir isolation + expected save state."""
import csv, ctypes, ctypes.wintypes as wt, hashlib, io, json, os, subprocess, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
PLAY = os.path.join(BUILD, "R1237B试玩存档")
OUTROOT = os.path.join(ROOT, "_r1237bverify", "bats")
BATS = [
    ("00", "00_从头试玩_R1237B.bat", "00_从头试玩", "fresh", None),
    ("01", "01_继续试玩_R1237B.bat", "01_继续试玩", "seed", "day2.json"),
    ("02", "02_暂停教程测试_R1237B.bat", "02_暂停教程", "fresh", None),
    ("03", "03_农业图标展示_R1237B.bat", "03_农业图标", "seed", "organic_day9.json"),
    ("04", "04_第三日结束前_R1237B.bat", "04_第三日结束前", "seed", "day3.json"),
    ("05", "05_第九日结束前_R1237B.bat", "05_第九日结束前", "seed", "organic_day9.json"),
    ("06", "06_第十日读档_R1237B.bat", "06_第十日读档", "seed", "day10_checkpoint.json"),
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


def sha(p):
    if not os.path.exists(p):
        return ""
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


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


def launch(tag, bat):
    out = os.path.join(OUTROOT, tag)
    os.makedirs(out, exist_ok=True)
    log = os.path.join(out, "player.log")
    if os.path.exists(log):
        os.remove(log)
    before = game_pids()
    desk = "r1237bbat_%s_%d" % (tag, int(time.time() * 1000) % 1000000)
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
    while time.time() - t0 < 16.0:
        time.sleep(0.5)
        spawned |= (game_pids() - before)
        if spawned and os.path.exists(log):
            txt = io.open(log, encoding="utf-8", errors="replace").read()
            if "存档隔离" in txt and time.time() - t0 > 4.0:
                break
    text = io.open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    for pid in spawned:
        subprocess.run(["taskkill", "/PID", str(pid), "/F"], capture_output=True)
    kernel32.CloseHandle(pi.hThread)
    kernel32.CloseHandle(pi.hProcess)
    if hdesk:
        user32.CloseDesktop(hdesk)
    return ok, sorted(spawned), text


def main():
    results = []
    for tag, batname, prof, kind, seed in BATS:
        bat = os.path.join(BUILD, batname)
        profdir = os.path.join(PLAY, prof)
        sg = os.path.join(profdir, "savegame.json")
        seed_sha = sha(os.path.join(PLAY, "_seed", seed)) if seed else ""
        ok, spawned, text = launch(tag, bat)
        iso = [l.strip() for l in text.splitlines() if "存档隔离" in l]
        iso_line = iso[-1] if iso else ""
        iso_ok = prof in iso_line
        save_exists = os.path.exists(sg)
        save_sha = sha(sg)
        if kind == "seed":
            state_ok = save_exists and save_sha == seed_sha
            state = "seeded:" + seed
        else:
            state_ok = not save_exists
            state = "fresh_no_save"
        splash = [l.strip() for l in text.splitlines() if "[Splash]" in l]
        row = {"launcher": tag, "bat": batname, "profile": prof, "created": bool(ok), "spawned_pids": spawned,
               "log_bytes": len(text), "isolation_line": iso_line, "isolation_expected": iso_ok,
               "profile_save_exists": save_exists, "profile_save_sha": save_sha[:16], "seed_sha": seed_sha[:16],
               "state_ok": state_ok, "state": state, "splash_lines": len(splash),
               "menu_scene_loaded": ("MainMenu_Waterline" in text) or ("[Splash] activate" in text)}
        results.append(row)
        print(json.dumps(row, ensure_ascii=False))
    # root launcher points to 00
    ok, spawned, text = launch("root", os.path.join(ROOT, "点击试玩第十一日_R1237B.bat"))
    iso = [l.strip() for l in text.splitlines() if "存档隔离" in l]
    row = {"launcher": "root", "bat": "点击试玩第十一日_R1237B.bat", "profile": "00_从头试玩", "created": bool(ok), "spawned_pids": spawned,
           "log_bytes": len(text), "isolation_line": iso[-1] if iso else "", "isolation_expected": ("00_从头试玩" in (iso[-1] if iso else "")),
           "state_ok": not os.path.exists(os.path.join(PLAY, "00_从头试玩", "savegame.json")), "state": "root->00 fresh"}
    results.append(row)
    print(json.dumps(row, ensure_ascii=False))
    io.open(os.path.join(OUTROOT, "bats_verify.json"), "w", encoding="utf-8").write(json.dumps(results, ensure_ascii=False, indent=1))
    allok = all(r["created"] and r["isolation_expected"] and r["state_ok"] and r["log_bytes"] > 0 for r in results)
    print("ALL_OK", allok, "remaining_pids", sorted(game_pids()))


if __name__ == "__main__":
    main()
