# -*- coding: utf-8 -*-
"""R11.7.1: stage StreamingAssets/R1171 (old/new PNGs for the 33 sprites + inspect.json for the check mode)."""
import csv, json, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1171/input_r1162a"
BAK = ROOT / "_r1171/old_sprites"
OUT = ROOT / "Assets/StreamingAssets/R1171"
OUT_JSON = ROOT / "Assets/Resources/R1171/inspect.json"


def main():
    (OUT / "new").mkdir(parents=True, exist_ok=True)
    (OUT / "old").mkdir(parents=True, exist_ok=True)
    OUT_JSON.parent.mkdir(parents=True, exist_ok=True)
    rows = list(csv.DictReader(open(ROOT / "_r1171/out/R1171_asset_decisions.csv", encoding="utf-8-sig")))
    by_id = {}
    order = []
    for r in rows:
        rid = r["resource_id"]
        if rid not in by_id:
            by_id[rid] = []
            order.append(rid)
        by_id[rid].append(r)
    entries = []
    for rid in order:
        rs = by_id[rid]
        shown = None
        for r in rs:
            if r["sprite"].startswith(rid + "_v0"):
                shown = r
        if shown is None:
            shown = rs[0]
        e = {"id": rid, "name": "", "decision": shown["decision"], "summary": "", "metrics": ""}
        # files
        for o in (0, 1):
            pick = None
            cands = [r for r in rs if (r["sprite"].endswith("_o%d" % o) or (o == 0 and not r["sprite"].endswith("_o1")))]
            if rid in ("flower_shop",):
                cands = [r for r in cands if "_v0_" in r["sprite"]] or cands
            if cands:
                pick = cands[0]
            if pick is None:
                continue
            sname = pick["sprite"]
            src_new = INP / ("candidate" if pick["status_pack"] == "candidate" else "review") / (sname + ".png")
            shutil.copy2(src_new, OUT / "new" / (sname + ".png"))
            oldname = sname + ".png"
            b = BAK / Path(pick["baselinePath"]).name
            if not b.exists():
                b = BAK / (sname + "_np.png")
            if b.exists():
                shutil.copy2(b, OUT / "old" / oldname)
            else:
                shutil.copy2(ROOT / pick["baselinePath"], OUT / "old" / oldname)
            e["new%d" % o] = sname + ".png"
            e["old%d" % o] = sname + ".png"
        if len(rs) == 1:
            r = rs[0]
            e["summary"] = r["decision_reason"]
            e["metrics"] = "W %+.1f%% D %+.1f%% 中心 %.3f 越界 %.3f IoU %.3f | 墙体 %.2f° 屋顶 %.2f° | %s | %s" % (
                float(r["werr_pct"]), float(r["derr_pct"]), float(r["center_offset"]), float(r["max_overflow"]), float(r["iou"]),
                float(r["body_max_deg"]), float(r["roof_max_deg"]), r["orientation_verdict"], r["decision"])
        else:
            e["summary"] = " || ".join("%s: %s" % (r["sprite"], r["decision_reason"]) for r in rs)
            e["metrics"] = " || ".join("%s: W %+.1f%% D %+.1f%% 中心 %.3f 越界 %.3f IoU %.3f 墙体 %.2f° 屋顶 %.2f° %s" % (
                r["sprite"], float(r["werr_pct"]), float(r["derr_pct"]), float(r["center_offset"]), float(r["max_overflow"]), float(r["iou"]),
                float(r["body_max_deg"]), float(r["roof_max_deg"]), r["orientation_verdict"]) for r in rs)
        entries.append(e)
    json.dump({"entries": entries}, open(OUT_JSON, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    n = len(list((OUT / "new").glob("*.png")))
    o = len(list((OUT / "old").glob("*.png")))
    print("entries", len(entries), "new png", n, "old png", o)
    for e in entries:
        print(" ", e["id"], e["decision"], "o0:", e.get("new0"), e.get("old0"), "o1:", e.get("new1"), e.get("old1"))


if __name__ == "__main__":
    main()
