# -*- coding: utf-8 -*-
"""R11.6.2-B: export ten strategy plans (day_end_battle stop, archived day-start saves)."""
import json, math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
import planner as P  # noqa: E402
import econ_r8 as E  # noqa: E402
from sim_core import load_data  # noqa: E402
from layout import FX, FY, FW, FH  # noqa: E402

OUT = os.path.join(HERE, "out", "plans")
PAN = {"cx": 50.0, "cy": 65.0, "ortho": 12.0}
COAST_BIDS = {"harbor_hut", "stilt_house", "coastal_restaurant"}
SAVE_REMAINING = 0.5
ORDER = ["balanced_c", "residence_c", "commercial_c", "agriculture_c", "compact_c", "beautify_c",
         "defense", "organic", "expansion", "mixed_city"]


def densest(pts, radius):
    best = None
    for cx, cy in pts:
        near = [(x, y) for x, y in pts if math.hypot(x - cx, y - cy) <= radius]
        key = (len(near), -sum(math.hypot(x - cx, y - cy) for x, y in near))
        if best is None or key > best[0]:
            best = (key, (sum(x for x, _ in near) / len(near), sum(y for _, y in near) / len(near)))
    return best[1] if best else None


def closeups(layout, data):
    by_id = data["by_id"]
    groups = {"residence": [], "commerce": [], "production": [], "coast": []}
    for bid, x, y, rot in layout.buildings:
        d = by_id[bid]
        c = (x + d["w"] / 2.0, y + d["h"] / 2.0)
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
    for s in ORDER:
        res = P.run(s, data=data)
        sm = E.summarize(res, s)
        sim = res["sim"]
        by_day = {}
        for day, at, it in res["schedule"]:
            by_day.setdefault(day, []).append(at)
        min_at = {d: min(v) for d, v in by_day.items()}
        cu = closeups(res["layout"], data)
        shots = []
        for d in (1, 3, 5, 7):
            base = min_at.get(d, 40.0)
            shots.append({"day": d, "file": "%s_d%d_panorama.png" % (s, d), "at_remaining": round(base - 1.0, 2),
                          **PAN, "label": "day%d panorama" % d})
        last = min_at.get(9, 20.0)
        day9 = [("panorama", PAN, last - 0.6)]
        for name, key in (("residential", "residence"), ("commercial", "commerce"), ("fountain", "fountain"),
                          ("farmland", "production"), ("coast", "coast")):
            cx, cy, ortho = cu[key]
            day9.append((name, {"cx": round(cx, 2), "cy": round(cy, 2), "ortho": ortho}, None))
        for k, (name, cam, fixed) in enumerate(day9, 1):
            at = round(fixed if fixed is not None else last - 0.6 - 0.3 * k, 2)
            shots.append({"day": 9, "file": "%s_d9_%s.png" % (s, name), "at_remaining": max(at, 0.1), **cam,
                          "label": "day9 " + name})
        archive = [3, 6, 9] if s == "organic" else [9]
        stop = {"type": "day_end_battle", "day": 9, "save_remaining": SAVE_REMAINING, "archive_days": archive}
        plan = E.export_plan(res, s, shots=shots, stop=stop)
        path = os.path.join(OUT, "plan_%s.json" % s)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(plan, f, ensure_ascii=False, indent=1)
        cnt = {}
        for b in sim.buildings:
            if b.bid in ("fountain", "road"):
                continue
            cnt[b.bid] = cnt.get(b.bid, 0) + 1
        meta[s] = {
            "summary": {k2: sm[k2] for k2 in ("final_funds", "final_pop", "n_place", "n_road", "n_decor",
                                              "actions_items", "left_primary", "left_decor", "total_wait",
                                              "max_wait", "waits_gt15")},
            "flow": {k2: sim.flow.get(k2) for k2 in list(sim.flow.keys())[:40]} if isinstance(sim.flow, dict) else {},
            "min_at": min_at, "shots": shots, "stop": stop, "archive_days": archive,
            "actions_per_day": {str(d): len(v) for d, v in sorted(by_day.items())},
            "built": dict(sorted(cnt.items())),
            "layout_stats": res["layout"].stats(),
            "pack_counts": {it["bid"]: 1 for it in res["items"] if it["kind"] == "place"},
            "sim_daily": sm["daily"],
        }
        print("==", s, "plan", os.path.getsize(path), "B fin", round(sm["final_funds"], 2), "pop", sm["final_pop"],
              "place", sm["n_place"], "road", sm["n_road"], "decor", sm["n_decor"],
              "left", sm["left_primary"], sm["left_decor"], "types", len(cnt))
    with open(os.path.join(OUT, "plans_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
