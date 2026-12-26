# -*- coding: utf-8 -*-
"""R12.1 parity check: formal R121Sim vs R12.0.1 B1 simulator across scenario types.

Writes R121_simulator_parity.csv (long format: one row per scenario x metric) and a JSON summary.
"""
import csv
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
for p in (HERE, os.path.join(ROOT, "Tools", "r120"), os.path.join(ROOT, "Tools", "r1201")):
    if p not in sys.path:
        sys.path.insert(0, p)

from r121lib import common as RC  # noqa: E402
from r1201lib import common as C1201  # noqa: E402
from r120lib import baseline  # noqa: E402

OUT_DIR = os.path.join(HERE, "out")
TOL = 0.011
METRICS = [
    ("final_funds", "现金", "final_funds"),
    ("final_stock", "库存", "final_stock"),
    ("final_pop", "人口", "final_pop"),
    ("total_income", "总收入", "total_income"),
    ("total_spend", "总支出", "total_spend"),
    ("total_refund", "总返还", "total_refund"),
    ("total_sold", "总销量", "total_sold"),
    ("total_unsold", "未售出", "total_unsold"),
    ("combo_count", "组合数", "r120.combo_count"),
    ("move_fee", "搬迁费", "r120.move_fee"),
]


def _get(summ, path):
    cur = summ
    for k in path.split("."):
        if not isinstance(cur, dict):
            return 0.0
        cur = cur.get(k, 0.0)
    return cur


def _replay(sim, actions, ticks, setup=None):
    sim.free_mode = True
    if setup:
        if "funds" in setup:
            sim.funds = float(setup["funds"])
            sim.day_stats["start_funds"] = sim.funds
        if "stock" in setup:
            sim.stock = float(setup["stock"])
            sim.day_stats["start_stock"] = sim.stock
    by_t = {}
    for a in actions:
        by_t.setdefault(int(a["t"]), []).append(a)
    for t in range(ticks):
        for a in by_t.get(t, []):
            op = a["op"]
            if op == "place":
                sim.place(a["bid"], int(a["x"]), int(a["y"]), crop=a.get("crop"),
                          is_true=bool(a.get("is_true")), free=bool(a.get("free")))
            elif op == "move":
                sim.move(int(a["uid"]), int(a["x"]), int(a["y"]))
            elif op == "demolish":
                sim.demolish(int(a["uid"]))
            elif op == "set_crop":
                sim.set_crop(int(a["uid"]), a["crop"])
        sim._tick(None)
    sim._finalize_game()
    return sim


def _pair(playthrough):
    r121 = RC.R121Sim(RC.load_formal_map(), RC.formal_data_r12(), playthrough=playthrough,
                      flags=RC.B1_FLAGS, params=RC.B1_PARAMS, init_fountain=True)
    b1 = C1201.make_sim(config="B1", tutorial=False, playthrough=playthrough)
    return r121, b1


def _road_base(t=0):
    acts = []
    for x in range(30, 44, 2):
        acts.append({"t": t, "op": "place", "bid": "road", "x": x, "y": 44})
    for y in range(44, 74, 2):
        acts.append({"t": t, "op": "place", "bid": "road", "x": 44, "y": y})
    return acts


def _place(t, bid, x, y, **kw):
    d = {"t": t, "op": "place", "bid": bid, "x": x, "y": y}
    d.update(kw)
    return d


def custom_scenarios(uid_probe):
    s = {}
    base = _road_base()
    s["combo_country_market_antifarm"] = {
        "type": "combo_rebate_antifarm", "playthrough": 1, "ticks": 260,
        "actions": base + [_place(0, "farm", 46, 46), _place(0, "ranch", 46, 50), _place(0, "market", 46, 56),
                           {"t": 200, "op": "demolish", "uid": uid_probe["farm"]},
                           _place(200, "farm", 46, 46), _place(202, "road", 28, 44)],
        "setup": {"funds": 20000}, "expect": "anti_farm",
        "note": "B1 模拟器按建筑 uid 付组合返还（拆后重建再铺路触发重算会再付 6.9），R12.1 每种组合只返一次（有意反刷取修正）。",
    }
    s["combo_last_placed_production"] = {
        "type": "dirty_routes_detection", "playthrough": 1, "ticks": 220,
        "actions": base + [_place(2, "stall", 46, 44), _place(2, "bakery", 46, 50),
                           _place(20, "orchard", 46, 56)],
        "setup": {"funds": 20000}, "expect": "dirty_routes_fix",
        "note": "生产建筑最后放置：B1 模拟器未置 dirty_routes，组合漏判；R12.1 每次重算路网并识别组合。",
    }
    s["combo_expiry_on_production_move"] = {
        "type": "dirty_routes_detection", "playthrough": 1, "ticks": 220,
        "actions": base + [_place(2, "stall", 46, 44), _place(2, "bakery", 46, 50),
                           _place(2, "orchard", 46, 56),
                           {"t": 20, "op": "move", "uid": uid_probe["orchard"], "x": 56, "y": 64}],
        "setup": {"funds": 20000}, "expect": "dirty_routes_fix",
        "note": "生产建筑移出组合距离：B1 模拟器路网未重算导致组合未失效；R12.1 正确失效并撤销奖励。",
    }
    s["move_fee_quota_and_rollover"] = {
        "type": "move_fee", "playthrough": 1, "ticks": 150,
        "actions": base + [_place(2, "stall", 46, 44),
                           {"t": 10, "op": "move", "uid": uid_probe["stall"], "x": 46, "y": 48},
                           {"t": 11, "op": "move", "uid": uid_probe["stall"], "x": 46, "y": 52},
                           {"t": 130, "op": "move", "uid": uid_probe["stall"], "x": 46, "y": 56}],
        "setup": {"funds": 20000}, "expect": "exact",
        "note": "每日首次免费，同日第二次收 5% 造价；次日重置免费额度。",
    }
    s["data_overrides_build_and_operate"] = {
        "type": "data_overrides", "playthrough": 1, "ticks": 260,
        "actions": base + [_place(2, "stilt_house", 46, 46), _place(2, "villa", 50, 46),
                           _place(2, "pottery_shop", 58, 46), _place(2, "coastal_restaurant", 58, 50)],
        "setup": {"funds": 20000}, "expect": "exact",
        "note": "4 项数据覆盖（高脚屋 330/coast_pop 5、别墅 300、陶艺店 46、海鲜餐厅 24）：B1 与 R12.1 同时加载。",
    }
    s["ngplus_true_and_normal_mix"] = {
        "type": "ngplus_true", "playthrough": 2, "ticks": 260,
        "actions": base + [_place(2, "harbor_hut", 46, 44, is_true=True), _place(2, "stall", 46, 50, is_true=True),
                           _place(2, "farm", 46, 54), _place(2, "orchard", 56, 60)],
        "setup": {"funds": 20000}, "expect": "exact",
        "note": "二周目真建筑与普通建筑混建：真建筑计入组合且造价倍率一致。",
    }
    return s


def _probe_uids():
    r121, _ = _pair(1)
    r121.free_mode = True
    r121.funds = 50000
    r121.day_stats["start_funds"] = 50000
    uids = {}
    for a in _road_base():
        r121.place(a["bid"], a["x"], a["y"], quiet=True)
    for bid, x, y in (("farm", 46, 46), ("ranch", 46, 50), ("market", 46, 56)):
        b = r121.place(bid, x, y, quiet=True)
        uids[bid] = b.uid if b else -1
    r121, _ = _pair(1)
    r121.free_mode = True
    r121.funds = 50000
    r121.day_stats["start_funds"] = 50000
    for a in _road_base():
        r121.place(a["bid"], a["x"], a["y"], quiet=True)
    for bid, x, y in (("stall", 46, 44), ("bakery", 46, 50), ("orchard", 46, 56)):
        b = r121.place(bid, x, y, quiet=True)
        uids[bid] = b.uid if b else -1
    return uids


def _val(sim, key, path):
    if key == "combo_count":
        return len(getattr(sim, "_combo_instances", []) or [])
    if key == "move_fee":
        return float(sim.r120_flow.get("move_fee", 0.0))
    return float(_get(sim.summary_data, path))


def classify(diff, scenario_expect, metric):
    if abs(diff) <= TOL:
        return "exact"
    if scenario_expect == "anti_farm" and metric == "combo_count":
        return "simulator_gap_fix_dirty_routes"
    if scenario_expect == "anti_farm":
        return "intended_anti_farm_rule_change"
    if scenario_expect == "dirty_routes_fix":
        return "simulator_gap_fix_dirty_routes"
    return "unexpected_diff"


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    cases_dir = os.path.join(OUT_DIR, "parity_cases")
    cases = baseline.build_parity_cases(cases_dir)
    scenarios = []
    for c in cases:
        scenarios.append({
            "name": c["name"], "type": "r1201_parity_case", "playthrough": int(c.get("playthrough", 1)),
            "ticks": int(c.get("ticks", 1080)), "actions": c.get("actions", []), "setup": c.get("setup"),
            "expect": "exact", "note": "沿用 R12.0.1 B1 旧 fixture 场景脚本（" + str(c.get("name")) + "）",
        })
    uids = _probe_uids()
    for name, sc in custom_scenarios(uids).items():
        sc["name"] = name
        scenarios.append(sc)

    rows = []
    summary = {}
    for sc in scenarios:
        r121, b1 = _pair(sc["playthrough"])
        sr = _replay(r121, sc["actions"], sc["ticks"], sc.get("setup"))
        sb = _replay(b1, sc["actions"], sc["ticks"], sc.get("setup"))
        overall = "exact"
        for key, label, path in METRICS:
            vr, vb = _val(sr, key, path), _val(sb, key, path)
            d = vr - vb
            cls = classify(d, sc["expect"], key)
            if cls != "exact" and overall == "exact":
                overall = cls
            rows.append({
                "scenario": sc["name"], "scenario_type": sc["type"], "ticks": sc["ticks"],
                "metric": key, "metric_label": label, "r121": round(vr, 4), "b1_simulator": round(vb, 4),
                "diff": round(d, 4), "tolerance": TOL, "classification": cls,
                "expect": sc["expect"], "note": sc["note"],
            })
        summary[sc["name"]] = {"type": sc["type"], "r121": {k: round(_val(sr, k, p), 4) for k, _, p in METRICS},
                               "b1": {k: round(_val(sb, k, p), 4) for k, _, p in METRICS},
                               "classification": overall, "expect": sc["expect"]}
        print(f"{sc['name']:34s} {overall:32s} r121_funds={sr.summary_data['final_funds']:10.2f} b1_funds={sb.summary_data['final_funds']:10.2f}")

    csv_path = os.path.join(OUT_DIR, "R121_simulator_parity.csv")
    with open(csv_path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    with open(os.path.join(OUT_DIR, "R121_simulator_parity_summary.json"), "w", encoding="utf-8") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    unexpected = [s["name"] for s in scenarios if summary[s["name"]]["classification"] == "unexpected_diff"]
    print("scenarios=", len(scenarios), "rows=", len(rows), "unexpected=", unexpected)
    return 0 if not unexpected else 1


if __name__ == "__main__":
    sys.exit(main())
