# -*- coding: utf-8 -*-
"""R11.6.2-B: collect ten new strategy runs and six historical resume runs into CSVs."""
import csv, json, math, os, sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RUNS = os.path.join(ROOT, "_r1162b", "runs")
OUT = os.path.join(HERE, "out")
os.makedirs(OUT, exist_ok=True)

HIST = ["balanced", "residence", "commercial", "agriculture", "compact", "beautify"]
NEW = ["balanced_c", "residence_c", "commercial_c", "agriculture_c", "compact_c", "beautify_c",
       "defense", "organic", "expansion", "mixed_city"]


def rj(p):
    if not os.path.exists(p):
        return None
    return json.load(open(p, encoding="utf-8-sig"))


def plaza_cells():
    def ind(x, y):
        dx = x - 31 if x > 31 else (31 - (x + 1) if 31 > x + 1 else 0)
        dy = y - 56 if y > 56 else (56 - (y + 1) if 56 > y + 1 else 0)
        return dx * dx + dy * dy < 100
    return set((x, y) for x in range(19, 43) for y in range(43, 68) if ind(x, y))


def map_land():
    m = json.load(open(os.path.join(ROOT, "Assets/Resources/EconomyR3/real_map_r55.json"), encoding="utf-8-sig"))
    w, h = m["w"], m["h"]
    cells = []
    for code, n in m["rle"]:
        cells += [int(code)] * int(n)
    land = set((i % w, i // w) for i, c in enumerate(cells) if c == 0)
    return w, h, land


def load_cfg():
    cfg = json.load(open(os.path.join(ROOT, "Assets/Resources/EconomyR3/r2_rec_config.json"), encoding="utf-8-sig"))
    return {b["id"]: b for b in cfg["buildings"]}


def base_map():
    out = {}
    for r in csv.DictReader(open(os.path.join(ROOT, "Tools/r116/out/R116_asset_manifest.csv"), encoding="utf-8-sig")):
        out[r["resource_id"]] = r["base_id"]
    return out


def analyze_run(family, s, dirname, w, h, land, plaza, cfg, basemap):
    d = os.path.join(RUNS, dirname)
    def load_dir(dd):
        return (rj(os.path.join(dd, "town_report_battle.json")), rj(os.path.join(dd, "town_report_management.json")),
                rj(os.path.join(dd, "r7_battle_report.json")), rj(os.path.join(dd, "r7_result.json")),
                rj(os.path.join(dd, "r7_snapshot.json")), rj(os.path.join(dd, "_run.json")), rj(os.path.join(dd, "plan.json")))
    bt, mg, br, rr, sn, run, plan = load_dir(d)
    if bt is None and dirname.startswith("new_"):
        alt = os.path.join(RUNS, "fix_" + dirname)
        if os.path.isdir(alt):
            bt2, mg2, br2, rr2, sn2, run2, plan2 = load_dir(alt)
            if bt2 is not None:
                bt, mg, br, rr, sn, run, plan = bt2, mg2, br2, rr2, sn2, run2, plan2
                d = alt
    res = {"family": family, "strategy": s, "dir": dirname, "has_battle_report": bt is not None,
           "has_management": mg is not None, "has_r7": br is not None and rr is not None,
           "run_seconds": (run or {}).get("seconds"), "run_rc": (run or {}).get("rc"),
           "real_unchanged": (run or {}).get("real_unchanged")}
    if bt is None:
        return res, [], [], {}
    daily = bt.get("daily") or []
    # daily rows
    d_rows = []
    prev_unlock = set()
    first_buy_day = {}
    prev_funds = 800.0
    for x in daily:
        cnts = x.get("counts") or {}
        avail = x.get("available_types") or []
        if isinstance(avail, str):
            avail = json.loads(avail)
        bought = x.get("bought_normal") or {}
        for bid, n in bought.items():
            if n and bid not in first_buy_day:
                first_buy_day[bid] = x["day"]
        new_u = sorted(set(avail) - prev_unlock)
        prev_unlock = set(avail)
        prod = x.get("prod", 0) or 0
        sold = x.get("sold", 0) or 0
        waste = x.get("waste", 0) or 0
        unsold = x.get("unsold", 0) or 0
        waste_rate = (waste / (sold + waste + unsold)) if (sold + waste + unsold) > 0 else 0.0
        row = {
            "family": family, "strategy": s, "day": x["day"], "funds": round(x["funds"], 2),
            "gross_income": round(x.get("gross_income", 0), 2), "gross_res": round(x.get("gross_res", 0), 2),
            "gross_shop": round(x.get("gross_shop", 0), 2), "spend": round(x.get("spend", 0), 2),
            "refund": round(x.get("refund", 0), 2), "net_cash": round(x.get("net_cash", 0), 2),
            "cash_change": round(x["funds"] - prev_funds, 2), "pop": x.get("pop"), "stock": round(x.get("stock", 0), 2),
            "cap": x.get("cap"), "prod": round(prod, 2), "sold": round(sold, 2), "waste": round(waste, 2),
            "unsold": round(unsold, 2), "waste_rate": round(waste_rate, 4), "life": round(x.get("life", 0), 2),
            "life_short": round(x.get("life_short", 0), 2), "shortage_seconds": x.get("shortage_seconds", 0),
            "shortage_events": x.get("shortage_events", 0), "building_count": x.get("building_count", 0),
            "area": x.get("area", 0), "actions": x.get("actions", 0), "failed_actions": x.get("failed_actions", 0),
            "wait_can_buy_ticks": x.get("wait_can_buy", 0), "wait_broke_ticks": x.get("wait_broke", 0),
            "saving_ticks": x.get("saving_ticks", 0), "idle_ticks": x.get("idle_ticks", 0),
            "observing_ticks": x.get("observing_ticks", 0), "cooldown_ticks": x.get("cooldown_ticks", 0),
            "available_types_count": x.get("available_types_count", len(avail)),
            "built_types_count": x.get("built_types_count", 0),
            "new_unlocks": "|".join(new_u),
            "bought_this_day": "|".join("%s:%d" % (k, v) for k, v in sorted(bought.items()) if v),
            "counts_json": json.dumps(cnts, ensure_ascii=False), "income_by_type_json": json.dumps(x.get("income_by_type") or {}, ensure_ascii=False),
            "spend_by_type_json": json.dumps(x.get("spend_by_type") or {}, ensure_ascii=False),
        }
        d_rows.append(row)
        prev_funds = x["funds"]
    # final buildings
    blds = bt.get("buildings") or []
    used_cells = set()
    road_cells = set()
    cat_cells = Counter()
    cat_count = Counter()
    bid_count = Counter()
    cap = 0
    paid_total = 0.0
    defense_cnt = 0
    defense_deco = 0
    defense_high = 0
    public_def = 0
    func_buildings = 0
    func_cell_set = set()
    deco_cell_set = set()
    DEF_HIGH = {"clinic", "market", "clock_tower", "lookout", "well", "stilt_house", "villa", "row_house",
                "apartment", "fish_shop", "pottery_shop", "coastal_restaurant", "bakery", "flower_shop", "cafe"}
    for b in blds:
        if b.get("bid") == "fountain":
            continue
        ww, hh = int(b.get("w", 1)), int(b.get("h", 1))
        cells = [(b["x"] + dx, b["y"] + dy) for dx in range(ww) for dy in range(hh)]
        cat = b.get("cat", "?")
        if b.get("is_road") or b.get("bid") == "road":
            for c in cells:
                road_cells.add(c)
                used_cells.add(c)
            cat_cells["road"] += len(cells)
            cat_count["road_tiles"] += 1
            continue
        for c in cells:
            used_cells.add(c)
        cat = {"commerce": "commerce", "shop": "commerce", "residence": "residence", "production": "agriculture",
               "public": "public", "scenery": "decor"}.get(cat, cat)
        cat_cells[cat] += len(cells)
        cat_count[cat] += 1
        if cat in ("residence", "commerce", "agriculture", "public"):
            func_cell_set.update(cells)
        elif cat == "decor":
            deco_cell_set.update(cells)
        bid_count[b.get("bid", "?")] += 1
        paid_total += float(b.get("paid", 0) or 0)
        base = basemap.get(b.get("bid"), b.get("bid"))
        c = cfg.get(b.get("bid")) or cfg.get(base) or {}
        if cat == "residence":
            cap += int(c.get("pop", 0) or 0)
        if cat in ("residence", "commerce", "agriculture", "public"):
            func_buildings += 1
        if c.get("defense_range", 0) > 0 and cat in ("residence", "commerce", "agriculture", "public"):
            defense_cnt += 1
        if base in DEF_HIGH:
            defense_high += 1
        if cat == "public":
            public_def += 1
        if cat == "decor" and (str(b.get("bid", "")).startswith("r61_") or base in ("big_tree", "flowerbed", "bench", "lamp")):
            defense_deco += 1
    legal = land - plaza
    built_legal = used_cells & legal
    nonroad = used_cells - road_cells
    func_cells = cat_cells["residence"] + cat_cells["commerce"] + cat_cells["agriculture"] + cat_cells["public"]
    deco_cells = cat_cells["decor"]
    al = bt.get("action_log") or []
    if not al and family == "historical_R1161":
        h17 = os.path.join(ROOT, "_r1161", "runs", "econ_" + s, "town_report_management.json")
        if os.path.exists(h17):
            al = (rj(h17) or {}).get("action_log") or []
    ops = Counter(a.get("op") for a in al)
    road_ops = [a for a in al if a.get("op") == "road"]
    road_action_tiles = sum(a.get("cells", 0) or 0 for a in road_ops)
    place_non_decor = sum(1 for a in al if a.get("op") == "place" and not str(a.get("bid", "")).startswith(("r61_", "big_tree", "flowerbed", "bench", "lamp")))
    place_decor = sum(1 for a in al if a.get("op") == "place") - place_non_decor
    actions_log = len(al)
    effective = place_non_decor + ops.get("move", 0) + ops.get("demolish", 0) + ops.get("crop", 0)
    sumw = sum(x.get("waste", 0) for x in daily)
    sums = sum(x.get("sold", 0) for x in daily)
    sumu = sum(x.get("unsold", 0) for x in daily)
    sum_income = sum(x.get("gross_income", 0) for x in daily)
    sum_spend = sum(x.get("spend", 0) for x in daily)
    sum_refund = sum(x.get("refund", 0) for x in daily)
    flow = bt.get("flow") or {}
    summ = bt.get("summary") or {}
    eng = bt.get("engine") or {}
    end_funds = daily[-1]["funds"] if daily else None
    row = {
        "family": family, "strategy": s, "run_seconds": res["run_seconds"], "real_unchanged": res["real_unchanged"],
        "daily_rows": len(daily), "end_funds": round(end_funds, 2) if end_funds is not None else None,
        "net_cash_change_9d": round(end_funds - 800.0, 2) if end_funds is not None else None,
        "total_income_9d": round(sum_income, 2), "total_res_income": round(sum(x.get("gross_res", 0) for x in daily), 2),
        "total_shop_income": round(sum(x.get("gross_shop", 0) for x in daily), 2),
        "total_spend_9d": round(sum_spend, 2), "total_refund_9d": round(sum_refund, 2),
        "construction_input_net": round(sum_spend - sum_refund, 2),
        "total_prod_9d": round(sum(x.get("prod", 0) for x in daily), 2), "total_sold_9d": round(sums, 2),
        "total_waste_9d": round(sumw, 2), "total_unsold_9d": round(sumu, 2),
        "waste_rate_9d": round(sumw / (sums + sumw + sumu), 4) if (sums + sumw + sumu) > 0 else 0.0,
        "total_life_short_9d": round(sum(x.get("life_short", 0) for x in daily), 2),
        "shortage_seconds_9d": sum(x.get("shortage_seconds", 0) for x in daily),
        "shortage_events_9d": sum(x.get("shortage_events", 0) for x in daily),
        "stockout_events": eng.get("stockout_events"), "restock_events": eng.get("restock_events"),
        "waste_events": eng.get("waste_events"),
        "engine_actions": eng.get("actions"), "failed_actions": eng.get("failed_actions"),
        "action_log_rows": actions_log, "action_log_failed": sum(1 for a in al if not a.get("ok", True)),
        "wait_can_buy_raw": eng.get("wait_can_buy"),
        "wait_broke_9d_ticks": sum(x.get("wait_broke", 0) for x in daily),
        "wait_can_buy_9d_ticks": sum(x.get("wait_can_buy", 0) for x in daily),
        "idle_ticks_9d": sum(x.get("idle_ticks", 0) for x in daily),
        "saving_ticks_9d": sum(x.get("saving_ticks", 0) for x in daily),
        "observing_ticks_9d": sum(x.get("observing_ticks", 0) for x in daily),
        "final_pop": daily[-1]["pop"] if daily else None, "pop_capacity": cap,
        "occupancy": round((daily[-1]["pop"] / cap), 3) if daily and cap else None,
        "final_stock": daily[-1]["stock"] if daily else None, "final_cap": daily[-1]["cap"] if daily else None,
        "area_end_engine": daily[-1]["area"] if daily else None,
        "built_cells_total": len(used_cells), "built_cells_legal": len(built_legal),
        "nonroad_cells": len(nonroad), "functional_cells": func_cells, "decor_cells": deco_cells,
        "road_cells": len(road_cells), "road_tiles": cat_count["road_tiles"],
        "legal_buildable_cells": len(legal),
        "coverage_total": round(len(built_legal) / len(legal), 4), "coverage_nonroad": round(len(nonroad & legal) / len(legal), 4),
        "coverage_functional": round(len(func_cell_set & legal) / len(legal), 4),
        "coverage_road": round(len(road_cells & legal) / len(legal), 4),
        "coverage_decor": round(len(deco_cell_set & legal) / len(legal), 4),
        "count_residence": cat_count["residence"], "count_commerce": cat_count["commerce"],
        "count_agriculture": cat_count["agriculture"], "count_public": cat_count["public"],
        "count_decor": cat_count["decor"], "count_road_tiles": cat_count["road_tiles"],
        "defense_buildings": defense_cnt, "defense_buildings_high": defense_high,
        "functional_buildings": func_buildings, "public_buildings": public_def,
        "decor_count_r61_or_basic": defense_deco,
        "has_battle_report": res["has_battle_report"], "dir": dirname,
        "run_seconds": res["run_seconds"], "run_rc": res["run_rc"], "real_unchanged": res["real_unchanged"],
        "distinct_bid": len(bid_count), "distinct_functional_types": len([k for k in bid_count if k in cfg]),
        "paid_asset_value": round(paid_total, 2),
        "ops_place_non_decor": place_non_decor, "ops_place_decor": place_decor,
        "ops_road": ops.get("road", 0), "ops_road_tiles": road_action_tiles,
        "ops_move": ops.get("move", 0), "ops_demolish": ops.get("demolish", 0), "ops_crop": ops.get("crop", 0),
        "action_log_rows": actions_log, "effective_decisions": effective,
        "plan_days": len(plan.get("days", [])) if plan else None,
        "counts_bid_json": json.dumps(dict(sorted(bid_count.items())), ensure_ascii=False),
        "flow_json": json.dumps(flow, ensure_ascii=False),
    }
    # unlock use delays
    deltas = []
    for bid, c in cfg.items():
        if bid in ("fountain", "road"):
            continue
        if bid in first_buy_day:
            dd = first_buy_day[bid] - int(c.get("day", 1))
            deltas.append({"bid": bid, "unlock_day": int(c.get("day", 1)), "first_buy_day": first_buy_day[bid], "delay_days": dd})
    row["unlock_used_types"] = len(deltas)
    row["unlock_delay_avg"] = round(sum(x["delay_days"] for x in deltas) / len(deltas), 2) if deltas else None
    row["unlock_unused_available"] = len([bid for bid, c in cfg.items() if bid not in ("fountain", "road")
                                          and bid not in first_buy_day and int(c.get("day", 1)) <= 9])
    row["unlock_delays_json"] = json.dumps(deltas, ensure_ascii=False)
    # reconciliation
    rec = []
    pf = 800.0
    for x in daily:
        r1 = x.get("gross_res", 0) + x.get("gross_shop", 0)
        diff_gross = x.get("gross_income", 0) - r1
        diff_conserve = (x["funds"] - pf) - (x.get("gross_income", 0) + x.get("refund", 0) - x.get("spend", 0))
        sbt = x.get("spend_by_type") or {}
        sbt_sum = sum(float(v) for v in sbt.values()) if isinstance(sbt, dict) else None
        rec.append({
            "family": family, "strategy": s, "day": x["day"], "start_funds": round(pf, 2),
            "income_res": round(x.get("gross_res", 0), 2), "income_shop": round(x.get("gross_shop", 0), 2),
            "income_other": 0.0, "income_gross": round(x.get("gross_income", 0), 2),
            "refund": round(x.get("refund", 0), 2), "spend_total": round(x.get("spend", 0), 2),
            "spend_by_type_sum": None if sbt_sum is None else round(sbt_sum, 2),
            "expected_end": round(pf + x.get("gross_income", 0) + x.get("refund", 0) - x.get("spend", 0), 2),
            "actual_end": round(x["funds"], 2), "diff": round(diff_conserve, 4),
            "gross_minus_parts": round(diff_gross, 4),
            "net_cash_row": round(x.get("net_cash", 0), 2), "cash_change": round(x["funds"] - pf, 2),
        })
        pf = x["funds"]
    cum = {
        "family": family, "strategy": s, "day": "CUM9", "start_funds": 800.0,
        "income_res": round(sum(x.get("gross_res", 0) for x in daily), 2),
        "income_shop": round(sum(x.get("gross_shop", 0) for x in daily), 2), "income_other": 0.0,
        "income_gross": round(sum_income, 2), "refund": round(sum_refund, 2), "spend_total": round(sum_spend, 2),
        "spend_by_type_sum": None, "expected_end": round(800.0 + sum_income + sum_refund - sum_spend, 2),
        "actual_end": round(end_funds, 2) if end_funds is not None else None,
        "diff": round((end_funds - 800.0) - (sum_income + sum_refund - sum_spend), 4) if end_funds is not None else None,
        "gross_minus_parts": round(sum(x.get("gross_income", 0) for x in daily) - sum(x.get("gross_res", 0) + x.get("gross_shop", 0) for x in daily), 4),
        "net_cash_row": None, "cash_change": round(end_funds - 800.0, 2) if end_funds is not None else None,
    }
    rec.append(cum)
    # battle row
    brow = {"family": family, "strategy": s, "dir": dirname}
    if br:
        samples = (rr or {}).get("samples") or []
        events = (rr or {}).get("events") or []
        ev_by = defaultdict(list)
        for e in events:
            ev_by[e.get("type")].append(e)
        first_fh = min([e.get("t", 0) for e in ev_by.get("fountain_hit", [])], default=None)
        first_bd = min([e.get("t", 0) for e in ev_by.get("building_destroyed", [])], default=None)
        peak_att = max([s0.get("fountainAttackers", 0) or 0 for s0 in samples], default=br.get("fountainAttackersMax"))
        peak_wait = max([s0.get("fountainWait", 0) or 0 for s0 in samples], default=None)
        peak_raid = max([s0.get("raidStarts", 0) or 0 for s0 in samples], default=None)
        # destruction per 10s
        grid = Counter()
        for e in ev_by.get("building_destroyed", []):
            grid[int(e.get("t", 0) // 10) * 10] += 1
        per10 = [grid.get(k, 0) for k in range(0, int(math.ceil(br.get("durationSeconds", 105) / 10.0)) * 10, 10)]
        first_spawn = min([e.get("t", 0) for e in ev_by.get("spawn", [])], default=None)
        percat = {}
        for pc in br.get("perCategory") or []:
            c = pc.get("category")
            if c:
                percat[c] = pc
        residence_pc = percat.get("住宅", {})
        shop_pc = percat.get("商店", {})
        decor_pc = percat.get("装饰", {})
        snap = sn or {}
        sb = snap.get("buildings") or []
        plaza_c = (snap.get("plaza") or {}).get("cells")
        snap_counts = Counter(b.get("kind") for b in sb)
        brow.update({
            "outcome": br.get("outcome"), "ending": br.get("ending"), "outcome_reason": br.get("outcomeReason"),
            "duration_s": br.get("durationSeconds"), "fountain_hp": br.get("fountainHp"), "fountain_max": br.get("fountainMaxHp"),
            "fountain_destroyed": br.get("fountainDestroyed"), "fountain_attackers_max_report": br.get("fountainAttackersMax"),
            "fountain_attackers_peak": peak_att, "first_fountain_hit_s": first_fh, "first_building_destroyed_s": first_bd,
            "first_spawn_s": first_spawn, "destruction_per_10s": "|".join(str(v) for v in per10),
            "buildings_total": br.get("buildingsTotal"), "buildings_destroyed": br.get("buildingsDestroyed"),
            "buildings_survived": br.get("buildingsSurvived"),
            "residences_total": br.get("residencesTotal"), "residences_destroyed": br.get("residencesDestroyed"),
            "shops_total": br.get("shopsTotal"), "shops_destroyed": br.get("shopsDestroyed"),
            "residence_pc_destroyed": residence_pc.get("destroyed"), "shop_pc_destroyed": shop_pc.get("destroyed"),
            "decor_buildings": decor_pc.get("buildings"), "decor_damage": decor_pc.get("damage"),
            "decor_kills": decor_pc.get("kills"), "decor_rescues": decor_pc.get("rescues"), "decor_triggers": decor_pc.get("triggers"),
            "residents_total": br.get("residentsTotal"), "reachable_residents": br.get("reachableResidents"),
            "stranded_residents": br.get("strandedResidents"), "stranded_during_battle": br.get("strandedDuringBattle"),
            "rescued": br.get("rescued"), "dissipated": br.get("dissipated"), "attacks_landed": br.get("attacksLanded"),
            "heart_built": br.get("heartBuilt"), "heart_alive": br.get("heartAlive"), "kira_casts": br.get("kiraCasts"),
            "kira_rescued": br.get("kiraRescued"), "wave_count": br.get("waveCount"),
            "layout_warnings": len(br.get("layoutWarnings") or []), "layout_warnings_text": json.dumps(br.get("layoutWarnings") or [], ensure_ascii=False)[:500],
            "warnings": len(br.get("warnings") or []), "blocked_houses": len(br.get("blockedHouses") or []),
            "anomalies": len(br.get("anomalies") or []), "stall_counts": json.dumps(br.get("stallCounts") or {}, ensure_ascii=False)[:300],
            "art01_unbound": len((br.get("art01") or {}).get("unboundIds") or []),
            "art03_missing": len((br.get("art03") or {}).get("missing") or []) if isinstance(br.get("art03"), dict) else None,
            "snapshot_id": br.get("snapshot_id"), "snapshot_buildings": len(sb), "snapshot_population": snap.get("populationTotal"),
            "snapshot_kinds": json.dumps(dict(snap_counts), ensure_ascii=False),
            "plaza_cells_present": plaza_c is not None, "plaza_cells_count": len(plaza_c) if plaza_c else None,
            "snapshot_has_heart": snap.get("hasHeartOfSea"), "has_plaza_keepout": (snap.get("plazaKeepOut") or {}).get("cells") is not None if isinstance(snap.get("plazaKeepOut"), dict) else False,
            "real_seconds_battle": br.get("realSeconds"), "speed_at_end": br.get("speed_at_end"),
            "ending_title": (bt.get("ending") or {}).get("title"), "ending_neutral": (bt.get("ending") or {}).get("neutral"),
            "final_funds": end_funds, "final_pop": daily[-1]["pop"] if daily else None,
            "snapshot_stats": json.dumps(br.get("snapshot_stats") or {}, ensure_ascii=False)[:300],
        })
    return row, d_rows, rec, brow


def main():
    w, h, land = map_land()
    plaza = plaza_cells()
    cfg = load_cfg()
    basemap = base_map()
    summary, daily_all, recs, battles = [], [], [], []
    for s in HIST:
        dirname = "resume_" + s
        row, dr, rc, br = analyze_run("historical_R1161", s, dirname, w, h, land, plaza, cfg, basemap)
        summary.append(row); daily_all += dr; recs += rc
        if br:
            battles.append(br)
    for s in NEW:
        dirname = "new_" + s
        row, dr, rc, br = analyze_run("new_calibrated", s, dirname, w, h, land, plaza, cfg, basemap)
        summary.append(row); daily_all += dr; recs += rc
        if br:
            battles.append(br)
    cols = ["family", "strategy", "day", "funds", "gross_income", "gross_res", "gross_shop", "spend", "refund",
            "net_cash", "cash_change", "pop", "stock", "cap", "prod", "sold", "waste", "unsold", "waste_rate", "life",
            "life_short", "shortage_seconds", "shortage_events", "building_count", "area", "actions", "failed_actions",
            "wait_can_buy_ticks", "wait_broke_ticks", "saving_ticks", "idle_ticks", "observing_ticks", "cooldown_ticks",
            "available_types_count", "built_types_count", "new_unlocks", "bought_this_day", "counts_json",
            "income_by_type_json", "spend_by_type_json"]
    with open(os.path.join(OUT, "R1162B_九日经营逐日数据.csv"), "w", encoding="utf-8-sig", newline="") as f:
        wtr = csv.DictWriter(f, fieldnames=cols)
        wtr.writeheader()
        for r in daily_all:
            wtr.writerow({k: r.get(k, "") for k in cols})
    scol = []
    for r in summary:
        for k in r:
            if k not in scol:
                scol.append(k)
    with open(os.path.join(OUT, "R1162B_策略汇总.csv"), "w", encoding="utf-8-sig", newline="") as f:
        wtr = csv.DictWriter(f, fieldnames=scol)
        wtr.writeheader()
        for r in summary:
            wtr.writerow(r)
    rcol = ["family", "strategy", "day", "start_funds", "income_res", "income_shop", "income_other", "income_gross",
            "refund", "spend_total", "spend_by_type_sum", "expected_end", "actual_end", "diff", "gross_minus_parts",
            "net_cash_row", "cash_change"]
    with open(os.path.join(OUT, "R1162B_资金对账.csv"), "w", encoding="utf-8-sig", newline="") as f:
        wtr = csv.DictWriter(f, fieldnames=rcol)
        wtr.writeheader()
        for r in recs:
            wtr.writerow({k: r.get(k, "") for k in rcol})
    if battles:
        bcol = []
        for b in battles:
            for k in b:
                if k not in bcol:
                    bcol.append(k)
        with open(os.path.join(OUT, "R1162B_第十日战斗结果.csv"), "w", encoding="utf-8-sig", newline="") as f:
            wtr = csv.DictWriter(f, fieldnames=bcol)
            wtr.writeheader()
            for b in battles:
                wtr.writerow(b)
    json.dump({"summary": summary, "battles": battles, "legal_cells": len(land - plaza), "land_cells": len(land), "plaza_cells": len(plaza)},
              open(os.path.join(OUT, "collected.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("summary rows", len(summary), "with battle", sum(1 for x in summary if x.get("has_battle_report")),
          "daily rows", len(daily_all), "battles", len(battles), "legal cells", len(land - plaza), "plaza", len(plaza))
    for x in summary:
        print(" ", x["family"], x["strategy"], "battle", x.get("has_battle_report"), "days", x.get("daily_rows"),
              "end", x.get("end_funds"), "pop", x.get("final_pop"), "area", x.get("area_end_engine"), "ops", x.get("action_log_rows"))


if __name__ == "__main__":
    main()
