# -*- coding: utf-8 -*-
"""Steady-state + cost analysis of a full layout under a parameter override set."""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import econ_r8 as E  # noqa: E402
import explore as X  # noqa: E402
import pack  # noqa: E402
from sim_core import load_data, make_sim, coverage  # noqa: E402

CATS = ("residence", "commerce", "production", "public", "scenery")


def layout_cost(t, data):
    by = data["by_id"]
    cats = {}
    for bid, x, y, rot in t.buildings:
        d = by[bid]
        e = cats.setdefault(d["cat"], {"n": 0, "cells": 0, "cost": 0.0})
        e["n"] += 1
        e["cells"] += d["w"] * d["h"]
        e["cost"] += d["cost"]
    rcells = 4 * len(t.roads)
    cats["road"] = {"n": len(t.roads), "cells": rcells, "cost": 4.0 * len(t.roads) * float(by["road"]["cost"]) / 4.0}
    # road building cost is per 2x2 tile: by_id["road"]["cost"] is per tile
    cats["road"]["cost"] = float(by["road"]["cost"]) * len(t.roads)
    cats["road"]["cells"] = rcells
    return cats


def steady(t, data, day_ticks=None):
    rules = data["rules"]
    day_ticks = day_ticks or int(rules["day_seconds"])
    sim = make_sim(data)
    for bid, x, y, rot in t.buildings:
        b = sim.place(bid, x, y, free=True)
        if b is None:
            print("  !! steady place fail", bid, x, y)
    for mx, my in t.roads:
        b = sim.place("road", 2 * mx, 2 * my, free=True)
        if b is None:
            print("  !! steady road fail", mx, my)
    sim.dirty = True
    sim._recompute()
    inacc = [b.bid for b in sim.buildings if b.state == 1 and b.d["cat"] in ("residence", "commerce") and not b.accessible]
    res = sim.active_res
    com = sim.active_shop
    prod = sim.active_prod
    pop = sum(b.b["pop"] for b in res)
    dem = sum(b.b["demand_ps"] for b in res) * 60
    life = sum(b.b["life_ps"] for b in res) * 60
    goods = sum(b.b["goods_ps"] for b in res) * 60
    shopcap = sum(b.b["sales_ps"] * b.b["night_mult"] * 60 for b in com)
    prate = sum(b.b["yield"] / b.b["cycle"] * 60 for b in prod)
    sim.stock = sim.cap
    sim.day_stats["start_stock"] = sim.stock
    for _ in range(day_ticks):
        sim._tick(None)
    ds = sim.daily[-1]
    return {
        "pop": pop, "demand_pm": dem, "life_pm": life, "goods_pm": goods, "shopcap_pm": shopcap,
        "prod_pm": prate, "cap": sim.cap,
        "income_res_day": ds["gross_res"], "income_shop_day": ds["gross_shop"],
        "sold_pm": ds["sold"] * 60.0 / day_ticks, "unsold_pm": ds["unsold"] * 60.0 / day_ticks,
        "prod_day": ds["prod"], "waste_day": ds["waste"], "life_short_day": ds["life_short"],
        "n_acc_fail": len(inacc), "acc_fail": inacc[:8],
        "total_day": ds["gross_res"] + ds["gross_shop"],
    }


def report(strategy, overrides=None, verbose=True):
    data = load_data(overrides=overrides)
    t = pack.pack(strategy, overrides=overrides)
    cost = layout_cost(t, data)
    st = steady(t, data)
    rules = data["rules"]
    day_s = int(rules["day_seconds"])
    if verbose:
        print("=== %s  used=%d  total_cells=%d  cov=%.1f%%" % (
            strategy, sum(v["cells"] for k, v in cost.items() if k != "road"),
            sum(v["cells"] for v in cost.values()),
            100.0 * sum(v["cells"] for v in cost.values()) / 5052.0))
        tot_cost = 0.0
        for c in CATS + ("road",):
            v = cost.get(c, {"n": 0, "cells": 0, "cost": 0.0})
            tot_cost += v["cost"]
            print("  %-10s n=%3d cells=%4d cost=%8.0f" % (c, v["n"], v["cells"], v["cost"]))
        print("  total cost %.0f" % tot_cost)
        inc = st["total_day"] / day_s  # per sec
        print("  pop=%d demand=%.1f/m life=%.1f/m goods=%.1f/m prod=%.1f/m shopcap=%.1f/m" % (
            st["pop"], st["demand_pm"], st["life_pm"], st["goods_pm"], st["prod_pm"], st["shopcap_pm"]))
        print("  sold=%.1f/m unsold=%.1f/m res_inc=%.0f/d shop_inc=%.0f/d total=%d/d payback=%.2f min cap=%d" % (
            st["sold_pm"], st["unsold_pm"], st["income_res_day"], st["income_shop_day"],
            st["total_day"], tot_cost / inc / 60.0 if inc > 0 else 0, st["cap"]))
        print("  waste=%d life_short=%d acc_fail=%d %s" % (
            st["waste_day"], st["life_short_day"], st["n_acc_fail"], st["acc_fail"]))
    return cost, st


if __name__ == "__main__":
    for s in ("balanced", "commercial", "garden"):
        report(s)
