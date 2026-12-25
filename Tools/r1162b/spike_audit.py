# -*- coding: utf-8 -*-
"""Summarize first-battle >100ms spikes across R11.6.2-B Release Player battle runs."""
import glob, json, os, statistics

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RUNS = os.path.join(ROOT, "_r1162b", "runs")


def main():
    groups = {"strategy": [], "paired": []}
    for d in sorted(glob.glob(os.path.join(RUNS, "*"))):
        name = os.path.basename(d)
        if not os.path.isdir(d):
            continue
        p = os.path.join(d, "r7_battle_report.json")
        if not os.path.exists(p):
            continue
        if name.startswith(("new_", "fix_new_")):
            g = "strategy"
        elif name.startswith(("lpair_", "pair_", "day10_", "collapse_")):
            g = "paired"
        else:
            continue
        try:
            j = json.load(open(p, encoding="utf-8-sig"))
        except Exception:
            continue
        perf = j.get("perf") or {}
        sp = perf.get("spikes_gt100") or []
        if not perf:
            continue
        first = sp[0] if sp else {}
        second = sp[1] if len(sp) > 1 else {}
        groups[g].append(dict(name=name, frames=perf.get("frames"), max_ms=perf.get("max_ms"),
                              over100=len(sp), over33=perf.get("over_33ms"),
                              f0_ms=first.get("ms"), f0_frame=first.get("frame"), f0_sim=first.get("sim"),
                              f0_art01=first.get("art01_tex"),
                              f1_ms=second.get("ms"), f1_frame=second.get("frame"), f1_sim=second.get("sim"),
                              f1_art01=second.get("art01_tex"), f1_real=second.get("real_s")))
    out = {}
    for g, rows in groups.items():
        out[g] = rows
        print("==", g, len(rows))
        for r in rows:
            print(" ", r["name"], "max", r["max_ms"], "over100", r["over100"], "first", r["f0_ms"], "frame", r["f0_frame"], "art01", r["f0_art01"],
                  "second", r["f1_ms"], "frame", r["f1_frame"], "sim", r["f1_sim"], "art01", r["f1_art01"])
        for key in ("f0_ms", "f1_ms", "over100"):
            vals = [r[key] for r in rows if isinstance(r.get(key), (int, float))]
            if vals:
                print("  ", key, "n", len(vals), "min", round(min(vals), 1), "median", round(statistics.median(vals), 1), "max", round(max(vals), 1))
    json.dump(out, open(os.path.join(ROOT, "Tools", "r1162b", "out", "spike_audit.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
