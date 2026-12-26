# -*- coding: utf-8 -*-
"""R12.0 reporting: aggregate phase JSONL results into required CSV/JSON/Markdown deliverables."""
import csv
import json
import os
import sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from r120lib import experiments as ex  # noqa: E402

FULL = os.path.join(ROOT, "_r120", "full")
RES = os.path.join(HERE, "results")
PHASES = ["baseline_plans", "m1", "m2", "m3", "m3paired", "m4", "m5", "skill", "freq", "daily",
          "fixed", "ablation", "search", "search_extra", "redev_scheme", "m3_overrides", "equal_rev",
          "m2_roads", "validation_holdout", "designs"]

STRATEGY_PRINCIPLE = {
    "balanced": "需求驱动：优先补足货物生产与商铺容量，再按收入最高买房；放置靠喷泉。",
    "residence": "住宅优先：生产/商铺只维持 0.8–1.05 倍需求下限，其余资金全部买收入最高住宅。",
    "commercial": "商业优先：先堆商铺销量×单价，再用住宅补人流，最后补生产。",
    "agriculture": "农业优先：保持 2 倍货物供给（农场种南瓜/果园/渔场/牧场），少量商铺与住宅。",
    "compact": "紧凑高密度：按每格面积收益选建筑，全部贴在喷泉附近。",
    "beautify": "美化导向：装饰数量按住宅+商铺的 0.7 倍配置，并优先花店/咖啡。",
    "defense": "防御射程导向：按射程²/造价铺防御建筑并最大化间距覆盖，二周目买真建筑。",
    "organic": "有机随机：按类别权重随机挑选可负担建筑，12% 概率空过。",
    "expansion": "扩张导向：先沿骨架向外铺路，再优先大型建筑并放在远端。",
    "mixed_city": "混合城市：逐个补齐所有解锁建筑类型（含 32 种 R61 装饰）一次。",
    "premium": "高端导向：存钱买当前解锁的最贵目标（公寓/别墅/餐厅/陶艺/钟楼/瞭望塔）。",
    "district": "分区聚集：同类别建筑放在已有同类建筑旁边形成片区。",
    "combo": "组合导向：锁定一个组合配方，逐个补齐成员并靠近已有成员放置。",
    "redevelopment": "改造导向：前 4 日均衡发展，第 5 日起周期性搬迁远处建筑/替换低阶建筑。",
    "cheap_spam": " cheapest_spam：每次只买当前最便宜的非装饰建筑（农场/海港小屋/摊位）。",
    "road_exploit": "道路拉长：先铺 40 段以上道路链，再把建筑放在最远端测试道路机制。",
}
STRATEGY_PRINCIPLE["cheap_spam"] = "廉价刷量：每次只买当前最便宜的非装饰建筑（农场/海港小屋/摊位）。"


def load_all():
    data = {}
    for ph in PHASES:
        rs = ex.load_phase(ph)
        # ex.load_phase reads from ex.RES, but we may not have set it; load directly
        p = os.path.join(FULL, "results", ph + ".jsonl")
        if os.path.exists(p):
            rs = []
            with open(p, encoding="utf-8") as f:
                for line in f:
                    try:
                        rs.append(json.loads(line))
                    except Exception:
                        pass
        data[ph] = rs
    return data


def jload(path):
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    return None


def mean(xs):
    xs = [x for x in xs if isinstance(x, (int, float))]
    return sum(xs) / len(xs) if xs else 0.0


def r2(x):
    return round(x, 2) if isinstance(x, (int, float)) else x


def write_csv(name, rows, cols):
    os.makedirs(RES, exist_ok=True)
    p = os.path.join(RES, name)
    with open(p, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in cols})
    return p


def build():
    data = load_all()
    metrics_dir = os.path.join(FULL, "metrics")
    stats = {}
    # ---------- strategy comparison ----------
    abl = [r for r in data["ablation"] if r.get("kind") == "strategy" and "error" not in r]
    base_cfg = ex.ablation_flags(0)[0]
    full_cfg = ex.ablation_flags(15)[0]
    base_rows = [r for r in abl if r.get("config") == base_cfg]
    full_rows = [r for r in abl if r.get("config") == full_cfg]
    strat_rows = []
    from r120lib import policies
    for s in policies.STRATEGIES:
        br = [r for r in base_rows if r["strategy"] == s]
        fr = [r for r in full_rows if r["strategy"] == s]
        all_r = [r for r in abl if r["strategy"] == s]
        best = max(all_r, key=lambda r: r["final_funds"]) if all_r else {}
        strat_rows.append({
            "strategy": s, "principle": STRATEGY_PRINCIPLE.get(s, ""),
            "baseline_funds_mean": r2(mean([r["final_funds"] for r in br])),
            "baseline_funds_max": r2(max([r["final_funds"] for r in br], default=0)),
            "baseline_pop_mean": r2(mean([r["final_pop"] for r in br])),
            "baseline_income_mean": r2(mean([r["total_income"] for r in br])),
            "baseline_spend_mean": r2(mean([r["total_spend"] for r in br])),
            "baseline_actions_mean": r2(mean([r["actions"] for r in br])),
            "baseline_coverage_mean": r2(mean([r["coverage_total"] for r in br])),
            "baseline_richness_mean": r2(mean([r["richness"] for r in br])),
            "baseline_combo_mean": r2(mean([r["combo_count"] for r in br])),
            "baseline_evac_mean": r2(mean([r["evac"] for r in br])),
            "full_funds_mean": r2(mean([r["final_funds"] for r in fr])),
            "full_pop_mean": r2(mean([r["final_pop"] for r in fr])),
            "full_income_mean": r2(mean([r["total_income"] for r in fr])),
            "full_combo_mean": r2(mean([r["combo_count"] for r in fr])),
            "full_coverage_mean": r2(mean([r["coverage_total"] for r in fr])),
            "full_moves_mean": r2(mean([r.get("moves", 0) for r in fr])),
            "full_move_fee_mean": r2(mean([r.get("move_fee", 0) for r in fr])),
            "best_config": best.get("config", ""), "best_funds": best.get("final_funds", ""),
            "all_configs_mean_funds": r2(mean([r["final_funds"] for r in all_r])),
            "all_configs_std_funds": r2((sum((r["final_funds"] - mean([x["final_funds"] for x in all_r])) ** 2
                                              for r in all_r) / max(1, len(all_r))) ** 0.5),
        })
    write_csv("R120_策略对比.csv", strat_rows, list(strat_rows[0].keys()) if strat_rows else [])

    # ---------- mechanism comparison ----------
    def agg_config(rows, cfg):
        rs = [r for r in rows if r.get("config") == cfg and "error" not in r]
        if not rs:
            return None
        counts = Counter()
        for r in rs:
            for k, v in (r.get("counts") or {}).items():
                counts[k] += v
        per_strat = defaultdict(list)
        for r in rs:
            per_strat[r["strategy"]].append(r["final_funds"])
        strat_means = [mean(v) for v in per_strat.values()]
        spread = (max(strat_means) - min(strat_means)) if strat_means else 0.0
        return {
            "config": cfg, "n_runs": len(rs),
            "funds_mean": r2(mean([r["final_funds"] for r in rs])),
            "funds_max": r2(max(r["final_funds"] for r in rs)),
            "pop_mean": r2(mean([r["final_pop"] for r in rs])),
            "income_mean": r2(mean([r["total_income"] for r in rs])),
            "spend_mean": r2(mean([r["total_spend"] for r in rs])),
            "actions_mean": r2(mean([r["actions"] for r in rs])),
            "coverage_mean": r2(mean([r["coverage_total"] for r in rs])),
            "combo_mean": r2(mean([r["combo_count"] for r in rs])),
            "richness_mean": r2(mean([r["richness"] for r in rs])),
            "evac_mean": r2(mean([r["evac"] for r in rs])),
            "moves_mean": r2(mean([r.get("moves", 0) for r in rs])),
            "move_fee_mean": r2(mean([r.get("move_fee", 0) for r in rs])),
            "runtime_mean": round(mean([r.get("runtime_s", 0) for r in rs]), 3),
            "strategy_funds_spread": r2(spread),
            "strategy_best": max(per_strat, key=lambda k: mean(per_strat[k])) if per_strat else "",
            "building_types_used": len(counts),
            "top_buildings": ",".join("%s:%d" % (k, v) for k, v in counts.most_common(5)),
        }
    mech_rows = []
    base_agg = agg_config(abl, base_cfg)
    mech_rows.append(dict(base_agg, group="ablation", uplift_pct=0.0))
    for i in range(16):
        name = ex.ablation_flags(i)[0]
        if name == base_cfg:
            continue
        a = agg_config(abl, name)
        if a:
            a["group"] = "ablation"
            a["uplift_pct"] = r2((a["funds_mean"] / base_agg["funds_mean"] - 1) * 100) if base_agg["funds_mean"] else 0
            mech_rows.append(a)
    extra_groups = [("m1", ["m1_C_independent_cap", "m1_C_building_once", "m1_A_independent_cap"]),
                    ("m2", ["m2_B_r20", "m2_C_r20", "m2_D_r20", "m2_E_r20"]),
                    ("m3", ["m3_B", "m3_C", "m3_D", "m3_E"]),
                    ("m4", ["m4_A", "m4_B", "m4_C", "m4_D", "m4_E", "m4_F", "m4_G", "m4_H"]),
                    ("m5", ["m5_terrain", "m5_growth_days", "m5_growth_combo", "m5_terrain_growth"])]
    for ph, cfgs in extra_groups:
        for cfg in cfgs:
            a = agg_config(data[ph], cfg)
            if a:
                a["group"] = ph
                a["uplift_pct"] = r2((a["funds_mean"] / base_agg["funds_mean"] - 1) * 100) if base_agg["funds_mean"] else 0
                mech_rows.append(a)
    write_csv("R120_机制对比.csv", mech_rows, list(mech_rows[0].keys()) if mech_rows else [])
    stats["base_agg"] = base_agg
    stats["full_agg"] = agg_config(abl, full_cfg)
    stats["ablation"] = {ex.ablation_flags(i)[0]: agg_config(abl, ex.ablation_flags(i)[0]) for i in range(16)}

    # ---------- building value (M3 paired) ----------
    paired = [r for r in data["m3paired"] if "error" not in r]
    pv = defaultdict(list)
    for r in paired:
        pv[(r["scheme"], r["target"], r["mode"])].append(r)
    pv_rows = []
    for (sch, tgt, mode), rs in sorted(pv.items()):
        pv_rows.append({"scheme": sch, "target": tgt, "mode": mode, "n": len(rs),
                        "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                        "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                        "income_mean": r2(mean([r["total_income"] for r in rs])),
                        "spend_mean": r2(mean([r["total_spend"] for r in rs])),
                        "target_count_mean": r2(mean([r["target_count"] for r in rs])),
                        "final_buildings_mean": r2(mean([r["final_buildings"] for r in rs])),
                        "moves_mean": r2(mean([r["moves"] for r in rs])),
                        "defense_cover_mean": r2(mean([r["defense_cover"] for r in rs]))})
    # deltas vs C (hold) and A
    idx = {(r["scheme"], r["target"], r["mode"]): r for r in pv_rows}
    for r in pv_rows:
        for ref in ("A", "B", "C"):
            rr = idx.get((r["scheme"], r["target"], ref))
            r["d_funds_vs_" + ref] = r2(r["funds_mean"] - rr["funds_mean"]) if rr else ""
            r["d_pop_vs_" + ref] = r2(r["pop_mean"] - rr["pop_mean"]) if rr else ""
    write_csv("R120_建筑价值.csv", pv_rows, list(pv_rows[0].keys()) if pv_rows else [])
    stats["paired_rows"] = len(paired)

    # ---------- daily ----------
    daily = data["daily"]
    dcols = ["config", "strategy", "seed", "day", "funds", "gross_income", "spend", "pop", "sold",
             "unsold", "life_short", "actions", "building_count", "wait_broke", "wait_can_buy",
             "idle_ticks", "saving_ticks"]
    write_csv("R120_逐日经营.csv", daily, dcols)

    # ---------- decision cases ----------
    dc = jload(os.path.join(metrics_dir, "decision_cases", "decision_cases.json")) or []
    dc_rows = []
    for c in dc:
        for o in c.get("options", []):
            row = {"case_id": c["case_id"], "base_strategy": c.get("base_strategy"), "day": c["day"],
                   "t": c["t"], "funds": c["funds"], "pop": c["pop"], "n_buildings": c["n_buildings"],
                   "option": o["label"], "action_spend": o.get("action_spend"),
                   "action_ops": o.get("action_ops"), "dominated": o["dominated"],
                   "dominated_by": ",".join(o["dominated_by"]),
                   "n_options": c["n_options"], "n_nondominated": c["n_nondominated"],
                   "nondominated": ",".join(c["nondominated"])}
            for k, v in o["short"].items():
                row["short_" + k] = v
            for k, v in o["long"].items():
                row["long_" + k] = v
            dc_rows.append(row)
    write_csv("R120_决策案例.csv", dc_rows, list(dc_rows[0].keys()) if dc_rows else [])
    stats["decision_cases"] = len(dc)
    stats["decision_summary"] = [{"case_id": c["case_id"], "day": c["day"], "n_options": c["n_options"],
                                  "n_nondominated": c["n_nondominated"], "nondominated": c["nondominated"]}
                                 for c in dc]

    # ---------- redevelopment value ----------
    rv = jload(os.path.join(metrics_dir, "redev_value", "redev_value_rows.json")) or []
    rv_cols = ["state_id", "seed", "day", "variant", "pure_layout", "move_ops", "buildings_added",
               "buildings_removed", "extra_spend", "pure_layout", "gain_funds_end_vs_maintain",
               "gain_income_1d_vs_maintain", "funds_end", "pop_end", "coverage_end", "day10_end",
               "oracle_gain", "best_variant"]
    write_csv("R120_改造价值.csv", rv, rv_cols)
    scheme_rows = [r for r in data.get("redev_scheme", []) if "error" not in r]
    variant_rows = [r for r in data["m4"] if r.get("kind") == "redev_variant" and "error" not in r]
    stats["redev_scheme"] = scheme_rows
    stats["redev_variant_rows"] = len(variant_rows)
    stats["redev_value_rows"] = len(rv)

    # ---------- battle ----------
    b_rows = jload(os.path.join(metrics_dir, "battle", "battle_rows.json")) or []
    b_man = jload(os.path.join(metrics_dir, "battle", "snapshots_manifest.json")) or []
    meta_by_id = {m["id"]: m for m in b_man}
    b_out = []
    for r in b_rows:
        m = meta_by_id.get(r["snap"], {})
        row = dict(r)
        row["pop_snapshot"] = m.get("pop")
        row["n_nonroad"] = m.get("n_nonroad")
        row["source"] = m.get("source")
        row["per_category"] = json.dumps(r.get("per_category"), ensure_ascii=False)
        row["per_wave"] = json.dumps(r.get("per_wave"), ensure_ascii=False)
        row["python_precheck_n"] = m.get("python_precheck_n")
        b_out.append(row)
    write_csv("R120_战斗关联.csv", b_out, list(b_out[0].keys()) if b_out else [])
    stats["battle_rows"] = len(b_rows)

    # ---------- sensitivity ----------
    sens = []
    def add_sens(group, params, rows, keyf):
        g = defaultdict(list)
        for r in rows:
            if "error" in r:
                continue
            k = keyf(r)
            if k is None:
                continue
            g[k].append(r)
        for k, rs in sorted(g.items(), key=lambda z: str(z[0])):
            sens.append({"group": group, "param": str(k), "n": len(rs),
                         "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                         "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                         "income_mean": r2(mean([r["total_income"] for r in rs])),
                         "combo_mean": r2(mean([r.get("combo_count", 0) for r in rs])),
                         "coverage_mean": r2(mean([r.get("coverage_total", 0) for r in rs])),
                         "evac_mean": r2(mean([r.get("evac", 0) for r in rs]))})
    add_sens("m1_trigger_stack", "", [r for r in data["m1"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("m2_mode_range", "", [r for r in data["m2"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("m3_scheme", "", [r for r in data["m3"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("m4_move_scheme", "", [r for r in data["m4"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("m5_terrain_growth", "", [r for r in data["m5"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("skill", "", [r for r in data["skill"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    add_sens("decision_frequency", "", [r for r in data["freq"] if r.get("kind") == "strategy"], lambda r: r.get("config"))
    write_csv("R120_参数敏感性.csv", sens, list(sens[0].keys()) if sens else [])
    stats["sensitivity_rows"] = len(sens)

    # ---------- search / optimizers ----------
    searches = data["search"] + data["search_extra"]
    srows = []
    for r in searches:
        if r.get("kind") == "search":
            srows.append({"method": r["method"], "config": r.get("config"), "seed": r["seed"],
                          "evals": r.get("evals"), "best_score": r.get("best_score"),
                          "best_funds": (r.get("best_info") or {}).get("funds"),
                          "best_pop": (r.get("best_info") or {}).get("pop"),
                          "best_income": (r.get("best_info") or {}).get("income"),
                          "best_spend": (r.get("best_info") or {}).get("spend"),
                          "best_buildings": (r.get("best_info") or {}).get("buildings"),
                          "seq_len": len(r.get("best_seq") or [])})
    stats["search"] = srows
    write_csv("R120_搜索优化.csv", srows, list(srows[0].keys()) if srows else [])

    # ---------- time scale ----------
    freq_rows = data["freq"]
    stats["freq"] = [{"config": r.get("config"), "strategy": r.get("strategy"), "seed": r.get("seed"),
                      "funds": r["final_funds"], "pop": r["final_pop"], "actions": r["actions"],
                      "runtime_s": r.get("runtime_s")} for r in freq_rows if "error" not in r]
    stats["coverage_targets"] = jload(os.path.join(metrics_dir, "coverage_targets.json"))
    stats["exploits"] = jload(os.path.join(metrics_dir, "exploit_checks.json"))
    stats["baseline_audit"] = jload(os.path.join(metrics_dir, "baseline", "baseline_audit.json"))
    stats["fixed_plans"] = [r for r in data["fixed"] if "error" not in r]
    stats["skill_rows"] = len([r for r in data["skill"] if "error" not in r])
    # valid 9-day run count
    valid = 0
    detail = {}
    for ph in ("ablation", "m1", "m2", "m3", "m4", "m5", "skill", "freq", "m3paired", "fixed", "daily",
               "baseline_plans", "redev_scheme", "m3_overrides", "m2_roads", "validation_holdout", "designs"):
        if ph == "daily":
            n = len(set((r.get("config"), r.get("strategy"), r.get("seed")) for r in data[ph]))
        else:
            n = sum(1 for r in data[ph] if r.get("valid", True) and "error" not in r)
        detail[ph] = n
        valid += n
    for ph in ("search", "search_extra"):
        for r in data[ph]:
            if r.get("valid"):
                valid += int(r.get("valid_evals", r.get("evals", 0)))
    detail["search_evals"] = sum(int(r.get("evals", 0)) for ph in ("search", "search_extra") for r in data[ph] if r.get("valid"))
    valid_total = sum(v for k, v in detail.items() if k != "search_evals") + detail["search_evals"]
    stats["valid_runs"] = valid_total
    stats["valid_detail"] = detail
    with open(os.path.join(RES, "r120_stats.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=1)
    return stats


if __name__ == "__main__":
    st = build()
    print("report build done; valid runs:", st.get("valid_runs"))
