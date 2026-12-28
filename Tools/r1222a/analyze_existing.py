# -*- coding: utf-8 -*-
"""Phase A/B/D static evidence: full9 re-audit, six-strategy summary, slot probe, metric dictionary."""
import csv
import collections
import json
import os
import statistics
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221"))
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221_ab"))
from r120lib import baseline, metrics as RM, policies  # noqa: E402
from r1221lib import overrides as OV  # noqa: E402

OUT = os.path.join(L.RAW, "analysis")
os.makedirs(OUT, exist_ok=True)
DOCS = L.DOCS
os.makedirs(DOCS, exist_ok=True)


def full9_audit():
    raw_path = os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json")
    raw = L.load_json(raw_path)
    state = raw["engine"]
    sim = L.state_to_sim(state)
    m = L.sim_metrics(sim)
    daily = raw["daily"]
    rows = []
    for r in daily:
        rows.append({k: r.get(k) for k in (
            "day", "funds", "gross_income", "gross_res", "gross_shop", "spend", "refund", "net_cash",
            "pop", "stock", "cap", "prod", "harbor_goods", "life", "sold", "waste", "life_short",
            "unsold", "shortage_seconds", "shortage_events", "building_count", "area", "actions",
            "failed_actions", "wait_can_buy", "wait_broke", "cooldown_ticks", "available_types_count",
            "built_types_count", "counts", "income_by_type", "sold_by_type", "prod_by_type")})
    actions_per_day = [r["actions"] for r in daily]
    bench_failed = True
    out = {
        "raw_path": raw_path, "raw_sha256": L.sha256(raw_path),
        "build_meta": raw["meta"], "summary": raw["summary"],
        "final_metrics_from_python_state": m,
        "daily": rows,
        "stats": {
            "day9_funds": raw["summary"]["funds"], "day9_pop": raw["summary"]["population"],
            "building_count_total": raw["summary"]["building_count"],
            "non_road_buildings_summary": raw["summary"]["non_road_buildings"],
            "road_buildings": raw["summary"]["road_buildings"], "road_cells": raw["summary"]["road_cells"],
            "functional_nonroad_nonfountain_non_scenery": m["functional_active"],
            "scenery_active": m["scenery_active"],
            "actions_total": m["actions"], "actions_per_day": actions_per_day,
            "zero_action_days": [r["day"] for r in daily if r["actions"] == 0],
            "coverage_total": m["coverage_total"], "occupied": m["occupied"],
            "legal_buildable": m["legal_buildable"], "empty": m["empty"],
            "total_spend": raw["summary"]["cumulative_spend"],
            "cumulative_income": raw["summary"]["cumulative_income"],
            "coverage_gain_per_action": round(m["occupied"] / max(1, m["actions"]), 3),
            "pop_per_action": round(m["pop"] / max(1, m["actions"]), 3),
            "spend_per_action": round(raw["summary"]["cumulative_spend"] / max(1, m["actions"]), 2),
            "leftover_funds_pct_of_cumulative_income": round(100.0 * raw["summary"]["funds"] / max(1e-9, raw["summary"]["cumulative_income"]), 2),
        },
        "state_events_n": len(state.get("events") or []),
    }
    return out


def baseline_summary():
    rows = L.load_json(os.path.join(L.BASE, "docs", "r1221", "raw", "baseline_runs.json"))
    by = collections.defaultdict(list)
    for r in rows:
        by[r.get("strategy") or r.get("arm_id")].append(r)
    out = {}
    keys = ["coverage_total", "final_funds", "final_pop", "final_nonroad", "final_buildings", "actions",
            "road_cells", "final_area", "total_income", "total_spend", "policy_fails", "failed_actions",
            "served_rate", "richness", "moves"]
    for st, rs in by.items():
        rec = {"n": len(rs)}
        for k in keys:
            vals = [float(r.get(k) or 0) for r in rs]
            rec[k] = {"mean": round(statistics.mean(vals), 4), "std": round(statistics.stdev(vals), 4) if len(vals) > 1 else 0.0,
                      "min": round(min(vals), 4), "max": round(max(vals), 4)}
        cov = rs[0]["coverage_detail"]
        rec["road_share_occupied"] = round(statistics.mean(float(r["coverage_detail"]["counts"]["road"]) / max(1, r["coverage_detail"]["occupied"]) for r in rs), 4)
        rec["empty_components"] = round(statistics.mean(float(r["coverage_detail"]["empty_components"]) for r in rs), 2)
        rec["largest_empty_component"] = round(statistics.mean(float(r["coverage_detail"]["largest_empty_component"]) for r in rs), 2)
        rec["dead_corner_cells"] = round(statistics.mean(float(r["coverage_detail"]["dead_corner_cells"]) for r in rs), 2)
        cnt = collections.defaultdict(list)
        for r in rs:
            for k, v in (r.get("counts") or {}).items():
                cnt[k].append(int(v))
        rec["mean_counts"] = {k: round(statistics.mean(v), 2) for k, v in sorted(cnt.items())}
        cat_cells = collections.defaultdict(list)
        for r in rs:
            cd = r["coverage_detail"]["counts"]
            tot = sum(cd.values())
            for c in ("residence", "commerce", "production", "public", "scenery", "road"):
                cat_cells[c].append(cd[c] / max(1, tot))
        rec["cell_share"] = {k: round(statistics.mean(v), 4) for k, v in cat_cells.items()}
        out[st] = rec
    return out


def slot_probe():
    sim_data, policy_data, ctx = OV.build_context({})
    blocks, parents = OV.load_skeleton("base")
    slots = policies._slots()
    W, H, legal = L.C.legal_cells()
    data = policy_data
    cell_union = {}
    per_bid = {}
    for bid, lst in slots.items():
        if bid in ("fountain",):
            continue
        d = data["by_id"].get(bid)
        if not d:
            continue
        w, h = d["w"], d["h"]
        s_cells = set()
        for s in lst:
            for yy in range(s["y"], s["y"] + h):
                for xx in range(s["x"], s["x"] + w):
                    i = yy * W + xx
                    if i in legal:
                        s_cells.add(i)
        per_bid[bid] = {"slots": len(lst), "area": w * h, "union_legal_cells": len(s_cells)}
        for i in s_cells:
            cell_union.setdefault(i, set()).add(bid)
    road_union = set()
    for bi, (rx, ry) in enumerate(blocks):
        for dx in (0, 1):
            for dy in (0, 1):
                i = (ry + dy) * W + (rx + dx)
                if i in legal:
                    road_union.add(i)
    all_nonroad_union = set(cell_union)
    out = {
        "legal_cells": len(legal), "skeleton_blocks": len(blocks),
        "skeleton_road_cells": len(road_union),
        "nonroad_slot_union_cells": len(all_nonroad_union),
        "nonroad_slot_union_pct_legal": round(100.0 * len(all_nonroad_union) / len(legal), 2),
        "nonroad_plus_road_union_cells": len(all_nonroad_union | road_union),
        "nonroad_plus_road_union_pct_legal": round(100.0 * len(all_nonroad_union | road_union) / len(legal), 2),
        "legal_cells_not_touchable_by_any_nonroad_slot": len(legal - all_nonroad_union),
        "per_bid": per_bid,
    }
    return out, slots


def full9_slot_membership(slots):
    raw = L.load_json(os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json"))
    rows = []
    in_slot = 0
    total = 0
    for b in raw["engine"]["buildings"]:
        if b["bid"] in ("fountain", "road"):
            continue
        total += 1
        sl = slots.get(b["bid"]) or []
        hit = any(s["x"] == b["x"] and s["y"] == b["y"] for s in sl)
        if hit:
            in_slot += 1
        rows.append({"uid": b["uid"], "bid": b["bid"], "x": b["x"], "y": b["y"], "in_python_slot_list": hit})
    return {"total_nonroad": total, "in_python_slot_list": in_slot,
            "outside_examples": [r for r in rows if not r["in_python_slot_list"]][:30], "rows": rows}


def baseline_final_empty_slot_gap(slots):
    rows = L.load_json(os.path.join(L.BASE, "docs", "r1221", "raw", "baseline_runs.json"))
    r0 = [r for r in rows if r.get("strategy") == "balanced" and r.get("seed") == 5101][0]
    sim_data, policy_data, ctx = OV.build_context({})
    sim = L.C.make_sim(config="B1", data=sim_data)
    sim.day = 9
    sim.funds = 1e9
    for row in r0["layout"]:
        uid, bid, x, y, w, h, state = row
        if bid in ("fountain", "road"):
            continue
        b = sim.place(bid, int(x), int(y), quiet=True)
    sim._recompute()
    W, H, legal = L.C.legal_cells()
    occupied = set()
    for b in sim.buildings:
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                occupied.add(yy * W + xx)
    empty_legal = legal - occupied
    reachable = set()
    valid_slots = 0
    per_bid_valid = {}
    for bid, lst in slots.items():
        d = sim.by_id.get(bid)
        if not d or not sim.unlocked(bid) or bid in ("fountain",):
            continue
        w, h = d["w"], d["h"]
        nok = 0
        for s in lst:
            if sim.can_place(bid, s["x"], s["y"]):
                nok += 1
                valid_slots += 1
                for yy in range(s["y"], s["y"] + h):
                    for xx in range(s["x"], s["x"] + w):
                        i = yy * W + xx
                        if i in empty_legal:
                            reachable.add(i)
        per_bid_valid[bid] = nok
    # count all legal valid placements of representative buildings anywhere (no slot list)
    anywhere = {}
    for bid in ("stone_house", "garden_cabin", "harbor_hut", "big_tree", "farm"):
        d = sim.by_id.get(bid)
        if not d:
            continue
        w, h = d["w"], d["h"]
        n = 0
        for yy in range(0, H - h + 1, 1):
            for xx in range(0, W - w + 1, 1):
                if sim.can_place(bid, xx, yy):
                    n += 1
        anywhere[bid] = n
    out = {
        "seed": 5101, "actions": r0.get("actions"), "final_funds": r0.get("final_funds"),
        "final_nonroad": r0.get("final_nonroad"), "coverage_total": r0.get("coverage_total"),
        "empty_legal_cells": len(empty_legal),
        "valid_slot_count_unlocked": valid_slots,
        "valid_slot_per_bid": per_bid_valid,
        "empty_legal_reachable_by_valid_slots": len(reachable),
        "empty_legal_reachable_pct": round(100.0 * len(reachable) / max(1, len(empty_legal)), 2),
        "valid_placements_anywhere_no_slot_list": anywhere,
    }
    return out


def metric_dict(slots, probe):
    P = "Tools/r1201/r1201lib/common.py"
    PM = "Tools/r120/r120lib/metrics.py"
    PE = "Tools/EconomyR3/econlab/engine.py"
    PP = "Tools/r120/r120lib/policies.py"
    FE = "Tools/r120/r120lib/features.py"
    C1 = "Assets/Scripts/EconomyR3/ER3Engine.cs"
    C2 = "Assets/Scripts/EconomyR3/EconomyR3Runtime.cs"
    C3 = "Assets/Scripts/BuildManager.cs"
    C4 = "Assets/Scripts/MobileUIR5/R5PlacementUi.cs"
    C5 = "Assets/Scripts/MobileUIR5/R5ScenarioRunner.Full9.cs"
    rows = [
        ("day / t / funds / stock", f"{PE} Sim.t/day/funds/stock; export_state", f"{C1} ER3Engine.t/day/funds/stock; ExportState", "一致", "同一schema econlab-state-2；Unity存档economyR3State.engine可被Python Sim.from_state直接加载（需将map kind unity_sample_scene映射为r55地图）", "否"),
        ("population", f"{PE} total_pop()=sum(active_res b.b['pop']); {P} summarize final_pop", f"{C1} TotalPop()/summary population；full9 raw summary.population", "一致", "均按已完工且接路住宅的有效pop求和；已验证full9最终状态32一致", "否"),
        ("building_count(总建筑数)", f"{P} summarize final_buildings=len(sim.buildings)", "full9 raw summary.building_count；engine daily.building_count", "一致", "均含道路与喷泉", "否"),
        ("final_nonroad vs non_road_buildings", f"{P} summarize: state==1且非道路非喷泉（含景观/装饰）", "full9 raw summary.non_road_buildings=building_count-road_buildings（含喷泉与装饰）", "不一致", "Python不含喷泉；Unity含喷泉；两者都含装饰。full9: Unity=34（含喷泉1+装饰23+功能10）/Python同状态=33。历史R12.2.0/R12.2.1用Python 139-141 nonroad对比Unity 51总建筑，口径错位", "是：直接造成‘141 vs 51’的夸大；应对齐functional或total口径"),
        ("functional buildings(非道路非喷泉非景观)", "派生：final_nonroad - scenery_active（Python counts中scenery类）", "派生：summary.counts中cat in residence/commerce/production/public", "派生一致（需按cat而非bid）", "历史报告未单独给此口径；以full9为例Unity功能建筑13 vs Python balanced 30种子约139（其中含约?带装饰均为0）", "是：真正可比的是功能建筑数（full9=13）"),
        ("decoration / scenery count", f"{P} summarize counts[cat=scenery]；R1221 decor_metrics", "full9 raw summary.decoration_count=0；daily.counts含big_tree/flowerbed/lamp", "不一致", "Unity summary.decoration_count固定0，未统计big_tree/flowerbed/lamp/bench等scenery（full9实有23个scenery但decoration_count=0）", "否（未被历史结论引用），但易误读"),
        ("road_blocks / road_buildings", f"{PM} coverage.road_tiles=count(b.is_road)；road_metrics.road_blocks", "full9 summary.road_buildings；engine buildings bid==road", "一致", "均为2×2路块实例数", "否"),
        ("road_cells", f"{PM} coverage.counts.road（按占地格统计合法格）", "full9 summary.road_cells；coverage由布局按格重算", "一致", "full9=68格=17块×4", "否"),
        ("legal_buildable / occupied / coverage_total", f"{P} legal_cells: LAND且不在plaza集合; {PM} coverage()", "无内建coverage；需由ExportState+同地图重算（本报告用Python同算法）", "定义可对齐（派生）", "Unity runtime无coverage字段；必须注明为派生指标。合法地4729格=LAND5073-广场344", "否（重算后一致）"),
        ("coverage_functional", f"{PM} coverage(): counts(res+com+prod+public)/legal", "派生：同公式", "派生一致", "含public不含scenery与road", "否"),
        ("empty_components / largest_empty_component / dead_corner_cells", f"{PM} coverage(): 合法空格4邻接BFS连通块；dead_corner=size<=4的块格数", "Unity无内建；须派生", "仅Python有定义", "‘死角落’不是游戏内置概念，是R12.2.1分析指标；Unity需从快照布局重算", "否（但历史结论全为Python派生）"),
        ("actions（操作数）", f"{PE} place/demolish/move/set_crop各+1；{PE} build_road_path整条路径+1（最多8路块=32格）", f"{C1} Place每栋/每路块+1；BuildRoadPath整条+1（UI不调用）；{C3} ExternalCommitRoadPath逐格TryPlaceRoadAt→PlaceBuildingInternal→EnginePlace，每路块+1；{C4} OnConfirmClick", "不一致", "Python一条铺路指令只计1次动作（build_road_path, engine.py:519-532）；Unity正式UI每次确认路径对每个2×2路块各计1次动作（BuildManager.cs:2698-2756,672-690,1447-1495）。同场景下Unity动作数显著高于Python（历史结论未计入）", "是：R12.2.1动作上限/覆盖率增益结论基于Python计法"),
        ("order_interval（下单间隔）", f"{FE} R120Sim._tick: 仅当t>=next_order_at才调strategy.act，之后next_order_at=t+order_interval（5s→约24动作/日）；{PP} TownStrategy.act", f"{C1} Tick: order_interval仅用于统计cooldown_ticks（t0-acted_at<order_interval-EPS），不阻止Place；{C2} EnginePlace无门禁；{C4} OnConfirmClick无冷却", "不一致", "Python把order_interval当策略动作硬门禁（策略层）；Unity把它当统计口径，引擎/UI无动作间隔或每日上限；真实玩家/脚本计划可随时确认，只有UI操作耗时与资金等待", "是：R12.2.1 A1/A2把5s当硬约束，实为模拟器策略假设，不是正式规则"),
        ("remaining operations today / daily action limit", "Python无引擎内上限；AB/R1221以floor(119/order_interval)+1估计理论上限，A2实验用strategy.daily_cap", "Unity无每日动作次数上限概念；raw daily无该字段", "不一致", "Unity不存在‘今日剩余操作次数’；只有策略cadence与资金/解锁等待", "是"),
        ("failed_actions / policy_fails", f"{PE} note_failed()由策略deny触发；{PP} st.stats['fails']为策略尝试失败计数", f"{C3} NoteR3Deny→engine.NoteFailed（预览/确认被拒时）；raw failed_actions", "部分一致但触发路径不同", "Unity的deny多数在UI预览/点击被拒；Python策略try_place失败不一定调用note_failed", "否"),
        ("purchase price / cost（造价）", f"{P} config_spec('B1')=formal_data+4项override: stilt_house.cost330, villa.income300, pottery_shop.price46, coastal_restaurant.sales24", "Assets/Resources/EconomyR3/r12_rules.json 同4项overrides，ER3R12Rules.cs:99-121 ApplyOverrides", "一致", "数值逐项一致；B1与r12_rules version R12.1一致", "否"),
        ("income（住宅/商业收入、售价、销量）", f"{PE} _tick shopping/residential 与 R120Sim M1/M2/B1", f"{C1} Tick TickShoppingR12/住宅收入；ER3R12Rules Decay", "规则参数一致；需回放验证数值", "M1-C c_dist=12 stack=independent_cap、M2-C range20 halflife10 exp、4 overrides一致；R12.1.4 parity 7/7及本报告回放进一步核验", "待回放结果"),
        ("shop capacity / service distance / road decay", f"{PM} coverage; {FE} M2-C reach decay; {PE} _compute_routes", f"{C1} ComputeRoads/ComputeRoutesR12/R12Rules.Decay", "一致（同参数）", "均以喷泉相邻广场为根、4邻接BFS，根道路距离衰减 0.5^((d-1)/10)", "否"),
        ("unlock conditions", f"{PE} unlocked(bid): d['day']<=self.day, ng_only, free_mode", f"{C1} Unlocked(bid)", "一致", "读取同一r2_rec_config.json的day字段", "否"),
        ("fountain forbidden zone / plaza", f"{PM} PLAZA_CELLS 344格; policies site checks; engine fz.hits_plaza", f"{C1} CanPlace FountainZone / IsPlazaCell / IsAdjacentToPlaza", "一致", "均以344格广场禁区为不可建；合法可建4729", "否"),
        ("footprint / rotation", f"{PE} place(bid,x,y)无rot参数；仅B4实验用__r90孪生定义", f"{C1} Place(bid,x,y,rot) + Footprint(rot)；{C3} PreviewState 0/1旋转R56Storefront/R55Orientable", "不一致", "Python引擎无rot参数，历史策略只试rot=0；Unity玩家可按R旋转非方形建筑（w/h互换）。B4仅模拟孪生槽位且+0.31pp", "是（较小，B4已量化）"),
        ("candidate slots / available_slots", f"{PP} _slots(): 基于300路块骨架、保留每块4格、非渔业槽必须全LAND且邻接骨架block；TownStrategy只在候选列表选点", f"{C1}/{C2} 无slot概念；CanPlaceBuilding/CanPlace检查任意合法footprint；{C3}预览可落任意合法格", "不一致", f"Python候选槽位并集仅覆盖{probe['nonroad_slot_union_pct_legal']}%合法地（{probe['nonroad_slot_union_cells']}/{probe['legal_cells']}），加300路块后{probe['nonroad_plus_road_union_pct_legal']}%；Unity玩家可在任何合法格建造（full9中多栋位于Python槽位表之外）", "是：解释‘资金充足仍大量空地/无法填满’的主因之一"),
        ("construction state / build_time", f"{PE} place: state=0, finish=t+build_time(5s, stall 1s, fast_build1); pending heap; _tick完工", f"{C1} Place/Tick: state=0, finish=t+d.fast_build?stall_build_time:build_time; pending heap", "一致", "回放验证；state=0施工中不计收入", "否"),
        ("tutorial placement", f"{P} make_sim→baseline.place_tutorial: 固定road(25,44)/stall(27,44)/harbor_hut(26,40)，actions=3", f"{C5} DriveEntryFlow: 搜索首个邻广场合法road格，再放harbor_hut/stall；full9观测到同坐标", "结果一致（本例）；机制不同", "Python硬编码坐标；Unity动态搜索，换地图/规则后可能不同", "否（本图一致）"),
        ("day settlement fields（每日资金结算）", PE + " _finalize_day: daily[{day,funds,gross_*,spend,refund,net_cash,pop,stock,cap,prod,life,sold,waste,life_short,unsold,...,actions,building_count,counts,…}]", C1 + " FinalizeDay → daily 同字段（raw full9 daily 43键）", "一致", "字段同名同义，full9 raw daily可直接与Python daily对齐", "否"),
        ("buy frequency / first_build_day", f"{PE} bought_normal/bought_true, first_build_day / true_first_day", f"{C1} bought_normal/bought_true/first_build_day（ExportState同名字段）", "一致", "full9 raw engine含first_build_day；daily.built_types_count=15", "否"),
        ("tutorial/natural semantic: full9 = natural play?", "历史对比把full9当‘真实自然游玩’", f"{C5} Full9Plan 固定34项脚本（17路块+11功能/装饰+20大树，第5/7/8/9日0动作，bench失败，Day9剩3625金）", "不成立", "full9是固定最小脚本计划，非玩家真实游玩：仅13栋功能建筑、行动集中在Day1-4+Day6，Day6后不再操作；与‘资金/规则限制’无关", "是：R12.2.0/12.2.1的‘73.5%来源’结论将full9当自然玩家基线，需降级"),
        ("unified snapshot field: day", "export_state.day / save.daily", "ExportState.day; savegame.json economyR3State.engine.day; raw.engine.day", "一致", "", "否"),
        ("unified snapshot field: money", "sim.funds", "engine.funds（R3经济金币，与GameManager.money同步）", "一致", "注意raw.summary.funds与engine.funds同；save顶层money为旧货币字段", "否"),
        ("unified snapshot field: buildings", "export_state.buildings[{uid,bid,x,y,state,finish_at,paid,crop,is_gift,is_true,...}]".replace("{", "(").replace("}", ")"), "ExportState.buildings 同schema；raw.engine.buildings", "一致", "可直接互相解析", "否"),
        ("unified snapshot field: roads", "buildings bid==road (2×2 blocks)", "同左", "一致", "", "否"),
        ("unified snapshot field: occupancy", "sim.occ / coverage.occupied/counts", "无独立字段；由buildings+地图派生", "派生可对齐", "", "否"),
        ("unified snapshot field: building_states", "buildings.state(0施工/1营业) + finish_at", "同左 + pending heap", "一致", "", "否"),
        ("unified snapshot field: income/expenses", "flow{income_res,income_shop,spend,...}, daily", "flow/day_stats/daily 同字段；raw.daily", "一致", "", "否"),
        ("unified snapshot field: available_slots", "policies._slots()候选表（非引擎概念）", "无对应概念；Unity=任意合法格可建", "不存在统一口径", "若要快照含available_slots，必须标注为Python策略候选数，不能与Unity自由度混比", "是"),
        ("unified snapshot field: construction_queue", "sim.pending [(finish_at,uid)]", "engine.pending [(finish_at,uid)]；ExportState未单列，可由state==0建筑重建", "一致（派生）", "", "否"),
    ]
    cols = ["metric", "python_definition", "csharp_definition", "consistent", "discrepancy_reason", "affects_historical_conclusions"]
    path = os.path.join(DOCS, "01_指标口径字典.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(cols)
        for r in rows:
            w.writerow(r)
    return [dict(zip(cols, r)) for r in rows]


def main():
    f9 = full9_audit()
    bs = baseline_summary()
    probe, slots = slot_probe()
    mem = full9_slot_membership(slots)
    gap = baseline_final_empty_slot_gap(slots)
    md = metric_dict(slots, probe)
    out = {"full9_audit": f9, "baseline_summary": bs, "slot_probe": probe,
           "full9_slot_membership": {k: v for k, v in mem.items() if k != "rows"},
           "baseline_final_empty_slot_gap": gap, "metric_dict": md}
    L.dump_json(os.path.join(OUT, "existing.json"), out)
    print(json.dumps({
        "full9_stats": f9["stats"], "full9_metrics_sample": {k: f9["final_metrics_from_python_state"][k] for k in ("coverage_total", "occupied", "empty_components", "functional_active", "scenery_active", "nonroad_nonfountain_active")},
        "slot_probe": {k: v for k, v in probe.items() if k != "per_bid"},
        "full9_slot_membership": {"total_nonroad": mem["total_nonroad"], "in_python_slot_list": mem["in_python_slot_list"], "outside_examples": mem["outside_examples"][:8]},
        "gap": gap,
    }, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
