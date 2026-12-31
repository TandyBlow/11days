# -*- coding: utf-8 -*-
"""Run selected existing scenarios against a given exe into a root dir."""
import argparse, json, os, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r123"
RUN_SCEN = os.path.join(ROOT, "Tools", "r123", "r1236", "run_scen.py")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", required=True)
    ap.add_argument("--scenarios", required=True)
    ap.add_argument("--timeout", type=int, default=600)
    ap.add_argument("--w", type=int, default=1280)
    ap.add_argument("--h", type=int, default=720)
    ap.add_argument("--extra", default="")
    a = ap.parse_args()
    report = []
    for sc in [s.strip() for s in a.scenarios.split(",") if s.strip()]:
        t0 = time.time()
        cmd = [sys.executable, RUN_SCEN, "--exe", a.exe, "--root", a.root,
               "--timeout", str(a.timeout), "--w", str(a.w), "--h", str(a.h), sc]
        if a.extra:
            cmd += ["--"] + a.extra.split(" ")
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        res_path = os.path.join(a.root, sc, "result_%s.json" % sc)
        res = None
        if os.path.exists(res_path):
            try:
                res = json.load(open(res_path, encoding="utf-8-sig"))
            except Exception:
                res = None
        row = {"scenario": sc, "rc": p.returncode, "seconds": round(time.time() - t0, 1),
               "pass": res.get("pass") if res else None, "fail": res.get("fail") if res else None,
               "elapsed": res.get("elapsed_seconds") if res else None}
        report.append(row)
        print(json.dumps(row, ensure_ascii=False), flush=True)
        out = os.path.join(a.root, "baseline_report.json")
        json.dump(report, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
