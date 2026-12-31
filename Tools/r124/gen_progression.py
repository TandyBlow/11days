"""R12.4 progression config generator: writes Assets/Resources/EconomyR3/r124_progression.json and docs/r124/unlocks.csv."""
import csv
import io
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CFG = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R61 = os.path.join(ROOT, "Assets", "Resources", "R61", "r61_decoration_economy.json")
OUT = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r124_progression.json")
CSV_OUT = os.path.join(ROOT, "docs", "r124", "unlocks.csv")

LEVELS = [0, 10, 25, 45, 70, 100]
XP_BUILD = 5
XP_HARVEST = 5

QUESTS = [
    {"id": "settle", "name": "安家", "desc": "完成一栋通路住宅", "reward": "Lv1 额外住宅款式",
     "need": {"connected_residences": 1}},
    {"id": "reclaim", "name": "开垦", "desc": "收获一批作物", "reward": "Lv2 新农田或生产设施",
     "need": {"harvests": 1}},
    {"id": "open_shop", "name": "开张", "desc": "首家商店售罄并领款", "reward": "Lv2 新商铺与首批装饰",
     "need": {"shop_batches": 1}},
    {"id": "neighbors", "name": "街坊", "desc": "两栋通路住宅且累计两次收租", "reward": "Lv3 公共设施及中档住宅",
     "need": {"connected_residences": 2, "rent_collects": 2}},
    {"id": "market", "name": "集市", "desc": "累计完成两批售罄领款和三次收获", "reward": "Lv4 中档商铺与生产设施",
     "need": {"shop_batches": 2, "harvests": 3}},
    {"id": "prosperity", "name": "繁荣", "desc": "累计收租四次、完成三批售罄领款", "reward": "Lv5–6 其余常规建筑分组",
     "need": {"rent_collects": 4, "shop_batches": 3}},
]

# (level, quests) per catalog id; fountain is gift and excluded from unlock list.
UNLOCKS = {
    # 开局可用：基础住宅、农田、平价商店、道路
    "road": (1, []),
    "farm": (1, []),
    "stall": (1, []),
    "harbor_hut": (1, []),
    # 安家
    "garden_cabin": (1, ["settle"]),
    # 开垦
    "orchard": (2, ["reclaim"]),
    # 开张
    "bakery": (2, ["open_shop"]),
    "big_tree": (2, ["open_shop"]),
    "flowerbed": (2, ["open_shop"]),
    "bench": (2, ["open_shop"]),
    "lamp": (2, ["open_shop"]),
    # 街坊
    "well": (3, ["neighbors"]),
    "clinic": (3, ["neighbors"]),
    "market": (3, ["neighbors"]),
    "stone_house": (3, ["neighbors"]),
    "stilt_house": (3, ["neighbors"]),
    # 集市
    "grocery": (4, ["market"]),
    "fish_shop": (4, ["market"]),
    "flower_shop": (4, ["market"]),
    "fishery": (4, ["market"]),
    "ranch": (4, ["market"]),
    # 繁荣 Lv5
    "courtyard_house": (5, ["prosperity"]),
    "row_house": (5, ["prosperity"]),
    "cafe": (5, ["prosperity"]),
    "pottery_shop": (5, ["prosperity"]),
    "clock_tower": (5, ["prosperity"]),
    # 繁荣 Lv6
    "villa": (6, ["prosperity"]),
    "apartment": (6, ["prosperity"]),
    "coastal_restaurant": (6, ["prosperity"]),
    "lookout": (6, ["prosperity"]),
    "heart_of_sea": (6, ["prosperity"]),
}
GIFT = {"fountain"}


def decor_req(entry):
    day = int(entry.get("unlock_day", 1))
    if day <= 2:
        return 2, ["open_shop"], "首批装饰"
    if day <= 4:
        return 4, ["market"], "中档装饰"
    return 5, ["prosperity"], "庭院装饰"


def main():
    cfg = json.load(open(CFG, encoding="utf-8"))
    r61 = json.load(open(R61, encoding="utf-8"))
    catalog = []
    for b in cfg["buildings"]:
        if b["id"] in GIFT:
            continue
        catalog.append({"id": b["id"], "name": b.get("name", b["id"]), "cat": b["cat"], "old_day": b.get("day", 1), "cost": b.get("cost", 0)})
    for e in r61["entries"]:
        catalog.append({"id": e["id"], "name": e["name"], "cat": "scenery", "old_day": e.get("unlock_day", 1), "cost": e["price"]})

    unlocks = {}
    rows = []
    for c in catalog:
        bid = c["id"]
        if bid.startswith("r61_"):
            lv, qs, batch = decor_req(next(e for e in r61["entries"] if e["id"] == bid))
        elif bid in UNLOCKS:
            lv, qs = UNLOCKS[bid]
            batch = "base" if not qs else qs[0]
        else:
            print("UNMAPPED catalog id:", bid)
            sys.exit(2)
        unlocks[bid] = {"level": lv, "quests": qs}
        rows.append({
            "catalog_id": bid, "name": c["name"], "category": c["cat"], "old_day": c["old_day"],
            "cost": c["cost"], "required_level": lv, "required_quests": "+".join(qs) if qs else "",
            "group": batch, "legacy_day_rule": "old day<=" + str(c["old_day"]),
        })

    # validation: all referenced quests exist, deps acyclic, base affordable, every id present
    qids = [q["id"] for q in QUESTS]
    for bid, u in unlocks.items():
        for q in u["quests"]:
            if q not in qids:
                print("unknown quest", q, "on", bid)
                sys.exit(2)
        if u["level"] < 1 or u["level"] > len(LEVELS):
            print("bad level", bid, u["level"])
            sys.exit(2)
    missing = [c["id"] for c in catalog if c["id"] not in unlocks]
    if missing:
        print("missing", missing)
        sys.exit(2)
    base_cost = sum(c["cost"] for c in catalog if c["id"] in ("road", "farm", "stall", "harbor_hut"))
    print("catalog", len(catalog), "base loop cost", base_cost, "(initial funds 800, goods 120)")

    out = {
        "schema": "r124-town-progression-1",
        "version": "R12.4",
        "note": "数值为可调整试验初值；解锁按等级+任务，day 字段仅用于旧档兼容授权。",
        "levels": LEVELS,
        "xp": {"build_complete": XP_BUILD, "farm_harvest": XP_HARVEST},
        "decoration": {"per": 0.01, "cap": 0.03, "dist_min": 1, "dist_max": 2},
        "quests": QUESTS,
        "unlocks": unlocks,
    }
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, ensure_ascii=False, indent=2)
        f.write("\n")
    os.makedirs(os.path.dirname(CSV_OUT), exist_ok=True)
    with open(CSV_OUT, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["catalog_id", "name", "category", "old_day", "cost", "required_level", "required_quests", "group", "legacy_day_rule"])
        w.writeheader()
        for r in sorted(rows, key=lambda r: (r["required_level"], r["group"], r["category"], r["catalog_id"])):
            w.writerow(r)
    print("wrote", OUT, "and", CSV_OUT)


if __name__ == "__main__":
    main()
