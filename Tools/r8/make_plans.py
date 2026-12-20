# -*- coding: utf-8 -*-
"""R8: export real-UI 9-day plans (r7_town) with panorama + Day-9 close-up shots."""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import econ_r8 as E  # noqa: E402
from sim_core import load_data  # noqa: E402
from layout import FX, FY, FW, FH  # noqa: E402

OUT = os.path.join(os.path.dirname(os.path.dirname(HERE)), "docs", "r8", "plans")
STRATS = ("balanced", "commercial", "garden")
PAN = {"cx": 50.0, "cy": 65.0, "ortho": 12.0}
COAST_BIDS = {"harbor_hut", "stilt_house", "coastal_restaurant"}
SAVE_REMAINING = 0.5
# Cash buffer above cost before each purchase; protects real runs from ~1 gold tick drift.
MIN_CASH = {"balanced": 0.0, "commercial": 6.0, "garden": 6.0}


def bcenter(bid, x, y, d):
    w, h = d["w"], d["h"]
    return (x + w / 2.0, y + h / 2.0)


def densest(pts, radius):
    if not pts:
        return None
    best = None
    for cx, cy in pts:
        near = [(x, y) for x, y in pts if math.hypot(x - cx, y - cy) <= radius]
        key = (len(near), -sum(math.hypot(x - cx, y - cy) for x, y in near))
        if best is None or key > best[0]:
            best = (key, (sum(x for x, _ in near) / len(near), sum(y for _, y in near) / len(near)))
    return best[1]


def closeups(layout, data):
    by_id = data["by_id"]
    groups = {"residence": [], "commerce": [], "production": [], "coast": []}
    for bid, x, y, rot in layout.buildings:
        d = by_id[bid]
        c = bcenter(bid, x, y, d)
        if d["cat"] in groups:
            groups[d["cat"]].append(c)
        if bid in COAST_BIDS:
            groups["coast"].append(c)
    out = {"fountain": (FX + FW / 2.0, FY + FH / 2.0, 3.2)}
    for k, rad, ortho in (("residence", 16.0, 3.8), ("commerce", 16.0, 3.8), ("production", 20.0, 4.0), ("coast", 16.0, 4.0)):
        c = densest(groups[k], rad)
        out[k] = (c[0], c[1], ortho) if c else (50.0, 65.0, ortho)
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    data = load_data()
    meta = {}
    for s in STRATS:
        res = E.run_sim(s, policy="order", data=data, min_cash=MIN_CASH[s])
        sm = E.summarize(res, s)
        if sm["left_primary"] or sm["left_decor"]:
            raise RuntimeError("%s incomplete: left %d/%d" % (s, sm["left_primary"], sm["left_decor"]))
        by_day = {}
        for day, at, it in res["schedule"]:
            by_day.setdefault(day, []).append(at)
        min_at = {d: min(v) for d, v in by_day.items()}
        cu = closeups(res["layout"], data)
        shots = []
        for d in (1, 3, 6):
            at = round(min_at[d] - 1.0, 2)
            shots.append({"day": d, "file": "%s_d%d_panorama.png" % (s, d), "at_remaining": at, **PAN,
                          "label": "day%d panorama" % d})
        last = min_at[9]
        day9 = [("panorama", PAN, last - 0.6)]
        for name, key in (("residential", "residence"), ("commercial", "commerce"), ("fountain", "fountain"),
                          ("farmland", "production"), ("coast", "coast")):
            cx, cy, ortho = cu[key]
            day9.append((name, {"cx": round(cx, 2), "cy": round(cy, 2), "ortho": ortho}, None))
        k = 0
        for name, cam, fixed in day9:
            k += 1
            at = round(fixed if fixed is not None else last - 0.6 - 0.3 * k, 2)
            shots.append({"day": 9, "file": "%s_d9_%s.png" % (s, name), "at_remaining": at, **cam,
                          "label": "day9 " + name})
        for sh in shots:
            if sh["day"] == 9 and sh["at_remaining"] <= SAVE_REMAINING + 1.0:
                raise RuntimeError("day9 shot too late: %s" % sh)
        stop = {"type": "day_end", "day": 9, "save_remaining": SAVE_REMAINING}
        plan = E.export_plan(res, s, shots=shots, stop=stop)
        path = os.path.join(OUT, "plan_%s.json" % s)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(plan, f, ensure_ascii=False, indent=1)
        meta[s] = {"summary": {k2: sm[k2] for k2 in ("final_funds", "final_pop", "n_place", "n_road", "n_decor",
                                                      "actions_items", "left_primary", "left_decor", "total_wait",
                                                      "max_wait", "waits_gt15")},
                   "min_at": min_at, "shots": shots, "stop": stop,
                   "actions_per_day": {str(d): len(v) for d, v in by_day.items()}}
        meta[s]["min_cash"] = MIN_CASH[s]
        print("==", s, "min_cash", MIN_CASH[s], "shots", len(shots), "plan", os.path.getsize(path), "B",
              "fin", round(sm["final_funds"], 2), "left", sm["left_primary"], sm["left_decor"])
        for sh in shots:
            print("   ", sh["file"], "day", sh["day"], "at", sh["at_remaining"], "cam", sh["cx"], sh["cy"], sh["ortho"])
    with open(os.path.join(OUT, "plans_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
