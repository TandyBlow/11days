# -*- coding: utf-8 -*-
"""R12.1: launch each of the 12 Windows launchers on an isolated desktop and verify the isolated save result."""
import ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, subprocess, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1试玩存档"
OUT = ROOT / "_r121_staging/launchers"
REAL = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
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
kernel32.CloseHandle.argtypes = [wt.HANDLE]


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_hashes():
    keep = ("savegame.json", "savegame.json.bak", "freebuild_layout.json", "freebuild_saved.json", "ngplus.unlocked")
    if not REAL.exists():
        return {}
    return {p.name: [p.stat().st_size, sha(p)] for p in sorted(REAL.glob("*")) if p.is_file() and p.name in keep}


def procs(profile):
    ps = ("Get-CimInstance Win32_Process -Filter \"Name='第十一日.exe'\" | Where-Object { $_.CommandLine -like '*"
          + profile + "*' } | ForEach-Object { $_.ProcessId }")
    r = subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, text=True, encoding="utf-8", errors="replace")
    return [int(x) for x in (r.stdout or "").split() if x.strip().isdigit()]


def run_bat(bat, profile, extra, outdir, report_dir, report_name, timeout=240, inspect=False):
    outdir.mkdir(parents=True, exist_ok=True)
    report_dir.mkdir(parents=True, exist_ok=True)
    logp = outdir / "player.log"
    for p in report_dir.glob(report_name):
        try:
            p.unlink()
        except Exception:
            pass
    wrapper = outdir / "launch_wrapper.bat"
    batpath = str((BUILD / bat).resolve())
    args = " ".join(extra + ["-r5out", str(outdir), "-logFile", str(logp)])
    wrapper.write_text("@echo off\r\nchcp 65001 >nul\r\ncall \"%s\" %s\r\n" % (batpath, args), encoding="utf-8")
    t0 = time.time()
    desk = "r1171launch_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
    hdesk = user32.CreateDesktopW(desk, None, None, 0, 0x10000000, None)
    si = STARTUPINFOW()
    si.cb = ctypes.sizeof(STARTUPINFOW)
    si.lpDesktop = desk
    si.dwFlags = STARTF_USESHOWWINDOW
    si.wShowWindow = SW_SHOWNOACTIVATE
    pi = PROCESS_INFORMATION()
    cmdline = 'cmd.exe /c "%s"' % wrapper
    ok = kernel32.CreateProcessW(None, ctypes.create_unicode_buffer(cmdline), None, None, False, 0, None,
                                 str(BUILD), ctypes.byref(si), ctypes.byref(pi))
    if not ok:
        user32.CloseDesktop(hdesk)
        return {"bat": bat, "error": "CreateProcessW failed %d" % ctypes.GetLastError()}
    kernel32.WaitForSingleObject(pi.hProcess, 15000)
    kernel32.CloseHandle(pi.hThread)
    kernel32.CloseHandle(pi.hProcess)
    rep = None
    rep_path = report_dir / report_name
    saw_proc = False
    while time.time() - t0 < timeout:
        if not inspect:
            if rep_path.exists():
                try:
                    rep = json.loads(rep_path.read_text(encoding="utf-8-sig"))
                    break
                except Exception:
                    pass
            if time.time() - t0 > 25 and not procs(profile):
                if rep_path.exists():
                    try:
                        rep = json.loads(rep_path.read_text(encoding="utf-8-sig"))
                    except Exception:
                        pass
                break
        else:
            if time.time() - t0 > 8 and procs(profile):
                saw_proc = True
                break
        time.sleep(0.5)
    if inspect and not saw_proc:
        saw_proc = bool(procs(profile))
    alive = procs(profile)
    if alive:
        time.sleep(1.5)
        for pid in alive:
            subprocess.run(["taskkill", "/PID", str(pid), "/F"], capture_output=True)
    user32.CloseDesktop(hdesk)
    time.sleep(0.6)
    return {"bat": bat, "profile": profile, "seconds": round(time.time() - t0, 1), "alive": bool(alive),
            "saw_proc": saw_proc, "log": logp.exists(), "report": rep, "report_exists": rep_path.exists()}


def plan(path, mode, stop_day, town):
    p = {"town": town, "mode": mode, "days": [], "shots": [], "stop": {"type": "day_start", "day": stop_day}}
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(p, ensure_ascii=False), encoding="utf-8")
    return str(path)


def eng_of(rep):
    if not rep:
        return {}
    e = rep.get("engine") or {}
    return {"day": rep.get("day", e.get("day")), "funds": e.get("funds"), "pop": e.get("pop"),
            "buildings": e.get("buildings"), "state": rep.get("state"), "save_file": rep.get("save_file"),
            "failed_actions": e.get("failed_actions"), "last_status": e.get("last_status")}


def seed_eng(seed_dir):
    sv = json.loads((seed_dir / "savegame.json").read_text(encoding="utf-8-sig"))
    st = json.loads(sv["economyR3State"])["engine"]
    return {"day": st["day"], "funds": round(st["funds"], 2), "pop": sv.get("population"), "buildings": len(st.get("buildings", []))}


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    before = real_hashes()
    res = []

    def profdir(name):
        return STORE / name

    def cont(name, bat, seed_name, day, tag):
        p = profdir(name)
        r = run_bat(bat, name, ["-r5scenario", "r7_town", "-r7plan", plan(OUT / ("plan_" + tag + ".json"), "continue", day, tag)],
                    OUT / tag, OUT / tag, "town_report_management.json")
        r["expect"] = dict(seed_eng(STORE / seed_name), mode="continue", day=day)
        r["engine"] = eng_of(r["report"])
        r["save_in_profile"] = name in (r["engine"].get("save_file") or "")
        r["profile_saved"] = (p / "savegame.json").exists()
        res.append(r)

    # 1 formal persistent profile
    p = profdir("R12.1_正式游戏")
    if p.exists():
        shutil.rmtree(p)
    r = run_bat("启动R12.1正式游戏.bat", "R12.1_正式游戏",
                ["-r5scenario", "r7_town", "-r7plan", plan(OUT / "plan_new1.json", "new", 1, "formal")],
                OUT / "formal", OUT / "formal", "town_report_management.json")
    r["expect"] = {"mode": "new_tutorial", "day": 1, "save_in_profile": True}
    r["engine"] = eng_of(r["report"])
    r["save_in_profile"] = "R12.1_正式游戏" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (p / "savegame.json").exists()
    res.append(r)

    # 2 fresh save wipes pre-existing profile save
    p = profdir("R12.1_全新存档")
    if p.exists():
        shutil.rmtree(p)
    p.mkdir(parents=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    old_sha = sha(p / "savegame.json")
    r = run_bat("试玩R12.1全新存档.bat", "R12.1_全新存档",
                ["-r5scenario", "r7_town", "-r7plan", plan(OUT / "plan_new1b.json", "new", 1, "fresh")],
                OUT / "fresh", OUT / "fresh", "town_report_management.json")
    r["expect"] = {"mode": "new_wiped", "day": 1, "save_in_profile": True}
    r["engine"] = eng_of(r["report"])
    r["save_in_profile"] = "R12.1_全新存档" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (p / "savegame.json").exists()
    r["wiped_old_seed"] = (p / "savegame.json").exists() and sha(p / "savegame.json") != old_sha
    res.append(r)

    # 3 keep progress keeps existing save unchanged
    p = profdir("R12.1_保留进度")
    p.mkdir(parents=True, exist_ok=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    seed_sha = sha(p / "savegame.json")
    r = run_bat("试玩R12.1保留进度.bat", "R12.1_保留进度",
                ["-r5scenario", "r7_town", "-r7plan", plan(OUT / "plan_cont9.json", "continue", 9, "continue")],
                OUT / "continue", OUT / "continue", "town_report_management.json")
    r["expect"] = dict(seed_eng(STORE / "seed_day9"), mode="continue", save_kept=True)
    r["engine"] = eng_of(r["report"])
    r["save_in_profile"] = "R12.1_保留进度" in (r["engine"].get("save_file") or "")
    r["save_kept"] = (p / "savegame.json").exists() and sha(p / "savegame.json") == seed_sha
    res.append(r)

    # 4..7 day launchers
    cont("R12.1_第三日", "试玩R12.1第三日.bat", "seed_day3", 3, "day3")
    cont("R12.1_第五日", "试玩R12.1第五日.bat", "seed_day5", 5, "day5")
    cont("R12.1_第七日", "试玩R12.1第七日.bat", "seed_day7", 7, "day7")
    cont("R12.1_第九日", "试玩R12.1第九日.bat", "seed_day9", 9, "day9")

    # 8 NG+
    p = profdir("R12.1_通关后")
    r = run_bat("试玩R12.1通关后.bat", "R12.1_通关后",
                ["-r5scenario", "r7_town", "-r7plan", plan(OUT / "plan_ng1.json", "new", 1, "ngplus")],
                OUT / "ngplus", OUT / "ngplus", "town_report_management.json")
    r["expect"] = {"mode": "ngplus_entry", "day": 1, "save_in_profile": True, "ngplus_file": True}
    r["engine"] = eng_of(r["report"])
    r["save_in_profile"] = "R12.1_通关后" in (r["engine"].get("save_file") or "")
    r["ngplus_file"] = (p / "ngplus.unlocked").exists()
    res.append(r)

    # 9..11 special saves
    cont("R12.1_街区改造", "试玩R12.1街区改造.bat", "seed_relocation", 9, "relocation")
    cont("R12.1_建筑组合", "试玩R12.1建筑组合.bat", "seed_combos", 9, "combos")
    cont("R12.1_高密度城镇", "试玩R12.1高密度城镇.bat", "seed_highdensity", 9, "highdensity")

    # 12 inspect mode
    r = run_bat("试玩R12.1建筑占地检查.bat", "R12.1_建筑占地检查", [], OUT / "inspect", OUT / "inspect", "none.json", inspect=True)
    r["profile_dir"] = profdir("R12.1_建筑占地检查").exists()
    res.append(r)

    after = real_hashes()
    out = {"real_before": before, "real_after": after, "real_save_unchanged": before == after, "results": res}
    (OUT / "verify_launchers.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    ok = 0
    for r in res:
        rep = r.get("report") or {}
        checks = [c for c in (rep.get("checks") or []) if c.startswith("FAIL")]
        if r.get("bat", "").endswith("通关后.bat"):
            # ngplus flag intentionally disables the "fresh save has no completion flag" probe
            checks = [c for c in checks if "fresh save has no completion flag" not in c]
        good = bool(rep) and not checks and r.get("save_in_profile", True)
        if r.get("expect") and "day" in r["expect"]:
            good = good and r["engine"].get("day") == r["expect"].get("day")
        if r.get("expect") and "buildings" in r["expect"]:
            good = good and r["engine"].get("buildings") == r["expect"].get("buildings")
        if r.get("bat", "").endswith("全新存档.bat"):
            good = good and bool(r.get("wiped_old_seed"))
        if r.get("bat", "").endswith("通关后.bat"):
            good = good and bool(r.get("ngplus_file"))
            try:
                sv = json.loads((profdir("R12.1_通关后") / "savegame.json").read_text(encoding="utf-8-sig"))
                good = good and json.loads(sv["economyR3State"])["engine"].get("playthrough") == 2
            except Exception:
                good = False
        if r.get("bat", "").endswith("建筑占地检查.bat"):
            good = bool(r.get("saw_proc")) and bool(r.get("profile_dir"))
        if good:
            ok += 1
        print(("OK " if good else "BAD "), r["bat"], "| eng", r.get("engine"), "| expect", r.get("expect"), "| alive", r.get("alive"),
              "| saved", r.get("profile_saved"), "| kept", r.get("save_kept"), "| wiped", r.get("wiped_old_seed"), "| ngplus", r.get("ngplus_file"))
    print("launchers_ok", ok, "/", len(res), "real_save_unchanged", out["real_save_unchanged"])


if __name__ == "__main__":
    main()
