# -*- coding: utf-8 -*-
"""R11.6.2-B Task E: building value table + paired replacement experiments from natural organic saves."""
import csv, json, math, os, sys, copy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "EconomyR3"))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r7"))
import offline_save as OS  # noqa: E402
import export_day9_town as ET  # noqa: E402
import convert_day9_to_day10 as CV  # noqa: E402
from econlab.engine import Sim  # noqa: E402
from sim_core import load_data  # noqa: E402

OUT = os.path.join(HERE, "out")
PAIR_DIR = os.path.join(ROOT, "_r1162b", "pairs")
SNAP_DIR = os.path.join(PAIR_DIR, "snaps")
BRANCH = os.path.join(ROOT, "_r1162b", "saves", "branch_organic")
CTX_VARS = {"x": 0}


def cfg_all():
    c = json.load(open(os.path.join(ROOT, "Assets/Resources/EconomyR3/r2_rec_config.json"), encoding="utf-8-sig"))
    rules = c["rules"]
    defs = {b["id"]: b for b in c["buildings"]}
    return c, rules, defs


def load_branch(day):
    sv = json.load(open(os.path.join(BRANCH, "save_day%d.json" % day), encoding="utf-8-sig"))
    root = json.loads(sv["economyR3State"])
    return sv, root, root["engine"]


def cells_of(b, defs):
    if isinstance(b, dict):
        bid, x, y = b["bid"], b["x"], b["y"]
        w, h = int(b.get("w") or defs.get(bid, {}).get("w", 1)), int(b.get("h") or defs.get(bid, {}).get("h", 1))
    else:
        bid, x, y = b.bid, b.x, b.y
        d = defs.get(bid, {})
        w, h = int(d.get("w", 1)), int(d.get("h", 1))
    return [(x + dx, y + dy) for dx in range(w) for dy in range(h)]


def road_main_component(sim, defs):
    road_cells = set()
    for b in sim.buildings:
        if b.is_road or b.bid == "road":
            for c in cells_of(b, defs):
                road_cells.add(c)
    if not road_cells:
        return set()
    fnt = (sim.fountain.x + 2, sim.fountain.y + 2) if sim.fountain else (31, 56)
    # components via 4-neighbor on road cells (tiles touch via cell adjacency)
    seen = set()
    best = set()
    for start in road_cells:
        if start in seen:
            continue
        comp = set()
        st = [start]
        seen.add(start)
        while st:
            c = st.pop()
            comp.add(c)
            for n in ((c[0] + 1, c[1]), (c[0] - 1, c[1]), (c[0], c[1] + 1), (c[0], c[1] - 1)):
                if n in road_cells and n not in seen:
                    seen.add(n)
                    st.append(n)
        if len(comp) > len(best) or (len(comp) == len(best) and best and min(abs(c[0]-fnt[0])+abs(c[1]-fnt[1]) for c in comp) < min(abs(c[0]-fnt[0])+abs(c[1]-fnt[1]) for c in best)):
            best = comp
    return best


def adj_roads(x, y, w, h, roads):
    n = 0
    for dx in range(w):
        for dy in (-1, h):
            if (x + dx, y + dy) in roads:
                n += 1
    for dy in range(h):
        for dx in (-1, w):
            if (x + dx, y + dy) in roads:
                n += 1
    return n


def find_place(sim, bid, defs, roads):
    w, h = defs[bid]["w"], defs[bid]["h"]
    best = None
    for y in range(0, sim.h - h + 1, 2):
        for x in range(0, sim.w - w + 1, 2):
            if not sim.can_place(bid, x, y):
                continue
            n = adj_roads(x, y, w, h, roads)
            d = abs(x + w / 2.0 - 29.0) + abs(y + h / 2.0 - 52.0)
            key = (-n, round(d, 1), y, x)
            if best is None or key < best[0]:
                best = (key, x, y, n)
    return best


def place_building(sim, bid, defs, roads):
    """Place at a legal road-adjacent spot (prefer existing road), else build a straight road spur."""
    best = find_place(sim, bid, defs, roads)
    if best is None:
        return None
    _, x, y, n = best
    w, h = defs[bid]["w"], defs[bid]["h"]
    road_spend = 0.0
    if n == 0:
        # find nearest main road cell and try straight road tiles toward footprint
        cands = sorted(roads, key=lambda c: abs(c[0] - (x + w // 2)) + abs(c[1] - (y + h // 2)))[:60]
        for rc in cands:
            spur = []
            tx = rc[0] // 2 * 2
            ty = rc[1] // 2 * 2
            # walk horizontally then vertically on macro tiles
            cx, cy = tx, ty
            ok = True
            steps = []
            while cx != (x // 2 * 2) and len(steps) < 14:
                cx += 2 if x > cx else -2
                steps.append((cx, cy))
            while cy != (y // 2 * 2) and len(steps) < 28:
                cy += 2 if y > cy else -2
                steps.append((cx, cy))
            placed_cells = []
            for rx, ry in steps:
                if rx < 0 or ry < 0 or rx + 2 > sim.w or ry + 2 > sim.h:
                    ok = False
                    break
                if not sim.can_place("road", rx, ry):
                    continue
                # stop once touching target footprint
                if adj_roads(x, y, w, h, {(rx + dx, ry + dy) for dx in (0, 1) for dy in (0, 1)}) > 0:
                    break
                placed_cells.append((rx, ry))
            if not ok or not placed_cells:
                continue
            # verify path actually connects to footprint after placing roads
            tcost = sim.unit_cost("road")
            if sim.funds < len(placed_cells) * tcost + sim.unit_cost(bid) + 4:
                continue
            placed_ok = []
            for rx, ry in placed_cells:
                if sim.place("road", rx, ry, quiet=True) is not None:
                    placed_ok.append((rx, ry))
                    for dx in (0, 1):
                        for dy in (0, 1):
                            roads.add((rx + dx, ry + dy))
                    road_spend += tcost
                else:
                    break
            if adj_roads(x, y, w, h, roads) > 0 or not placed_ok:
                break
            # spur did not reach; keep and retry other candidate? leave roads (small cost)
            break
    b = sim.place(bid, x, y)
    if b is None:
        return None
    return {"bid": bid, "x": x, "y": y, "cost": sim.unit_cost(bid), "road_spend": round(road_spend, 2), "total_spend": round(sim.unit_cost(bid) + road_spend, 2)}


def run_hold(state, defs, actions=None, stop_t=1080):
    sim = Sim.from_state(json.loads(json.dumps(state)), load_data())
    roads = road_main_component(sim, defs)
    done = []
    # advance to branch tick handled by caller state t; perform actions at state tick immediately
    if actions:
        for bid in actions:
            if not sim.unlocked(bid):
                done.append({"bid": bid, "error": "locked"})
                continue
            r = place_building(sim, bid, defs, roads)
            if r is None:
                done.append({"bid": bid, "error": "no_legal_place_or_funds"})
            else:
                done.append(r)
    flow0 = dict(sim.flow)
    while sim.t < stop_t:
        sim._tick(None)
    sim.finish_game()
    state2 = sim.export_state()
    return sim, state2, done, flow0


def hold_until(state, defs, bid, cost, branch_from_day):
    """Advance a natural save with no purchases until bid is unlocked and funds >= cost (+margin)."""
    sim = Sim.from_state(json.loads(json.dumps(state)), load_data())
    target_cost = cost
    while sim.t < 1080:
        if sim.day >= branch_from_day and sim.unlocked(bid) and sim.funds >= target_cost + 4:
            return sim.export_state(), sim.t, sim.day, round(sim.funds, 2)
        sim._tick(None)
    return None, 1080, sim.day, round(sim.funds, 2)


def write_snapshot(tag, sim, state):
    raw = {
        "strategy": tag, "source_kind": "paired_experiment_python_engine",
        "engine": state, "flow": state.get("flow", {}), "daily": state.get("daily", []),
        "summary": {"population": sim.total_pop()},
        "meta": {"method": "econlab reference engine held from natural Player save branch",
                 "no_direct_edits": True},
    }
    pdir = os.path.join(PAIR_DIR, "raw")
    os.makedirs(pdir, exist_ok=True)
    os.makedirs(SNAP_DIR, exist_ok=True)
    rawp = os.path.join(pdir, "raw_%s.json" % tag)
    json.dump(raw, open(rawp, "w", encoding="utf-8"), ensure_ascii=False)
    townp = os.path.join(pdir, "town_%s.json" % tag)
    ET.export_raw(rawp, townp, ET.defs())
    src = json.load(open(townp, encoding="utf-8"))
    src["_file"] = "formal_%s.json" % tag
    map_data = json.load(open(CV.MAP_PATH, encoding="utf-8-sig"))
    snap, check = CV.formal_snapshot(src, map_data)
    snap["id"] = "r1162_pair_" + tag
    snap["title"] = "R11.6.2-B 配对实验 " + tag
    snap["note"] = "Paired experiment branch from natural organic Player save; same rules, no injected funds/pop."
    snap["source"] = "r1162b_pair:" + tag
    import layout as LY
    plaza_pairs = sorted([[x, y] for x, y in LY.PLAZA_CELLS])
    snap["plaza"] = {"source": "fountain_zone_r11_3", "cells": plaza_pairs}
    snap["plazaKeepOut"] = {"cells": plaza_pairs}
    illegal = []
    for sb in snap["buildings"]:
        if sb.get("kind") == "fountain":
            continue
        for yy in range(sb.get("y", 0), sb.get("y", 0) + sb.get("h", 1)):
            for xx in range(sb.get("x", 0), sb.get("x", 0) + sb.get("w", 1)):
                if (xx, yy) in LY.PLAZA_CELLS:
                    illegal.append(sb.get("id"))
                    break
    snap["pairPlazaOverlap"] = sorted(set(illegal))
    pop_by_uid = {b.uid: int(round(b.b.get("pop", 0) or 0)) for b in sim.buildings}
    for b in snap["buildings"]:
        if b.get("kind") == "residence":
            b["pop"] = pop_by_uid.get(b.get("uid"), b.get("capacity", 0))
            b["popBasis"] = "explicit"
        else:
            b.setdefault("capacity", 0)
            b["pop"] = 0
            b["popBasis"] = ""
    sp = os.path.join(SNAP_DIR, tag + ".json")
    with open(sp, "w", encoding="utf-8") as f:
        json.dump(snap, f, ensure_ascii=False, separators=(",", ":"))
    return sp


TARGETS = ["stilt_house", "villa", "apartment", "pottery_shop", "coastal_restaurant", "clinic", "market", "clock_tower", "lookout"]
ALT = {
    "stilt_house": ["stone_house", "harbor_hut"],
    "villa": ["courtyard_house", "courtyard_house"],
    "apartment": ["row_house", "row_house"],
    "pottery_shop": ["cafe"],
    "coastal_restaurant": ["cafe", "flower_shop"],
    "clinic": ["well", "well"],
    "market": ["clinic"],
    "clock_tower": ["market"],
    "lookout": ["market", "clinic"],
}


def paired_main():
    OS.register_real_map()
    c, rules, defs = cfg_all()
    saves = {}
    for d in (3, 6, 9):
        sv, root, st = load_branch(d)
        saves[d] = st
    rows, econ = [], {}
    for bid in TARGETS:
        u = int(defs[bid]["day"])
        cost = float(defs[bid]["cost"])
        if u <= 4:
            base_day = 3
            base_state = saves[3]
        elif u <= 6:
            base_day = 6
            base_state = saves[6]
        else:
            base_day = 6
            base_state = saves[6]
        st, bt, bday, bfunds = hold_until(base_state, defs, bid, cost, base_day)
        rec = {"bid": bid, "unlock_day": u, "cost": cost, "source_day": base_day,
               "branch_tick": bt, "branch_day": bday, "branch_funds": bfunds, "affordable": st is not None}
        if st is None:
            # record unaffordable; also test from day9 save
            st9, bt9, bd9, bf9 = hold_until(saves[9], defs, bid, cost, 9)
            rec["day9_branch_funds_max"] = bf9
            if st9 is None:
                rows.append(rec)
                econ[bid] = rec
                print("PAIR", bid, "NOT AFFORDABLE", rec)
                continue
            st, bt, bday, bfunds, base_day = st9, bt9, bd9, bf9, 9
            rec.update({"source_day": 9, "branch_tick": bt, "branch_day": bday, "branch_funds": bfunds, "affordable": True})
        acts = {"A": [bid], "B": list(ALT[bid]), "C": []}
        res = {}
        for k, ac in acts.items():
            # budget check for B: same total spend cap as A
            if k == "B":
                pass
            sim, st2, done, flow0 = run_hold(st, defs, actions=ac)
            dflow = {}
            for kk, vv in sim.flow.items():
                try:
                    dflow[kk] = round(float(vv) - float(flow0.get(kk, 0) or 0), 2)
                except Exception:
                    pass
            tag = "%s_%s" % (bid, k)
            sp = write_snapshot(tag, sim, st2)
            res[k] = {"sim": sim, "done": done, "dflow": dflow, "snap": sp,
                      "funds": round(sim.funds, 2), "pop": sim.total_pop(),
                      "stock": round(sim.stock, 2), "area": sim.total_area() if hasattr(sim, "total_area") else None,
                      "buildings": len(sim.buildings)}
        base = res["C"]
        for k in ("A", "B"):
            r = res[k]
            spent = sum(d.get("total_spend", 0) for d in r["done"] if "error" not in d)
            rows.append(dict(rec, arm=k, placed=json.dumps(r["done"], ensure_ascii=False),
                             spend=round(spent, 2), end_funds=r["funds"], funds_vs_C=round(r["funds"] - base["funds"], 2),
                             pop=r["pop"], pop_vs_C=r["pop"] - base["pop"], stock=r["stock"],
                             stock_vs_C=round(r["stock"] - base["stock"], 2), area=r["area"],
                             area_vs_C=(r["area"] - base["area"]) if r["area"] is not None and base["area"] is not None else None,
                             income_since_branch=r["dflow"].get("income_res", 0) + r["dflow"].get("income_shop", 0),
                             income_vs_C=round((r["dflow"].get("income_res", 0) + r["dflow"].get("income_shop", 0)) - (base["dflow"].get("income_res", 0) + base["dflow"].get("income_shop", 0)), 2),
                             snap=os.path.relpath(r["snap"], ROOT), dflow=json.dumps(r["dflow"], ensure_ascii=False)))
        rows.append(dict(rec, arm="C", placed="[]", spend=0.0, end_funds=base["funds"], funds_vs_C=0.0,
                         pop=base["pop"], pop_vs_C=0, stock=base["stock"], stock_vs_C=0.0, area=base["area"],
                         area_vs_C=0, income_since_branch=base["dflow"].get("income_res", 0) + base["dflow"].get("income_shop", 0),
                         income_vs_C=0.0, snap=os.path.relpath(base["snap"], ROOT), dflow=json.dumps(base["dflow"], ensure_ascii=False)))
        econ[bid] = {"branch": rec, "arms": {k: {kk: vv for kk, vv in v.items() if kk != "sim"} for k, v in res.items()}}
        print("PAIR", bid, "branch day", bday, "t", bt, "funds", bfunds, "A_funds", res["A"]["funds"], "B_funds", res["B"]["funds"], "C_funds", res["C"]["funds"],
              "A_pop", res["A"]["pop"], "C_pop", res["C"]["pop"])
    os.makedirs(OUT, exist_ok=True)
    json.dump(econ, open(os.path.join(PAIR_DIR, "paired.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1, default=str)
    if rows:
        keys = []
        for r in rows:
            for k in r:
                if k not in keys:
                    keys.append(k)
        with open(os.path.join(OUT, "R1162B_配对实验.csv"), "w", encoding="utf-8-sig", newline="") as f:
            w = csv.DictWriter(f, fieldnames=keys)
            w.writeheader()
            for r in rows:
                w.writerow(r)
    print("paired rows", len(rows))


def value_table():
    c, rules, defs = cfg_all()
    coll = None
    cp = os.path.join(OUT, "collected.json")
    if os.path.exists(cp):
        coll = json.load(open(cp, encoding="utf-8"))
    # daily data for affordability per strategy
    dirs = [d for d in os.listdir(os.path.join(ROOT, "_r1162b", "runs")) if d.startswith("new_")]
    strat_daily = {}
    for d in dirs:
        bt = os.path.join(ROOT, "_r1162b", "runs", d, "town_report_battle.json")
        if os.path.exists(bt):
            rep = json.load(open(bt, encoding="utf-8-sig"))
            if len(rep.get("daily") or []) >= 9:
                strat_daily[d[4:]] = rep
    for d in os.listdir(os.path.join(ROOT, "_r1162b", "runs")):
        if d.startswith("fix_new_"):
            bt = os.path.join(ROOT, "_r1162b", "runs", d, "town_report_battle.json")
            if os.path.exists(bt):
                rep = json.load(open(bt, encoding="utf-8-sig"))
                if len(rep.get("daily") or []) >= 9:
                    strat_daily[d[8:]] = rep
    paired = {}
    pp = os.path.join(PAIR_DIR, "paired.json")
    if os.path.exists(pp):
        paired = json.load(open(pp, encoding="utf-8"))
    feat = set(TARGETS)
    rows = []
    for bid, b in defs.items():
        cat = b["cat"]
        if cat not in ("residence", "commerce", "production", "public") and bid != "heart_of_sea":
            continue
        unlocked = int(b["day"])
        cost = float(b["cost"])
        area = b["w"] * b["h"]
        inc = float(b.get("income", 0) or 0)
        price = float(b.get("price", 0) or 0)
        sales = float(b.get("sales", 0) or 0)
        direct = inc if cat == "residence" else (price * sales if cat == "commerce" else 0.0)
        cycle = float(b.get("cycle", 0) or 0)
        out = float(b.get("out", 0) or 0)
        goods_pm = 0.0
        if cat == "production":
            if bid == "farm":
                best = max(c["yield"] / c["cycle"] for c in c["crops"])
                goods_pm = best * 60.0
                prod_note = "best crop %.1f/s -> %.1f/min (wheat 12/min default when placed)" % (best, goods_pm)
            else:
                goods_pm = out / cycle * 60.0 if cycle else 0.0
                prod_note = "%.1f goods/min (first at %.0fs)" % (goods_pm, float(b.get("first_cycle", 0) or 0))
        else:
            prod_note = ""
        bonus = {k: v for k, v in b.items() if k not in ("id", "name", "cat", "day", "cost", "cost_ng", "w", "h",
                                                         "pop", "income", "price", "sales", "dist", "cycle", "out",
                                                         "first_cycle", "defense_range", "limit", "ng_only", "fast_build",
                                                         "move_no_downtime", "restock_no_wait", "true_eligible", "tower_dur",
                                                         "tower_dmg", "tower_interval", "tower_range", "tower_text", "crop",
                                                         "coast_income", "coast_goods", "coast_pop", "adj_shop_types",
                                                         "no_life", "shallow_ok", "gift") and v not in (0, 0.0, "", [], False, None)}
        # organic natural trajectory
        bought = {}
        first_buy = {}
        deltas = {}
        if coll:
            for r in coll["summary"]:
                if not r.get("end_funds"):
                    continue
                cn = json.loads(r.get("counts_bid_json") or "{}")
                bought[r["strategy"]] = cn.get(bid, 0)
                for ud in json.loads(r.get("unlock_delays_json") or "[]"):
                    if ud["bid"] == bid:
                        first_buy[r["strategy"]] = ud["first_buy_day"]
                        deltas[r["strategy"]] = ud["delay_days"]
        organic = strat_daily.get("organic")
        first_aff_day = None
        funds_at_unlock_end = None
        buy_day_organic = first_buy.get("organic")
        if organic:
            for x in organic["daily"]:
                if x["day"] == unlocked:
                    funds_at_unlock_end = round(x["funds"], 2)
                if x["day"] >= unlocked and first_aff_day is None and x["funds"] >= cost:
                    first_aff_day = x["day"]
        # day9 start funds from natural save
        s9 = os.path.join(ROOT, "_r1162b", "runs", "new_organic", "save_day9.json")
        d9_start = None
        if os.path.exists(s9):
            sv = json.load(open(s9, encoding="utf-8-sig"))
            d9_start = round(json.loads(sv["economyR3State"])["engine"]["funds"], 2)
        # natural hold affordability in organic saves (from branch saves)
        aff_hold = []
        for bd in (3, 6, 9):
            sp = os.path.join(BRANCH, "save_day%d.json" % bd)
            if os.path.exists(sp) and unlocked >= 3:
                sv = json.load(open(sp, encoding="utf-8-sig"))
                st = json.loads(sv["economyR3State"])["engine"]
                if st["day"] <= bd:
                    try:
                        OS.register_real_map()
                        r = hold_until(st, defs, bid, cost, max(bd, unlocked))
                        if r[0] is not None:
                            aff_hold.append("%d->d%d" % (bd, r[2]))
                    except Exception:
                        pass
        n_built = sum(1 for v in bought.values() if v > 0)
        pinfo = paired.get(bid) or {}
        pb = pinfo.get("branch") or {}
        arms = pinfo.get("arms") or {}
        def arm_f(k, f):
            return (arms.get(k) or {}).get(f)
        alt_list = ALT.get(bid) or []
        alt_cost = sum(float(defs[x]["cost"]) for x in alt_list) if alt_list else None
        unlock_t = (unlocked - 1) * 120
        branch_t = pb.get("branch_tick")
        row = {
            "resource_id": bid, "name": b["name"], "category": cat, "featured_unused9": bid in feat,
            "unlock_day": unlocked, "unlock_time_s": unlock_t,
            "remaining_play_s_after_unlock": 1080 - unlock_t,
            "price_funds": cost, "price_ng_plus": b.get("cost_ng"),
            "cheaper_equivalent": "+".join(alt_list),
            "cheaper_equivalent_cost": alt_cost,
            "paired_affordable_natural_branch": pb.get("affordable"),
            "paired_branch_day": pb.get("branch_day"),
            "paired_branch_tick_s": branch_t,
            "paired_branch_funds": pb.get("branch_funds"),
            "remaining_play_s_at_branch": (1080 - branch_t) if branch_t is not None else None,
            "remaining_play_days_at_branch": round((1080 - branch_t) / 120.0, 2) if branch_t is not None else None,
            "paired_A_end_funds": arm_f("A", "funds"), "paired_B_end_funds": arm_f("B", "funds"), "paired_C_end_funds": arm_f("C", "funds"),
            "paired_A_funds_vs_C": round(arm_f("A", "funds") - arm_f("C", "funds"), 2) if arm_f("A", "funds") is not None and arm_f("C", "funds") is not None else None,
            "paired_B_funds_vs_C": round(arm_f("B", "funds") - arm_f("C", "funds"), 2) if arm_f("B", "funds") is not None and arm_f("C", "funds") is not None else None,
            "paired_A_pop": arm_f("A", "pop"), "paired_B_pop": arm_f("B", "pop"), "paired_C_pop": arm_f("C", "pop"),
            "paired_A_pop_vs_C": (arm_f("A", "pop") - arm_f("C", "pop")) if arm_f("A", "pop") is not None and arm_f("C", "pop") is not None else None,
            "paired_B_pop_vs_C": (arm_f("B", "pop") - arm_f("C", "pop")) if arm_f("B", "pop") is not None and arm_f("C", "pop") is not None else None,
            "footprint": "%dx%d" % (b["w"], b["h"]), "footprint_cells": area,
            "build_time_s": 1 if b.get("fast_build") else rules["build_time"],
            "pop": b.get("pop", 0), "direct_income_per_day": direct,
            "commerce_price": price, "commerce_sales_per_min": sales, "goods_per_min": round(goods_pm, 2),
            "production_note": prod_note,
            "income_per_cost_day": round(direct / cost, 4) if cost else None,
            "income_per_area_day": round(direct / area, 3) if area else None,
            "payback_days_direct": round(cost / direct, 2) if direct > 0 else None,
            "pop_per_cost": round(b.get("pop", 0) / cost, 4) if cost else None,
            "coast_bonus": "inc+%.2f goods+%.2f pop+%d" % (b.get("coast_income", 0), b.get("coast_goods", 0), b.get("coast_pop", 0)) if (b.get("coast_income") or b.get("coast_goods") or b.get("coast_pop")) else "",
            "special_effects": json.dumps(bonus, ensure_ascii=False),
            "day10_defense_range": b.get("defense_range"), "day10_tower_dmg": b.get("tower_dmg"),
            "day10_tower_interval": b.get("tower_interval"), "day10_tower_text": b.get("tower_text", ""),
            "unlock_funds_organic_day_end": funds_at_unlock_end,
            "organic_day9_start_funds": d9_start,
            "organic_first_affordable_day_end": first_aff_day,
            "organic_first_buy_day": buy_day_organic,
            "organic_bought": bought.get("organic", 0),
            "built_in_10_strategies": n_built,
            "total_copies_10": sum(bought.values()),
            "natural_hold_affordable": "|".join(aff_hold),
        }
        rows.append(row)
    with open(os.path.join(OUT, "R1162B_建筑经济价值.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        for r in rows:
            w.writerow(r)
    print("value rows", len(rows), "runs used", len(strat_daily))


if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    if what in ("all", "paired"):
        paired_main()
    if what in ("all", "table"):
        value_table()
