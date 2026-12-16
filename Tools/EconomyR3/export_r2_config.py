"""Export the complete r2_rec config from the reference econlab package to versioned JSON."""
import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

from econlab import data, versions  # noqa: E402

OUT = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")

NUM_OPT = [
    "pop", "income", "price", "sales", "dist", "cycle", "out", "first_cycle",
    "scenery_value", "scenery_radius", "radius",
    "coast_income", "coast_goods", "shortage_penalty", "coast_pop",
    "scenery_type_bonus", "scenery_type_cap", "scenery_type_range",
    "row_adj_bonus", "row_adj_cap", "villa_scenery_bonus", "villa_scenery_cap",
    "apt_bonus_pop", "apt_range", "bakery_range", "bakery_refund_per",
    "fish_range", "fish_price_bonus", "flower_range", "flower_income_bonus",
    "cafe_scenery_bonus", "cafe_scenery_cap", "pottery_bonus", "pottery_cap",
    "pottery_range", "rest_coast_price", "rest_scenery_min", "rest_sales_bonus",
    "well_bonus", "clinic_life_discount", "market_demand_bonus", "clock_bonus",
    "lookout_dist_bonus", "adj_res_income", "adj_shop_price", "bench_demand_bonus",
    "lamp_night_sales", "cap_bonus", "island_income_bonus", "ranch_bonus",
    "ranch_cap", "ranch_range", "limit",
]
BOOL_OPT = ["ng_only", "gift", "no_life", "shallow_ok", "fast_build",
            "move_no_downtime", "restock_no_wait"]


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        h.update(f.read())
    return h.hexdigest()


def norm_building(b):
    out = {
        "id": b["id"], "name": b["name"], "cat": b["cat"], "day": int(b["day"]),
        "w": int(b["w"]), "h": int(b["h"]), "cost": b["cost"],
        "cost_ng": b["cost_ng"], "true_eligible": bool(b["true_eligible"]),
        "defense_range": int(b.get("defense_range", 0)),
        "crop": b.get("crop", ""),
        "adj_shop_types": list(b.get("adj_shop_types", ())),
    }
    for k in NUM_OPT:
        out[k] = b.get(k, 0.0 if k not in ("limit", "pop") else 0)
    for k in BOOL_OPT:
        out[k] = bool(b.get(k, False))
    t = b.get("tower", {})
    out["tower_dur"] = t.get("dur", 0)
    out["tower_dmg"] = t.get("dmg", 0)
    out["tower_interval"] = t.get("interval", 0.0)
    out["tower_range"] = t.get("range", 0)
    out["tower_text"] = t.get("text", "")
    return out


def main():
    overrides = versions.get_overrides("r2_rec")
    d = data.make_data(overrides)
    rules = d["rules"]
    cfg = {
        "schema": "economy-r3-config-1",
        "version": "r2_rec",
        "versionLabel": versions.VERSIONS["r2_rec"]["label"],
        "source": {
            "package": "R2_20261215_2315",
            "labCommit": "fd83a3f3e283acef4234ba8b5e228bc7418f6dd7",
            "dataPySha256": sha256(os.path.join(HERE, "econlab", "data.py")),
            "versionsPySha256": sha256(os.path.join(HERE, "econlab", "versions.py")),
            "enginePySha256": sha256(os.path.join(HERE, "econlab", "engine.py")),
        },
        "rules": dict(rules),
        "crops": [{"id": k, **v} for k, v in d["crops"].items()],
        "buildings": [norm_building(b) for b in d["buildings"]],
    }
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        json.dump(cfg, f, ensure_ascii=False, indent=1)
        f.write("\n")
    print("wrote", os.path.relpath(OUT, ROOT), os.path.getsize(OUT), "bytes")
    print("buildings", len(cfg["buildings"]), "crops", len(cfg["crops"]),
          "rules", len(cfg["rules"]))
    for b in cfg["buildings"]:
        print(f'{b["id"]:20s} {b["name"]:6s} {b["cat"]:10s} day{b["day"]} {b["w"]}x{b["h"]} '
              f'cost {b["cost"]} ng {b["cost_ng"]} true {b["true_eligible"]}')


if __name__ == "__main__":
    main()
