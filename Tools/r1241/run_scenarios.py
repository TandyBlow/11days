# -*- coding: utf-8 -*-
"""Run a list of scenarios on an isolated desktop via run_scen.py and write a CSV report."""
import argparse, csv, json, os, subprocess, sys, time

ROOT = r"D:\others\TapTapGameJam\11days_r123"
RUN_SCEN = os.path.join(ROOT, "Tools", "r123", "r1236", "run_scen.py")


def parse_list(path):
    rows = []
    for line in open(path, encoding="utf-8").read().splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split("|")
        name = parts[0].strip()
        w = int(parts[1]) if len(parts) > 1 and parts[1].strip() else 1280
        h = int(parts[2]) if len(parts) > 2 and parts[2].strip() else 720
        extra = parts[3].strip() if len(parts) > 3 else ""
        rows.append((name, w, h, extra))
    return rows


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--root", required=True)
    ap.add_argument("--list", required=True)
    ap.add_argument("--csv", required=True)
    ap.add_argument("--timeout", type=int, default=600)
    ap.add_argument("--save-src", default="")
    a = ap.parse_args()
    rows = parse_list(a.list)
    out_rows = []
    for name, w, h, extra in rows:
        t0 = time.time()
        cmd = [sys.executable, RUN_SCEN, "--exe", a.exe, "--root", a.root,
               "--timeout", str(a.timeout), "--w", str(w), "--h", str(h)]
        if a.save_src:
            cmd += ["--save-src", a.save_src]
        cmd.append(name)
        if extra:
            cmd += ["--"] + extra.split()
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        res_path = os.path.join(a.root, name, "result_%s.json" % name)
        res = None
        if os.path.exists(res_path):
            try:
                res = json.load(open(res_path, encoding="utf-8-sig"))
            except Exception:
                res = None
        fails = [c for c in (res or {}).get("checks", []) if c.startswith("FAIL")]
        row = {"scenario": name, "w": w, "h": h, "extra": extra, "rc": p.returncode,
               "pass": res.get("pass") if res else "",
               "fail": res.get("fail") if res else "",
               "seconds": round(time.time() - t0, 1),
               "fails": " || ".join(fails[:12])}
        out_rows.append(row)
        with open(a.csv, "w", encoding="utf-8-sig", newline="") as f:
            wr = csv.DictWriter(f, fieldnames=list(row.keys()))
            wr.writeheader()
            wr.writerows(out_rows)
        print(json.dumps(row, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
