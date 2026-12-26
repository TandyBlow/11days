# -*- coding: utf-8 -*-
"""Probe dominant map-axis structure line clusters (LSD) for R11.6.2-A sprites."""
import csv, json, math, os, sys
from pathlib import Path
import numpy as np
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r1161"))
import orient_lib as O

INP = ROOT / "_r1171/input_r1162a"


def clusters(segs, fam, max_dev=25.0, min_len=18.0, tol=0.10):
    items = []
    for s in segs:
        if s["family"] != fam or s["L"] < min_len or abs(s["ground_dev"]) > max_dev:
            continue
        off = (s["um"] if fam == "u" else s["vm"])
        lo = (s["u1"] if fam == "u" else s["v1"])
        hi = (s["u2"] if fam == "u" else s["v2"])
        span = (min(lo, hi), max(lo, hi))
        items.append((off, s["L"], s["ground_dev"], span, s))
    items.sort(key=lambda t: t[0])
    out = []
    used = [False] * len(items)
    for i in range(len(items)):
        if used[i]:
            continue
        grp = [i]; used[i] = True
        for j in range(i + 1, len(items)):
            if used[j]:
                continue
            if abs(items[j][0] - items[i][0]) <= tol:
                # require overlap or closeness along the axis
                a = items[i][3]; b = items[j][3]
                if min(a[1], b[1]) - max(a[0], b[0]) > -0.4:
                    grp.append(j); used[j] = True
        tot = sum(items[k][1] for k in grp)
        if tot < 30.0:
            continue
        woff = sum(items[k][0] * items[k][1] for k in grp) / tot
        wang = sum(items[k][2] * items[k][1] for k in grp) / tot
        s0 = min(items[k][3][0] for k in grp); s1 = max(items[k][3][1] for k in grp)
        out.append((tot, round(woff, 2), round(wang, 2), round(s0, 2), round(s1, 2), len(grp)))
    out.sort(key=lambda t: -t[0])
    return out


def main():
    rows = list(csv.DictReader(open(INP / "fit.csv", encoding="utf-8")))
    only = set(sys.argv[1:])
    for r in rows:
        if only and r["sprite"] not in only:
            continue
        b = "candidate" if r["status"] == "candidate" else "review"
        src = INP / b / (r["sprite"] + ".png")
        segs = O.detect_segments(src, min_len=12)
        cu = clusters(segs, "u")
        cv = clusters(segs, "v")
        print("==", r["sprite"], "segs", len(segs))
        print("  u-lines (v=off, span u):", [(c[1], c[2], c[3], c[4], int(c[0])) for c in cu[:7]])
        print("  v-lines (u=off, span v):", [(c[1], c[2], c[3], c[4], int(c[0])) for c in cv[:7]])
        vv = [s for s in segs if abs(s["vertical_dev"]) <= 10 and s["L"] >= 18]
        if vv:
            w = sum(s["L"] for s in vv)
            med = O._wmedian([abs(s["vertical_dev"]) for s in vv], [s["L"] for s in vv])
            print("  vertical n=%d L=%.0f med|dev|=%.2f" % (len(vv), w, med))


if __name__ == "__main__":
    main()
