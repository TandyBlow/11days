# -*- coding: utf-8 -*-
"""R8.1 Part 2: economy parameter sensitivity on the three R8 layout plans (order builder)."""
import itertools
import json
import multiprocessing as mp
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
import core as C  # noqa: E402
import econ_r8 as E  # noqa: E402
import pack  # noqa: E402

OUT = os.path.join(ROOT, "docs", "r81", "out")
STRATS = ("balanced", "commercial", "garden")
OLD_CFG = C.jload(os.path.join(C.REF, "r2_rec_config.old.json"))
_LAYOUTS = None


def make_overrides(cost_mult=1.0, price_mult=1.0, funds=600, goods=50, decor_mult=None):
    if decor_mult is None:
        decor_mult = cost_mult
    ov = {"rules": {"initial_funds": float(funds), "initial_goods": float(goods)},
          "buildings": {}, "crops": {}, "r61_price_mult": decor_mult}
    for b in OLD_CFG["buildings"]:
        cat = b["cat"]
        o = {}
        if cat != "road":
            mult = decor_mult if cat == "scenery" else cost_mult
            o["cost"] = int(round(b["cost"] * mult))
        if cat == "commerce":
            o["price"] = round(b["price"] * price_mult, 1)
        if o:
            ov["buildings"][b["id"]] = o
    return ov


def _layouts():
    global _LAYOUTS
    if _LAYOUTS is None:
        _LAYOUTS = {s: pack.pack(s) for s in STRATS}
    return _LAYOUTS


def run_combo(args):
    idx, cost_mult, price_mult, funds, goods, decor_mult = args
    t0 = time.time()
    ov = make_overrides(cost_mult, price_mult, funds, goods, decor_mult)
    data = C.load_data("old", overrides=ov)
    layouts = _layouts()
    out = {"idx": idx, "cost_mult": cost_mult, "price_mult": price_mult, "funds": funds, "goods": goods,
           "decor_mult": decor_mult, "towns": {}}
    grid = C.load_grid()[2]
    for s in STRATS:
        res = E.run_sim(s, policy="order", data=data, layout=layouts[s], min_cash=0.0)
        sm = E.summarize(res, s)
        sim = res["sim"]
        cov = C.coverage_of_state(sim, grid, data["by_id"])
        cat_counts = {}
        for b in sim.buildings:
            if b.bid == "fountain":
                continue
            cat = b.d["cat"]
            cat_counts[cat] = cat_counts.get(cat, 0) + 1
        out["towns"][s] = {
            "final_funds": round(sim.funds, 2), "final_stock": round(sim.stock, 2), "final_pop": sim.total_pop(),
            "n_place": sm["n_place"], "n_road": sm["n_road"], "n_decor": sm["n_decor"],
            "left_primary": sm["left_primary"], "left_decor": sm["left_decor"],
            "total_wait": sm["total_wait"], "max_wait": sm["max_wait"], "waits_gt15": sm["waits_gt15"],
            "coverage_pct": cov["coverage_pct"], "coverage_cells": cov["covered_land"],
            "coverage_by_cat": cov["by_cat"], "cat_counts": cat_counts,
            "summary": sm["summary"],
            "daily": sm["daily"],
            "complete": sm["left_primary"] == 0 and sm["left_decor"] == 0,
        }
    out["elapsed_s"] = round(time.time() - t0, 2)
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    quick = "--quick" in sys.argv
    costs = [1.00, 0.90, 0.80, 0.75, 0.69]
    prices = [1.00, 1.05, 1.10]
    funds_l = [600, 700, 800]
    goods_l = [50, 80, 120]
    combos = []
    for i, (cm, pm, f, g) in enumerate(itertools.product(costs, prices, funds_l, goods_l)):
        combos.append((i, cm, pm, f, g, None))
    # full grid uses decor_mult = cost_mult (mirrors R8); decor independence is tested separately
    # supplementary decor-only sweep at the R8 other-axes baseline and at each cost row
    if quick:
        combos = [c for c in combos if c[1] in (1.0, 0.8, 0.69) and c[2] == 1.1 and c[3] in (600, 800)]
    results = []
    workers = max(1, min(6, os.cpu_count() or 1))
    t0 = time.time()
    with mp.Pool(processes=workers) as pool:
        for k, r in enumerate(pool.imap_unordered(run_combo, combos, chunksize=1)):
            results.append(r)
            if (k + 1) % 15 == 0 or k + 1 == len(combos):
                print("done %d/%d  %.1fs" % (k + 1, len(combos), time.time() - t0), flush=True)
    results.sort(key=lambda r: r["idx"])
    out = {"grid": {"cost_mult": costs, "price_mult": prices, "initial_funds": funds_l, "initial_goods": goods_l},
           "decor_note": "grid keeps decor_mult = cost_mult; separate decor sweep in decor_sweep.json",
           "results": results}
    path = os.path.join(OUT, "sens_grid.json" if not quick else "sens_grid_quick.json")
    with open(path, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False)
    print("written", path, os.path.getsize(path), "B  elapsed %.1fs" % (time.time() - t0))


if __name__ == "__main__":
    main()
