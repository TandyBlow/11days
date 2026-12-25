# -*- coding: utf-8 -*-
"""R11.6.2-B Task I: verify each launcher reaches the expected save (not just process alive)."""
import ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R11.6.2-B试玩存档"
OUT = ROOT / "_r1162b/launchers"
OUT.mkdir(parents=True, exist_ok=True)
REAL = Path(os.path.expanduser(r"~\AppData\Local\Roaming") )
REAL = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))
user32 = ctypes.windll.user32
user32.PostMessageW.argtypes = [wt.HWND, wt.UINT, wt.WPARAM, wt.LPARAM]
user32.GetWindowThreadProcessId.argtypes = [wt.HWND, ctypes.POINTER(wt.DWORD)]


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def real_hashes():
    keep = ("savegame.json", "savegame.json.bak", "freebuild_layout.json", "freebuild_saved.json", "ngplus.unlocked")
    return {p.name: (p.stat().st_size, sha(p)) for p in sorted(REAL.glob("*")) if p.is_file() and p.name in keep} if REAL.exists() else {}


def procs():
    r = subprocess.run(["powershell", "-NoProfile", "-Command",
                        "Get-CimInstance Win32_Process -Filter \"Name='第十一日.exe'\" | Select-Object ProcessId,CommandLine | ConvertTo-Json -Compress"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    t = (r.stdout or "").strip()
    if not t:
        return []
    try:
        d = json.loads(t)
        return d if isinstance(d, list) else [d]
    except Exception:
        return []


def grab_std(pid):
    found = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lp):
        p = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid:
            r = wt.RECT()
            user32.GetClientRect(hwnd, ctypes.byref(r))
            if r.right - r.left > 200 and r.bottom - r.top > 200:
                found.append(hwnd)
        return True

    user32.EnumWindows(cb, 0)
    if not found:
        return None
    try:
        sys.path.insert(0, str(ROOT / "Tools/r57"))
        from win_cap import capture_client
        im = capture_client(found[0])
        if im is None:
            return None
        px = im.resize((64, 36)).convert("L")
        vals = list(px.getdata())
        mean = sum(vals) / len(vals)
        std = (sum((v - mean) ** 2 for v in vals) / len(vals)) ** 0.5
        im.save(OUT / ("shot_%d.png" % pid))
        return {"std": round(std, 1), "mean": round(mean, 1)}
    except Exception as e:
        return {"error": str(e)}


def close_pid(pid, timeout=8.0):
    found = []

    @ctypes.WINFUNCTYPE(ctypes.c_bool, wt.HWND, wt.LPARAM)
    def cb(hwnd, lp):
        p = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid:
            found.append(hwnd)
        return True

    user32.EnumWindows(cb, 0)
    for h in found:
        user32.PostMessageW(h, 0x0010, 0, 0)
    t0 = time.time()
    while time.time() - t0 < timeout:
        if not any(p.get("ProcessId") == pid for p in procs()):
            return True
        time.sleep(0.3)
    subprocess.run(["taskkill", "/PID", str(pid), "/F"], capture_output=True)
    return False


def seed_info(path):
    sv = json.load(open(path, encoding="utf-8-sig"))
    root = json.loads(sv["economyR3State"])
    st = root["engine"]
    return {"day": st["day"], "t": st["t"], "funds": round(st["funds"], 2), "pop": sv.get("population"), "buildings": len(st["buildings"])}


def run_bat(bat, extra, outname, timeout=90):
    outdir = OUT / outname
    if outdir.exists():
        shutil.rmtree(outdir)
    outdir.mkdir(parents=True)
    args = ["cmd", "/c", str(BUILD / bat)] + extra + ["-r5out", str(outdir)]
    subprocess.run(args, cwd=str(BUILD), timeout=30)
    # wait for spawned player to exit (scenario quits itself)
    t0 = time.time()
    pid = None
    while time.time() - t0 < timeout:
        ps = [p for p in procs() if p.get("CommandLine") and "-r5out" in p.get("CommandLine", "") and str(outdir) in p.get("CommandLine", "")]
        if ps:
            pid = ps[0]["ProcessId"]
            break
        time.sleep(0.5)
    rep = None
    t0 = time.time()
    while time.time() - t0 < timeout:
        for cand in list(outdir.glob("town_report_management.json")) + list(outdir.glob("town_report_battle.json")):
            try:
                rep = json.load(open(cand, encoding="utf-8-sig"))
                break
            except Exception:
                pass
        if rep is not None:
            break
        if pid is not None and not any(p.get("ProcessId") == pid for p in procs()):
            break
        time.sleep(0.6)
    time.sleep(1.0)
    shot = None
    if pid is not None and any(p.get("ProcessId") == pid for p in procs()):
        shot = grab_std(pid)
    if pid is not None and any(p.get("ProcessId") == pid for p in procs()):
        close_pid(pid)
    res = {"bat": bat, "pid": pid, "report": None, "shot": shot}
    if rep is not None:
        eng = rep.get("engine") or {}
        res["report"] = {"day": rep.get("day"), "engine_day": eng.get("day"), "t": eng.get("t"),
                         "funds": eng.get("funds"), "pop": eng.get("pop"), "state": rep.get("state"),
                         "checks": [c for c in (rep.get("checks") or []) if "PASS" in c][:4]}
    return res


def main():
    for p in procs():
        close_pid(p["ProcessId"])
    before = real_hashes()
    results = []

    def plan(path, mode, stop_day, town):
        p = {"town": town, "mode": mode, "days": [], "shots": [],
             "stop": {"type": "day_start", "day": stop_day}}
        json.dump(p, open(path, "w", encoding="utf-8"), ensure_ascii=False)
        return str(path)

    # 1 fresh
    pf = OUT / "plan_fresh.json"
    r = run_bat("试玩R11.6.2-B全新存档.bat", ["-r5scenario", "r7_town", "-r7plan", plan(pf, "new", 1, "fresh")], "fresh", timeout=150)
    r["expect"] = {"mode": "new", "day": 1, "funds": 800.0}
    results.append(r)
    # 2 continue (seed retained profile with residence day9 to simulate retained progress)
    prof_cont = STORE / "R11.6.2-B试玩_保留进度"
    prof_cont.mkdir(parents=True, exist_ok=True)
    seed_cont = STORE / "seed_prosperous" / "savegame.json"
    shutil.copy2(seed_cont, prof_cont / "savegame.json")
    pc = OUT / "plan_continue.json"
    r = run_bat("试玩R11.6.2-B保留进度.bat", ["-r5scenario", "r7_town", "-r7plan", plan(pc, "continue", 9, "continue")], "continue", timeout=120)
    r["expect"] = dict(seed_info(seed_cont), mode="continue", profile_kept=True)
    results.append(r)
    # 3 seeded launchers
    for title, key, town, stopday in [
        ("自然经营第三日", "natural_day3", "organic", 3),
        ("自然经营第六日", "natural_day6", "organic", 6),
        ("自然经营第九日", "natural_day9", "organic", 9),
        ("繁荣城镇", "prosperous", "prosperous", 9),
        ("防御城镇", "defense", "defense", 9),
        ("紧凑城镇", "compact", "compact", 9),
    ]:
        pp = OUT / ("plan_%s.json" % key)
        bat = "试玩R11.6.2-B%s.bat" % title
        r = run_bat(bat, ["-r5scenario", "r7_town", "-r7plan", plan(pp, "continue", stopday, town)], key, timeout=120)
        r["expect"] = dict(seed_info(STORE / ("seed_" + key) / "savegame.json"), mode="continue")
        results.append(r)
    # 4 building inspect launcher: process + window capture
    outdir = OUT / "inspect"
    outdir.mkdir(parents=True, exist_ok=True)
    subprocess.run(["cmd", "/c", str(BUILD / "建筑检查R11.6.2-B.bat"), "-r5out", str(outdir)], cwd=str(BUILD), timeout=30)
    time.sleep(8)
    ps = [p for p in procs() if "r115inspect" in (p.get("CommandLine") or "")]
    shot = None
    if ps:
        shot = grab_std(ps[0]["ProcessId"])
        close_pid(ps[0]["ProcessId"])
    results.append({"bat": "建筑检查R11.6.2-B.bat", "pid": ps[0]["ProcessId"] if ps else None,
                    "cmdline_has_r115inspect": bool(ps), "shot": shot})
    after = real_hashes()
    out = {"real_save_unchanged": before == after, "results": results}
    json.dump(out, open(OUT / "verify_launchers.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for r in results:
        print(r["bat"], "pid", r.get("pid"), "report", (r.get("report") or {}).get("engine_day"), (r.get("report") or {}).get("funds"),
              "expect", (r.get("expect") or {}).get("day"), (r.get("expect") or {}).get("funds"), "shot", r.get("shot") or r.get("cmdline_has_r115inspect"))
    print("real_save_unchanged", out["real_save_unchanged"])


if __name__ == "__main__":
    main()
