# -*- coding: utf-8 -*-
"""Generate R12.0 charts, derived tables, package selection and Markdown conclusions."""
import csv
import json
import math
import os
import shutil
import statistics
import sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import report as R  # noqa: E402
from r120lib import experiments as ex  # noqa: E402
from r120lib import policies  # noqa: E402

FULL = os.path.join(ROOT, "_r120", "full")
RES = os.path.join(HERE, "results")
PKG = os.path.join(RES, "pkg")
CHARTS = os.path.join(RES, "charts")
SUBDIRS = ["00_实验结论与推荐方案", "01_正式基线与一致性验证", "02_建筑组合", "03_道路服务距离",
           "04_建筑差异化", "05_街区改造", "06_机制组合与消融", "07_建造决策案例", "08_不同策略九日布局",
           "09_第十日战斗关联", "10_R12.1正式设计建议"]


def jload(path, default=None):
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    return default


def jlines(path):
    rows = []
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            for line in f:
                try:
                    rows.append(json.loads(line))
                except Exception:
                    pass
    return rows


def mean(xs):
    xs = [x for x in xs if isinstance(x, (int, float))]
    return sum(xs) / len(xs) if xs else 0.0


def r2(x):
    return round(x, 2) if isinstance(x, (int, float)) else x


def write_csv(name, rows, cols=None):
    os.makedirs(RES, exist_ok=True)
    p = os.path.join(RES, name)
    if not rows:
        open(p, "w", encoding="utf-8-sig").close()
        return p
    if cols is None:
        cols = list(rows[0].keys())
    with open(p, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in cols})
    return p


def derived(stats):
    """Derived tables for reports: factorial effects, strategy spread, M2/M4/M3 summaries."""
    data = R.load_all()
    out = {}
    abl = [r for r in data["ablation"] if r.get("kind") == "strategy" and "error" not in r]
    base_cfg = ex.ablation_flags(0)[0]
    base_rows = [r for r in abl if r.get("config") == base_cfg]
    # strategy baseline and full
    bstrat = {}
    full_cfg = ex.ablation_flags(15)[0]
    for s in policies.STRATEGIES:
        rs = [r for r in base_rows if r["strategy"] == s]
        fr = [r for r in abl if r.get("config") == full_cfg and r["strategy"] == s]
        bstrat[s] = {"funds": mean([r["final_funds"] for r in rs]),
                     "funds_max": max([r["final_funds"] for r in rs], default=0),
                     "pop": mean([r["final_pop"] for r in rs]),
                     "income": mean([r["total_income"] for r in rs]),
                     "spend": mean([r["total_spend"] for r in rs]),
                     "cov": mean([r["coverage_total"] for r in rs]),
                     "actions": mean([r["actions"] for r in rs]),
                     "full_funds": mean([r["final_funds"] for r in fr]),
                     "full_pop": mean([r["final_pop"] for r in fr]),
                     "full_income": mean([r["total_income"] for r in fr]),
                     "full_cov": mean([r["coverage_total"] for r in fr]),
                     "full_combo": mean([r["combo_count"] for r in fr]),
                     "full_moves": mean([r.get("moves", 0) for r in fr]),
                     "full_fee": mean([r.get("move_fee", 0) for r in fr])}
    out["strategy_base"] = bstrat
    # top buildings share in baseline
    tc = Counter()
    nruns = 0
    for r in base_rows:
        if "counts" in r:
            nruns += 1
            for k, v in r["counts"].items():
                tc[k] += v
    total_b = sum(tc.values()) or 1
    out["base_top_buildings"] = [(k, v, round(v / total_b, 3)) for k, v in tc.most_common(15)]
    out["base_building_types"] = len(tc)
    out["base_runs"] = len(base_rows)
    out["base_mean_funds"] = mean([r["final_funds"] for r in base_rows])
    out["base_mean_income"] = mean([r["total_income"] for r in base_rows])
    out["base_mean_pop"] = mean([r["final_pop"] for r in base_rows])
    out["base_mean_cov"] = mean([r["coverage_total"] for r in base_rows])
    out["base_mean_evac"] = mean([r.get("evac", 0) for r in base_rows])
    # factorial effects on funds and income
    def cfg_mean(cfg, key="final_funds"):
        rs = [r for r in abl if r.get("config") == cfg]
        return mean([r[key] for r in rs])
    effects = {}
    for bit, idx in (("m1", 0), ("m2", 1), ("m3", 2), ("m4", 3)):
        plus = []
        minus = []
        for i in range(16):
            name = ex.ablation_flags(i)[0]
            if (i >> idx) & 1:
                plus.append(cfg_mean(name))
            else:
                minus.append(cfg_mean(name))
        effects[bit] = {"funds_plus": r2(mean(plus)), "funds_minus": r2(mean(minus)),
                        "funds_effect": r2(mean(plus) - mean(minus))}
        plus_i = []
        minus_i = []
        for i in range(16):
            name = ex.ablation_flags(i)[0]
            if (i >> idx) & 1:
                plus_i.append(cfg_mean(name, "total_income"))
            else:
                minus_i.append(cfg_mean(name, "total_income"))
        effects[bit]["income_effect"] = r2(mean(plus_i) - mean(minus_i))
    # 2-way interaction contrasts on funds
    inter = {}
    for a, b in ((0, 1), (0, 2), (0, 3), (1, 2), (1, 3), (2, 3)):
        vals = {0: [], 1: [], 2: [], 3: []}
        for i in range(16):
            name = ex.ablation_flags(i)[0]
            vals[((i >> a) & 1) + 2 * ((i >> b) & 1)].append(cfg_mean(name))
        contrast = (vals[3][0] - vals[1][0] - vals[2][0] + vals[0][0]) / 1.0
        # averages each cell has 4 configs, so means already averaged over others
        # contrast = mean11 - mean10 - mean01 + mean00
        inter["m%d_m%d" % (a + 1, b + 1)] = r2(contrast)
    effects["interactions_funds"] = inter
    out["effects"] = effects
    # ablation table
    ab_rows = []
    for i in range(16):
        name, flags, params, ds = ex.ablation_flags(i)
        rs = [r for r in abl if r.get("config") == name]
        if not rs:
            continue
        per = defaultdict(list)
        for r in rs:
            per[r["strategy"]].append(r["final_funds"])
        sm = [mean(v) for v in per.values()]
        ab_rows.append({"config": name, "m1": int(bool(i & 1)), "m2C": int(bool(i & 2)),
                        "m3E": int(bool(i & 4)), "m4C": int(bool(i & 8)), "n": len(rs),
                        "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                        "income_mean": r2(mean([r["total_income"] for r in rs])),
                        "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                        "spend_mean": r2(mean([r["total_spend"] for r in rs])),
                        "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                        "combo_mean": r2(mean([r["combo_count"] for r in rs])),
                        "moves_mean": r2(mean([r.get("moves", 0) for r in rs])),
                        "move_fee_mean": r2(mean([r.get("move_fee", 0) for r in rs])),
                        "evac_mean": round(mean([r.get("evac", 0) for r in rs]), 4),
                        "strategy_spread": r2(max(sm) - min(sm)) if sm else 0,
                        "strategy_best": max(per, key=lambda k: mean(per[k])) if per else "",
                        "strategy_best_funds": r2(max(sm)) if sm else 0})
    write_csv("R120_消融16组.csv", ab_rows)
    out["ablation"] = ab_rows
    out["uplift_full_vs_base_pct"] = r2((mean([r["final_funds"] for r in abl if r.get("config") == full_cfg]) / out["base_mean_funds"] - 1) * 100) if out["base_mean_funds"] else 0
    out["income_uplift_full_vs_base_pct"] = r2((cfg_mean(full_cfg, "total_income") / out["base_mean_income"] - 1) * 100) if out["base_mean_income"] else 0
    # M2 range table
    m2 = [r for r in data["m2"] if r.get("kind") == "strategy" and "error" not in r]
    ranges = ["m2_C_r8", "m2_C_r12", "m2_C_r16", "m2_C_r20", "m2_C_r24", "m2_C_r32", "m2_C_r48", "m2_C_rall"]
    m2_range = []
    for cfg in ranges:
        rs = [r for r in m2 if r.get("config") == cfg]
        row = {"config": cfg, "range": cfg.split("_r")[-1], "n": len(rs),
               "funds_mean": r2(mean([r["final_funds"] for r in rs])),
               "income_mean": r2(mean([r["total_income"] for r in rs])),
               "pop_mean": r2(mean([r["final_pop"] for r in rs])),
               "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4)}
        for key in ("potential_demand", "reachable_demand", "decay_loss", "fulfilled",
                    "unmet_capacity", "unmet_stock", "unmet_no_route", "coverage_extra"):
            row[key] = r2(mean([r["flow"].get(key, 0) for r in rs])) if rs else 0
        for s in ("balanced", "residence", "commercial", "compact", "district", "expansion", "road_exploit"):
            row["funds_" + s] = r2(mean([r["final_funds"] for r in rs if r["strategy"] == s]))
        m2_range.append(row)
    write_csv("R120_M2范围敏感.csv", m2_range)
    out["m2_range"] = m2_range
    m2_modes = []
    for cfg in ("m2_B_r20", "m2_C_r20", "m2_D_r20", "m2_E_r20"):
        rs = [r for r in m2 if r.get("config") == cfg]
        m2_modes.append({"config": cfg, "n": len(rs),
                         "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                         "income_mean": r2(mean([r["total_income"] for r in rs])),
                         "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                         "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                         "reachable": r2(mean([r["flow"].get("reachable_demand", 0) for r in rs])),
                         "decay_loss": r2(mean([r["flow"].get("decay_loss", 0) for r in rs])),
                         "fulfilled": r2(mean([r["flow"].get("fulfilled", 0) for r in rs])),
                         "unmet_capacity": r2(mean([r["flow"].get("unmet_capacity", 0) for r in rs])),
                         "unmet_stock": r2(mean([r["flow"].get("unmet_stock", 0) for r in rs])),
                         "unmet_no_route": r2(mean([r["flow"].get("unmet_no_route", 0) for r in rs])),
                         "coverage_extra": r2(mean([r["flow"].get("coverage_extra", 0) for r in rs]))})
    write_csv("R120_M2模式对比.csv", m2_modes)
    out["m2_modes"] = m2_modes
    # M1 trigger/stack
    m1 = [r for r in data["m1"] if r.get("kind") == "strategy" and "error" not in r]
    m1_rows = []
    for trig in ("A", "B", "C", "D"):
        for stack in ("repeat", "building_once", "diminish", "share_capacity", "independent_cap"):
            cfg = "m1_%s_%s" % (trig, stack)
            rs = [r for r in m1 if r.get("config") == cfg]
            m1_rows.append({"config": cfg, "trigger": trig, "stack": stack, "n": len(rs),
                            "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                            "income_mean": r2(mean([r["total_income"] for r in rs])),
                            "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                            "combo_mean": r2(mean([r["combo_count"] for r in rs])),
                            "combo_max": max([r["combo_count"] for r in rs], default=0),
                            "combo_rate": round(mean([1.0 if r["combo_count"] > 0 else 0.0 for r in rs]), 3),
                            "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4)})
    write_csv("R120_M1组合敏感.csv", m1_rows)
    out["m1_sens"] = m1_rows
    # M3 paired summary
    paired = [r for r in data["m3paired"] if "error" not in r]
    pv = defaultdict(list)
    for r in paired:
        pv[(r["scheme"], r["target"], r["mode"])].append(r)
    p_rows = []
    for scheme in ("B", "C", "D", "E"):
        for tgt in ("stilt_house", "villa", "apartment", "pottery_shop", "coastal_restaurant",
                    "clinic", "market", "clock_tower", "lookout"):
            vals = {m: mean([x["final_funds"] for x in pv[(scheme, tgt, m)]]) for m in "ABCD"}
            if not any(vals.values()):
                continue
            p_rows.append({"scheme": scheme, "target": tgt,
                           "A_buy": r2(vals["A"]), "B_substitute": r2(vals["B"]),
                           "C_hold": r2(vals["C"]), "D_move": r2(vals["D"]),
                           "A_minus_B": r2(vals["A"] - vals["B"]),
                           "A_minus_C": r2(vals["A"] - vals["C"]),
                           "D_minus_A": r2(vals["D"] - vals["A"])})
    write_csv("R120_M3配对汇总.csv", p_rows)
    out["m3_paired"] = p_rows
    # M3 schemes aggregate
    m3r = [r for r in data["m3"] if r.get("kind") == "strategy" and "error" not in r]
    m3_rows = []
    for scheme in ("A", "B", "C", "D", "E"):
        rs = [r for r in m3r if r.get("config") == "m3_" + scheme]
        m3_rows.append({"scheme": scheme, "n": len(rs),
                        "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                        "income_mean": r2(mean([r["total_income"] for r in rs])),
                        "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                        "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                        "actions_mean": r2(mean([r["actions"] for r in rs]))})
    write_csv("R120_M3方案对比.csv", m3_rows)
    out["m3_schemes"] = m3_rows
    # M4 schemes + variants
    m4 = [r for r in data["m4"] if "error" not in r]
    m4s = []
    for sch in "ABCDEFGH":
        rs = [r for r in m4 if r.get("kind") == "strategy" and r.get("config") == "m4_" + sch]
        m4s.append({"scheme": sch, "n": len(rs),
                    "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                    "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                    "moves_mean": r2(mean([r.get("moves", 0) for r in rs])),
                    "move_fee_mean": r2(mean([r.get("move_fee", 0) for r in rs])),
                    "income_mean": r2(mean([r["total_income"] for r in rs]))})
    write_csv("R120_M4搬迁费对比.csv", m4s)
    out["m4_schemes"] = m4s
    m4v = []
    for sch in "ABCDEFGH":
        for var in ("never_move", "daily_tidy", "mid_replan", "day9_replan"):
            rs = [r for r in m4 if r.get("kind") == "redev_variant" and r["scheme"] == sch
                  and r["variant"] == var]
            m4v.append({"scheme": sch, "variant": var, "n": len(rs),
                        "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                        "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                        "income_mean": r2(mean([r["total_income"] for r in rs])),
                        "moves_mean": r2(mean([r["move_count"] for r in rs])),
                        "move_fee_mean": r2(mean([r["move_fee"] for r in rs])),
                        "repeat_moves_mean": r2(mean([r["repeat_moves"] for r in rs]))})
    write_csv("R120_M4改造变体.csv", m4v)
    out["m4_variants"] = m4v
    # redev_scheme
    rsch = [r for r in data.get("redev_scheme", []) if "error" not in r]
    out["redev_scheme"] = rsch
    # metrics
    out["coverage_targets"] = jload(os.path.join(FULL, "metrics", "coverage_targets.json"), [])
    out["decision_cases"] = jload(os.path.join(FULL, "metrics", "decision_cases", "decision_cases.json"), [])
    out["redev_value"] = jload(os.path.join(FULL, "metrics", "redev_value", "redev_value_rows.json"), [])
    out["redev_maps"] = jload(os.path.join(FULL, "metrics", "redev_value", "redev_value_maps.json"), [])
    out["battle_rows"] = jload(os.path.join(FULL, "metrics", "battle", "battle_rows.json"), [])
    out["battle_manifest"] = jload(os.path.join(FULL, "metrics", "battle", "snapshots_manifest.json"), [])
    out["exploits"] = jload(os.path.join(FULL, "metrics", "exploit_checks.json"), {})
    out["m2bench"] = jload(os.path.join(FULL, "metrics", "m2_update_benchmark.json"), {})
    out["baseline_audit"] = jload(os.path.join(FULL, "metrics", "baseline", "baseline_audit.json"), {})
    out["fixed_plans"] = [r for r in data["fixed"] if "error" not in r]
    out["daily"] = data["daily"]
    out["freq"] = [r for r in data["freq"] if "error" not in r]
    out["skill"] = [r for r in data["skill"] if "error" not in r]
    out["search"] = [r for r in data["search"] + data["search_extra"] if r.get("kind") == "search"]
    out["data"] = data
    return out


def make_charts(d, stats):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    os.makedirs(CHARTS, exist_ok=True)
    # 1) ablation bars
    ab = d["ablation"]
    if ab:
        fig, ax = plt.subplots(figsize=(10, 5.2), dpi=120)
        names = [r["config"].replace("m1", "M1").replace("m2C", "M2").replace("m2A", "-").replace("m3", "M3").replace("m4", "M4") for r in ab]
        vals = [r["funds_mean"] for r in ab]
        ax.bar(range(len(vals)), vals, color="#3f88c5")
        ax.set_xticks(range(len(vals)))
        ax.set_xticklabels(names, rotation=40, ha="right", fontsize=7)
        ax.set_ylabel("Mean final funds (3 seeds x 16 strategies)")
        ax.set_title("R12.0 ablation: 16 M1-M4 combinations (offline sim)")
        fig.tight_layout()
        p = os.path.join(CHARTS, "chart_ablation_funds.png")
        fig.savefig(p)
        plt.close(fig)
    # 2) strategy baseline vs full
    sb = d["strategy_base"]
    if sb:
        order = sorted(policies.STRATEGIES, key=lambda s: -sb[s]["funds"])
        fig, ax = plt.subplots(figsize=(10, 4.8), dpi=120)
        x = range(len(order))
        ax.bar([i - 0.2 for i in x], [sb[s]["funds"] for s in order], width=0.4, label="baseline (R11.7.1)", color="#8a8a8a")
        ax.bar([i + 0.2 for i in x], [sb[s]["full_funds"] for s in order], width=0.4, label="full M1+M2+M3+M4", color="#3f88c5")
        ax.set_xticks(list(x))
        ax.set_xticklabels(order, rotation=35, ha="right", fontsize=8)
        ax.set_ylabel("Mean final funds")
        ax.set_title("R12.0 named strategies: baseline vs full mechanism combination")
        ax.legend(fontsize=8)
        fig.tight_layout()
        p = os.path.join(CHARTS, "chart_strategy_funds.png")
        fig.savefig(p)
        plt.close(fig)
    # 3) M2 range curves
    mr = d["m2_range"]
    if mr:
        order = ["8", "12", "16", "20", "24", "32", "48", "all"]
        mr2 = sorted(mr, key=lambda r: order.index(r["range"]))
        fig, ax = plt.subplots(figsize=(8.4, 4.6), dpi=120)
        for s in ("balanced", "residence", "commercial", "compact", "district", "road_exploit"):
            ax.plot([r["range"] for r in mr2], [r["funds_" + s] for r in mr2], marker="o", label=s)
        ax.plot([r["range"] for r in mr2], [r["funds_mean"] for r in mr2], marker="s", linestyle="--", color="black", label="all 16 mean")
        ax.set_xlabel("M2-C road service range (cells; all = full map)")
        ax.set_ylabel("Mean final funds")
        ax.set_title("R12.0 M2-C distance decay: range sensitivity by strategy")
        ax.legend(fontsize=7)
        ax.grid(alpha=0.25)
        fig.tight_layout()
        p = os.path.join(CHARTS, "chart_m2_range.png")
        fig.savefig(p)
        plt.close(fig)
    # 4) M4 schemes
    ms = d["m4_schemes"]
    if ms:
        fig, ax = plt.subplots(figsize=(8.0, 4.2), dpi=120)
        ax.bar([r["scheme"] for r in ms], [r["funds_mean"] for r in ms], color="#76b041")
        ax.set_ylabel("Mean final funds")
        ax.set_title("R12.0 M4 move-fee schemes A-H (all strategies, 2 seeds)")
        fig.tight_layout()
        p = os.path.join(CHARTS, "chart_m4_schemes.png")
        fig.savefig(p)
        plt.close(fig)
    # 5) decision cases nondominated counts
    dc = d["decision_cases"]
    if dc:
        fig, ax = plt.subplots(figsize=(10, 4.2), dpi=120)
        ids = [c["case_id"].replace("case_", "") for c in dc]
        ax.bar(range(len(dc)), [c["n_nondominated"] for c in dc], color="#e4572e", label="non-dominated")
        ax.bar(range(len(dc)), [c["n_options"] - c["n_nondominated"] for c in dc],
               bottom=[c["n_nondominated"] for c in dc], color="#cccccc", label="dominated")
        ax.set_xticks(range(len(dc)))
        ax.set_xticklabels(ids, rotation=55, ha="right", fontsize=6)
        ax.set_ylabel("Candidate next actions")
        ax.set_title("R12.0 decision cases: non-dominated vs dominated actions (long objective)")
        ax.legend(fontsize=8)
        fig.tight_layout()
        p = os.path.join(CHARTS, "chart_decision_pareto.png")
        fig.savefig(p)
        plt.close(fig)
    return CHARTS


if __name__ == "__main__":
    st = R.build()
    d = derived(st)
    make_charts(d, st)
    print("derived+charts done; base funds", round(d["base_mean_funds"], 1),
          "full uplift%", d["uplift_full_vs_base_pct"], "income uplift%", d["income_uplift_full_vs_base_pct"])
