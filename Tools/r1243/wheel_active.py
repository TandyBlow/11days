# -*- coding: utf-8 -*-
"""Real OS wheel test on the active input desktop, only after user idle >= min_idle, restores foreground."""
import argparse, ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, sys, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")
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


class LII(ctypes.Structure):
    _fields_ = [("cbSize", wt.DWORD), ("dwTime", wt.DWORD)]


kernel32.CreateProcessW.argtypes = [wt.LPCWSTR, wt.LPWSTR, ctypes.c_void_p, ctypes.c_void_p, wt.BOOL, wt.DWORD,
                                    ctypes.c_void_p, wt.LPCWSTR, ctypes.POINTER(STARTUPINFOW), ctypes.POINTER(PROCESS_INFORMATION)]
kernel32.CreateProcessW.restype = wt.BOOL
kernel32.WaitForSingleObject.argtypes = [wt.HANDLE, wt.DWORD]
kernel32.GetExitCodeProcess.argtypes = [wt.HANDLE, ctypes.POINTER(wt.DWORD)]
kernel32.TerminateProcess.argtypes = [wt.HANDLE, wt.UINT]
kernel32.CloseHandle.argtypes = [wt.HANDLE]


def idle_sec():
    i = LII(); i.cbSize = ctypes.sizeof(LII)
    user32.GetLastInputInfo(ctypes.byref(i))
    return ((kernel32.GetTickCount() - i.dwTime) & 0xFFFFFFFF) / 1000.0


def sha(path):
    if not os.path.exists(path):
        return None
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def snap_real():
    out = {}
    for name in ("savegame.json", "freebuild_layout.json"):
        p = os.path.join(REAL_DIR, name)
        out[name] = {"sha256": sha(p), "mtime": os.path.getmtime(p) if os.path.exists(p) else None}
    return out


def spawn(cmdline, cwd, show):
    si = STARTUPINFOW(); si.cb = ctypes.sizeof(STARTUPINFOW); si.dwFlags = STARTF_USESHOWWINDOW; si.wShowWindow = show
    pi = PROCESS_INFORMATION()
    ok = kernel32.CreateProcessW(None, ctypes.create_unicode_buffer(cmdline), None, None, False,
                                 CREATE_UNICODE_ENVIRONMENT, None, cwd, ctypes.byref(si), ctypes.byref(pi))
    return ok, pi


def wait_proc(pi, timeout):
    r = kernel32.WaitForSingleObject(pi.hProcess, int(timeout * 1000))
    if r != 0:
        return None
    code = wt.DWORD(); kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code)); return code.value


def summarize(out):
    path = os.path.join(out, "wheel_frames.csv")
    if not os.path.exists(path):
        return None
    rows = []
    with open(path, encoding="utf-8-sig") as f:
        head = f.readline().strip().split(",")
        for line in f:
            p = line.rstrip("\n").split(",")
            if len(p) == len(head):
                rows.append(dict(zip(head, p)))
    order = []; stat = {}
    for d in rows:
        c = d["case"]
        if c not in stat:
            stat[c] = {"case": c, "frames": 0, "wheel_frames": 0, "raw_wheel_sum": 0.0, "dortho_sum": 0.0,
                       "dortho_abs": 0.0, "focused": set(), "inside": set(), "over_ui": set(),
                       "cursor": [], "unity": [], "ortho_start": None, "ortho_end": None, "valid_zoom": 0, "bad_zoom": 0,
                       "wheel_focus_on": 0, "wheel_focus_off": 0, "wheel_inside": 0, "wheel_over_ui": 0}
            order.append(c)
        s = stat[c]; s["frames"] += 1
        w = float(d["raw_wheel"]); do = float(d["delta_ortho"])
        if abs(w) > 1e-6: s["wheel_frames"] += 1
        s["raw_wheel_sum"] += w; s["dortho_sum"] += do; s["dortho_abs"] += abs(do)
        fo0 = int(d["focused"]); in0 = int(d["inside"]); ui0 = int(d["over_ui"])
        s["focused"].add(fo0); s["inside"].add(in0); s["over_ui"].add(ui0)
        if abs(w) > 1e-6:
            s["wheel_focus_on"] += fo0
            s["wheel_focus_off"] += 1 - fo0
            s["wheel_inside"] += in0
            s["wheel_over_ui"] += ui0
        if abs(do) > 0.001 and (fo0 == 0 or in0 == 0 or ui0 == 1): s["bad_zoom"] += 1
        if abs(do) > 0.01 and fo0 == 1 and in0 == 1 and ui0 == 0: s["valid_zoom"] += 1
        cur = d["cursor_x"] + ":" + d["cursor_y"]; uni = d["unity_mx"] + ":" + d["unity_my"]
        if cur not in s["cursor"] and len(s["cursor"]) < 4: s["cursor"].append(cur)
        if uni not in s["unity"] and len(s["unity"]) < 4: s["unity"].append(uni)
        if s["ortho_start"] is None: s["ortho_start"] = float(d["ortho"])
        s["ortho_end"] = float(d["ortho"])
    allow = {"inside_center", "edge_left", "edge_right", "edge_top", "edge_bottom", "refocus_inside", "resize_inside", "final_inside"}
    lines = ["case,frames,wheel_frames,raw_wheel_sum,dortho_sum,dortho_abs,focused_any,inside_any,over_ui_any,expected_zoom,dortho_result,passed,cursor_samples,unity_samples,ortho_start,ortho_end,wheel_focus_on_frames,wheel_focus_off_frames,wheel_inside_frames,wheel_over_ui_frames"]
    allowed_changed = allowed_total = forbidden_bad = 0
    for c in order:
        s = stat[c]; fo = 1 if 1 in s["focused"] else 0; ins = 1 if 1 in s["inside"] else 0; ui = 1 if 1 in s["over_ui"] else 0
        exp = c in allow and c not in ("boot", "done")
        changed = s["valid_zoom"] > 0
        if c in ("boot", "done"):
            passed = 1
        elif exp:
            allowed_total += 1
            passed = 1 if (changed and s["bad_zoom"] == 0 and s["wheel_frames"] > 0) else 0
            if changed: allowed_changed += 1
        else:
            passed = 1 if (s["dortho_abs"] <= 0.001 and s["bad_zoom"] == 0) else 0
        if s["bad_zoom"] > 0 or (not exp and c not in ("boot", "done") and s["dortho_abs"] > 0.001):
            forbidden_bad += 1
        lines.append("%s,%d,%d,\"%.2f\",\"%.4f\",\"%.4f\",%d,%d,%d,%d,%s,%d,%s,%s,\"%.4f\",\"%.4f\",%d,%d,%d,%d" % (
            c, s["frames"], s["wheel_frames"], s["raw_wheel_sum"], s["dortho_sum"], s["dortho_abs"], fo, ins, ui,
            1 if exp else 0, "changed" if changed else "unchanged", passed,
            "|".join(s["cursor"]), "|".join(s["unity"]), s["ortho_start"], s["ortho_end"],
            s["wheel_focus_on"], s["wheel_focus_off"], s["wheel_inside"], s["wheel_over_ui"]))
    with open(os.path.join(out, "wheel_summary.csv"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return {"rows": len(rows), "cases": len(order), "allowed_changed": allowed_changed, "allowed_total": allowed_total,
            "forbidden_bad": forbidden_bad,
            "stats": [{"case": c, "frames": stat[c]["frames"], "wheel_frames": stat[c]["wheel_frames"],
                       "raw_wheel_sum": round(stat[c]["raw_wheel_sum"], 2), "dortho_sum": round(stat[c]["dortho_sum"], 4),
                       "dortho_abs": round(stat[c]["dortho_abs"], 4), "focused": sorted(stat[c]["focused"]),
                       "inside": sorted(stat[c]["inside"]), "over_ui": sorted(stat[c]["over_ui"]),
                       "cursor": stat[c]["cursor"][:2], "unity": stat[c]["unity"][:2],
                       "ortho_start": stat[c]["ortho_start"], "ortho_end": stat[c]["ortho_end"]} for c in order]}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", default=r"D:\others\TapTapGameJam\11days_r1243\_r1243verify\final_wheel_active")
    ap.add_argument("--min-idle", type=float, default=25.0)
    ap.add_argument("--max-wait", type=float, default=1800.0)
    ap.add_argument("--duration", type=int, default=70)
    ap.add_argument("--timeout", type=int, default=90)
    ap.add_argument("--rec", default="")
    a = ap.parse_args()
    exe = os.path.abspath(a.exe)
    root = os.path.abspath(a.root)
    out = os.path.join(root, "r1243_wheel")
    save = os.path.join(root, "saves", "r1243_wheel")
    if os.path.isdir(out): shutil.rmtree(out)
    os.makedirs(out, exist_ok=True); os.makedirs(save, exist_ok=True)
    script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "wheel_inject.py")
    # wait for idle window without showing anything
    t_wait = time.time()
    while True:
        if idle_sec() >= a.min_idle:
            break
        if time.time() - t_wait > a.max_wait:
            with open(os.path.join(out, "_wheel_run.json"), "w", encoding="utf-8") as f:
                json.dump({"aborted": "user_not_idle", "max_wait": a.max_wait}, f)
            print(json.dumps({"aborted": "user_not_idle", "max_wait": a.max_wait})); return
        time.sleep(0.5)
    time.sleep(0.3)
    idle0 = idle_sec()
    if idle0 < a.min_idle:
        print(json.dumps({"aborted": "idle_dropped", "idle": round(idle0, 2)})); return
    prev_fg = user32.GetForegroundWindow()
    real_before = snap_real()
    gargs = ["-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720",
             "-r5scenario", "r1243_wheel", "-r5out", out, "-savedir", save, "-r5w", "1280", "-r5h", "720",
             "-logFile", os.path.join(out, "player.log"), "-r1243duration", str(a.duration)]
    rec = a.rec
    if rec:
        if os.path.isdir(rec): shutil.rmtree(rec)
        gargs += ["-r1243rec", rec]
    gcmd = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in [exe] + gargs)
    ok, gpi = spawn(gcmd, os.path.dirname(exe), SW_SHOWNOACTIVATE)
    if not ok:
        print(json.dumps({"error": "CreateProcessW game failed", "err": ctypes.GetLastError()})); sys.exit(1)
    t0 = time.time()
    time.sleep(0.4)
    icmd = '"%s" "%s" "%s" %d "%s" --fast' % (sys.executable, script, out, gpi.dwProcessId, exe)
    iok, ipi = spawn(icmd, os.path.dirname(script), 0)
    grc = wait_proc(gpi, a.timeout)
    killed = False
    if grc is None:
        kernel32.TerminateProcess(gpi.hProcess, 9); killed = True; grc = -9
    irc = wait_proc(ipi, 4) if iok else None
    if iok and irc is None: kernel32.TerminateProcess(ipi.hProcess, 9)
    if iok:
        kernel32.CloseHandle(ipi.hThread); kernel32.CloseHandle(ipi.hProcess)
    kernel32.CloseHandle(gpi.hThread); kernel32.CloseHandle(gpi.hProcess)
    if prev_fg:
        try:
            user32.ShowWindow(prev_fg, 9); user32.SetForegroundWindow(prev_fg)
        except Exception: pass
    real_after = snap_real()
    res_path = os.path.join(out, "result_r1243_wheel.json")
    cres = json.load(open(res_path, encoding="utf-8-sig")) if os.path.exists(res_path) else None
    summary = summarize(out)
    manifest = {"args": [exe] + gargs, "rc": grc, "killed": killed, "injector_started": bool(iok), "injector_rc": irc,
                "seconds": round(time.time() - t0, 1), "idle_before_start_s": round(idle0, 1),
                "real_unchanged": real_before == real_after, "real_before": real_before, "real_after": real_after,
                "isolated_desktop": False, "input_desktop": True, "restored_foreground": bool(prev_fg),
                "active_desktop_note": "OS rejects SetCursorPos/SendInput on non-input desktops (error 5); active input desktop used after idle guard",
                "result": {k: cres.get(k) for k in ("pass", "fail", "elapsed_seconds")} if cres else None,
                "fails": [c for c in (cres or {}).get("checks", []) if c.startswith("FAIL")],
                "summary": summary, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_wheel_run.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("rc", "killed", "injector_started", "injector_rc", "seconds", "idle_before_start_s",
                                               "real_unchanged", "isolated_desktop", "input_desktop", "result", "fails")}, ensure_ascii=False))
    if summary:
        print(json.dumps({k: summary[k] for k in ("rows", "cases", "allowed_changed", "allowed_total", "forbidden_bad")}))
        for s in summary["stats"]:
            print(s["case"], "fr", s["frames"], "wf", s["wheel_frames"], "wsum", s["raw_wheel_sum"], "do", s["dortho_sum"],
                  "f", s["focused"], "in", s["inside"], "ui", s["over_ui"], "cur", s["cursor"], "uni", s["unity"])


if __name__ == "__main__":
    main()
