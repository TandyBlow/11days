# -*- coding: utf-8 -*-
"""Generate the four R12.2.2-B1 full9 plans (B_plan_01/02, C_plan_01/02) with x29..39 road coverage."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

PLAN_SPECS = [("B_plan_01", "planned", 6201), ("B_plan_02", "planned", 6202),
              ("C_plan_01", "highcov", 6201), ("C_plan_02", "highcov", 6202)]


def main():
    sys.path.insert(0, os.path.join(L.WT, "Tools", "r1222a"))
    import make_rescue_plans as A
    os.makedirs(L.PLANS, exist_ok=True)
    A.PLANS = L.PLANS
    out = []
    for name, style, seed in PLAN_SPECS:
        p, meta, recs, st = A.build(name, style, seed)
        obj = L.load_json(p)
        obj["meta"]["plan_name"] = name
        obj["meta"]["kind"] = "B balanced plan" if name.startswith("B") else "C high coverage plan"
        L.dump_json(p, obj)
        roads_x = sorted(set(r["x"] for r in recs if r["bid"] == "road"))
        out.append({"name": name, "style": style, "seed": seed, "sha256": L.sha256(p),
                    "bytes": os.path.getsize(p), "records": meta["records"],
                    "nonroad_records": meta["nonroad_records"], "road_blocks": meta["road_blocks"],
                    "roads_x_max": max(roads_x) if roads_x else None,
                    "covers_x29_39": all(x in roads_x for x in L.TARGET_ROAD_X),
                    "sim_final": meta["sim_final"], "funds_end": meta["funds_end"],
                    "income_total": meta["income_total"], "pop_end": meta["pop_end"],
                    "slots_done": meta["slots_done"], "slots_skipped": meta["slots_skipped"]})
        print(name, out[-1]["sha256"][:16], "records", meta["records"], "roads_x_max", out[-1]["roads_x_max"],
              "cov", meta["sim_final"]["coverage_total"], "pop", meta["pop_end"], "funds", meta["funds_end"])
    L.dump_json(os.path.join(L.DOCS, "plans_summary.json"), out)


if __name__ == "__main__":
    main()
