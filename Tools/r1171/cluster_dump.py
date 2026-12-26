# -*- coding: utf-8 -*-
"""Dump direct LSD structural-line clusters (family, offset, angle, span) for all 33 R11.6.2-A sprites."""
import csv, json, math, sys
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r1161"))
import orient_lib as O
INP = ROOT / "_r1171/input_r1162a"


def cluster(segs, fam, min_len=18.0, tol=0.08, dtol=3.0, max_dev=26.0):
    items = []
    for s in segs:
        if s["family"] != fam or s["L"] < min_len or abs(s["ground_dev"]) > max_dev:
            continue
        off = s["um"] if fam == "u" else s["vm"]
        lo, hi = sorted((s["u1"] if fam == "u" else s["v1"], s["u2"] if fam == "u" else s["v2"]))
        items.append(dict(off=off, L=s["L"], deg=s["ground_dev"], lo=lo, hi=hi))
    items.sort(key=lambda t: t["off"])
    used = [False] * len(items)
    out = []
    for i in range(len(items)):
        if used[i]:
            continue
        grp = [i]; used[i] = True
        for j in range(i + 1, len(items)):
            if used[j] or abs(items[j]["off"] - items[i]["off"]) > tol or abs(items[j]["deg"] - items[i]["deg"]) > dtol:
                continue
            a = (items[i]["lo"], items[i]["hi"]); b = (items[j]["lo"], items[j]["hi"])
            if min(a[1], b[1]) - max(a[0], b[0]) > -0.30:
                grp.append(j); used[j] = True
        tot = sum(items[k]["L"] for k in grp)
        if tot < 26.0:
            continue
        off = sum(items[k]["off"] * items[k]["L"] for k in grp) / tot
        deg = sum(items[k]["deg"] * items[k]["L"] for k in grp) / tot
        lo = min(items[k]["lo"] for k in grp); hi = max(items[k]["hi"] for k in grp)
        out.append(dict(fam=fam, off=round(off, 2), deg=round(deg, 2), L=int(round(tot)),
                        lo=round(lo, 2), hi=round(hi, 2), n=len(grp),
                        maxdev=round(max(abs(items[k]["deg"]) for k in grp), 2)))
    out.sort(key=lambda c: -c["L"])
    return out


def main():
    rows = list(csv.DictReader(open(INP / "fit.csv", encoding="utf-8")))
    res = {}
    for r in rows:
        b = "candidate" if r["status"] == "candidate" else "review"
        src = INP / b / (r["sprite"] + ".png")
        segs = O.detect_segments(src, min_len=12)
        cu = cluster(segs, "u"); cv = cluster(segs, "v")
        vv = [s for s in segs if abs(s["vertical_dev"]) <= 8 and s["L"] >= 18]
        vert = None
        if vv:
            w = sum(s["L"] for s in vv)
            vert = dict(L=int(round(w)), med=round(O._wmedian([abs(s["vertical_dev"]) for s in vv], [s["L"] for s in vv]), 2))
        res[r["sprite"]] = dict(u=cu, v=cv, vertical=vert)
    json.dump(res, open(ROOT / "_r1171/clusters_dump.json", "w", encoding="utf-8"), ensure_ascii=False, indent=0)
    for s, d in res.items():
        print("==", s, "vert", d["vertical"])
        print("  u:", [(c["off"], c["deg"], c["L"], c["lo"], c["hi"], c["maxdev"]) for c in d["u"][:8]])
        print("  v:", [(c["off"], c["deg"], c["L"], c["lo"], c["hi"], c["maxdev"]) for c in d["v"][:8]])


if __name__ == "__main__":
    main()
