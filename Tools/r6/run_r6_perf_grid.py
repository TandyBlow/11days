# -*- coding: utf-8 -*-
"""Measure R6 default freebuild product on 10/26/51/75/120-building layouts."""
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import run_r6_scenario as rr

ROOT = rr.ROOT
PERF = os.path.join(ROOT, "_r6verify", "perf")
COUNTS = [10, 26, 51, 75, 120]


def main():
    summary = []
    for n in COUNTS:
        tag = "perf_%03d" % n
        layout = os.path.join(PERF, "layouts", tag + ".json")
        save = os.path.join(rr.OUT_ROOT, "save_" + tag)
        os.makedirs(save, exist_ok=True)
        shutil.copy2(layout, os.path.join(save, "freebuild_layout.json"))
        rr.run("r6_perf", width=1536, height=864, extra=["-freebuild", "-r6perfname", tag],
               out_name="perf_r6_%03d" % n, save_name=tag, timeout=180)
        rp = os.path.join(rr.OUT_ROOT, "perf_r6_%03d" % n, "r6_perf_report.json")
        if os.path.exists(rp):
            summary.append(json.load(open(rp, encoding="utf-8-sig")))
    with open(os.path.join(PERF, "r6_perf_summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    print("collected", len(summary))


if __name__ == "__main__":
    main()
