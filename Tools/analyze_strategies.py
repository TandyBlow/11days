"""按天汇总 AcceptanceAutoPlayer 的 CSV，输出每日经营状态。"""
import csv
import glob
import os
from collections import defaultdict

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOG_DIR = os.path.join(ROOT, "Acceptance_20261202", "logs")


def load(path):
    with open(path, newline="", encoding="utf-8") as f:
        return list(csv.DictReader(f))


def main():
    for path in sorted(glob.glob(os.path.join(LOG_DIR, "strategy_*.csv"))):
        name = os.path.splitext(os.path.basename(path))[0].replace("strategy_", "")
        rows = load(path)
        if not rows:
            print(name, "empty")
            continue
        by_day = defaultdict(list)
        for r in rows:
            by_day[int(r["day"])].append(r)
        day_durations = sorted({r.get("day_duration", "?") for r in rows})
        scales = sorted({r.get("time_scale", "?") for r in rows})
        action_counts = defaultdict(int)
        for r in rows:
            action_counts[r.get("action_type", "?")] += 1
        print(f"\n## {name}")
        print(f"day_duration={','.join(day_durations)} time_scale={','.join(scales)}")
        print("actions:", ", ".join(f"{k}={v}" for k, v in sorted(action_counts.items())))
        print("| day | ticks | max money | max goods | max pop | end houses/shops/farms/trees/roads | actions | build fails |")
        print("| ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: |")
        prev_interactions = 0
        for day in sorted(by_day):
            rs = by_day[day]
            normal = [r for r in rs if r["state"] == "Normal"] or rs
            last = normal[-1]
            max_money = max(int(r["money"]) for r in normal)
            max_goods = max(int(r["goods"]) for r in normal)
            max_pop = max(int(r["pop"]) for r in normal)
            interactions = int(last["interactions"]) - prev_interactions
            prev_interactions = int(last["interactions"])
            buildings = "/".join(last[k] for k in ("houses", "shops", "farms", "trees", "roads"))
            print(f"| {day} | {len(rs)} | {max_money} | {max_goods} | {max_pop} | {buildings} | {interactions} | {last['build_failures']} |")
        ending = next((r["note"] for r in rows if r["note"].startswith("ENDING:")), "none")
        print(f"ending: {ending}; real seconds: {rows[-1]['real_seconds']}")


if __name__ == "__main__":
    main()
