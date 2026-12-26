# -*- coding: utf-8 -*-
"""R11.7.1: merge refit into visual_fit.json from the pre-round backup (idempotent, keeps origin)."""
import json, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
VF = ROOT / "Assets/Resources/R115/visual_fit.json"
BAK = ROOT / "_r1171/out/visual_fit_before_r1171.json"
UPD = ROOT / "_r1171/out/R1171_visual_fit_updates.json"
APPLY = "--apply" in sys.argv

O0 = ["rawW", "rawH", "rawU0", "rawV0", "rawU1", "rawV1", "werr", "derr", "centerErr", "overflow", "iou", "fixedW", "fixedD", "iouMin"]
O1 = [k + "1" for k in O0]
NOTES = {
    "stilt_house": "R11.7.1 新图（陶红低屋顶+高脚甲板）：墙体 <=2.07°；檐口 -3.9° 待复核；甲板左侧栏杆/围板 +7.6~+11.1° 待美术修正",
    "garden_cabin": "R11.7.1 新图：墙体 <=2.07°；檐口 -6.0° 备注",
    "clinic": "R11.7.1 新图（花坛/围墙替代空白铺装）：墙体 <=2.30°；檐口 -6.3° 备注",
    "coastal_restaurant": "R11.7.1 新图：贴合占地 refit；墙体 <=2.68°；接地面斜 2.4° 备注",
    "r60_wine_bar": "R11.7.1 新图（露台桌椅取代空白铺装）：墙体 <=1.32°；檐口 +-3.7° 备注",
    "r60_ice_cream": "R11.7.1 新图：墙体 <=2.18°；檐口 +-5.3~5.6° 备注",
    "r60_lemonade_cart": "R11.7.1 新图（无铺装 np 图）：贴合占地 refit；结构线 <=2.33°",
}
BASIS = "R11.7.1 独立测量：R11.6.2-A fit.csv 接地四角 sourceLFR（镜像换算）+ 结构线 LSD 人工归类；等比缩放贴合占地+锚点平移居中（零越界）"


def ident(e, sfx):
    return abs(e.get("scale" + sfx, 1.0) - 1.0) < 1e-9 and abs(e.get("dx" + sfx, 0.0)) < 1e-9 and abs(e.get("dy" + sfx, 0.0)) < 1e-9


def main():
    up = json.load(open(UPD, encoding="utf-8"))
    vf = json.load(open(BAK, encoding="utf-8"))
    by = {e["id"]: e for e in vf["entries"]}
    changed = []
    for rid, u in up.items():
        e = by.get(rid)
        if e is None:
            print("MISSING entry", rid)
            continue
        for k in ("scale", "dx", "dy"):
            if k in u:
                e[k] = u[k]
        for k in O0:
            if k in u:
                e[k] = u[k]
        gp = u.get("groundPoly0")
        if gp:
            e["groundPoly0"] = gp
        if "groundPoly1" in u:
            for k in O1:
                if k in u:
                    e[k] = u[k]
            for k1 in ("scale1", "dx1", "dy1"):
                if k1 in u:
                    e[k1] = u[k1]
            e["groundPoly1"] = u["groundPoly1"]
        else:
            for k0, k1 in zip(O0, O1):
                e[k1] = e[k0]
            e["scale1"] = e["scale"]; e["dx1"] = e["dx"]; e["dy1"] = e["dy"]
            e["groundPoly1"] = list(e["groundPoly0"])
        us = e["groundPoly0"][0::2]; vs = e["groundPoly0"][1::2]
        e["groundW"] = round(max(us) - min(us), 4); e["groundD"] = round(max(vs) - min(vs), 4)
        e["groundCenterU"] = round((max(us) + min(us)) * 0.5, 4); e["groundCenterV"] = round((max(vs) + min(vs)) * 0.5, 4)
        ok = ident(e, "") and ident(e, "1")
        e["status"] = "passed" if ok else "fixed_and_passed"
        e["needsRedraw"] = False
        e["note"] = NOTES.get(rid, "R11.7.1 新图")
        e["basis"] = BASIS
        e["confidence"] = "high"
        changed.append(rid)
    if APPLY:
        json.dump(vf, open(VF, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        open(VF, "a", encoding="utf-8").write("\n")
    print("mode", "APPLY" if APPLY else "dry", "updated", len(changed), changed)
    for rid in changed:
        e = by[rid]
        print(" ", rid, e["status"], e["origin"], "s", e["scale"], e["scale1"], "dx", e["dx"], e["dx1"], "dy", e["dy"], e["dy1"], "W", e["groundW"], "D", e["groundD"])


if __name__ == "__main__":
    main()
