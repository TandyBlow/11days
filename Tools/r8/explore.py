# -*- coding: utf-8 -*-
"""R8 economy parameter exploration helpers."""
import copy
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import econ_r8 as E  # noqa: E402
import pack  # noqa: E402
from sim_core import load_data, CFG_PATH  # noqa: E402

BASE_CFG = json.load(open(CFG_PATH, encoding="utf-8-sig"))
_LAYOUTS = {}


def layout_of(strategy):
    if strategy not in _LAYOUTS:
        _LAYOUTS[strategy] = pack.pack(strategy)
    return _LAYOUTS[strategy]


def make_overrides(cost_mult=1.0, res_mult=1.0, price_mult=1.0, sales_mult=1.0, prod_mult=1.0,
                   initial_funds=None, initial_goods=None, day_seconds=None, build_time=None,
                   b_over=None, rules_over=None, r61_mult=None, crop_mult=None, skip_cats=()):
    ov = {"rules": {}, "buildings": {}, "crops": {}}
    for b in BASE_CFG["buildings"]:
        cat = b["cat"]
        if cat in skip_cats:
            continue
        o = {}
        if cat != "road":
            o["cost"] = int(round(b["cost"] * cost_mult))
        if cat == "residence":
            o["income"] = round(b["income"] * res_mult, 2)
        if cat == "commerce":
            o["price"] = round(b["price"] * price_mult, 2)
            o["sales"] = round(b["sales"] * sales_mult, 2)
        if cat == "production" and b["id"] != "farm":
            o["out"] = round(b["out"] * prod_mult, 2)
        if o:
            ov["buildings"][b["id"]] = o
    if crop_mult is not None:
        for c in BASE_CFG["crops"]:
            ov["crops"][c["id"]] = {"yield": round(c["yield"] * crop_mult, 3)}
    elif prod_mult != 1.0:
        for c in BASE_CFG["crops"]:
            ov["crops"][c["id"]] = {"yield": round(c["yield"] * prod_mult, 3)}
    if r61_mult is None:
        r61_mult = cost_mult
    ov["r61_price_mult"] = r61_mult
    r = ov["rules"]
    if initial_funds is not None:
        r["initial_funds"] = initial_funds
    if initial_goods is not None:
        r["initial_goods"] = initial_goods
    if day_seconds is not None:
        r["day_seconds"] = day_seconds
    if build_time is not None:
        r["build_time"] = build_time
    if rules_over:
        r.update(rules_over)
    if b_over:
        for bid, o in b_over.items():
            cur = ov["buildings"].get(bid, {})
            cur.update(o)
            ov["buildings"][bid] = cur
    return ov


def run3(overrides, policy="engine", **kw):
    data = load_data(overrides=overrides)
    out = {}
    for s in ("balanced", "commercial", "garden"):
        t = layout_of(s)
        res = E.run_sim(s, policy=policy, layout=t, data=data, **kw)
        sm = E.summarize(res, s)
        out[s] = (sm, res)
    return out


def brief(sm):
    return ("fin=%7.1f pop=%4d done=%3d road=%2d left=%3d/%2d spend=%6d inc=%6d wait=%4.0f maxw=%4.0f gt15=%2d "
            "waste=%4.0f unsold=%4.0f short=%3d" % (
                sm["final_funds"], sm["final_pop"], sm["n_place"], sm["n_road"], sm["left_primary"],
                sm["left_decor"], sm["summary"]["total_spend"], sm["summary"]["total_income"],
                sm["total_wait"], sm["max_wait"], sm["waits_gt15"],
                sm["summary"]["total_waste"], sm["summary"]["total_unsold"], sm["summary"]["shortage_events"]))


if __name__ == "__main__":
    ov = make_overrides(cost_mult=0.65, initial_funds=800, initial_goods=80)
    res = run3(ov)
    for s, (sm, r) in res.items():
        print("==", s, brief(sm))
        print("   gross:", [round(d["gross"]) for d in sm["daily"]])
        print("   spend:", [round(d["spend"]) for d in sm["daily"]])
        print("   pop:", [d["pop"] for d in sm["daily"]], "stock:", [round(d["stock"]) for d in sm["daily"]])
