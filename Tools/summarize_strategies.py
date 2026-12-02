import csv
import glob
import os

LOG_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                       "Acceptance_20261202", "logs")

for path in sorted(glob.glob(os.path.join(LOG_DIR, "strategy_*.csv"))):
    name = os.path.splitext(os.path.basename(path))[0]
    rows = []
    with open(path, newline="", encoding="utf-8") as f:
        for row in csv.DictReader(f):
            rows.append(row)
    if not rows:
        print(f"{name}: empty")
        continue
    last = rows[-1]
    ending = next((r["note"] for r in rows if r["note"].startswith("ENDING:")), "none")
    max_money = max(int(r["money"]) for r in rows)
    max_goods = max(int(r["goods"]) for r in rows)
    max_pop = max(int(r["pop"]) for r in rows)
    max_day = max(int(r["day"]) for r in rows)
    final = f"money={last['money']} goods={last['goods']} pop={last['pop']} houses={last['houses']} shops={last['shops']} farms={last['farms']} trees={last['trees']}"
    print(f"{name}: day={max_day} seconds={last['real_seconds']} max_money={max_money} max_goods={max_goods} max_pop={max_pop} final[{final}] suggestions={last['suggestions']}/{last['misleading']} ending={ending}")
