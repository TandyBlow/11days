# -*- coding: utf-8 -*-
"""Aggregate final-build scenario regression results into R1162B_场景回归结果.json."""
import json, os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RUNS = os.path.join(ROOT, "_r1162b", "runs")
NAMES = ["r114_catalog", "r114_flow", "r114_reload"] + ["r114_layout_" + x for x in "ABCDEFGHIJKL"] + \
        ["full9_r1161", "day10_battle_full9_compat", "day10_battle_full9_r1162", "collapse_show_r1161",
         "r1162_cycles", "build8_a", "build8_b", "build8_c"]
out = []
for n in NAMES:
    p = os.path.join(RUNS, n, "_run.json")
    if not os.path.exists(p):
        out.append({"name": n, "missing": True})
        continue
    j = json.load(open(p, encoding="utf-8-sig"))
    r = j.get("result") or {}
    out.append({"name": n, "time": j.get("time"), "rc": j.get("rc"), "pass": r.get("pass"), "fail": r.get("fail"),
                "elapsed_s": r.get("elapsed_seconds"), "real_unchanged": j.get("real_unchanged"),
                "exe_sha256": j.get("exe_sha256")})
json.dump(out, open(os.path.join(ROOT, "Tools", "r1162b", "out", "R1162B_场景回归结果.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("scenarios", len(out), "missing", [x["name"] for x in out if x.get("missing")], "not pass", [(x["name"], x.get("pass"), x.get("fail")) for x in out if not x.get("missing") and x.get("fail")])
