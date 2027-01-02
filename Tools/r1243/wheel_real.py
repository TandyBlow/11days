# -*- coding: utf-8 -*-
"""Real-desktop wheel test driver: game + injector on an isolated desktop, writes wheel summary."""
import argparse, ctypes, ctypes.wintypes as wt, hashlib, json, os, shutil, sys, time

user32 = ctypes.windll.user32
kernel32 = ctypes.windll.kernel32
REAL_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")
CREATE_UNICODE_ENVIRONMENT = 0x00000400
STARTF_USESHOWWINDOW = 0x00000001
SW_SHOWNOACTIVATE = 4
CREATE_NO_WINDOW = 0x08000000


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


def snap_real():
    out = {}
    for name in ("savegame.json", "freebuild_layout.json"):
        p = os.path.join(REAL_DIR, name)
        out[name] = {"sha256": sha(p), "mtime": os.path.getmtime(p) if os.path.exists(p) else None}
    return out


def start_on_desktop(cmdline, cwd, desktop, show=SW_SHOWNOACTIVATE):
    cmdbuf = ctypes.create_unicode_buffer(cmdline)
    si = STARTUPINFOW()
    si.cb = ctypes.sizeof(STARTUPINFOW)
    si.lpDesktop = desktop
    si.dwFlags = STARTF_USESHOWWINDOW
    si.wShowWindow = show
    pi = PROCESS_INFORMATION()
    ok = kernel32.CreateProcessW(None, cmdbuf, None, None, False, CREATE_UNICODE_ENVIRONMENT, None,
                                 cwd, ctypes.byref(si), ctypes.byref(pi))
    return ok, pi


def wait_proc(pi, timeout):
    r = kernel32.WaitForSingleObject(pi.hProcess, int(timeout * 1000))
    rc = None
    if r == 0:
        code = wt.DWORD()
        kernel32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
        rc = code.value
    return rc


def summarize(out):
    path = os.path.join(out, "wheel_frames.csv")
    if not os.path.exists(path):
        return None
    rows = []
    with open(path, encoding="utf-8-sig") as f:
        head = f.readline().strip().split(",")
        for line in f:
            p = line.rstrip("\n").split(",")
            if len(p) != len(head):
                continue
            d = dict(zip(head, p))
            try:
                rows.append(d)
            except Exception:
                pass
    order = []
    stat = {}
    for d in rows:
        c = d["case"]
        if c not in stat:
            stat[c] = {"case": c, "frames": 0, "wheel_frames": 0, "raw_wheel_sum": 0.0, "dortho_sum": 0.0,
                       "dortho_abs": 0.0, "focused": set(), "inside": set(), "over_ui": set(),
                       "cursor": set(), "unity": set(), "ortho_start": None, "ortho_end": None, "valid_zoom": 0, "bad_zoom": 0}
            order.append(c)
        s = stat[c]
        s["frames"] += 1
        w = float(d["raw_wheel"]); do = float(d["delta_ortho"])
        if abs(w) > 1e-6:
            s["wheel_frames"] += 1
        s["raw_wheel_sum"] += w
        s["dortho_sum"] += do
        s["dortho_abs"] += abs(do)
        fo0 = int(d["focused"]); in0 = int(d["inside"]); ui0 = int(d["over_ui"])
        s["focused"].add(fo0); s["inside"].add(in0); s["over_ui"].add(ui0)
        if abs(do) > 0.001 and (fo0 == 0 or in0 == 0 or ui0 == 1): s["bad_zoom"] += 1
        if abs(do) > 0.01 and fo0 == 1 and in0 == 1 and ui0 == 0: s["valid_zoom"] += 1
        s["cursor"].add((d["cursor_x"], d["cursor_y"]))
        s["unity"].add((d["unity_mx"], d["unity_my"]))
        if s["ortho_start"] is None:
            s["ortho_start"] = float(d["ortho"])
        s["ortho_end"] = float(d["ortho"])
    allow_cases = {"inside_center", "edge_left", "edge_right", "edge_top", "edge_bottom",
                   "refocus_inside", "resize_inside", "final_inside"}
    lines = ["case,frames,wheel_frames,raw_wheel_sum,dortho_sum,dortho_abs,focused_any,inside_any,over_ui_any,"
             "expected_zoom,dortho_result,passed,cursor_samples,unity_samples,ortho_start,ortho_end"]
    allowed_changed = 0
    allowed_total = 0
    forbidden_bad = 0
    for c in order:
        s = stat[c]
        fo = 1 if 1 in s["focused"] else 0
        ins = 1 if 1 in s["inside"] else 0
        ui = 1 if 1 in s["over_ui"] else 0
        # allowed zoom only when focused+inside and not over ui for all frames with wheel; otherwise expect no zoom
        exp = c in allow_cases and not ui and fo and ins
        changed = s["dortho_abs"] > 0.01
        if c in ("boot", "done"):
            passed = 1
        elif exp:
            allowed_total += 1
            passed = 1 if changed else 0
            if changed:
                allowed_changed += 1
        else:
            passed = 1 if s["dortho_abs"] <= 1e-3 else 0
            if not passed:
                forbidden_bad += 1
        lines.append("%s,%d,%d,\"%.2f\",\"%.4f\",\"%.4f\",%d,%d,%d,%d,%s,%d,%s,%s,\"%.4f\",\"%.4f\"" % (
            c, s["frames"], s["wheel_frames"], s["raw_wheel_sum"], s["dortho_sum"], s["dortho_abs"],
            fo, ins, ui, 1 if exp else 0, "changed" if changed else "unchanged", passed,
            "|".join("%s:%s" % x for x in list(s["cursor"])[:4]), "|".join("%s:%s" % x for x in list(s["unity"])[:4]),
            s["ortho_start"], s["ortho_end"]))
    sp = os.path.join(out, "wheel_summary.csv")
    with open(sp, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    return {"rows": len(rows), "cases": len(order), "allowed_changed": allowed_changed, "allowed_total": allowed_total,
            "forbidden_bad": forbidden_bad, "summary": sp, "stats": [
                {"case": c, "frames": stat[c]["frames"], "wheel_frames": stat[c]["wheel_frames"],
                 "raw_wheel_sum": round(stat[c]["raw_wheel_sum"], 2), "dortho_sum": round(stat[c]["dortho_sum"], 4),
                 "focused": sorted(stat[c]["focused"]), "inside": sorted(stat[c]["inside"]),
                 "over_ui": sorted(stat[c]["over_ui"]), "cursor": list(stat[c]["cursor"])[:3],
                 "unity": list(stat[c]["unity"])[:3], "ortho_start": stat[c]["ortho_start"], "ortho_end": stat[c]["ortho_end"]}
                for c in order]}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", default=r"D:\others\TapTapGameJam\11days_r1243\_r1243verify\final_wheel")
    ap.add_argument("--duration", type=int, default=80)
    ap.add_argument("--timeout", type=int, default=120)
    ap.add_argument("--rec", default="")
    a = ap.parse_args()
    exe = os.path.abspath(a.exe)
    root = os.path.abspath(a.root)
    out = os.path.join(root, "r1243_wheel")
    save = os.path.join(root, "saves", "r1243_wheel")
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(out, exist_ok=True)
    os.makedirs(save, exist_ok=True)
    script = os.path.join(os.path.dirname(os.path.abspath(__file__)), "wheel_inject.py")
    real_before = snap_real()
    desk_name = "r1243wheel_%d_%d" % (os.getpid(), int(time.time() * 1000) % 1000000)
    hdesk = user32.CreateDesktopW(desk_name, None, None, 0, 0x10000000, None)
    if not hdesk:
        print(json.dumps({"error": "CreateDesktopW failed"})); sys.exit(1)
    gargs = ["-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720",
             "-r5scenario", "r1243_wheel", "-r5out", out, "-savedir", save, "-r5w", "1280", "-r5h", "720",
             "-logFile", os.path.join(out, "player.log"), "-r1243duration", str(a.duration)]
    if a.rec:
        gargs += ["-r1243rec", a.rec]
    gcmd = " ".join('"%s"' % x if (" " in x or not x.startswith("-")) else x for x in [exe] + gargs)
    ok, gpi = start_on_desktop(gcmd, os.path.dirname(exe), desk_name)
    if not ok:
        print(json.dumps({"error": "game CreateProcessW failed", "err": ctypes.GetLastError()})); user32.CloseDesktop(hdesk); sys.exit(1)
    t0 = time.time()
    time.sleep(0.5)
    py = sys.executable
    icmd = '"%s" "%s" "%s" %d "%s"' % (py, script, out, gpi.dwProcessId, exe)
    iok, ipi = start_on_desktop(icmd, os.path.dirname(script), desk_name, 0)
    grc = wait_proc(gpi, a.timeout)
    killed = False
    if grc is None:
        kernel32.TerminateProcess(gpi.hProcess, 9); killed = True; grc = -9
    irc = wait_proc(ipi, 5) if iok else None
    if iok and irc is None:
        kernel32.TerminateProcess(ipi.hProcess, 9)
    if iok:
        kernel32.CloseHandle(ipi.hThread); kernel32.CloseHandle(ipi.hProcess)
    kernel32.CloseHandle(gpi.hThread); kernel32.CloseHandle(gpi.hProcess)
    user32.CloseDesktop(hdesk)
    real_after = snap_real()
    res_path = os.path.join(out, "result_r1243_wheel.json")
    cres = json.load(open(res_path, encoding="utf-8-sig")) if os.path.exists(res_path) else None
    summary = summarize(out)
    manifest = {"args": [exe] + gargs, "rc": grc, "killed": killed, "injector_started": bool(iok), "injector_rc": irc,
                "seconds": round(time.time() - t0, 1), "real_unchanged": real_before == real_after,
                "real_before": real_before, "real_after": real_after, "isolated_desktop": True,
                "result": {k: cres.get(k) for k in ("pass", "fail", "elapsed_seconds")} if cres else None,
                "fails": [c for c in (cres or {}).get("checks", []) if c.startswith("FAIL")],
                "summary": summary, "time": time.strftime("%Y-%m-%d %H:%M:%S")}
    with open(os.path.join(out, "_wheel_run.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({k: manifest[k] for k in ("rc", "killed", "injector_started", "injector_rc", "seconds",
                                              "real_unchanged", "isolated_desktop", "result", "fails")}, ensure_ascii=False))
    if summary:
        print(json.dumps({k: summary[k] for k in ("rows", "cases", "allowed_changed", "allowed_total", "forbidden_bad")}))
        for s in summary["stats"]:
            print(s["case"], "fr", s["frames"], "wf", s["wheel_frames"], "wsum", s["raw_wheel_sum"], "do", s["dortho_sum"],
                  "f", s["focused"], "in", s["inside"], "ui", s["over_ui"], "cur", s["cursor"][:2], "uni", s["unity"][:2])


if __name__ == "__main__":
    main()
