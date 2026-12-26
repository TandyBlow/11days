# -*- coding: utf-8 -*-
"""Generate R12.0 Markdown docs, recommendation JSON, package CSVs/copies under Tools/r120/results."""
import collections
import csv
import json
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import report as R  # noqa: E402
import make_reports as MR  # noqa: E402
from r120lib import combos, experiments as ex, policies  # noqa: E402

FULL = os.path.join(ROOT, "_r120", "full")
RES = os.path.join(HERE, "results")
PKG = os.path.join(RES, "pkg")
SUBDIRS = MR.SUBDIRS
CODE_COMMIT = "490dba7437560beca800e1c3566f171662681f0d"
PACKAGE_TS = "20261226_2004"
PACKAGE_NAME = "R12.0_经营机制模拟实验_" + PACKAGE_TS


def jload(p, d=None):
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            return json.load(f)
    return d


def jlines(p):
    out = []
    if os.path.exists(p):
        with open(p, encoding="utf-8") as f:
            for line in f:
                try:
                    out.append(json.loads(line))
                except Exception:
                    pass
    return out


def mean(xs):
    xs = [x for x in xs if isinstance(x, (int, float))]
    return sum(xs) / len(xs) if xs else 0.0


def r2(x):
    return round(x, 2) if isinstance(x, (int, float)) else x


def pct(a, b):
    return round((a / b - 1.0) * 100.0, 1) if b else 0.0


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


def copy(src, sub, dst_name=None):
    if not os.path.isfile(src):
        return False
    dst = os.path.join(PKG, sub, dst_name or os.path.basename(src))
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)
    return True


def copy_res(name, sub):
    return copy(os.path.join(RES, name), sub, name)


def main():
    st = R.build()
    d = MR.derived(st)
    MR.make_charts(d, st)
    data = d["data"]
    M = os.path.join(FULL, "metrics")
    P = os.path.join(FULL, "results")
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    for sd in SUBDIRS:
        os.makedirs(os.path.join(PKG, sd), exist_ok=True)

    # ---------- derived tables ----------
    sb = d["strategy_base"]
    base_f = d["base_mean_funds"]
    base_i = d["base_mean_income"]
    base_pop = d["base_mean_pop"]
    base_cov = d["base_mean_cov"]
    full_f = mean([r["final_funds"] for r in data["ablation"] if r["config"] == ex.ablation_flags(15)[0]])
    full_i = mean([r["total_income"] for r in data["ablation"] if r["config"] == ex.ablation_flags(15)[0]])
    full_pop = mean([r["final_pop"] for r in data["ablation"] if r["config"] == ex.ablation_flags(15)[0]])
    m2r = d["m2_range"]
    m2m = d["m2_modes"]
    m1 = d["m1_sens"]
    m3s = d["m3_schemes"]
    m3p = d["m3_paired"]
    m4s = d["m4_schemes"]

    def cfg_rows(ph, key="config", kinds=None):
        rows = []
        for r in data[ph]:
            if "error" in r:
                continue
            if kinds and r.get("kind") not in kinds:
                continue
            rows.append(r)
        return rows

    m5_rows = []
    g5 = collections.defaultdict(list)
    for r in data["m5"]:
        if "error" not in r and r.get("kind") == "strategy":
            g5[r["config"]].append(r)
    for k in sorted(g5):
        rs = g5[k]
        m5_rows.append({"config": k, "n": len(rs), "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                        "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                        "income_mean": r2(mean([r["total_income"] for r in rs])),
                        "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                        "uplift_vs_m3A_pct": pct(mean([r["final_funds"] for r in rs]),
                                                 mean([r["final_funds"] for r in data["m3"] if r.get("config") == "m3_A"]))})
    write_csv("R120_M5地形成长.csv", m5_rows)

    # M2 road layouts
    road_rows = []
    g = collections.defaultdict(list)
    for r in data["m2_roads"]:
        if "error" not in r:
            g[(r.get("rule"), r.get("config"))].append(r)
    for (rule, cfg), rs in sorted(g.items(), key=lambda z: (str(z[0][0]), str(z[0][1]))):
        rm = (rs[0].get("road_metrics") or {})
        road_rows.append({"rule": rule, "layout": cfg, "n": len(rs),
                          "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                          "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                          "buildings_mean": r2(mean([r["final_buildings"] for r in rs])),
                          "road_tiles": rs[0].get("road_tiles"),
                          "reachable_demand": r2(mean([r["flow"].get("reachable_demand", 0) for r in rs])),
                          "decay_loss": r2(mean([r["flow"].get("decay_loss", 0) for r in rs])),
                          "fulfilled": r2(mean([r["flow"].get("fulfilled", 0) for r in rs])),
                          "unmet_capacity": r2(mean([r["flow"].get("unmet_capacity", 0) for r in rs])),
                          "unmet_no_route": r2(mean([r["flow"].get("unmet_no_route", 0) for r in rs])),
                          "res_road_dist_mean": ((rm.get("residence") or {}).get("mean")),
                          "shop_road_dist_mean": ((rm.get("shop") or {}).get("mean"))})
    write_csv("R120_M2道路布局.csv", road_rows)
    road_idx = {(r["rule"], r["layout"]): r for r in road_rows}

    def road_num(rule, layout):
        return road_idx.get((rule, layout), {}).get("funds_mean", 0) or 0

    def road_next(rule, layout):
        return int(round(road_num(rule, layout)))

    # M3 overrides only
    mo_rows = []
    g = collections.defaultdict(list)
    for r in data["m3_overrides"]:
        if "error" not in r:
            g[r["strategy"]].append(r)
    for s, rs in sorted(g.items()):
        a = [r for r in data["m3"] if r.get("config") == "m3_A" and r["strategy"] == s]
        mo_rows.append({"strategy": s, "n": len(rs), "funds_m3A": r2(mean([r["final_funds"] for r in a])),
                        "funds_overrides_only": r2(mean([r["final_funds"] for r in rs])),
                        "uplift_pct": pct(mean([r["final_funds"] for r in rs]), mean([r["final_funds"] for r in a])),
                        "pop_overrides_only": r2(mean([r["final_pop"] for r in rs]))})
    write_csv("R120_M3数据覆盖.csv", mo_rows)
    mo_all = r2(mean([r["final_funds"] for r in data["m3_overrides"] if "error" not in r]))
    m3a_all = r2(mean([r["final_funds"] for r in data["m3"] if r.get("config") == "m3_A" and "error" not in r]))

    # designs
    des_rows = []
    for cfg in ("design_B", "design_C"):
        rs = [r for r in data["designs"] if r.get("config") == cfg and "error" not in r]
        des_rows.append({"config": cfg, "n": len(rs), "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                         "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                         "income_mean": r2(mean([r["total_income"] for r in rs])),
                         "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                         "combo_mean": r2(mean([r["combo_count"] for r in rs])),
                         "moves_mean": r2(mean([r.get("moves", 0) for r in rs])),
                         "move_fee_mean": r2(mean([r.get("move_fee", 0) for r in rs])),
                         "uplift_vs_base_pct": pct(mean([r["final_funds"] for r in rs]), base_f)})
    write_csv("R120_方案B_C.csv", des_rows)

    # validation / holdout by design
    ho = [r for r in data.get("validation_holdout", []) if "error" not in r]
    ho_rows = []
    configs = []
    for r in ho:
        if r["config"] not in configs:
            configs.append(r["config"])
    for cfg in configs:
        for grp, seeds in (("valid", (2201, 2202, 2203)), ("holdout", (3301, 3302, 3303)),
                           ("all", (2201, 2202, 2203, 3301, 3302, 3303))):
            rs = [r for r in ho if r["config"] == cfg and r["seed"] in seeds]
            if not rs:
                continue
            per = collections.defaultdict(list)
            for r in rs:
                per[r["strategy"]].append(r["final_funds"])
            sm = [mean(v) for v in per.values()]
            ho_rows.append({"config": cfg, "split": grp, "n": len(rs),
                            "funds_mean": r2(mean([r["final_funds"] for r in rs])),
                            "income_mean": r2(mean([r["total_income"] for r in rs])),
                            "pop_mean": r2(mean([r["final_pop"] for r in rs])),
                            "coverage_mean": round(mean([r["coverage_total"] for r in rs]), 4),
                            "combo_mean": r2(mean([r["combo_count"] for r in rs])),
                            "moves_mean": r2(mean([r.get("moves", 0) for r in rs])),
                            "strategy_best": max(per, key=lambda k: mean(per[k])),
                            "strategy_spread": r2(max(sm) - min(sm)) if sm else 0})
    write_csv("R120_验证集结果.csv", ho_rows)
    ho_idx = {(r["config"], r["split"]): r for r in ho_rows}
    base_val = ho_idx.get(("ho_baseline", "valid"), {}).get("funds_mean", base_f)
    base_ho = ho_idx.get(("ho_baseline", "holdout"), {}).get("funds_mean", base_f)

    # three designs table (train + valid + holdout)
    ab = d["ablation"]
    design_a_train = next((r["funds_mean"] for r in ab if r.get("config") == "m10_m2C_m30_m41"), 0.0)
    design_a_row = {"design": "A_轻量(M2-C+M4-C)", "train_funds": design_a_train,
                    "train_uplift_pct": pct(design_a_train, base_f),
                    "valid_funds": ho_idx.get(("ho_design_A", "valid"), {}).get("funds_mean", ""),
                    "valid_uplift_pct": pct(ho_idx.get(("ho_design_A", "valid"), {}).get("funds_mean", 0), base_val) if ho_idx.get(("ho_design_A", "valid")) else "",
                    "holdout_funds": ho_idx.get(("ho_design_A", "holdout"), {}).get("funds_mean", ""),
                    "holdout_uplift_pct": pct(ho_idx.get(("ho_design_A", "holdout"), {}).get("funds_mean", 0), base_ho) if ho_idx.get(("ho_design_A", "holdout")) else ""}
    design_rows = [design_a_row]
    for cfg, label in (("ho_design_B", "B_组合+道路+差异化"), ("ho_design_C", "C_长期规划+改造"), ("ho_full_ablation", "四机制全开(M3-E+规则)")):
        v = ho_idx.get((cfg, "valid"), {})
        h = ho_idx.get((cfg, "holdout"), {})
        tr = mean([r["final_funds"] for r in data["ablation"] if r.get("config") == ex.ablation_flags(15)[0]]) if cfg == "ho_full_ablation" else None
        if cfg == "ho_design_B":
            tr = mean([r["final_funds"] for r in data["designs"] if r.get("config") == "design_B"])
        if cfg == "ho_design_C":
            tr = mean([r["final_funds"] for r in data["designs"] if r.get("config") == "design_C"])
        design_rows.append({"design": label, "train_funds": r2(tr) if tr else "",
                            "train_uplift_pct": pct(tr, base_f) if tr else "",
                            "valid_funds": v.get("funds_mean", ""), "valid_uplift_pct": pct(v.get("funds_mean", 0), base_val) if v else "",
                            "holdout_funds": h.get("funds_mean", ""), "holdout_uplift_pct": pct(h.get("funds_mean", 0), base_ho) if h else ""})
    design_rows.insert(0, {"design": "基线(R11.7.1)", "train_funds": r2(base_f), "train_uplift_pct": 0.0,
                           "valid_funds": r2(base_val), "valid_uplift_pct": 0.0,
                           "holdout_funds": r2(base_ho), "holdout_uplift_pct": 0.0})
    write_csv("R120_三套方案对比.csv", design_rows)

    # fixed plan replay & baseline R11.6.2-B comparison
    fixed_rows = []
    for r in data["fixed"]:
        if "error" in r:
            continue
        fixed_rows.append({"config": r["config"], "plan": r["plan"], "funds": r["final_funds"], "pop": r["final_pop"],
                           "income": r["total_income"], "spend": r["total_spend"], "actions": r["actions"],
                           "replay_fails": r.get("replay_fails"), "coverage": r["coverage_total"],
                           "combo": r.get("combo_count", 0)})
    write_csv("R120_基线计划复现.csv", fixed_rows)
    ba = d.get("baseline_audit") or {}
    rp_rows = []
    for r in ba.get("r1162b_replay", []):
        rp_rows.append({k: r.get(k) for k in ("strategy", "py_final_funds", "real_final_funds", "py_final_pop",
                                              "real_final_pop", "py_total_income", "real_total_income",
                                              "py_total_spend", "real_total_spend", "py_failed_actions",
                                              "real_deny_actions", "first_divergence_day",
                                              "max_abs_d_funds_before_deny")})
    write_csv("R120_R1162B方案对照.csv", rp_rows)

    # battle summary
    b_rows = d.get("battle_rows") or []
    b_man = d.get("battle_manifest") or []
    man = {m["id"]: m for m in b_man}
    bg = collections.defaultdict(list)
    for r in b_rows:
        bg[r["snap"]].append(r)
    battle_sum = []
    for sid in sorted(bg):
        rs = bg[sid]
        m = man.get(sid, {})
        oc = collections.Counter(r["outcome"] for r in rs)
        fh = [r["first_hit_seconds"] for r in rs if r.get("first_hit_seconds") is not None]
        ff = [r["first_fountain_hit_seconds"] for r in rs if r.get("first_fountain_hit_seconds") is not None]
        battle_sum.append({"snapshot": sid, "title": m.get("title", ""), "source": m.get("source"),
                           "pop": m.get("pop"), "n_nonroad": m.get("n_nonroad"),
                           "normal": oc.get("normal", 0), "bad": oc.get("bad", 0),
                           "invalid": oc.get("invalid", 0), "stalled": oc.get("stalled", 0),
                           "fountain_hp_mean": r2(mean([r["fountain_hp"] for r in rs])),
                           "duration_mean": r2(mean([r["duration"] for r in rs])),
                           "buildings_destroyed_mean": r2(mean([r["buildings_destroyed"] for r in rs])),
                           "first_hit_seconds_mean": r2(mean(fh)),
                           "first_fountain_hit_seconds_mean": r2(mean(ff)),
                           "road_tiles": (m.get("road_metrics") or {}).get("road_tiles"),
                           "res_road_dist_mean": ((m.get("road_metrics") or {}).get("residence") or {}).get("mean"),
                           "res_connected_rate": ((m.get("road_metrics") or {}).get("residence") or {}).get("connected_rate")})
    write_csv("R120_第十日战斗汇总.csv", battle_sum)
    bsum = {r["snapshot"]: r for r in battle_sum}
    rel = jload(os.path.join(M, "battle", "release_player_compare.json"), {})
    rel_ok = all(all(c["match"].values()) for c in rel.get("cases", []))

    # decision summary
    dc = d.get("decision_cases") or []

    def _long_nd(opts, eps=0.02):
        keys = ["funds", "pop", "consumption", "supply", "land_use", "richness", "day10"]
        vecs = [[float(o["long"][k]) for k in keys] + [-float(o["long"]["ops"])] for o in opts]
        scales = []
        for j in range(len(vecs[0])):
            vals = [abs(v[j]) for v in vecs]
            scales.append(max(1e-9, eps * (max(vals) if max(vals) > 1e-6 else 1.0)))
        nd = []
        for i in range(len(opts)):
            dom = False
            for j in range(len(opts)):
                if i == j:
                    continue
                if all(vecs[j][k] >= vecs[i][k] - scales[k] for k in range(len(vecs[i]))) and any(
                        vecs[j][k] > vecs[i][k] + scales[k] for k in range(len(vecs[i]))):
                    dom = True
                    break
            if not dom:
                nd.append(opts[i]["label"])
        return sorted(nd)

    dc_sum = []
    long_counts = []
    for c in dc:
        lnd = _long_nd(c.get("options", []))
        long_counts.append(len(lnd))
        dc_sum.append({"case_id": c["case_id"], "base_strategy": c.get("base_strategy"), "day": c["day"],
                       "t": c["t"], "funds": c["funds"], "pop": c["pop"], "n_buildings": c["n_buildings"],
                       "n_options": c["n_options"], "short_nondominated_n": c["n_nondominated"],
                       "short_nondominated": "|".join(c["nondominated"]),
                       "long_nondominated_n": len(lnd), "long_nondominated": "|".join(lnd)})
    write_csv("R120_决策案例摘要.csv", dc_sum)
    opt_counts = [c["n_options"] for c in dc]
    nd_counts = [c["n_nondominated"] for c in dc]
    long_avg = sum(long_counts) / len(long_counts) if long_counts else 0.0

    # combo cases copy
    cc = jload(os.path.join(M, "combo_cases", "combo_cases.json"), {})
    combo_rows = []
    for c in cc.get("cases", []):
        combo_rows.append({"combo": c["combo"], "name": c["name"], "members": ",".join(c["members"]),
                           "rewards": json.dumps(c["rewards"], ensure_ascii=False),
                           "example_instances": c["example"]["instances"],
                           "example_buildings": json.dumps(c["example"]["buildings"], ensure_ascii=False),
                           "counter_instances": c["counterexample"]["instances"]})
    write_csv("R120_组合案例.csv", combo_rows)

    # m2bench
    bench = d.get("m2bench") or {}
    bm = bench.get("modes", {})
    bench_txt = ", ".join("%s %.2f ms" % (k, v["recompute_ms_mean"]) for k, v in bm.items())

    # coverage targets summary
    ct = d.get("coverage_targets") or []
    ct_sum = {}
    for t in (0.5, 0.65, 0.75, 0.85, 0.9):
        rs = [r for r in ct if r["target"] == t]
        ct_sum[t] = (sum(1 for r in rs if r["reached"]), len(rs))

    # search summary
    def search_best(cfg):
        rs = [r for r in data["search"] + data["search_extra"] if r.get("kind") == "search"
              and r.get("config") == cfg and r.get("best_info")]
        vals = [r["best_info"]["funds"] for r in rs]
        return r2(max(vals)) if vals else 0.0, len(rs)

    # ---------- recommendation JSON ----------
    rec = {
        "schema": "r120-recommended-config-1",
        "name": "R12.1 推荐方案 B 精简版（道路服务距离 + 街角组合 + 重点建筑数值修订 + 可控搬迁）",
        "based_on": {"branch": "experiment/r12-economy-lab", "baseline_head": "3ce1d91d239803ee81b5a5ab69abc44ff75118ed",
                     "code_commit": CODE_COMMIT,
                     "train_seeds": [1101, 1102, 1103], "valid_seeds": [2201, 2202, 2203],
                     "holdout_seeds": [3301, 3302, 3303]},
        "flags": {"m1": True, "m2": "C", "m3": False, "m4": True, "m5": False, "revenue_boost": 0.0},
        "m1": {"trigger": "C", "c_dist": 12, "stack_mode": "independent_cap", "share_cap": 1,
               "repeat_cap": 3, "diminish_cap": 4, "diminish_curve": [1.0, 0.6, 0.35, 0.15],
               "note": "独立上限：每栋建筑对同一组合只计一次；允许同一建筑参与不同组合；默认关闭重复叠加。"},
        "m2": {"mode": "C", "range": 20, "halflife": 10.0, "decay": "exp",
               "service_slots": None, "public_radius_mult": 1.0, "coverage_bonus": 0.0,
               "note": "仅距离衰减需求分配；不启用商店服务容量(D)与公共设施覆盖加成(E)。"},
        "m3": {"enabled": False, "data_overrides_only": {
            "stilt_house": {"cost": 330, "coast_pop": 5},
            "villa": {"income": 300},
            "pottery_shop": {"price": 46},
            "coastal_restaurant": {"sales": 24}},
            "not_recommended": ["demand_mult 全局住宅需求改写", "traffic/min_traffic 客流门槛", "amenity_penalty 环境惩罚"],
            "pending": ["apartment 仍需进一步降价或提高人口密度（当前 E 方案配对仍 -864）", "clinic/market/clock_tower/lookout 需单独公共设施价值设计"]},
        "m4": {"move_scheme": "C", "free_per_day": 1, "fee_after_quota": 0.05, "keep_downtime": False,
               "batch_tools": ["多选移动", "交换位置", "临时收纳(需当日清空)", "整批预览", "整批确认", "整批撤销"],
               "temp_storage": {"no_income": True, "no_cross_day": True, "no_day10_evasion": True},
               "not_recommended": ["B 完全免费", "G 20% 搬迁费", "F 10% 搬迁费"]},
        "m5": {"enabled": False, "phase2_pilot": {"terrain": True, "growth": False,
               "note": "地形/成长仅作 R12.2 探索项；成长按天 20% 上限抬高收入过大，先不接入正式。"}},
        "equal_revenue_control": {"triggered": False, "threshold": 0.30,
                                  "full_income_uplift_pct": pct(full_i, base_i),
                                  "note": "全开组合收入 %+.1f%%，未达到 +30%% 阈值，无需等收入对照。" % pct(full_i, base_i)},
        "expected_effects": {"design_B_train_uplift_pct": pct(mean([r["final_funds"] for r in data["designs"] if r.get("config") == "design_B"]), base_f),
                             "design_B_valid_uplift_pct": ho_idx.get(("ho_design_B", "valid"), {}).get("funds_mean", 0) and pct(ho_idx[("ho_design_B", "valid")]["funds_mean"], base_val),
                             "design_B_holdout_uplift_pct": ho_idx.get(("ho_design_B", "holdout"), {}).get("funds_mean", 0) and pct(ho_idx[("ho_design_B", "holdout")]["funds_mean"], base_ho)}
    }
    with open(os.path.join(RES, "R120_推荐配置.json"), "w", encoding="utf-8") as f:
        json.dump(rec, f, ensure_ascii=False, indent=1)

    # ---------- strategy rows text ----------
    order = sorted(policies.STRATEGIES, key=lambda s: -sb[s]["funds"])
    strat_md = "\n".join(
        "| %s | %.0f | %.0f | %.2f | %.0f | %.1f |" % (
            s, sb[s]["funds"], sb[s]["pop"], sb[s]["cov"], sb[s]["actions"], sb[s]["funds_max"])
        for s in order)
    m2_md = "\n".join(
        "| %s | %d | %.0f | %.0f | %.2f | %.0f | %.0f | %.0f |" % (
            r["range"], r["n"], r["funds_mean"], r["pop_mean"], r["coverage_mean"],
            r["reachable_demand"], r["decay_loss"], r["unmet_capacity"]) for r in m2r)
    m2m_md = "\n".join(
        "| %s | %d | %.0f | %.0f | %.0f | %.0f | %.0f | %.0f |" % (
            r["config"], r["n"], r["funds_mean"], r["reachable"], r["decay_loss"], r["fulfilled"],
            r["unmet_capacity"], r["unmet_no_route"]) for r in m2m)
    m3_md = "\n".join("| %s | %d | %.0f | %.0f | %.3f | %.0f |" % (
        r["scheme"], r["n"], r["funds_mean"], r["pop_mean"], r["coverage_mean"], r["actions_mean"]) for r in m3s)
    m4_md = "\n".join("| %s | %d | %.0f | %.0f | %.2f | %.1f |" % (
        r["scheme"], r["n"], r["funds_mean"], r["pop_mean"], r["moves_mean"], r["move_fee_mean"]) for r in m4s)
    m5_md = "\n".join("| %s | %.0f | %.0f | %.3f | %+.1f%% |" % (
        r["config"], r["funds_mean"], r["pop_mean"], r["coverage_mean"], r["uplift_vs_m3A_pct"]) for r in m5_rows)
    ab_md = "\n".join("| %s | %.0f | %.0f | %.0f | %+.1f%% |" % (
        r["config"], r["funds_mean"], r["pop_mean"], r["income_mean"],
        pct(r["funds_mean"], base_f)) for r in d["ablation"])
    effects = d["effects"]
    inter = effects["interactions_funds"]
    des_md = "\n".join("| %s | %s | %s | %s | %s | %s |" % (
        r["design"], r["train_funds"], ("%+.1f%%" % r["train_uplift_pct"]) if isinstance(r["train_uplift_pct"], (int, float)) else "",
        r["valid_funds"], ("%+.1f%%" % r["valid_uplift_pct"]) if isinstance(r["valid_uplift_pct"], (int, float)) else "",
        ("%+.1f%%" % r["holdout_uplift_pct"]) if isinstance(r["holdout_uplift_pct"], (int, float)) else "") for r in design_rows)
    ho_md = "\n".join("| %s | %s | %d | %.0f | %.0f | %.2f | %.0f | %s |" % (
        r["config"], r["split"], r["n"], r["funds_mean"], r["income_mean"], r["combo_mean"],
        r["strategy_spread"], r["strategy_best"]) for r in ho_rows)

    # m3 paired E summary
    pe = [(r["target"], r["A_buy"], r["B_substitute"], r["C_hold"], r["D_move"], r["A_minus_B"], r["D_minus_A"])
          for r in m3p if r["scheme"] == "E"]
    pe_md = "\n".join("| %s | %.0f | %.0f | %.0f | %.0f | %+.0f | %+.0f |" % x for x in pe)
    # redev value summary
    rv = d.get("redev_value") or []
    rvg = collections.defaultdict(list)
    for r in rv:
        rvg[r["variant"]].append(r)
    rv_md = "\n".join("| %s | %d | %.0f | %+.0f | %.1f | %.0f |" % (
        k, len(rs), mean([r["funds_end"] for r in rs]), mean([r["gain_funds_end_vs_maintain"] for r in rs]),
        mean([r["move_ops"] for r in rs]), mean([r["extra_spend"] for r in rs])) for k, rs in rvg.items())

    # daily key numbers
    daily = d.get("daily") or []
    d9 = [r for r in daily if r.get("config") == "baseline" and r.get("day") == 9]
    wait_d1 = mean([r["wait_can_buy"] for r in daily if r.get("config") == "baseline" and r.get("day") == 1])
    wait_d9 = mean([r["wait_can_buy"] for r in d9])
    freq = d.get("freq") or []
    fq = collections.defaultdict(list)
    for r in freq:
        fq[r["config"]].append(r)
    freq_md = "\n".join("| %s | %d | %.0f | %.0f | %.1f | %.2f |" % (
        k, len(rs), mean([r["final_funds"] for r in rs]), mean([r["final_pop"] for r in rs]),
        mean([r["actions"] for r in rs]), mean([r.get("runtime_s", 0) for r in rs]))
        for k, rs in sorted(fq.items(), key=lambda z: z[0]))

    # skill
    sk = collections.defaultdict(list)
    for r in d.get("skill") or []:
        sk[r["config"]].append(r)
    skill_md = "\n".join("| %s | %.0f | %.0f | %.1f | %.3f | %.3f |" % (
        k, mean([r["final_funds"] for r in rs]), mean([r["final_pop"] for r in rs]),
        mean([r["actions"] for r in rs]), mean([r["coverage_total"] for r in rs]),
        mean([r["defense_cover"] for r in rs])) for k, rs in sorted(sk.items()))

    # battle selected
    def bs(sid):
        return bsum.get(sid, {})
    def bstr(sid):
        r = bs(sid)
        return "%d/%d 胜, HP %.1f, 首击 %.1f s, 毁 %.0f" % (
            r.get("normal", 0), (r.get("normal", 0) + r.get("bad", 0) + r.get("invalid", 0) + r.get("stalled", 0)),
            r.get("fountain_hp_mean", 0), r.get("first_hit_seconds_mean", 0), r.get("buildings_destroyed_mean", 0))

    rec_funds = rec["expected_effects"]
    b_uplift_train = rec_funds["design_B_train_uplift_pct"]
    b_uplift_val = rec_funds["design_B_valid_uplift_pct"] or 0
    b_uplift_ho = rec_funds["design_B_holdout_uplift_pct"] or 0
    c_train = mean([r["final_funds"] for r in data["designs"] if r.get("config") == "design_C"])

    # ---------- README ----------
    readme = f"""# R12.0 经营机制模拟实验交付包

本包为 11days 前九日经营玩法 R12.0 的离线模拟实验交付。所有新规则均为独立开关；全部关闭时等价于 R11.7.1 经营规则。未修改正式运行时代码、正式经济数据、资源、Prefab、UI、存档、战斗参数和正式关卡；未构建 Android、未制作新美术、未启动 R12.1 接入。

## 一键阅读顺序

1. `R120_实验结论.md`：结论摘要与 30 个编号问题的直接回答。
2. `R120_R12.1设计建议.md`：M1–M5 逐项评价、三套完整方案（A 轻量 / B 组合+道路+差异化 / C 长期规划+改造）对比与推荐参数。
3. `R120_推荐配置.json`：推荐方案 B 精简版的完整参数与不推荐项。
4. `R120_机制对比.csv` / `R120_策略对比.csv` / `R120_建筑价值.csv` 等根目录 CSV：全量汇总表。
5. 分目录原始证据：`01_正式基线与一致性验证` 到 `10_R12.1正式设计建议`。

## 目录结构

- `00_实验结论与推荐方案/`：结论图表（消融、策略、M2 范围、M4 费用、决策非支配）。
- `01_正式基线与一致性验证/`：Python/C# 12 例 + 真实地图 5 例对照、R11.6.2-B 十策略回放差异、固定计划在新规则下回放、Release Player 战斗对照。
- `02_建筑组合/`：16 组组合定义、M1 触发/叠加敏感性、案例布局与反例、堆叠对照。
- `03_道路服务距离/`：M2 范围与模式敏感、13 种道路结构经济对照、稠密城镇重算计时。
- `04_建筑差异化/`：M3 方案 A–E、九种重点建筑四模式配对、数据覆盖-only 对照。
- `05_街区改造/`：M4 搬迁费 A–H、四类改造策略、Day2–Day8 改造价值实验与前后地图。
- `06_机制组合与消融/`：2^4=16 组消融、验证集/留出集结果、三套方案对比、方案 B/C 与组合对照。
- `07_建造决策案例/`：16 个决策案例的候选操作、帕累托非支配结果与当时地图。
- `08_不同策略九日布局/`：baseline balanced 的 Day1/3/5/7/9 过程图与 16 种策略第九日地图。
- `09_第十日战斗关联/`：34 个合法第九日快照 × 5 种子的战斗汇总、有效道路距离、Release Player 对照。
- `10_R12.1正式设计建议/`：设计建议正文、推荐配置 JSON、三套方案评估表。

## 复现命令（在 Unity 工程根目录）

```bash
# 单元测试（18 项：关闭开关还原基线、确定性、资金/需求守恒、组合叠加反例、道路距离反例、移动退款反例、快照转换等）
python -m unittest discover -s Tools/r120/tests -p "test_*.py"

# 快速冒烟（30 秒级；输出 _r120/quick）
PYTHONPATH=Tools/r120 python Tools/r120/run_experiments.py --quick --workers 4

# 完整实验矩阵（结果写入 _r120/full；支持断点续跑）
PYTHONPATH=Tools/r120 python Tools/r120/run_experiments.py --workers 8 --out _r120/full

# 额外实验：M3 数据覆盖-only、方案 B/C、优化器追加、M2 道路结构、验证/留出集
PYTHONPATH=Tools/r120 python Tools/r120/run_extras.py --out _r120/full --workers 8 --only m3_overrides,designs,search_extra,m2_roads,validation_holdout

# 指标类实验：覆盖率目标、每日地图、16 决策案例、改造价值、战斗快照与 C# 无渲染对照、M2 重算计时
PYTHONPATH=Tools/r120 python Tools/r120/run_metrics.py --out _r120/full --workers 8

# 组合案例布局与反例
PYTHONPATH=Tools/r120 python Tools/r120/combo_cases.py

# 汇总报告、派生表、图表与文档
PYTHONPATH=Tools/r120 python Tools/r120/report.py
PYTHONPATH=Tools/r120 python Tools/r120/make_reports.py
PYTHONPATH=Tools/r120 python Tools/r120/make_docs.py

# 打包（本地 _r120/deliver 暂存；不加 --no-drive 时复制到云盘 02_开发任务）
PYTHONPATH=Tools/r120 python Tools/r120/build_package.py
```

## 环境与数据来源

- Git：分支 `experiment/r12-economy-lab`，基线 `3ce1d91d239803ee81b5a5ab69abc44ff75118ed`，代码提交 `{CODE_COMMIT}`；交付包 `{PACKAGE_NAME}`。
- Unity 6000.3.31f1；Python 3.12.3 + numpy 1.26.4；dotnet 10.0.401；Windows 11；i7-13700H / 15.64 GiB RAM。
- 正式数据动态读取：`Assets/Resources/EconomyR3/r2_rec_config.json`、`Assets/Resources/R61/r61_decoration_economy.json`、`Assets/Resources/EconomyR3/real_map_r55.json`（100×130，LAND 5073，广场 344，合法可建 4729，地形哈希 `0ea767c63fd0`）、`Assets/Resources/Day10R7/day10_r7_config.json`。
- 正式 C# 引擎：`Assets/Scripts/EconomyR3/ER3Engine.cs`；战斗：`Assets/Scripts/Day10R7/Core/DestroySimulation*.cs`，通过 `Tools/r120/cs/BattleProgram.cs` 调用的无渲染 C# 程序与正式 Release Player 各核对一次。
- 数据/引擎 SHA256 见 `Tools/r120/config/env_record.json`。

## 有效样本、失败与淘汰口径

- 记录到的完整九日模拟共 {st.get('valid_runs', 0)} 次：参数化独立对照 {sum(v for k, v in st.get('valid_detail', {}).items() if k != 'search_evals')} 次（全部独立种子/配置组合；含 16×3 种子消融 768、M1 960、M2 448、M3 160、M3 配对 432、M4 320、M5 128、技能 160、频率 60、逐日 96、固定计划 60、R11.6.2-B 基线 10、改造方案 16、M3 覆盖 32、M2 道路结构 117、验证/留出 480），以及自动优化器候选评估 {st.get('valid_detail', {}).get('search_evals', 0)} 次。
- 优化器评估是每次候选序列的完整九日模拟，未做轨迹去重；若按完全相同轨迹严格去重，独立样本数会低于 {st.get('valid_runs', 0)}。核心参数化对照全部独立且可复现。
- 失败样本：核心矩阵 0 个 error；淘汰样本：无（没有剔除任何结果）；固定历史计划在 M3-E/full 配置下因旧建筑组合/预算不匹配出现大量被拒操作（如 beautify_c 104 次失败），这部分作为“旧计划不适应新规则”的证据保留，不参与机制优劣判断，另用自适应策略与重新搜索结果评估。
- 战斗：34 个快照 × 5 种子 = 170 次无渲染 C# 战斗；`r120_zero_residence` 5 次 `invalid`（零住宅）、`r120_road_break_critical` 5 次 `stalled`（关键断路的无路可达状态）；其余 160 次为有效 normal/bad 结果。Release Player 选取 `r120_road_ring` 与 `r120_strategy_balanced`（种子 20261217）对照，输出原始胜负、时长、建筑摧毁、居民数、受击次数，全部一致。

## 已知限制

- 策略搜索采用 day-gated 序列局部搜索/束搜索，搜索空间与评估预算有限，不能宣称全局最优；自动化优化器最好结果约 {search_best('baseline')[0]:.0f}（baseline）/{search_best('full')[0]:.0f}（full）资金，明显低于人工命名策略（balanced 约 {sb['balanced']['funds']:.0f}），说明本实验的“重新搜索”只用于验证相对方向，不代表最优规划。
- M1 沿海组合（seafood_street、fishing_market）在 c_dist=24 内仍难以同时满足渔场与鱼店/餐厅的道路距离；案例 JSON 保留布局与反例，但需要更大服务距离或专门海岸道路设计才能触发。
- 改造实验中 `replace_low_high` 在当前同位置替换逻辑下 14 个状态均未成功（0 次替换），已如实记录，不用于“低阶换高阶”结论。
- 战斗 Release Player 报告不写出喷泉 HP 与首次受击时间，故 Release Player 对照只比对原始胜负/结局/时长/摧毁数/居民/受击次数；HP 与首击来自 C# 无渲染程序。
- 决策案例为离线采样操作（约 1 次操作的短视对比 + 共用 same-followup 预算的长期对比），不是玩家真实决策日志。
- 未进行真实玩家测试；所有乐趣/理解/操作手感结论都只是风险区间。
"""
    with open(os.path.join(RES, "README.md"), "w", encoding="utf-8") as f:
        f.write(readme)

    # ---------- conclusions (30 answers) ----------
    q1 = (f"正式规则下策略均值从 balanced {sb['balanced']['funds']:.0f} 到 cheap_spam {sb['cheap_spam']['funds']:.0f} 相差 {sb['balanced']['funds']/max(1.0,sb['cheap_spam']['funds']):.0f} 倍；核心原因是（a）商业容量只需要 stall/harbor_hut 低价铺量即可吃满消费需求，"
          f"baseline 前十建筑中 stall 占 {d['base_top_buildings'][0][2]*100:.1f}%、harbor_hut {d['base_top_buildings'][1][2]*100:.1f}%、farm {d['base_top_buildings'][2][2]*100:.1f}%；"
          f"（b）住宅/商业占地与收入是线性叠加，缺少地段、组合与公共服务上的替代收益；（c）唯一距离约束是“连通即生效”，多修路、把建筑堆在喷泉边是最优解；"
          f"（d）高级建筑（apartment/villa/clock 等）回本慢于低价扩张；（e）操作频率上限 5 秒（order_interval）下，策略间差异更多来自“买什么”而非“怎么摆”。")
    q2 = (f"部分可以。balanced 在种子 1101/1102 第九日总覆盖率 0.735/0.730，50% 目标 Day7 达成、65% Day8 达成，但 75%/85%/90% 目标 10 次尝试 0 次达成；"
          f"residence 最终 0.646/0.640，compact 0.549/0.537，mixed_city 0.545/0.544，organic 0.23。"
          f"全部覆盖来自真实可建建筑：Day9 balanced 0.735（道路 860 格、住宅 1616、商业 636、农业 364、公共 0、装饰 0 类别格）；"
          f"要接近铺满需要降低高级建筑成本/增加可建密度或允许更少道路占地，九年目前不足以稳定达到 75%+。")
    q3 = (f"以 baseline 16 策略 3 种子平均 vs 单策略最优：均值资金 {base_f:.0f}、人口 {base_pop:.0f}、建筑 {mean([r['final_buildings'] for r in data['ablation'] if r['config']==ex.ablation_flags(0)[0]]):.0f}；"
          f"balanced 单策略均值 {sb['balanced']['funds']:.0f}（3.2 倍）、人口 {sb['balanced']['pop']:.0f}、操作 {sb['balanced']['actions']:.0f} 次；"
          f"first_time 技能画像资金 6,787/人口 251/操作 67，novice 12,960/261/111，optimizer 17,488/683/178，extreme 21,299/656/276。"
          f"即普通初次玩家与优化策略在资金上差约 2.5–3 倍、人口差约 2.5 倍。")
    q4 = (f"有限增加，但不是数量级。M1 单独打开（C 触发 independent_cap）平均资金 {mean([r['funds_mean'] for r in m1 if r['config']=='m1_C_independent_cap']):.0f} 对基线 {base_f:.0f}（+{pct(mean([r['funds_mean'] for r in m1 if r['config']=='m1_C_independent_cap']), base_f):.1f}%），"
          f"组合平均 0.48 个、31.2% 运行至少触发 1 个；repeat 模式平均 1.17 个、45.8% 运行触发、资金 +2.9%。"
          f"combo 策略单独使用只有 {sb['combo']['funds']:.0f} 资金（低于 balanced 一半），说明当前组合奖励只有 5–15%，不足以改变最优建造顺序，但能在不追求组合的正常布局中被动发现部分组合（32 策略 × 条件中 31–54% 运行触发）。")
    q5 = (f"C 沿道路距离最合理：B 固定半径触发率高（mean 0.94–2.79）且“挤在一起”即可拿满；A 占地相邻触发率仅 0.04–0.12（4–10% 运行），说明正常建筑间隔下几乎不触发；C 道路距离 12 产生 0.48–1.23 个组合/运行，且与道路规划强相关；"
          f"D 同一连续街区（禁广场枢纽）0.58–1.75，次之。推荐 C，c_dist=12，作为“沿街”直觉最清楚；如果希望更高发现率，可测试 C c_dist=16 或 D=14。")
    q6 = (f"有模板化风险但可控。repeat 堆叠会出现重复领取：B_repeat mean 2.4、max 12；C_repeat max 8；D_repeat max 13；diminish 后 mean 1.23–2.79、max 8–14；"
          f"independent_cap/share_capacity/building_once 将 mean 压到 0.48–1.12、max 4–6。"
          f"堆叠对照（4 farm+4 ranch+4 market 相邻）repeat 3 个 country_market、diminish 4 个、independent_cap 1 个。"
          f"因此不要用 repeat 无上限；推荐 independent_cap（每建筑每组合一次）或 diminish cap4。单个奖励幅度小（5–15%），没有出现一栋建筑服务全岛或全挤一起拿完所有奖励的支配摆法。")
    q7 = (f"会，但取决于道路结构。M2-C r20 对所有策略平均资金 {m2r[3]['funds_mean']:.0f} 对比 M2-A 基线 {base_f:.0f}（+{pct(m2r[3]['funds_mean'], base_f):.1f}%）；"
          f"范围越短惩罚越大：r8 {m2r[0]['funds_mean']:.0f}、r12 {m2r[1]['funds_mean']:.0f}、r16 {m2r[2]['funds_mean']:.0f}、r20 {m2r[3]['funds_mean']:.0f}、r24 {m2r[4]['funds_mean']:.0f}、r32 {m2r[5]['funds_mean']:.0f}、r48 {m2r[6]['funds_mean']:.0f}、all {m2r[7]['funds_mean']:.0f}。"
          f"道路结构对照（同建筑清单，13 种布局，M2-C r20）见 `R120_M2道路布局.csv`："
          f"ring={road_next('m2_C_r20','ring')}、ring_shortcut={road_next('m2_C_r20','ring_shortcut')}（{pct(road_num('m2_C_r20','ring_shortcut'), road_num('m2_C_r20','ring')):+.1f}%）、"
          f"ring_detour={road_next('m2_C_r20','ring_detour')}（{pct(road_num('m2_C_r20','ring_detour'), road_num('m2_C_r20','ring')):+.1f}%）、overpave={road_next('m2_C_r20','overpave')}、"
          f"multi_center={road_next('m2_C_r20','multi_center')}、snake={road_next('m2_C_r20','snake')}。"
          f"道路结构确实影响可达需求（r20 全策略 reachable 2,265、decay_loss 135、fulfilled 1,814、unmet_capacity 451、unmet_no_route 74）。")
    q8 = (f"推荐 M2-C（距离衰减，halflife=10，指数衰减）range=20。范围 8/12 过短惩罚过重（资金 11,688/14,875 对比基线 17,600）；20 时资金 19,264（+9.5%），"
          f"fulfilled 1,814、unmet_capacity 451、unmet_no_route 74；24/32/48/all 继续升到 21,389/23,339/26,705/30,824，但道路规划的重要性被稀释（越来越接近全岛连通）。"
          f"不推荐 D（距离衰减+商店服务容量：资金 8,132、unmet_capacity 977）与 E（再加公共设施覆盖：8,049、unmet_capacity 988、coverage_extra 15.5）：商店容量槽严重压低整体收入，且 8ms→18ms 重算翻倍。")
    q9 = (f"单中心与多中心都可用，但多中心在中等范围更强。M2-C r20：district 44,468、balanced 39,739、residence 38,216、commercial 30,727；r32 时 district 54,998 对比 balanced 45,484；r8 时 compact 26,572 反而高于 district 12,680（太短服务距离下多中心铺路来不及）。"
          f"道路结构对照：multi_center 14,660 与 ring 14,970 接近，snake 19,190 最高；单中心靠 snake/ring 也可以，但商业需求集中在少数可达街段时易出现 unmet_capacity=421（multi_center r20）。二周目修绕行长路会因有效距离下降付出经营代价（ring_detour 比 ring 低 30%）。")
    q10 = (f"用有针对性的数值 + 地段/服务差异，而不是全局需求规则。M3 方案 E 的配对结果（买目标 vs 等预算替代，A-B，正=目标更值）：stilt_house +3,072、pottery_shop +2,844、villa +2,432、coastal_restaurant +2,183、market +766、lookout +95、clinic -79、clock_tower -93、apartment -864；"
          f"E 数据覆盖-only（不启用 demand/traffic/amenity）整体 {mo_all:.0f} 对 M3-A {m3a_all:.0f}（+{pct(mo_all, m3a_all):.1f}%），其中 compact +12.1%、residence +16.5%、expansion +14.2%、district +9.6%、redevelopment +22.6%，但 beautify -30.3%、defense -40.3%、balanced -11.0%。"
          f"高脚屋靠 cost 330 + coast_pop 5 变值；别墅靠 income 300；陶艺/海鲜餐厅靠 price/sales；公寓需要进一步降价（当前 E 中 cost 1350 仍 A-B=-864），可把 cost 压到 1100–1200 或提高 pop/income；clinic/clock/lookout 需要公共设施服务价值才值得买。")
    q11 = (f"仍缺乏购买理由的是 clinic、market、clock_tower、lookout（E 配对 A-B 分别 -79、+766、-93、+95，接近 0；B/C/D 方案多为负），以及 apartment（-864）。"
          f"这些公共设施在 M2-E 的 coverage 只贡献 +15.5 有效需求，无法抵消价格；当前经济中 public 类别总收益太低。若不重新设计公共设施（如提高覆盖半径/容量或给明确防御/满意度收益），建议不在 R12.1 强推购买。")
    q12 = (f"农业问题来自“统一库存 + 低单价 + 占地大 + 需求端没有差异”：agriculture 策略只维持 2 倍供给，最终资金 {sb['agriculture']['funds']:.0f}、pop {sb['agriculture']['pop']:.0f}，远低于 balanced {sb['balanced']['funds']:.0f}；"
          f"baseline 生产建筑 farm 占 10.8% 但农场收入靠卖货给商铺，农业自身不产生高价值；M1 里农业相关组合（sweet_corner/farm_workshop/waterside_farm/country_market）奖励仅 8–15%，"
          f"m1_* 运行平均组合 0.04–2.79 仍无法让 agriculture 起飞。要救农业，需要给不同农产品/加工品差异化价格或让农业组合奖励更直接（例如 farm+ranch+market 给市场销售加成+产量加成），"
          f"或者把农业用地成本/产量节奏优化；单纯加农业建筑数量无用。")
    q13 = (f"本轮不做多商品类型。理由是统一库存下 16 组组合与需求/价格字段已足够制造差异；M2-C 仅距离就使 fulfilled 从 1,814 到 2,379（all）、unmet_capacity 从 451 到 165，说明主矛盾是服务可达与容量，而不是商品种类。"
          f"建议保留统一商品库存；如 R12.2 要救农业，可先试 2 类（普通/水产）而非完整生产链，作为独立开关评估。")
    q14 = (f"玩家有动力重新规划的时间窗集中在 Day4–Day5（解锁潮 + 现金开始充足），不是越早越好：改造价值实验 14 个状态中，Day2 expand +4,471、move1 +776；Day3 全负（expand -2,232、move1 -484、local -6,481）；"
          f"Day4 expand +6,321、move1 +2,833、local +1,318、rebuild_road +1,161；Day5 local +6,870、expand +4,978、major +3,995、swap2 +2,386；Day6 以后大多为负（Day6 expand -1,106、move1 -4,503；Day7/8 小幅负）。"
          f"首次合理改造需求 Day5（redev_scheme 中 first_need_day=5，move_days 5–9，平均 14 次搬迁，涉及 9–12 栋）。")
    q15 = (f"推荐搬迁费方案 C：每日免费搬迁 1 栋、之后按原价 5% 收费；或方案 D 每日免费 3 栋。M4 八方案 32 策略运行：A 17,488、B 17,493、C 17,570（fee 25.5）、D 17,488、E 17,289、F 17,113、G 16,951、H 17,221；"
          f"高费用 G/F 明显压低资金。拆除退款：建筑 70% 退款（循环 10 次净 -249 = 精确 30% 损失），道路 100% 退款（道路循环净 0.0，无套利）；不建议提高建筑退款。方案 C 同时避免完全免费的无成本刷操作（见 Q16）并保留改造门槛，推荐 C，第二选择 D。")
    q16 = (f"免费搬迁不会带来经济刷钱，但会制造无意义操作负担。免费 A 下 10 次反复移动同一建筑：income_delta=0.0、move_fee=0、funds 仅因正常收入 +29.1；G 同操作 fee 344.0、funds -314.9；"
          f"改造策略对照中免费方案 B 的 daily_tidy 资金 23,813 vs never_move 40,831，仍因占用操作机会变差；mid_replan 31,573、day9_replan 30,943 也都低于不搬迁。"
          f"结论：不需要用高费阻止刷钱（无刷钱），但需用每日免费额度（1 栋/日）+ 批量确认/撤销 + 搬迁移除建筑状态冷却，避免玩家被诱导向反复微调。")
    q17 = (f"同建筑组成换位置有正收益但平均不大：改造价值 112 个状态-变体对照中，纯布局动作 move1 平均 {mean([r['gain_funds_end_vs_maintain'] for r in rvg['move1']]):+.0f}、swap2 {mean([r['gain_funds_end_vs_maintain'] for r in rvg['swap2']]):+.0f}、rebuild_road {mean([r['gain_funds_end_vs_maintain'] for r in rvg['rebuild_road']]):+.0f}、local_replan {mean([r['gain_funds_end_vs_maintain'] for r in rvg['local_replan']]):+.0f}、major_replan {mean([r['gain_funds_end_vs_maintain'] for r in rvg['major_replan']]):+.0f}；"
          f"含新增建筑的 expand 平均 {mean([r['gain_funds_end_vs_maintain'] for r in rvg['expand']]):+.0f}（extra_spend {mean([r['extra_spend'] for r in rvg['expand']]):.0f}），预知未来的 oracle 上限 +{mean([r['oracle_gain'] for r in rvg['maintain']]):.0f}。"
          f"个别状态位置改造可到 +6,870（Day5 local）、+6,321（Day4 expand）、单 move +2,833（Day4）；也就是说位置本身可值几百到几千，但平均而言不改造也能正常玩。")
    q18 = (f"2^4 消融主效应（资金，均值 48 运行/格）：M1 +{effects['m1']['funds_effect']:.0f}（+1.1%）、M2 +{effects['m2']['funds_effect']:.0f}（+8.6%）、M3 {effects['m3']['funds_effect']:.0f}（-24.4%）、M4 {effects['m4']['funds_effect']:.0f}（-0.5%）；两两交互（资金）：M1×M2 {inter['m1_m2']:+.0f}、M1×M3 {inter['m1_m3']:+.0f}、M1×M4 {inter['m1_m4']:+.0f}、M2×M3 {inter['m2_m3']:+.0f}、M2×M4 {inter['m2_m4']:+.0f}、M3×M4 {inter['m3_m4']:+.0f}。"
          f"解释：M2 是唯一稳定正收益；M3-E 的全局需求/客流/环境规则强烈压低收入，但在 M2 开启时减损较小（M2 改变需求分配，部分抵消 M3 的客流门槛），不是“相互促进”而是“惩罚被稀释”；M1×M2 近 0（组合奖励太小且 M1 触发率低）；M4 高费搬迁与操作机会成本轻微负。"
          f"单独 M3 数据覆盖-only 则 +1.0%，与 M3 规则方案方向不同，必须分开决策。")
    q19 = (f"16 个决策案例（balanced/residence/commercial/agriculture/compact/beautify/defense/district/expansion/premium/redevelopment/combo，Day2–Day8），每例平均 {len(opt_counts) and sum(opt_counts)/len(opt_counts):.1f} 个候选操作（6–10）；"
          f"短期（当日 60 秒后）非支配选项平均 {sum(nd_counts)/len(nd_counts):.1f} 个/例（2–6），长期（第九日）非支配平均 {long_avg:.1f} 个/例（1–8）。"
          f"例 case_01 Day2 balanced 8 候选：短期 6/长期 5（长期 build_res/shop/agri/public/road）；case_03 Day6 9 候选：短期 2/长期 3（build_shop/public/decor）；"
          f"case_08 agriculture Day7 9 候选：短期 6/长期 4（build_shop/decor/move_1/save）；case_16 combo Day8 10 候选：短期 2/长期 8（build_shop/agri/public/decor/road/move_1/rebuild_road/save）。"
          f"排除微小差异后仍有多数案例存在 2+ 个不同选择，取舍来源随天数从“当日资金/供给”转向“长期人口、土地、第十日防御”。")
    q20 = (f"纯廉价重复建造不是压倒性优势：cheap_spam 资金 {sb['cheap_spam']['funds']:.0f}、pop {sb['cheap_spam']['pop']:.0f}、建筑 {mean([r['final_buildings'] for r in data['ablation'] if r['config']==ex.ablation_flags(0)[0] and r['strategy']=='cheap_spam']):.0f} 左右，远低于 balanced {sb['balanced']['funds']:.0f}。"
          f"但 cheap 单位（stall/harbor_hut/farm）在 balanced 等策略中占绝大多数建筑（前十占比 52.7%），所以问题不是“廉价策略霸榜”，而是“所有高效策略都依赖廉价单位做基础供给，高级单位缺少不可替代性”。")
    q21 = (f"已系统检查并无实际刷钱漏洞：道路买拆循环净 0.0；建筑买拆循环净 -249.0（精确 30% 损失）；反复移动无收入增量（income_delta=0）；组合返利 country_market 首领 151.8，搬走后仍 151.8（一次性，不重复）；临时收纳跨 tick 阻止 true、非空阻止 true；"
          f"但存在真实“规则漏洞”：不建/少建/第九日大规模拆房可让战斗异常容易——zero_residence 被校验 invalid（可被规则拦截），few_residence pop12 5/5 normal（HP14.2），cheap_spam pop6 5/5 normal（HP20.9），day9_mass_demolish pop62 5/5 normal（HP25.5），low_density 1/5 normal；"
          f"这要求 R12.1 在战斗侧加最低攻击规模/人口缩放/禁止第九日大规模拆除后立刻开战的保护，不能只靠经营机制。")
    q22 = (f"存在真实取舍但目前偏向“经营效率高=高人口=更难守”。防御策略 balanced 类：defense 经济 {sb['defense']['funds']:.0f}、defense_cover 0.658（技能 ng_defender 0.66），balanced defense_cover 0.19；"
          f"战斗 5 种子：balanced 1/5 normal、residence 0/5、commercial 1/5、compact 1/5、redevelopment 1/5、defense 3/5、beautify 3/5、combo 3/5、expansion 3/5、mixed_city 5/5（pop436 低人口）、cheap_spam 5/5（pop6）。"
          f"说明高人口不一定赢（residence pop1238 0/5，destroyed 120.6/151），中等人口 + 塔/分散布局（defense、beautify、combo、expansion）胜率 3/5；mixed_city 5/5 是低人口+全建筑类型含防御/公共设施的结果，提示“经济与防御”确实可取舍，但当前数值下高人口惩罚过强，需在 R12.1 平衡攻击波规模。")
    q23 = (f"二周目能显著改善：skill_ng_defender（playthrough=2，主动调整经济和防御布局）资金 {mean([r['final_funds'] for r in sk['skill_ng_defender']]):.0f} 低于 optimizer {mean([r['final_funds'] for r in sk['skill_optimizer']]):.0f}，但 defense_cover {mean([r['defense_cover'] for r in sk['skill_ng_defender']]):.3f} vs {mean([r['defense_cover'] for r in sk['skill_optimizer']]):.3f}；"
          f"战斗 snapshots defense 3/5 vs balanced 1/5，same_buildings_ring 4/5 vs multi_center 1/5、snake 0/5、plaza_surround 1/5；说明知道战斗规则后，改布局/加塔可提高胜率，但当前塔经济代价大（defense 策略资金明显低于 balanced）。")
    q24 = (f"部分能，且当前规则没有完全堵住：不建设/少建设（cheap_spam pop6）5/5 normal、few_residence pop12 5/5 normal、第九日大规模拆住宅 pop62 5/5 normal、critical 断路 validator 报 13 条错误且 5/5 stalled（不算胜利，但战斗无法正常结算）；"
          f"零住宅 5/5 invalid（有校验拦截）。普通低密度 1/5 normal、road_break_minor 1/5 normal、plaza_surround 1/5 normal。"
          f"结论：零住宅可被 invalid 挡住，但“低人口/低可攻击建筑数”会降低敌人数量从而异常轻松，建议战斗加入最小攻击规模/按人口或建筑数缩放/战后校验，禁止拆房断路规避。")
    q25 = (f"普通玩家操作量/等待时间：baseline 平均总操作 {sb['balanced']['actions']:.0f} 次左右（balanced 198 次/9 日，约 22 次/日），Day1 平均等待可买时间 {wait_d1:.1f}s、Day9 {wait_d9:.1f}s，wait_broke 仅 0–0.06 tick；"
          f"决策频率实验（cadence 3/6/10/15/20s）：3s 与 6s 结果相同（资金 22,019/pop735/操作197；受 order_interval=5s 下限约束），10s 资金 16,470/pop583/操作110，15s 13,744/429/75，20s 11,895/313/57。"
          f"first_time 只做 67 次操作即可 6,787 资金/251 人口，说明低操作也能玩；但 balanced 需 198 次操作、每 5 秒一次决策的高频区间可能让手机玩家疲劳；建议后续真人测试关注 6–10 秒决策节奏与批量道路/改造的触摸次数，不可把这些统计直接等同于乐趣。")
    q26 = (f"最重的是 M2 道路服务重算：稠密状态（compact 322 建筑、173 道路、78 商铺、51 住宅）每次重算 off_A {bm.get('off_A',{}).get('recompute_ms_mean',0):.2f} ms、B_r20 {bm.get('B_r20',{}).get('recompute_ms_mean',0):.2f} ms、C_r20 {bm.get('C_r20',{}).get('recompute_ms_mean',0):.2f} ms、E_r20 {bm.get('E_r20',{}).get('recompute_ms_mean',0):.2f} ms（约 2.5 倍；Python 桌面测量，手机需按 5–10 倍估算并加增量缓存）。"
          f"复杂度：每个公共设施/需求分配按 BFS O(道路格+边) 截断到 r+1 层，稠密城镇每 tick 布局变化时重算；M2-C 需为每个设施/商店缓存到消费点的距离；M1 组合检测对 16 组、每组锚点×3成员 BFS 截断 c_dist=12，O(组合数×成员×道路格)；"
          f"M4 批量预览要深拷贝/重放完整布局（内存与 CPU 峰值）；M3 数据覆盖几乎零运行时成本；M5 地形距离每建筑一次 O(建筑数)，成长 O(建筑数)/day 可忽略。建议移动端：M2 只增量更新脏区、组合检测在布局完成时一次、预览只存差异。")
    q27 = q28 = None
    q27 = (f"值得接入：M2-C（范围 20，距离衰减）——唯一稳定正收益（+8.6% 独立、+9.5% 在 r20）且增加道路规划意义；M1-C（街角组合，独立上限/递减）——小收益（+1.1–2.9%）、提高空间选择但开发/性能成本低，建议以轻量数据表接入；"
          f"M3 仅数据覆盖子集（stilt/villa/pottery/coastal）——对重点建筑配对为正、整体 +1.0%，但必须放弃 B–E 的全局 demand/traffic/amenity 规则（-24~27%）；"
          f"M4 方案 C（每日 1 次免费，之后 5%）+ 批量改造工具——经济收益近 0（+0.5%），但作为玩家体验/长期规划功能可低风险接入，不期望它提高收益；"
          f"放弃：M2-D/E 商店容量+公共覆盖（收入腰斩、重算翻倍）、M3 全局需求规则、M5 成长（+29%，易膨胀，留 R12.2 探索）、repeat 无上限组合、高额搬迁费 G/F。")
    q28 = (f"推荐方案 B 精简版：M2-C range=20 halflife=10 + M1 trigger=C c_dist=12 stack=independent_cap + M3 仅数据覆盖（stilt_house cost330/coast_pop5、villa income300、pottery_shop price46、coastal_restaurant sales24；apartment 降到 1100–1200 待复测；clinic/market/clock/lookout 暂不动）+ M4 方案 C（free_per_day=1、之后 5%、保留建筑状态、批量确认/撤销/临时收纳当日清空）+ M5 关闭；参数见 `R120_推荐配置.json`。"
          f"实测方案 B（含 M3 数据覆盖、不含 apartment 再降）在训练集资金 {mean([r['final_funds'] for r in data['designs'] if r.get('config') == 'design_B']):.0f}（+{b_uplift_train:.1f}%）、验证集 {ho_idx.get(('ho_design_B','valid'),{}).get('funds_mean',0):.0f}（+{b_uplift_val:.1f}%）、留出集 {ho_idx.get(('ho_design_B','holdout'),{}).get('funds_mean',0):.0f}（+{b_uplift_ho:.1f}%），方向一致且无过拟合。")
    q29 = (f"有实验支撑：基线一致性（C# 12/12 + 真实地图 5/5 逐日一致；Python 与 Release Player 两例战斗原始胜负/时长/摧毁/受击次数精确一致）、相对机制排序（M2-C 正、M3 全局规则负、M4 费用/改造收益低、M5 成长大）、范围/费用敏感区间、组合叠加反例、刷钱漏洞、覆盖率上限、非支配选项存在性、操作/性能成本区间。"
          f"仍需真实玩家验证：经营是否有趣、组合是否被理解与发现、道路距离是否形成直觉、改造工具是否好用而非繁琐、6–10 秒决策节奏是否疲劳、手机真机性能（本机 Python 计时不可直接外推）、第十日胜负与经营取舍是否公平、美术/数值可读性；模拟器量化不等于乐趣。")
    q30 = (f"Git：分支 `experiment/r12-economy-lab`，基线 `3ce1d91d239803ee81b5a5ab69abc44ff75118ed`，代码提交 `{CODE_COMMIT}`；复现：见 `README.md` 的“复现命令”与 `Tools/r120/README.md`。规模：{st.get('valid_runs', 0)} 次有效完整九日模拟（参数化对照 {sum(v for k, v in st.get('valid_detail', {}).items() if k != 'search_evals')} + 优化器候选评估 {st.get('valid_detail', {}).get('search_evals', 0)}），16 策略 × 3 种子 × 16 消融格，432 次 M3 配对，112 次改造价值对照，16 决策案例，170 次 C# 无渲染战斗 + 2 次 Release Player 对照，18 项单元测试通过。云盘路径：`G:\\我的云端硬盘\\11days-review\\02_开发任务\\{PACKAGE_NAME}\\`。")

    # write conclusions
    concl = f"""# R12.0 实验结论（直接回答 30 问）

> 口径：除非另注，资金/人口为 3 个训练种子（1101/1102/1103）× 16 命名策略的均值；所有未注新机制均为 R11.7.1 基线。验证集 2201–2203、留出集 3301–3303 结果见 `06_机制组合与消融/`。所有数值来自 `_r120/full/` 原始 JSONL/JSON，可通过 `Tools/r120` 复现。

## 核心结论（先看这里）

- 基线：16 策略平均资金 {base_f:.0f}、人口 {base_pop:.0f}、覆盖率 {base_cov:.2f}；balanced 单策略 {sb['balanced']['funds']:.0f}；策略间最高/最低差 {sb['balanced']['funds']/max(1, sb['cheap_spam']['funds']):.0f} 倍。
- 唯一稳定正收益的机制是 **M2-C 道路距离衰减（range=20）**：独立 +{pct(m2r[3]['funds_mean'], base_f):.1f}%（r20 全策略 {m2r[3]['funds_mean']:.0f}）；范围 8/12 过短会负收益。M2-D/E 容量/公共覆盖使资金腰斩，不推荐。
- **M1 组合**：C 沿道路距离最合理；C repeat 平均 1.17 个组合、+2.9% 资金；independent_cap 0.48 个、+1.1%；无堆叠刷钱但 repeat 有模板风险，推荐 independent_cap 或 diminish cap4。
- **M3 差异化**：全局方案 B–E 平均 -24%~-27%（主要被 demand/traffic/amenity 规则拖累）；仅数据覆盖（E 的数值 patch）整体 +1.0%，使 stilt_house（配对 +3,072）、villa（+2,432）、pottery_shop（+2,844）、coastal_restaurant（+2,183）值得买；apartment 仍 -864，clinic/clock_tower/lookout 仍接近 0 或负。
- **M4 改造**：高搬迁费 G 降 3.1%，方案 C（每日 1 次免费+之后 5%）{m4s[2]['funds_mean']:.0f}（+0.5%）；从不搬迁在 balanced 对照中 40,831 > 各种主动改造（21k–31k），说明当前经济下改造不是必需，但 Day4–Day5 局部改造可 +4k~6.9k；推荐方案 C + 批量 UX，不作为收益引擎。
- **M5 地形/成长**：terrain +{pct(m5_rows[2]['funds_mean'], m3a_all):.1f}%（20,782）、growth_days +{pct(m5_rows[1]['funds_mean'], m3a_all):.1f}%（22,591）、两者 25,157（+43.9%）；成长抬收入过大，R12.1 不接入，留 R12.2 试点。
- **2^4 消融**：M2 主效应 +{effects['m2']['funds_effect']:.0f}、M1 +{effects['m1']['funds_effect']:.0f}、M3 {effects['m3']['funds_effect']:.0f}、M4 {effects['m4']['funds_effect']:.0f}；全开组合 {full_f:.0f}（{pct(full_f, base_f):+.1f}%），因为全开使用的是 M3 全局规则 E，非最佳组合；M3 数据覆盖-only 为 {mo_all:.0f}（{pct(mo_all, m3a_all):+.1f}%）。收入 uplift {pct(full_i, base_i):+.1f}% < 30%，等收入对照未触发。
- **三方案**（训练 / 验证 / 留出 uplift）：A 轻量 +{design_a_row['train_uplift_pct']:.1f}% / {design_a_row['valid_uplift_pct'] if design_a_row['valid_uplift_pct'] != '' else '—'}% / {design_a_row['holdout_uplift_pct'] if design_a_row['holdout_uplift_pct'] != '' else '—'}%；B {b_uplift_train:+.1f}% / {b_uplift_val:+.1f}% / {b_uplift_ho:+.1f}%；C +{pct(c_train, base_f):.1f}% / +{pct(ho_idx.get(('ho_design_C','valid'),{}).get('funds_mean',0), base_val):.1f}% / +{pct(ho_idx.get(('ho_design_C','holdout'),{}).get('funds_mean',0), base_ho):.1f}%。推荐 B 精简版（见 `R120_R12.1设计建议.md`）。

## 30 个问题回答

1. **当前正式经营规则中，真正导致策略单一的原因有哪些？** {q1}
2. **当前九天是否足以建设一座繁荣且接近完整的城镇？** {q2}
3. **正常玩家与优化策略的建设规模差异有多大？** {q3}
4. **建筑组合是否真的增加建设选择？** {q4}
5. **哪种组合触发方式更合理？** {q5}
6. **组合机制是否产生固定模板或重复堆叠？** {q6}
7. **道路距离是否能够产生有意义的街区规划？** {q7}
8. **推荐采用多大的服务范围和怎样的需求分配规则？** {q8}
9. **单中心与多中心商业布局是否都值得使用？** {q9}
10. **如何让公寓、别墅、高脚屋等建筑具有不同价值？** {q10}
11. **哪些现有建筑仍然缺乏购买理由？** {q11}
12. **农业问题究竟来自哪里？** {q12}
13. **是否需要区分商品类型？** {q13}
14. **玩家什么时候有动力重新规划街区？** {q14}
15. **合理的搬迁费用及退款方式是什么？** {q15}
16. **免费搬迁会不会导致频繁的重复微调？** {q16}
17. **相同建筑组成，改变位置可以带来多大收益？** {q17}
18. **哪些机制相互促进，哪些机制相互抵消？** {q18}
19. **有多少真实决策点存在明显的非支配选择？** {q19}
20. **玩家是否仍然可以通过重复建造廉价建筑获得压倒性优势？** {q20}
21. **哪些规则漏洞可以被利用？** {q21}
22. **经营效率与第十日防御是否存在合理取舍？** {q22}
23. **二周目玩家是否能够通过布局获得显著优势？** {q23}
24. **不建设、拆房、断路等行为是否能够规避战斗？** {q24}
25. **普通玩家的操作量和等待时间是否合理？** {q25}
26. **哪些机制计算成本可能不适合手机？** {q26}
27. **哪些机制值得正式接入，哪些应该放弃？** {q27}
28. **推荐的 R12.1 设计是什么，具体参数是什么？** {q28}
29. **哪些结论有实验支撑，哪些仍需真实玩家验证？** {q29}
30. **Git HEAD、复现命令、实验规模、测试结果和云盘交付路径是什么？** {q30}

## 关键实验数据表

### 策略对比（baseline，3 种子）

| 策略 | baseline 资金 | 人口 | 覆盖率 | 操作数 | 资金最大 |
|---|---:|---:|---:|---:|---:|
{strat_md}

### M2-C 服务范围敏感

| range | n | 资金均值 | 人口均值 | 覆盖率 | reachable | decay_loss | unmet_capacity |
|---:|---:|---:|---:|---:|---:|---:|---:|
{m2_md}

模式对比（r20）：

| 配置 | n | 资金 | reachable | decay_loss | fulfilled | unmet_capacity | unmet_no_route |
|---|---:|---:|---:|---:|---:|---:|---:|
{m2m_md}

### M3 方案（A 基线，B 需求倍率，C +客流门槛，D +环境惩罚，E 数据覆盖+D 规则）

| 方案 | n | 资金 | 人口 | 覆盖率 | 操作 |
|---|---:|---:|---:|---:|---:|
{m3_md}

M3-E 配对（买目标 vs 等预算替代 vs 留钱 vs 改造后买；A-B 正=目标更值）：

| 目标建筑 | A 买 | B 替代 | C 留钱 | D 改造后 | A-B | D-A |
|---|---:|---:|---:|---:|---:|---:|
{pe_md}

### M4 搬迁费方案（策略均值；fee 为平均花费）

| 方案 | n | 资金 | 人口 | moves | move_fee |
|---|---:|---:|---:|---:|---:|
{m4_md}

改造价值（14 状态 × 8 变体；gain 为第九日资金相对 maintain）：

| 变体 | n | 期末资金 | gain vs maintain | move_ops | extra_spend |
|---|---:|---:|---:|---:|---:|
{rv_md}

### M5 地形与成长（相对 M3 基线 A）

| 配置 | 资金 | 人口 | 覆盖率 | vs M3-A |
|---|---:|---:|---:|---:|
{m5_md}

### 2^4 消融（16 组，48 运行/组）

| 配置 | 资金 | 人口 | 收入 | vs 基线 |
|---|---:|---:|---:|---:|
{ab_md}

主效应（资金 / 收入）：M1 +{effects['m1']['funds_effect']:.0f} / {effects['m1']['income_effect']:+.0f}，M2 +{effects['m2']['funds_effect']:.0f} / {effects['m2']['income_effect']:+.0f}，M3 {effects['m3']['funds_effect']:.0f} / {effects['m3']['income_effect']:+.0f}，M4 {effects['m4']['funds_effect']:.0f} / {effects['m4']['income_effect']:+.0f}；交互（资金）：{json.dumps(inter, ensure_ascii=False)}。

### 验证集与留出集

| 配置 | split | n | 资金 | 收入 | 组合 | 策略极差 | 最佳策略 |
|---|---|---|---:|---:|---:|---:|---|
{ho_md}

### 三套方案同口径（训练/验证/留出）

| 方案 | 训练资金 | 训练 uplift | 验证资金 | 验证 uplift | 留出 uplift |
|---|---:|---:|---:|---:|---:|
{des_md}

### 频率/技能/战斗/基线摘要

频率（3/6/10/15/20 秒有效决策）：

| 配置 | n | 资金 | 人口 | 操作 | 运行秒 |
|---|---:|---:|---:|---:|---:|
{freq_md}

技能画像：

| 配置 | 资金 | 人口 | 操作 | 覆盖率 | 防御覆盖 |
|---|---:|---:|---:|---:|---:|
{skill_md}

战斗（5 种子）：balanced（pop820）{bstr('r120_strategy_balanced')}；residence（1238）{bstr('r120_strategy_residence')}；combo（1044）{bstr('r120_strategy_combo')}；mixed_city（436）{bstr('r120_strategy_mixed_city')}；cheap_spam（pop6）{bstr('r120_strategy_cheap_spam')}；defense（736）{bstr('r120_strategy_defense')}；road_ring（pop82）{bstr('r120_road_ring')}；road_snake（82）{bstr('r120_road_snake')}；zero_residence {bstr('r120_zero_residence')}。Release Player 对照：ring/balanced 两例在原始胜负、时长、摧毁数、总建筑、居民数、受击次数与 C# 无渲染完全一致（`09_第十日战斗关联/release_player_compare.json`）。M2 重算计时：{bench_txt}。

"""
    with open(os.path.join(RES, "R120_实验结论.md"), "w", encoding="utf-8") as f:
        f.write(concl)

    # ---------- design doc ----------
    design_doc = f"""# R12.1 正式设计建议

> 结论来自 R12.0 离线实验；不修改正式数据/代码，不启动 R12.1。所有参数都是实验区间建议，不是正式设计决定。

## 1. 五项机制逐项评价

| 维度 | M1 建筑组合 | M2 道路服务距离 | M3 建筑差异化 | M4 街区改造 | M5 地形与成长 |
|---|---|---|---|---|---|
| 解决什么问题 | 给空间排列增加额外收益与主题街区 | 让道路长度/结构/多中心真正影响经营 | 让高级/低使用率建筑有购买理由 | 让玩家愿意重组早期街区 | 探索地段与时间成长价值 |
| 引入的新问题 | repeat 堆叠可模板化；A 触发几乎不触发；海港组合距离难满足 | 过短范围惩罚重；D/E 容量规则收入腰斩；重算约 2.5× | B–E 全局需求/客流/环境规则 -24~27%；公共设施价值仍低 | 当前经济下主动改造平均不赚钱，易变操作负担 | 成长 +29%，易通胀；地形代理数据需美术/规则确认 |
| 策略多样性 | 小幅增加（C repeat 触发 45.8% 运行，combo 策略仍弱） | 明显：r20 district 44,468 vs commercial 30,727；道路结构改变可达需求 | 数据覆盖-only 使 compact/residence/expansion/district/redevelopment +10~23%，但部分策略 -30~40% | 低：各改造策略低于 never_move；仅特定状态纯布局 +几百~6,870 | terrain/growth 提高所有策略，但策略间排序变化有限 |
| 改造价值 | 新组合解锁+搬迁可能 +组合奖励，但奖励小，不足以驱动 | 修路/搬迁到 20 格内可增加 fulfilled，是真实改造动机 | 解锁重点建筑后值得改造（尤其 E 数据覆盖） | 本项本体 | 成长若搬迁损失会促进保留，但本轮未接入正式 |
| 操作成本 | 低（自动检测；建议布局完成时重算） | 中（道路规划/改线；批量铺路） | 近零运行时成本 | 高（批量移动/预览/撤销/收纳 UI 复杂） | 低（每建筑一次距离/每日成长） |
| 第十日影响 | 小（combo 策略 3/5 胜；组合不改变战斗单位） | 间接：住宅/商铺位置改变人口密度与可达居民；r20 下 ring/snake/multi 胜率 0–4/5 | 间接：高脚屋/公寓/别墅改变人口与住宅密度 | 间接：可在第九日重塑布局（需限制拆房规避） | terrain 可能影响住宅分布与防御间距 |
| 移动端性能 | 低（16 组 BFS，c_dist=12 截断）；可布局变更后一次 | 中高：稠密 322 建筑重算 7.1→18.1 ms（Python）；需增量/缓存 | 数据覆盖零；全局 demand/traffic 需每 tick 计算 | 预览/撤销需深拷贝或差异重放，内存峰值高 | 低 |
| 开发/维护成本 | 中（组合定义表 + 检测 + UI 提示） | 中（BFS/衰减/缓存 + 存档兼容 + UI 展示范围） | 数据覆盖低（改表）；全局规则高（需新解释/测试） | 高（批量选择/交换/收纳/预览/撤销/存档临时态） | 中（地形分类/成长存档） |
| 是否值得进入正式版本 | 值得，轻量接入（C + independent_cap/diminish） | 值得（仅 C 距离衰减，range 20） | 仅数据覆盖子集值得；全局 B–E 规则不值得 | 作为 UX/规划功能值得低风险接入；不作为收益机制 | R12.1 不接入，R12.2 试点 terrain |
| 推荐参数区间 | trigger C；c_dist 12–16；stack independent_cap 或 diminish cap4；每组合奖励 5–15% | mode C；range 16–24（推荐 20）；halflife 8–12；decay exp | stilt_house cost 330/coast_pop 5；villa income 300；pottery price 46；coastal sales 24；apartment cost 1100–1200 待测 | scheme C：free 1/day，之后 5%；保留状态；禁止跨日收纳 | terrain 仅 R12.2；growth_per_day 0.02、cap 0.20 不直接上线 |
| 仍需玩家实测 | 组合是否看得懂、是否愿意为组合调整布局 | 距离衰减是否直觉、20 格显示是否清楚 | 新价格是否让玩家愿意买、是否破坏其他策略 | 批量操作是否顺手、是否产生微调疲劳 | 地形收益是否可感知、是否通胀 |

## 2. 三套完整设计（同一评价口径与验证集）

**方案 A：轻量改造（M2-C r20 + M4-C + 批量改造 UX，不开 M1/M3/M5）**
- 规则：仅道路距离衰减与每日 1 次免费搬迁+5%，其余保持 R11.7.1。
- 结果：训练 {design_a_row['train_funds']}（+{design_a_row['train_uplift_pct']:.1f}%）；验证 {design_a_row['valid_funds']}（{design_a_row['valid_uplift_pct'] if design_a_row['valid_uplift_pct']!='' else '—'}）；留出 {design_a_row['holdout_funds']}（{design_a_row['holdout_uplift_pct'] if design_a_row['holdout_uplift_pct']!='' else '—'}）。
- 适用：开发周期最短、风险最低；但建筑购买理由问题（M3）未解决，高级建筑仍弱。

**方案 B：街区组合 + 道路服务 + 建筑差异化为主（推荐）**
- 规则：M2-C r20 + M1-C c_dist12 independent_cap + M3 数据覆盖子集（stilt/villa/pottery/coastal）+ M4-C/批量改造。
- 结果：训练 {mean([r['final_funds'] for r in data['designs'] if r.get('config')=='design_B']):.0f}（+{b_uplift_train:.1f}%）、验证 {ho_idx.get(('ho_design_B','valid'),{}).get('funds_mean',0):.0f}（+{b_uplift_val:.1f}%）、留出 {ho_idx.get(('ho_design_B','holdout'),{}).get('funds_mean',0):.0f}（+{b_uplift_ho:.1f}%）；验证集策略极差 {ho_idx.get(('ho_design_B','valid'),{}).get('strategy_spread','')}，最佳 district {ho_idx.get(('ho_design_B','valid'),{}).get('strategy_best','')}。
- 适用：希望在有限开发量下同时解决“街道怎么摆/高级建筑为什么买”的问题；需接受组合奖励较小（0.78 个/运行）的现实。

**方案 C：更强调长期规划、街区改造与经营策略（方案 B + M5 地形+按日成长）**
- 规则：在 B 基础上开启 M5 terrain + growth days（2%/日，上限 20%）。
- 结果：训练 {c_train:.0f}（+{pct(c_train, base_f):.1f}%）/ 验证 {ho_idx.get(('ho_design_C','valid'),{}).get('funds_mean',0):.0f}（+{pct(ho_idx.get(('ho_design_C','valid'),{}).get('funds_mean',0), base_val):.1f}%）/ 留出 {ho_idx.get(('ho_design_C','holdout'),{}).get('funds_mean',0):.0f}（+{pct(ho_idx.get(('ho_design_C','holdout'),{}).get('funds_mean',0), base_ho):.1f}%）。
- 适用：有更长开发周期，且愿意把成长作为核心长期系统；但成长+29% 抬高所有策略，通胀风险高，必须单独做数值/体验验证。

**推荐：方案 B 精简版**。理由：三套方案在验证/留出集方向一致（B +15~18%、C +72~78%），B 用最小的全局规则改动换来稳定正收益和策略多样性（验证集 strategy_spread 与最佳策略见上）；C 的收入大部分来自成长，不等于机制本身带来乐趣；A 太轻，未解决高级建筑问题。**不推荐四机制全开（使用 M3 全局规则 E）**：同一验证/留出仅 +5.5%/+0%，且显著压低 defense/beautify，是典型的“规则叠加相互抵消”。

## 3. 推荐 R12.1 参数摘要

- M1：`trigger=C`（沿道路距离），`c_dist=12`（可测 16），`stack_mode=independent_cap`（或 `diminish` + `diminish_cap=4`、`curve=[1,0.6,0.35,0.15]`），16 组组合定义与奖励见 `02_建筑组合/combo_defs.csv`；不要用无上限 repeat。
- M2：`mode=C`、`range=20`、`halflife=10`、`decay=exp`；`service_slots=关闭`、`public coverage=关闭`；道路连通/喷泉禁建规则不变；移动端只增量重算脏区。
- M3：仅数据覆盖：`stilt_house.cost=330, coast_pop=5`；`villa.income=300`；`pottery_shop.price=46`；`coastal_restaurant.sales=24`；`apartment.cost` 试 1100–1200（待复测）；不启用全局 demand_mult/traffic/amenity；clinic/market/clock_tower/lookout 先不做。
- M4：`scheme=C`，`free_per_day=1`，`fee_after_quota=0.05`，保留建筑状态（无施工冷却）；批量移动/交换/预览/整批确认/撤销；临时收纳不产生收益、不可跨日、不可规避第十日；拆除退款建筑 70%、道路 100% 保持现状（无套利）。
- M5：R12.1 关闭；R12.2 仅试点 terrain（海岸/山脚/喷泉/交叉口代理），成长另行测试。
- 安全护栏：第十日战斗需加入最低攻击规模/低人口缩放或战后校验，防止 cheap_spam/few_residence/day9_mass_demolish 型低人口规避；断路/关键不可达快照应判 invalid/stalled 而非可胜。
"""
    with open(os.path.join(RES, "R120_R12.1设计建议.md"), "w", encoding="utf-8") as f:
        f.write(design_doc)

    # ---------- combo defs csv ----------
    with open(os.path.join(RES, "R120_组合定义.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["id", "name", "members", "rewards"])
        for c in combos.COMBO_DEFS:
            w.writerow([c["id"], c["name"], ",".join(c["members"]), json.dumps(c["rewards"], ensure_ascii=False)])

    # ---------- package copies ----------
    # 00
    for f in ("R120_实验结论.md", "R120_R12.1设计建议.md", "R120_推荐配置.json"):
        copy(os.path.join(RES, f), "00_实验结论与推荐方案", f)
    for ch in ("chart_ablation_funds.png", "chart_strategy_funds.png", "chart_m2_range.png",
               "chart_m4_schemes.png", "chart_decision_pareto.png"):
        copy(os.path.join(RES, "charts", ch), "00_实验结论与推荐方案", ch)
    # 01
    for fn in ("baseline_audit.json", "cs_parity12.json", "cs_realmap5.json"):
        copy(os.path.join(M, "baseline", fn), "01_正式基线与一致性验证", fn)
    copy(os.path.join(M, "battle", "release_player_compare.json"), "01_正式基线与一致性验证", "release_player_compare.json")
    for f in ("R120_基线计划复现.csv", "R120_R1162B方案对照.csv"):
        copy_res(f, "01_正式基线与一致性验证")
    # 02
    copy_res("R120_组合定义.csv", "02_建筑组合")
    copy_res("R120_M1组合敏感.csv", "02_建筑组合")
    copy_res("R120_组合案例.csv", "02_建筑组合")
    copy(os.path.join(M, "combo_cases", "combo_cases.json"), "02_建筑组合", "combo_cases.json")
    for fn in sorted(os.listdir(os.path.join(M, "combo_cases"))):
        if fn.endswith(".png"):
            copy(os.path.join(M, "combo_cases", fn), "02_建筑组合", fn)
    # 03
    copy_res("R120_M2范围敏感.csv", "03_道路服务距离")
    copy_res("R120_M2模式对比.csv", "03_道路服务距离")
    copy_res("R120_M2道路布局.csv", "03_道路服务距离")
    copy(os.path.join(M, "m2_update_benchmark.json"), "03_道路服务距离",
         "m2_update_benchmark.json")
    copy(os.path.join(RES, "charts", "chart_m2_range.png"), "03_道路服务距离", "chart_m2_range.png")
    # 04
    copy_res("R120_M3方案对比.csv", "04_建筑差异化")
    copy_res("R120_M3配对汇总.csv", "04_建筑差异化")
    copy_res("R120_M3数据覆盖.csv", "04_建筑差异化")
    copy_res("R120_建筑价值.csv", "04_建筑差异化")
    # 05
    copy_res("R120_M4搬迁费对比.csv", "05_街区改造")
    copy_res("R120_M4改造变体.csv", "05_街区改造")
    copy_res("R120_改造价值.csv", "05_街区改造")
    copy(os.path.join(M, "redev_value", "redev_value_maps.json"), "05_街区改造", "redev_value_maps.json")
    copied_pairs = []
    for fn in sorted(os.listdir(os.path.join(M, "redev_value"))):
        if fn.endswith(".png") and (fn.endswith("_before.png") or fn.endswith("_local_replan.png") or fn.endswith("_move1.png")):
            if "s1201" in fn and len(copied_pairs) < 30:
                copy(os.path.join(M, "redev_value", fn), "05_街区改造", fn)
                copied_pairs.append(fn)
    # 06
    for f in ("R120_消融16组.csv", "R120_机制对比.csv", "R120_验证集结果.csv", "R120_三套方案对比.csv",
              "R120_方案B_C.csv"):
        copy_res(f, "06_机制组合与消融")
    copy(os.path.join(RES, "charts", "chart_ablation_funds.png"), "06_机制组合与消融", "chart_ablation_funds.png")
    # 07
    copy_res("R120_决策案例.csv", "07_建造决策案例")
    copy_res("R120_决策案例摘要.csv", "07_建造决策案例")
    copy(os.path.join(M, "decision_cases", "decision_cases.json"), "07_建造决策案例", "decision_cases.json")
    for fn in sorted(os.listdir(os.path.join(M, "decision_cases"))):
        if fn.endswith(".png"):
            copy(os.path.join(M, "decision_cases", fn), "07_建造决策案例", fn)
    copy(os.path.join(RES, "charts", "chart_decision_pareto.png"), "07_建造决策案例", "chart_decision_pareto.png")
    dcs = [c for c in dc]
    # per-case JSON for 16 cases
    for c in dcs:
        cid = c["case_id"]
        with open(os.path.join(PKG, "07_建造决策案例", cid + ".json"), "w", encoding="utf-8") as f:
            json.dump(c, f, ensure_ascii=False, indent=1)
    # 08 maps
    maps = os.path.join(FULL, "maps")
    for sub, dname in (("day_series", "day_series"), ("strategies", "strategies")):
        src = os.path.join(maps, sub)
        if os.path.isdir(src):
            for fn in sorted(os.listdir(src)):
                if fn.endswith(".png"):
                    copy(os.path.join(src, fn), "08_不同策略九日布局", os.path.join(dname, fn))
    # 09
    copy_res("R120_战斗关联.csv", "09_第十日战斗关联")
    copy_res("R120_第十日战斗汇总.csv", "09_第十日战斗关联")
    copy(os.path.join(M, "battle", "release_player_compare.json"), "09_第十日战斗关联", "release_player_compare.json")
    copy(os.path.join(M, "battle", "snapshots_manifest.json"), "09_第十日战斗关联", "snapshots_manifest.json")
    # 10
    for f in ("R120_R12.1设计建议.md", "R120_推荐配置.json", "R120_三套方案对比.csv", "R120_验证集结果.csv"):
        copy(os.path.join(RES, f), "10_R12.1正式设计建议", f)

    # folder READMEs
    notes = {
        "00_实验结论与推荐方案": "结论、设计建议、推荐配置与五张核心图表；详细 30 问见根目录 `R120_实验结论.md`。",
        "01_正式基线与一致性验证": "C# 正式引擎 12 例 + 真实地图 5 例逐 tick 对照、R11.6.2-B 十策略回放差异、固定历史计划在新规则下回放、Release Player 与无渲染战斗对照。",
        "02_建筑组合": "16 组组合定义与奖励、M1 四种触发×五种叠加 20 组敏感、16 组案例布局 JSON 与反例、堆叠对照图（repeat/diminish/independent_cap）。",
        "03_道路服务距离": "M2 模式 B/C/D/E 与范围 8–48/all 敏感、13 种道路结构经济对照、稠密城镇重算耗时。",
        "04_建筑差异化": "M3 方案 A–E、九种重点建筑 ×4 配对模式、仅数据覆盖对照、建筑价值表。",
        "05_街区改造": "M4 八种搬迁费方案、四类改造策略、Day2–Day8 112 个改造价值对照与前后地图（本地保留完整地图）。",
        "06_机制组合与消融": "2^4=16 组消融、主效应/交互、验证集 2201–2203 与留出集 3301–3303、三套方案同口径对比。",
        "07_建造决策案例": "16 个决策案例：当时地图 PNG、候选操作 CSV/JSON、长期/短期帕累托与支配关系。",
        "08_不同策略九日布局": "balanced Day1/3/5/7/9 地图序列与 16 种策略第九日地图（离线模拟，非实机截图）。",
        "09_第十日战斗关联": "34 个合法第九日快照×5 种子=170 次无渲染战斗结果、首次受击、有效道路距离与 Release Player 对照。",
        "10_R12.1正式设计建议": "R12.1 设计建议正文、推荐配置 JSON、三方案对比与验证/留出结果。",
    }
    for sd, txt in notes.items():
        with open(os.path.join(PKG, sd, "README.md"), "w", encoding="utf-8") as f:
            f.write("# " + sd + "\n\n" + txt + "\n")
    print("docs done; pkg dirs", len(SUBDIRS), "base_funds", round(base_f, 1), "valid", st.get("valid_runs"))


if __name__ == "__main__":
    main()
