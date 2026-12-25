# -*- coding: utf-8 -*-
"""Unified DayN_start / before_settlement / after_settlement rows and cumulative asset table."""
import csv, json, os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")


def main():
    daily = list(csv.DictReader(open(os.path.join(OUT, "R1162B_九日经营逐日数据.csv"), encoding="utf-8-sig")))
    summ = {(r["family"], r["strategy"]): r for r in csv.DictReader(open(os.path.join(OUT, "R1162B_策略汇总.csv"), encoding="utf-8-sig"))}
    rows = []
    prev = {}
    for r in daily:
        fam, s, d = r["family"], r["strategy"], int(r["day"])
        sf = prev.get((fam, s), 800.0)
        gross = float(r["gross_income"] or 0)
        spend = float(r["spend"] or 0)
        refund = float(r["refund"] or 0)
        end = float(r["funds"] or 0)
        before = sf + gross + refund - spend
        sbt = json.loads(r.get("spend_by_type_json") or "{}")
        road = float(sbt.get("road", 0) or 0)
        base = dict(family=fam, strategy=s, day=d, gross_income=round(gross, 2), spend=round(spend, 2),
                    refund=round(refund, 2), build_and_move_spend=round(spend - road, 2), road_spend=round(road, 2),
                    move_demolish_spend=0.0, net_cash_change=round(end - sf, 2), row_net_cash=r.get("net_cash"))
        for tp, f in (("Day%d_start" % d, sf), ("Day%d_before_settlement" % d, before), ("Day%d_after_settlement" % d, end)):
            x = dict(base)
            x["timepoint"] = tp
            x["funds"] = round(f, 2)
            rows.append(x)
        prev[(fam, s)] = end
    with open(os.path.join(OUT, "R1162B_九日经营时间点.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        for x in rows:
            w.writerow(x)
    groups = {}
    for r in daily:
        groups.setdefault((r["family"], r["strategy"]), []).append(r)
    rec = list(csv.DictReader(open(os.path.join(OUT, "R1162B_资金对账.csv"), encoding="utf-8-sig")))
    dmax = {(x["family"], x["strategy"]): x["diff"] for x in rec if x["day"] == "CUM9"}
    cum = []
    for (fam, s), rs in groups.items():
        rs = sorted(rs, key=lambda x: int(x["day"]))
        sm = summ.get((fam, s)) or {}
        gross = sum(float(x["gross_income"]) for x in rs)
        spend = sum(float(x["spend"]) for x in rs)
        refund = sum(float(x["refund"]) for x in rs)
        road = sum(float(json.loads(x.get("spend_by_type_json") or "{}").get("road", 0) or 0) for x in rs)
        cum.append(dict(family=fam, strategy=s, days=len(rs), start_funds=800.0,
                        cumulative_net_cash_change=round(float(rs[-1]["funds"]) - 800.0, 2),
                        cumulative_gross_income=round(gross, 2),
                        cumulative_res_income=round(sum(float(x["gross_res"]) for x in rs), 2),
                        cumulative_shop_income=round(sum(float(x["gross_shop"]) for x in rs), 2),
                        cumulative_spend=round(spend, 2), cumulative_road_spend=round(road, 2),
                        cumulative_build_move_spend=round(spend - road, 2), cumulative_refund=round(refund, 2),
                        cumulative_construction_input_net=round(spend - refund, 2),
                        end_disposable_funds=round(float(rs[-1]["funds"]), 2),
                        construction_asset_value_paid_standing=sm.get("paid_asset_value"),
                        max_abs_conservation_diff=dmax.get((fam, s))))
    with open(os.path.join(OUT, "R1162B_九日累计与资产.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(cum[0].keys()))
        w.writeheader()
        for x in cum:
            w.writerow(x)
    print("timepoint rows", len(rows), "cum", len(cum))


if __name__ == "__main__":
    main()
