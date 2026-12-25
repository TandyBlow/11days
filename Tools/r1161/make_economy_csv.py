# -*- coding: utf-8 -*-
"""R11.6.1: real-UI economy runs -> R1161_economy_daily.csv (+ summary)."""
import csv
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(HERE, "out")
RUNS = os.path.join(ROOT, "_r1161", "runs")
STRATS = ("balanced", "residence", "commercial", "agriculture", "compact", "beautify")
COLS = ["strategy", "day", "funds", "gross_income", "gross_res", "gross_shop", "spend", "pop", "stock", "prod",
        "sold", "waste", "unsold", "life_short", "building_count", "actions", "shortage_events",
        "sim_funds", "sim_gross", "sim_pop", "sim_buildings", "sim_actions"]


def num(v, nd=2):
    try:
        return round(float(v), nd)
    except Exception:
        return ""


def main():
    meta = json.load(open(os.path.join(OUT, "plans", "plans_meta.json"), encoding="utf-8"))
    rows = []
    summary = []
    for s in STRATS:
        rp = os.path.join(RUNS, "econ_" + s, "town_report_management.json")
        if not os.path.exists(rp):
            print("MISSING", rp)
            continue
        r = json.load(open(rp, encoding="utf-8-sig"))
        daily = r.get("daily") or []
        sim_daily = {d["day"]: d for d in meta[s].get("sim_daily", [])}
        for d in daily:
            day = d.get("day")
            sd = sim_daily.get(day, {})
            rows.append({
                "strategy": s, "day": day, "funds": num(d.get("funds")),
                "gross_income": num(d.get("gross_income")), "gross_res": num(d.get("gross_res")),
                "gross_shop": num(d.get("gross_shop")), "spend": num(d.get("spend")), "pop": d.get("pop"),
                "stock": num(d.get("stock")), "prod": num(d.get("prod")), "sold": num(d.get("sold")),
                "waste": num(d.get("waste")), "unsold": num(d.get("unsold")),
                "life_short": num(d.get("life_short")), "building_count": d.get("building_count"),
                "actions": d.get("actions"), "shortage_events": d.get("shortage_events"),
                "sim_funds": sd.get("funds", ""), "sim_gross": sd.get("gross", ""), "sim_pop": sd.get("pop", ""),
                "sim_buildings": sd.get("buildings", ""), "sim_actions": sd.get("actions", ""),
            })
        eng = r.get("engine") or {}
        acts = r.get("action_log") or []
        fails = [a for a in acts if isinstance(a, dict) and not a.get("ok", True)]
        summary.append({"strategy": s, "final_day": eng.get("day"), "final_funds": eng.get("funds"),
                        "final_pop": eng.get("pop"), "final_buildings": eng.get("buildings"),
                        "actions_logged": len(acts), "actions_failed": len(fails),
                        "shortage_events": eng.get("shortage_events"), "waste_events": eng.get("waste_events"),
                        "softlock": json.dumps(r.get("softlock"), ensure_ascii=False)[:120],
                        "checks": len(r.get("checks") or []), "elapsed_s": r.get("elapsed_s")})
    path = os.path.join(OUT, "R1161_economy_daily.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLS)
        w.writeheader()
        w.writerows(rows)
    json.dump(summary, open(os.path.join(OUT, "economy_summary.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    for x in summary:
        print(x)
    print("daily rows", len(rows))


if __name__ == "__main__":
    main()
