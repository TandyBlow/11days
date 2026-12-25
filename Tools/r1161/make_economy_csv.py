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
COLS = ["strategy", "day", "start_funds", "funds", "gross_income", "gross_res", "gross_shop", "spend", "refund",
        "net_cash", "pop", "cap", "stock", "prod", "sold", "waste", "unsold", "life", "life_short",
        "shortage_seconds", "shortage_events", "building_count", "area", "road_count", "decor_count",
        "available_types_count", "built_types_count", "new_types", "available_types", "actions", "failed_actions",
        "wait_can_buy", "wait_broke", "saving_ticks", "idle_ticks", "observing_ticks", "income_per_min",
        "sim_funds", "sim_gross", "sim_pop", "sim_buildings", "sim_actions"]
DECOR_KEYS = {"big_tree", "lamp", "flowerbed", "bench"}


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
        prev_funds = 800.0
        prev_types = set()
        for d in daily:
            day = d.get("day")
            sd = sim_daily.get(day, {})
            counts = d.get("counts") or {}
            avail = d.get("available_types") or []
            newt = [t for t in avail if t not in prev_types]
            prev_types = set(avail)
            road_n = counts.get("road", 0)
            decor_n = sum(v for k, v in counts.items() if k.startswith("r61_") or k in DECOR_KEYS)
            rows.append({
                "strategy": s, "day": day, "start_funds": num(prev_funds), "funds": num(d.get("funds")),
                "gross_income": num(d.get("gross_income")), "gross_res": num(d.get("gross_res")),
                "gross_shop": num(d.get("gross_shop")), "spend": num(d.get("spend")), "refund": num(d.get("refund")),
                "net_cash": num(d.get("net_cash")), "pop": d.get("pop"), "cap": d.get("cap"),
                "stock": num(d.get("stock")), "prod": num(d.get("prod")), "sold": num(d.get("sold")),
                "waste": num(d.get("waste")), "unsold": num(d.get("unsold")), "life": num(d.get("life")),
                "life_short": num(d.get("life_short")), "shortage_seconds": num(d.get("shortage_seconds")),
                "shortage_events": d.get("shortage_events"), "building_count": d.get("building_count"),
                "area": d.get("area"), "road_count": road_n, "decor_count": decor_n,
                "available_types_count": d.get("available_types_count"), "built_types_count": d.get("built_types_count"),
                "new_types": "|".join(newt), "available_types": "|".join(avail),
                "actions": d.get("actions"), "failed_actions": d.get("failed_actions"),
                "wait_can_buy": d.get("wait_can_buy"), "wait_broke": d.get("wait_broke"),
                "saving_ticks": d.get("saving_ticks"), "idle_ticks": d.get("idle_ticks"),
                "observing_ticks": d.get("observing_ticks"), "income_per_min": num(d.get("income_per_min")),
                "sim_funds": num(sd.get("funds")), "sim_gross": num(sd.get("gross")), "sim_pop": sd.get("pop", ""),
                "sim_buildings": sd.get("buildings", ""), "sim_actions": sd.get("actions", ""),
            })
            prev_funds = float(d.get("funds") or 0)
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
