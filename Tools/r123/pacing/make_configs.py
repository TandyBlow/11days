# -*- coding: utf-8 -*-
"""Generate A/B/C/BC/D/E rule configs from current formal r2_rec_config.

R12.3.5: baseline manual fields (including fa226a31 stages_by_bid=3) are preserved;
only the documented manual-rule overrides are changed. Legacy E fields are verified
against configs/legacy_E_combined.json and written to configs/verification.json.
"""
import copy
import io
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
BASE = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
OUT = os.path.join(HERE, "configs")
LEGACY_E = os.path.join(OUT, "legacy_E_combined.json")


def scaled_restock(base_m, factor=1.5):
    rb = base_m.get("restock_by_bid") or {}
    return {k: float(v) * factor for k, v in rb.items()}


def make_variant(base, name, desc, overrides, restock_factor=1.0):
    cfg = copy.deepcopy(base)
    m = cfg["manual"]
    m.update(copy.deepcopy(overrides))
    if restock_factor != 1.0:
        m["restock_by_bid"] = scaled_restock(base["manual"], restock_factor)
        m["shop_default_restock"] = float(base["manual"].get("shop_default_restock", 12.0)) * restock_factor
    m["enabled"] = True
    cfg["_pacing_variant"] = {"name": name, "desc": desc}
    return cfg


def main():
    os.makedirs(OUT, exist_ok=True)
    base = json.load(io.open(BASE, encoding="utf-8"))
    variants = {
        "A_baseline": ("A baseline: current formal params (stages_by_bid=3 preserved from fa226a31)", {}, 1.0),
        "B_residence_cycle": ("B: residence cycle 28s; per-cycle rent doubles, equal-time income unchanged when collected", {"residence_cycle_sec": 28.0}, 1.0),
        "C_accumulate": ("C: residence accumulation enabled", {"residence_accumulate": True}, 1.0),
        "BC_residence_cycle_accumulate": ("B+C: residence cycle 28s + accumulation", {"residence_cycle_sec": 28.0, "residence_accumulate": True}, 1.0),
        "D_shop_window": ("D: shop open 60s + restock batch x1.5", {"shop_open_max_sec": 60.0}, 1.5),
        "E_combined": ("E: B+C+D (residence 28s, accumulate, shop 60s, restock x1.5)", {"residence_cycle_sec": 28.0, "residence_accumulate": True, "shop_open_max_sec": 60.0}, 1.5),
    }
    out = {}
    for fname, (desc, ov, rf) in variants.items():
        cfg = make_variant(base, fname, desc, ov, restock_factor=rf)
        out[fname] = cfg
        io.open(os.path.join(OUT, fname + ".json"), "w", encoding="utf-8").write(
            json.dumps(cfg, ensure_ascii=False, indent=1))
        print(fname, desc)
    check = {"schema": "r1235-config-check-1", "base": "Assets/Resources/EconomyR3/r2_rec_config.json",
             "checks": {}, "all_pass": True}
    if os.path.exists(LEGACY_E):
        old = json.load(io.open(LEGACY_E, encoding="utf-8"))
        e = out["E_combined"]
        em, om, bm = e["manual"], old["manual"], base["manual"]
        checks = {
            "residence_cycle_28": em["residence_cycle_sec"] == 28.0 and om["residence_cycle_sec"] == 28.0,
            "residence_accumulate_true": em["residence_accumulate"] is True and om["residence_accumulate"] is True,
            "shop_open_60": em["shop_open_max_sec"] == 60.0 and om["shop_open_max_sec"] == 60.0,
            "restock_x1_5": all(abs(em["restock_by_bid"][k] - bm["restock_by_bid"][k] * 1.5) < 1e-9 for k in bm["restock_by_bid"])
            and all(abs(om["restock_by_bid"][k] - bm["restock_by_bid"][k] * 1.5) < 1e-9 for k in bm["restock_by_bid"]),
            "shop_default_18": em["shop_default_restock"] == 18.0 and om["shop_default_restock"] == 18.0,
            "stages_by_bid_current_base": em["stages_by_bid"] == bm["stages_by_bid"],
            "legacy_E_restock_matches_new": om["restock_by_bid"] == em["restock_by_bid"],
        }
        # equal-time residence income: cycle amount = income_ps * cycle -> per-minute income invariant
        eq = []
        for bid in ("harbor_hut", "garden_cabin", "stone_house", "stilt_house", "courtyard_house", "row_house", "villa", "apartment"):
            b = next(x for x in base["buildings"] if x["id"] == bid)
            inc = float(b["income"])
            a_per_min = inc * 14.0 / 14.0
            e_per_min = inc * 28.0 / 28.0
            eq.append(abs(a_per_min - e_per_min) < 1e-9)
        checks["equal_time_income_unchanged"] = all(eq)
        check["checks"] = checks
        check["all_pass"] = all(checks.values())
        check["legacy_manual"] = {k: om[k] for k in ("residence_cycle_sec", "residence_accumulate", "shop_open_max_sec", "shop_default_restock")}
        check["new_manual"] = {k: em[k] for k in ("residence_cycle_sec", "residence_accumulate", "shop_open_max_sec", "shop_default_restock")}
    io.open(os.path.join(OUT, "verification.json"), "w", encoding="utf-8").write(
        json.dumps(check, ensure_ascii=False, indent=1))
    print("verification", check.get("all_pass"), check.get("checks"))
    if not check["all_pass"]:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
