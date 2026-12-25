# -*- coding: utf-8 -*-
"""Merge Task E economy pairs and Task G battle pairs into root R1162B_配对实验.csv."""
import csv, os

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")


def main():
    eco = list(csv.DictReader(open(os.path.join(OUT, "R1162B_配对实验.csv"), encoding="utf-8-sig")))
    bat = list(csv.DictReader(open(os.path.join(OUT, "R1162B_配对实验_战斗.csv"), encoding="utf-8-sig")))
    cols = ["experiment_kind", "source_table"]
    for r in eco + bat:
        for k in r:
            if k not in cols:
                cols.append(k)
    rows = []
    for r in eco:
        x = {"experiment_kind": "building_value_economy", "source_table": "R1162B_配对实验_建筑经济.csv"}
        x.update(r)
        rows.append(x)
    for r in bat:
        x = {"experiment_kind": r.get("experiment_kind", "battle"), "source_table": "R1162B_配对实验_战斗.csv"}
        x.update(r)
        rows.append(x)
    with open(os.path.join(OUT, "R1162B_配对实验_合并.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print("combined rows", len(rows), "cols", len(cols))


if __name__ == "__main__":
    main()
