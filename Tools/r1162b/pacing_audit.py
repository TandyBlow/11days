# -*- coding: utf-8 -*-
"""R11.6.2-B Task F: per-day pacing table from collected nine-day runs."""
import csv, json, os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")


def main():
    daily = list(csv.DictReader(open(os.path.join(OUT, "R1162B_九日经营逐日数据.csv"), encoding="utf-8-sig")))
    summary = {r["strategy"]: r for r in csv.DictReader(open(os.path.join(OUT, "R1162B_策略汇总.csv"), encoding="utf-8-sig"))}
    rows = []
    for r in daily:
        s = r["strategy"]
        d = int(r["day"])
        counts = json.loads(r.get("counts_json") or "{}")
        new_u = [x for x in (r.get("new_unlocks") or "").split("|") if x]
        bought = {}
        for kv in (r.get("bought_this_day") or "").split("|"):
            if ":" in kv:
                k, v = kv.rsplit(":", 1)
                try:
                    bought[k] = int(v)
                except Exception:
                    pass
        used_new = [b for b in new_u if bought.get(b, 0) > 0]
        wait_broke = float(r.get("wait_broke_ticks") or 0)
        real_day_s = 120.0 / 3.0
        rows.append({
            "family": r["family"], "strategy": s, "day": d,
            "management_real_s_at_3x": round(real_day_s, 1),
            "actions": r.get("actions"), "failed_actions": r.get("failed_actions"),
            "built_this_day": sum(bought.values()),
            "built_this_day_json": json.dumps(bought, ensure_ascii=False),
            "new_unlocks": "|".join(new_u), "new_unlocks_count": len(new_u),
            "new_unlocks_used_same_day": "|".join(used_new),
            "new_unlocks_used_delay_days": ";".join(
                "%s:+%s" % (u["bid"], u["delay_days"]) for u in json.loads(summary.get(s, {}).get("unlock_delays_json") or "[]") if u["bid"] in new_u) or "",
            "funds_start": round(float(r["funds"]) - float(r["cash_change"]), 2) if r.get("cash_change") not in ("", None) else "",
            "funds_end": r.get("funds"), "income": r.get("gross_income"), "spend": r.get("spend"),
            "net_cash": r.get("net_cash"),
            "money_short_flag": 1 if float(r.get("funds") or 0) < 100 else 0,
            "wait_broke_ticks": wait_broke, "wait_broke_real_s_at_3x": round(wait_broke / 3.0, 1),
            "wait_broke_share_of_day": round(wait_broke / 120.0, 3),
            "wait_can_buy_ticks_artifact": r.get("wait_can_buy_ticks"),
            "idle_ticks": r.get("idle_ticks"), "saving_ticks": r.get("saving_ticks"),
            "observing_ticks": r.get("observing_ticks"), "cooldown_ticks": r.get("cooldown_ticks"),
            "pop_end": r.get("pop"), "building_count": r.get("building_count"), "area": r.get("area"),
            "shortage_seconds": r.get("shortage_seconds"), "life_short": r.get("life_short"),
            "waste": r.get("waste"), "waste_rate": r.get("waste_rate"),
        })
    with open(os.path.join(OUT, "R1162B_经营节奏.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        for r in rows:
            w.writerow(r)
    # compact aggregate per strategy
    agg = {}
    for r in rows:
        if r["family"] != "new_calibrated":
            continue
        s = r["strategy"]
        a = agg.setdefault(s, {"days": 0, "actions": 0, "built": 0, "wait_broke_ticks": 0.0, "money_short_days": 0,
                               "new_unlocks": 0, "new_unlocks_used": 0, "failed_actions": 0, "idle": 0, "saving": 0, "observe": 0})
        a["days"] += 1
        a["actions"] += int(r["actions"] or 0)
        a["built"] += int(r["built_this_day"] or 0)
        a["wait_broke_ticks"] += float(r["wait_broke_ticks"] or 0)
        a["money_short_days"] += int(r["money_short_flag"] or 0)
        a["new_unlocks"] += int(r["new_unlocks_count"] or 0)
        a["new_unlocks_used"] += len([x for x in (r["new_unlocks_used_same_day"] or "").split("|") if x])
        a["failed_actions"] += int(r["failed_actions"] or 0)
        a["idle"] += int(r["idle_ticks"] or 0)
        a["saving"] += int(r["saving_ticks"] or 0)
        a["observe"] += int(r["observing_ticks"] or 0)
    for s, a in agg.items():
        a["wait_broke_real_s"] = round(a["wait_broke_ticks"] / 3.0, 1)
        a["wait_share"] = round(a["wait_broke_ticks"] / (120.0 * a["days"]), 3)
    json.dump(agg, open(os.path.join(OUT, "pacing_agg.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("pacing rows", len(rows))
    for s, a in agg.items():
        print(" ", s, "actions", a["actions"], "built", a["built"], "wait_broke_real_s", a["wait_broke_real_s"], "share", a["wait_share"],
              "money_short_days", a["money_short_days"], "unlock", a["new_unlocks"], "used_same_day", a["new_unlocks_used"])


if __name__ == "__main__":
    main()
