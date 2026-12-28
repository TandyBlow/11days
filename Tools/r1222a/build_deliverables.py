# -*- coding: utf-8 -*-
"""Assemble R12.2.2-A CSVs, raw evidence package, MANIFEST and SHA256SUMS."""
import collections
import csv
import hashlib
import json
import os
import shutil
import subprocess
import sys
import zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
import analyze_real as AR  # noqa: E402

ROOT = L.WT
PKG = os.path.join(ROOT, "deliver", "R12.2.2-A_真实经营基线与模拟器差异审查")
DOCS = L.DOCS
AN = os.path.join(L.RAW, "analysis")
REAL = os.path.join(L.RAW, "real")
PLANS = os.path.join(HERE, "plans")
BASE = L.BASE
BASELINE_SHA = "456d19d9ad30f995e6646104659a6cff49c584a7"

RUNS = [
    ("A2_full9_rerun", "A_自然游玩(full9固定脚本)", "Tools/r1222a/plans/none_full9_builtin"),
    ("B2_planned_5101", "B_规划游玩", "Tools/r1222a/plans/B2_planned_5101.json"),
    ("B3_planned_5102", "B_规划游玩", "Tools/r1222a/plans/B3_planned_5102.json"),
    ("C2_highcov_5101", "C_高覆盖游玩", "Tools/r1222a/plans/C2_highcov_5101.json"),
    ("C3_highcov_5102", "C_高覆盖游玩", "Tools/r1222a/plans/C3_highcov_5102.json"),
    ("B1_planned_balanced", "B_规划游玩(中止)", "Tools/r1222a/plans/planned_balanced_5101.json"),
    ("C1_high_coverage", "C_高覆盖游玩(中止)", "Tools/r1222a/plans/high_coverage_road_5101.json"),
]
SAMPLE_ID = {"B1_planned_balanced": "B1_aborted_planned_balanced", "C1_high_coverage": "C1_aborted_high_coverage"}


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def write_csv(name, header, rows, docs=True):
    os.makedirs(PKG, exist_ok=True)
    p = os.path.join(PKG, name)
    with open(p, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=header, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in header})
    if docs:
        os.makedirs(DOCS, exist_ok=True)
        shutil.copy2(p, os.path.join(DOCS, name))
    return p


def git_out(args, cwd=None):
    try:
        return subprocess.check_output(["git"] + args, cwd=cwd or ROOT, stderr=subprocess.STDOUT,
                                       text=True, encoding="utf-8").strip()
    except Exception as e:
        return "ERR:" + str(e)


def load_samples():
    AR.main()
    real = L.load_json(os.path.join(AN, "real.json"))
    out = {}
    for sid, s in real["samples"].items():
        name = {"A1_full9_existing_r1214": "A1_full9_existing_r1214",
                "B1_planned_balanced": "B1_aborted_planned_balanced",
                "C1_high_coverage": "C1_aborted_high_coverage"}.get(sid, sid)
        out[name] = s
    order = ["A1_full9_existing_r1214", "A2_full9_rerun", "B2_planned_5101", "B3_planned_5102",
             "C2_highcov_5101", "C3_highcov_5102", "B1_aborted_planned_balanced", "C1_aborted_high_coverage"]
    return {k: out[k] for k in order if k in out}, real


def style_of(sid):
    if sid.startswith("A1"):
        return "A_自然游玩(full9固定脚本,R12.1.4历史)"
    if sid.startswith("A2"):
        return "A_自然游玩(full9固定脚本,隔离重跑)"
    if sid.startswith("B1_aborted"):
        return "B_规划游玩(中止,道路pan卡死)"
    if sid.startswith("C1_aborted"):
        return "C_高覆盖游玩(中止,道路pan卡死)"
    if sid.startswith("B"):
        return "B_规划游玩"
    if sid.startswith("C"):
        return "C_高覆盖游玩"
    return sid


def build_02(samples):
    hdr = ["sample_id", "style", "source_kind", "day", "snapshot_t", "official_funds", "official_gross_income",
           "official_gross_res", "official_gross_shop", "official_spend", "official_refund", "official_net_cash",
           "official_pop", "official_stock", "official_actions", "official_failed_actions",
           "official_building_count", "official_counts_json", "official_wait_can_buy", "official_saving_ticks",
           "official_cooldown_ticks", "official_observing_ticks", "derived_funds", "derived_pop",
           "derived_total_income", "derived_income_res", "derived_income_shop", "derived_total_spend",
           "derived_total_refund", "derived_actions", "derived_failed_actions", "derived_building_count_total",
           "derived_nonroad_nonfountain_active", "derived_functional_active", "derived_scenery_active",
           "derived_residence_active", "derived_commerce_active", "derived_production_active",
           "derived_public_active", "derived_road_blocks", "derived_road_cells", "derived_legal_buildable",
           "derived_occupied", "derived_coverage_total", "derived_coverage_functional", "derived_empty",
           "derived_empty_components", "derived_largest_empty_component", "derived_dead_corner_cells",
           "derived_isolated_dead_corners", "derived_constructing", "derived_res_accessible",
           "derived_res_inaccessible", "derived_richness", "derived_snapshot_file", "note"]
    rows = []
    for sid, s in samples.items():
        daily = s.get("daily_official") or []
        snaps = s.get("day_end_snapshots") or {}
        fmetrics = s.get("final_metrics") or {}
        byd = {str(d.get("day")): d for d in daily}
        days = sorted(set(byd.keys()) | set(snaps.keys()), key=lambda z: int(z))
        for d in days:
            off = byd.get(d, {})
            snap = snaps.get(d) or {}
            if not snap and d == "9":
                snap = dict(fmetrics)
            r = {"sample_id": sid, "style": style_of(sid), "source_kind": "unity_ui_injection",
                 "day": d, "snapshot_t": snap.get("snapshot_t", off.get("t", "")),
                 "official_funds": off.get("funds", ""), "official_gross_income": off.get("gross_income", ""),
                 "official_gross_res": off.get("gross_res", ""), "official_gross_shop": off.get("gross_shop", ""),
                 "official_spend": off.get("spend", ""), "official_refund": off.get("refund", ""),
                 "official_net_cash": off.get("net_cash", ""), "official_pop": off.get("pop", ""),
                 "official_stock": off.get("stock", ""), "official_actions": off.get("actions", ""),
                 "official_failed_actions": off.get("failed_actions", ""),
                 "official_building_count": off.get("building_count", ""),
                 "official_counts_json": json.dumps(off.get("counts"), ensure_ascii=False, sort_keys=True) if off.get("counts") else "",
                 "official_wait_can_buy": off.get("wait_can_buy", ""), "official_saving_ticks": off.get("saving_ticks", ""),
                 "official_cooldown_ticks": off.get("cooldown_ticks", ""),
                 "official_observing_ticks": off.get("observing_ticks", ""),
                 "derived_snapshot_file": snap.get("snapshot_file", "")}
            for k in ("funds", "pop", "total_income", "income_res", "income_shop", "total_spend", "total_refund",
                      "actions", "failed_actions", "building_count_total", "nonroad_nonfountain_active",
                      "functional_active", "scenery_active", "residence_active", "commerce_active",
                      "production_active", "public_active", "road_blocks", "road_cells", "legal_buildable",
                      "occupied", "coverage_total", "coverage_functional", "empty", "empty_components",
                      "largest_empty_component", "dead_corner_cells", "isolated_dead_corners", "constructing",
                      "res_accessible", "res_inaccessible", "richness"):
                r["derived_" + k] = snap.get(k, "")
            if sid.startswith("A1"):
                r["note"] = "历史R12.1.4记录；仅day9有导出engine状态，其余日仅官方daily汇总"
            elif "aborted" in sid:
                r["note"] = "中止样本：仅前6日快照；未作为基线，仅作为F9道路pan驱动缺陷证据"
            else:
                r["note"] = "day_end为当日最后一个savegame快照派生的Python口径空间指标；官方daily为引擎当日结算"
            rows.append(r)
    hdr += []
    return write_csv("02_真实经营逐日数据.csv", hdr, rows)


def build_03(samples, real):
    hdr = ["sample_id", "status", "style", "play_mode", "plan_file", "plan_sha256", "plan_seed", "generator",
           "engine_source", "exe_sha256", "build_provenance_revision", "build_provenance_dirty",
           "isolation_desktop", "isolated_savedir", "fresh_save", "no_mutex", "real_save_before_sha",
           "real_save_after_sha", "real_save_unchanged", "started", "finished", "wall_seconds", "rc",
           "result_pass", "result_fail", "days_completed", "official_day9_funds", "official_day9_pop",
           "actions_paid", "failed_actions", "coverage_total", "occupied", "building_count_total",
           "nonroad_nonfountain_active", "functional_active", "scenery_active", "road_cells",
           "limitations_and_notes"]
    prov = real.get("provenance") or {}
    exe_sha = real.get("exe_sha256")
    rows = []
    real_now = L.real_save_hashes()
    for sid, s in samples.items():
        fm = s.get("final_metrics") or {}
        man = s.get("manifest") or {}
        if sid.startswith("A1"):
            rm = s.get("run_manifest") or {}
            rows.append({
                "sample_id": sid, "status": "historical", "style": style_of(sid),
                "play_mode": "unity_r7_full9_scenario(内置Full9Plan,非OS鼠标)",
                "plan_file": "Assets/Scripts/MobileUIR5/R5ScenarioRunner.Full9.cs:Full9Plan",
                "plan_sha256": "", "plan_seed": "fixed_deterministic", "generator": "R12.1.4",
                "engine_source": "Unity R12.1.4 Release (C# ER3Engine)",
                "exe_sha256": exe_sha, "build_provenance_revision": prov.get("revision", ""),
                "build_provenance_dirty": prov.get("dirty", ""),
                "isolation_desktop": rm.get("isolated_desktop", True), "isolated_savedir": "_r1214/run/full9/full9_save",
                "fresh_save": True, "no_mutex": True, "real_save_before_sha": "", "real_save_after_sha": "",
                "real_save_unchanged": "not_recorded_in_historical_run",
                "started": "", "finished": "", "wall_seconds": rm.get("seconds", ""), "rc": rm.get("rc", 0),
                "result_pass": (rm.get("result") or {}).get("pass", ""),
                "result_fail": (rm.get("result") or {}).get("fail", ""),
                "days_completed": 9, "official_day9_funds": fm.get("funds"), "official_day9_pop": fm.get("pop"),
                "actions_paid": fm.get("actions"), "failed_actions": fm.get("failed_actions"),
                "coverage_total": fm.get("coverage_total"), "occupied": fm.get("occupied"),
                "building_count_total": fm.get("building_count_total"),
                "nonroad_nonfountain_active": fm.get("nonroad_nonfountain_active"),
                "functional_active": fm.get("functional_active"), "scenery_active": fm.get("scenery_active"),
                "road_cells": fm.get("road_cells"),
                "limitations_and_notes": "R12.1.4既有full9记录复核；固定34-step Full9Plan经真实R5 UI注入执行，非人类自然游玩；仅1条唯一轨迹"})
            continue
        rp = os.path.join(ROOT, "Tools", "r1222a", "plans")
        plan_meta = {}
        out_plan = None
        for _, _, rel in RUNS:
            if rel.endswith(sid + ".json"):
                out_plan = os.path.join(ROOT, rel.replace("Tools/r1222a/", "Tools/r1222a/"))
        if out_plan and os.path.exists(out_plan):
            try:
                plan_meta = L.load_json(out_plan).get("meta", {})
            except Exception:
                plan_meta = {}
        plan_path = man.get("plan") or ""
        aborted = "中止" in style_of(sid)
        days = sorted([int(k) for k in (s.get("day_end_snapshots") or {}).keys()])
        raw_ok = bool(s.get("raw_summary"))
        deny = s.get("deny_log_counts") or {}
        rows.append({
            "sample_id": sid, "status": "aborted" if aborted else "completed",
            "style": style_of(sid), "play_mode": "unity_r7_full9_scenario(内置Full9Plan,UI触摸注入,非OS鼠标)" if sid.startswith("A2") else "unity_r7_full9_scenario(-r7plan,UI触摸注入,非OS鼠标)",
            "plan_file": plan_path or "", "plan_sha256": man.get("plan_sha256") or "",
            "plan_seed": plan_meta.get("seed", "fixed_deterministic" if sid.startswith("A2") else ""),
            "generator": "make_rescue_plans.py" if plan_meta else ("full9_builtin" if sid.startswith("A2") else "make_plans.py"),
            "engine_source": "Unity R12.1.4 Release (C# ER3Engine)",
            "exe_sha256": man.get("exe_sha256", exe_sha),
            "build_provenance_revision": prov.get("revision", ""), "build_provenance_dirty": prov.get("dirty", ""),
            "isolation_desktop": (man.get("run_manifest") or {}).get("isolated_desktop", ""),
            "isolated_savedir": os.path.join("_r1222a", "real", sid, "save"),
            "fresh_save": True, "no_mutex": True,
            "real_save_before_sha": man.get("real_save_before_sha", ""),
            "real_save_after_sha": man.get("real_save_after_sha", ""),
            "real_save_unchanged": man.get("real_save_unchanged", ""),
            "started": man.get("started", ""), "finished": man.get("finished", ""),
            "wall_seconds": man.get("seconds", ""), "rc": man.get("rc", ""),
            "result_pass": (man.get("result_pass_fail") or {}).get("pass", ""),
            "result_fail": (man.get("result_pass_fail") or {}).get("fail", ""),
            "days_completed": max(days) if days else 0,
            "official_day9_funds": (s.get("raw_summary") or {}).get("funds", fm.get("funds")),
            "official_day9_pop": (s.get("raw_summary") or {}).get("population", fm.get("pop")),
            "actions_paid": (s.get("raw_summary") or {}).get("actions_paid", fm.get("actions")),
            "failed_actions": (s.get("raw_summary") or {}).get("failed_actions", fm.get("failed_actions")),
            "coverage_total": fm.get("coverage_total"), "occupied": fm.get("occupied"),
            "building_count_total": fm.get("building_count_total"),
            "nonroad_nonfountain_active": fm.get("nonroad_nonfountain_active"),
            "functional_active": fm.get("functional_active"), "scenery_active": fm.get("scenery_active"),
            "road_cells": fm.get("road_cells"),
            "limitations_and_notes": (
                "中止：F9PlaceRoadStep固定pan目标(0.32,0.55)落在R5StatusOverlay/Status_3/Status_10上导致道路步骤重试卡死到day6(约790s), 未完成9日; 不计入基线; player.log FAILED步=%s" % deny.get("FAILED ", 0)
                if aborted else
                "隔离Win32桌面+独立savedir+全新存档+no-mutex；通过R5ScenarioRunner对真实R5 UI注入触摸(非OS级真实鼠标)；地图固定无Unity随机种子，独立性来自新存档+不同plan_seed/布局；所有建造走正常UI与引擎扣费；player.log FAILED步=%s(道路path mismatch=%s, preview mismatch=%s, road pre-card bad=%s)；实际执行计划子集，终局以raw引擎导出为准" % (
                    deny.get("FAILED ", 0), deny.get("road path mismatch", 0), deny.get("preview mismatch", 0), deny.get("road pre-card bad", 0)))})
    write_csv("03_游玩样本与实验条件.csv", hdr, rows)
    return rows


def build_05(samples, real):
    ef = L.load_json(os.path.join(AN, "efficiency.json"))
    rows = []
    for arm in ("baseline_balanced", "A1_interval_4.0", "A1_interval_3.0", "A1_interval_2.0", "A1_interval_1.0",
                "B4_rotated_slot_candidates", "B1_skeleton_450", "B3_road_batch_1", "A3_build_time_3.0"):
        a = ef["arms"].get(arm)
        if not a:
            continue
        rows.append({
            "group": "python_simulation_R12.2.1_AB", "scenario": arm, "n": a.get("n"),
            "action_definition": "python_policy_action(1 building OR 1 road-path up to 8 blocks OR 1 crop; order_interval gate)",
            "actions_mean": a.get("actions"), "nonroad_mean": a.get("nonroad"),
            "coverage_mean": a.get("coverage_total"), "occupied_mean": a.get("occupied"),
            "funds_end_mean": a.get("funds"), "pop_mean": a.get("pop"),
            "occupied_cells_per_action": a.get("covered_cells_per_action"), "pop_per_action": a.get("pop_per_action"),
            "spend_per_action": a.get("spend_per_action"), "income_per_action": a.get("income_per_action"),
            "road_cells_mean": a.get("road_cells"), "road_share_occupied": a.get("road_share_occupied"),
            "dead_corner_cells_mean": a.get("dead_corner_cells"), "empty_components_mean": a.get("empty_components"),
            "largest_empty_component_mean": a.get("largest_empty_component"),
            "evidence": "raw/analysis/efficiency.json; raw aborted? docs/r1221_ab source"})
    for sid, s in samples.items():
        if "aborted" in sid:
            continue
        fm = s.get("final_metrics") or {}
        off = s.get("raw_summary") or {}
        acts = fm.get("actions")
        cov = fm.get("coverage_total")
        occupied = fm.get("occupied")
        pop = fm.get("pop")
        spend = fm.get("total_spend") if fm.get("total_spend") is not None else off.get("cumulative_spend")
        income = fm.get("total_income") if fm.get("total_income") is not None else off.get("cumulative_income")
        road = fm.get("road_cells")
        rows.append({
            "group": "unity_real_ui_injection", "scenario": sid, "n": 1,
            "action_definition": "unity_actions_paid(1 per placed building OR 1 per road 2x2 block OR 1 crop switch; no daily cap in engine)",
            "actions_mean": acts, "nonroad_mean": fm.get("nonroad_nonfountain_active"),
            "coverage_mean": cov, "occupied_mean": occupied, "funds_end_mean": fm.get("funds"), "pop_mean": pop,
            "occupied_cells_per_action": round(occupied / acts, 3) if occupied and acts else "",
            "pop_per_action": round(pop / acts, 3) if pop is not None and acts else "",
            "spend_per_action": round(spend / acts, 2) if spend is not None and acts else "",
            "income_per_action": round(income / acts, 2) if income is not None and acts else "",
            "road_cells_mean": road,
            "road_share_occupied": round(road / occupied, 4) if road and occupied else "",
            "dead_corner_cells_mean": fm.get("dead_corner_cells"),
            "empty_components_mean": fm.get("empty_components"),
            "largest_empty_component_mean": fm.get("largest_empty_component"),
            "evidence": "raw/real/%s" % sid})
    hdr = ["group", "scenario", "n", "action_definition", "actions_mean", "nonroad_mean", "coverage_mean",
           "occupied_mean", "funds_end_mean", "pop_mean", "occupied_cells_per_action", "pop_per_action",
           "spend_per_action", "income_per_action", "road_cells_mean", "road_share_occupied",
           "dead_corner_cells_mean", "empty_components_mean", "largest_empty_component_mean", "evidence"]
    write_csv("05_建设动作效率分析.csv", hdr, rows)
    bt = ef["building_table"]
    bh = list(bt[0].keys())
    write_csv("05_1_建筑单位土地收益.csv", bh, bt)
    r2 = []
    for row in ef["pair_detail"]:
        for arm in ("baseline", "interval_3_0"):
            d = row.get(arm) or {}
            ed = d.get("empty_decomposition") or {}
            x = {"seed": row["seed"], "arm": "A1_interval_3.0" if arm == "interval_3_0" else "baseline_balanced",
                 "actions": d.get("actions"), "nonroad_mean_or_1": d.get("nonroad_active", d.get("nonroad")), "pop": d.get("pop"),
                 "coverage_total": d.get("coverage_total"), "occupied": d.get("occupied"), "empty": d.get("empty"),
                 "empty_components": d.get("empty_components"), "largest_empty_component": d.get("largest_empty_component"),
                 "dead_corner_cells": d.get("dead_corner_cells"), "road_cells": d.get("road_cells"),
                 "road_share_occupied": d.get("road_share_occupied"), "wait_can_buy_s": d.get("wait_can_buy_s"),
                 "wait_broke_s": d.get("wait_broke_s"), "saving_ticks": d.get("saving_ticks"),
                 "observing_ticks": d.get("observing_ticks"), "cooldown_ticks": d.get("cooldown_ticks"),
                 "construction_seconds_sum": d.get("construction_seconds_sum"),
                 "res_count": d.get("res_count"), "res_accessible": d.get("res_accessible"),
                 "res_inaccessible": d.get("res_inaccessible"), "cat_counts_json": json.dumps(d.get("cat_counts"), ensure_ascii=False),
                 "pop_by_bid_json": json.dumps(d.get("pop_by_bid"), ensure_ascii=False),
                 "counts_by_bid_json": json.dumps(d.get("counts_by_bid"), ensure_ascii=False)}
            for k, v in ed.items():
                x[k] = v
            r2.append(x)
    h2 = ["seed", "arm", "actions", "nonroad_mean_or_1", "pop", "coverage_total", "occupied", "empty",
          "empty_components", "largest_empty_component", "dead_corner_cells", "road_cells", "road_share_occupied",
          "wait_can_buy_s", "wait_broke_s", "saving_ticks", "observing_ticks", "cooldown_ticks",
          "construction_seconds_sum", "res_count", "res_accessible", "res_inaccessible", "cat_counts_json",
          "pop_by_bid_json", "counts_by_bid_json", "empty_legal_cells", "empty_in_any_slot",
          "empty_outside_any_slot", "empty_in_valid_functional_slot", "empty_in_valid_decor_slot_only",
          "empty_in_blocked_functional_slot"]
    write_csv("05_2_空地构成与受限原因_Python策略槽位口径.csv", h2, r2)
    r3 = []
    for arm, lst in ef["daily_means"].items():
        for d in lst:
            x = dict(d)
            x["arm"] = arm
            r3.append(x)
    h3 = ["arm", "day", "funds", "gross_income", "spend", "net_cash", "pop", "actions", "building_count",
          "nonroad", "coverage_total", "occupied", "empty", "empty_components", "largest_empty_component",
          "dead_corner_cells"]
    write_csv("05_3_每日建设与资金_Python均值.csv", h3, r3)
    ab = L.load_json(os.path.join(BASE, "docs", "r1221_ab", "AB_raw_runs.json"))
    rows_by = collections.defaultdict(dict)
    for r in ab:
        rows_by[r.get("arm_id")][r.get("seed")] = r
    b_arm = rows_by.get("baseline_balanced", {})
    t_arm = rows_by.get("A1_interval_3.0", {})
    bids = sorted(set([k for r in b_arm.values() for k in (r.get("counts") or {})] +
                      [k for r in t_arm.values() for k in (r.get("counts") or {})]))
    r5 = []
    for bid in bids:
        db = [float((b_arm[s].get("counts") or {}).get(bid, 0)) for s in b_arm if s in t_arm]
        dt = [float((t_arm[s].get("counts") or {}).get(bid, 0)) for s in b_arm if s in t_arm]
        if not db:
            continue
        r5.append({"bid": bid, "n_pairs": len(db), "baseline_mean_count": round(sum(db) / len(db), 3),
                   "interval3_mean_count": round(sum(dt) / len(dt), 3),
                   "delta_mean": round((sum(dt) - sum(db)) / len(db), 3)})
    r5.sort(key=lambda z: z["delta_mean"])
    write_csv("05_4_order_interval3_建筑数量变化_30seed.csv",
              ["bid", "n_pairs", "baseline_mean_count", "interval3_mean_count", "delta_mean"], r5)
    r4 = []
    for row in ef["pair_detail"]:
        for arm in ("baseline", "interval_3_0"):
            d = row.get(arm) or {}
            for bid, v in (d.get("pop_by_bid") or {}).items():
                r4.append({"seed": row["seed"], "arm": "A1_interval_3.0" if arm == "interval_3_0" else "baseline_balanced",
                           "bid": bid, "pop": v, "count": (d.get("counts_by_bid") or {}).get(bid, "")})
    write_csv("05_5_order_interval3_人口构成_6seed.csv", ["seed", "arm", "bid", "pop", "count"], r4)
    return rows


def build_04():
    rows = [
        ("D01", "规则/配置", "R12.1规则配置与四项覆盖值", "Tools/r1201/r1201lib/common.py:42-58 (DATA_OVERRIDES_B1, CONFIGS['B1'])",
         "Assets/Resources/EconomyR3/r12_rules.json; Assets/Scripts/EconomyR3/ER3R12Rules.cs", "stilt_house cost330 coast_pop5; villa income300; pottery_shop price46; coastal_restaurant sales24; m1 c_dist12 stack independent_cap; m2 range20 halflife10 exp; m4 free_per_day1 fee0.05; 16 combos",
         "同值从Resources r12_rules.json加载", "一致", "规则一致", "parity_full9.json 最终收入/资金/人口与Unity一致; AB baseline", "不构成差异；无需因模拟器差异改经济参数", "否", "raw/analysis/parity_full9.json"),
        ("D02", "规则/建造合法性", "占地/地形/喷泉广场禁建/建造上限", "Tools/EconomyR3/econlab/engine.py:259-308 can_place",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:366-405 CanPlace; EconomyR3Runtime.cs:483-506", "LAND/SEA等按bid规则; hits_plaza禁止; limit; occ; 无道路邻接前置条件",
         "同逻辑逐格校验; UI预览走CanPlaceBuilding(data,x,y,rot)", "一致(rot=0)", "规则一致", "full9全量动作在Python重放成功47/47uid>4 placements; counts_equal=true", "无", "否", "raw/analysis/parity_full9.json"),
        ("D03", "规则/连通与服务", "道路根集合/建筑可达性/组合与公共光环", "Tools/EconomyR3/econlab/engine.py:552-658 _compute_roads/_road_adj_live",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:711-789 ComputeRoads; 918+ Recompute", "根从喷泉/广场邻接道路BFS; residence/commerce accessible=邻接root road(4邻); 其他cat=True",
         "同规则；full9所有functional acc=True，Python派生res_accessible=61/61等", "一致(rot=0)", "规则一致", "parity资金/收入/人口逐日一致; full9 Python派生res 1 accessible 1", "无; rot影响见D08", "否", "raw/analysis/parity_full9.json; raw/analysis/real.json"),
        ("D04", "规则/时间", "建造时间/施工状态/完工时机/建造队列", "Tools/EconomyR3/econlab/engine.py:327-343, 385-386; features.py _tick pending先完成",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:423-438; Tick 963+ pending先完成", "build_time5; stall_build_time1(stall fast_build); state0施工→state1; finish_at=t+bt",
         "同值同序; Unity states/finish_at导出后可被Python from_state还原", "一致", "规则一致", "parity_full9 best crop_t=172 时 funds diff -0.0047, building_count diff 0, actions 51=51; daily funds/spend/pop/counts全等", "不构成差异", "否", "raw/analysis/parity_full9.json"),
        ("D05", "规则/结算", "每日收入/支出/退款/存货/生产/消费结算", "Tools/EconomyR3/econlab/engine.py _tick/finalize; R120Sim _tick",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:963+ Tick", "每tick生产/生活/购物/居住收入; 日终finalize; refund=0.7/road_refund=1.0",
         "同序; full9重放除作物切换时刻猜测导致prod/stock ±0.5外逐日资金/收入/支出/人口/动作/建筑数相等", "一致", "规则一致", "parity full9 daily_diff_count=7 仅prod/stock(作物切换时刻不确定crop_t=172 ±); prod total Python847.5 vs Unity848.0, waste -0.5", "不构成差异; 作物切换时刻可从C#动作日志精确导出的改进点", "否", "raw/analysis/parity_full9.json"),
        ("D06", "规则/解锁与成长", "解锁日程/价格/组合/状态(m1/m2/m4)", "Tools/EconomyR3/econlab/engine.py unlocked day<=day; r12 rules; R120Sim",
         "Assets/Scripts/EconomyR3/ER3Engine.cs Unlocked; ER3R12Rules", "day7全部解锁; 四项覆盖同值; 组合16", "同表同规则", "一致", "规则一致", "full9日1只出现day1解锁+高阶建筑(如stone_house day2等按计划); replay all placements accepted", "无", "否", "raw/analysis/parity_full9.json; 01_指标口径字典.csv"),
        ("D07", "快照/存档格式", "运行时全状态快照可导出性与字段完备性", "Tools/EconomyR3/econlab/engine.py:1722-1769 export_state; 1772+ from_state",
         "Assets/Scripts/EconomyR3/EconomyR3Runtime.cs:730-741 FillSaveData; ER3Engine.cs ExportState", "schema econlab-state-2: t,day,funds,stock,buildings[uid,bid,x,y,rot,state,finish_at,paid,down_until,crop,next_yield,...], actions,flow,day_stats,daily,built_days,first_build_day,r12...",
         "savegame.json.economyR3State内嵌同一schema engine; 缺少直接字段: population/occupancy grid/roads独立列表/accessible/available_slots/construction_queue/deny统计; 需Python from_state+_finalize_game派生", "部分一致(可互读但需派生)", "口径/格式差异", "Unity full9 engine导出经Sim.from_state加载，recompute后可算全部指标; state_to_sim脚本可行", "可建立统一快照; 现有导出不满足任务最小字段需新增派生导出器", "部分", "raw/analysis/parity_full9.json; Tools/r1222a/r1222a_lib.py"),
        ("D08", "引擎能力", "建筑旋转/朝向", "Tools/EconomyR3/econlab/engine.py:259/311 (无rot参数); policies.py slot无旋转候选",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:366/408 (rot &1, Footprint旋转); BuildManager.cs:2655 ExternalRotatePreview; R5PlacementUi.cs:175 chipRotate", "不能旋转; 仅原始w×h", "支持rot0/1(宽高交换); UI有朝向按钮; full9未使用",
         "不一致(API/候选)", "结构差异", "AB臂B4_rotated_slot_candidates: coverage 0.7330 vs baseline 0.7298 (+0.31pp, 30 seed)", "Python空间效率/覆盖率可能低估; 历史结论需注明未启用旋转; 影响小(+0.31pp)", "部分", "raw/analysis/efficiency.json"),
        ("D09", "操作节奏", "每日操作间隔/次数上限(order_interval)", "Tools/r120/r120lib/features.py:744-775 R120Sim._tick: 仅当 t>=next_order_at 调 strategy.act, 之后 next_order_at=t+rules['order_interval']; 附录: line1075 cd显示",
         "Assets/Scripts/EconomyR3/ER3Engine.cs:963+, 1216-1218 (仅cooldown_ticks统计); 282 MarkActed无门控; EconomyR3Runtime.cs:521-530 EnginePlace无上限; R5PlacementUi无每日上限", "策略层硬门控: order_interval=5s→约24次/日, 9日上限约216-3教程=213动作; 资金足时tick无动作空等; order_interval=3→约40/日(AB 299 vs 197动作)",
         "引擎允许任意时刻Place; UI只受实时操作耗时和120s/日限制; full9 actions_paid=51(含crop1); 无daily cap字段", "不一致(策略层vs引擎/UI规则)", "结构差异", "Python seed5101 196/213=92.0%上限, actions[22?] ; Unity full9 actions_per_day [22,4,4,1,0,20,0,0,0], day5/7/8/9零动作; B2/C2按计划12构建/日可行", "历史结论'行动次数不足'在Python混合了order_interval策略门控与真实UI耗时; 不能把Python动作上限当成游戏规则，也不能据Python 138-141非道路 vs Unity 51总建筑直接得出经济规则差异", "是", "raw/analysis/existing.json; raw/analysis/efficiency.json; 02_真实经营逐日数据.csv"),
        ("D10", "操作计数", "道路操作计数: 整条路径vs每2×2块", "Tools/EconomyR3/econlab/engine.py:519-532 build_road_path: 每块place quiet=True, 整路径最后 actions+=1",
         "Assets/Scripts/BuildManager.cs:2698-2756 ExternalCommitRoadPath循环TryPlaceRoadAt(672-687)→PlaceBuildingInternal(1483)→EnginePlace→MarkActed(EconomyR3Runtime.cs:527); R5PlacementUi.cs:932", "N块道路=1 action(如seed5101 road_cells848≈212块但总动作196含非道路138); 每块单点place不quiet则1/块",
         "每个2×2块EnginePlace→MarkActed各+1; full9 17道路块=17 actions(占51的33.3%); 一次拖拽确认对玩家只是1次UI操作但引擎计N动作", "不一致", "结构差异", "seed5101 baseline: nonroad138+road_blocks211=349 Unity等价动作 vs Python actions196; full9: road17/51; A1_3.0 road_cells1023.6≈256块, actions299", "Python covered_cells_per_action 17.49 vs full9 7.08 部分源于道路动作计费差异; '道路效率'/'动作不足'结论需按引擎口径重算", "是", "raw/analysis/efficiency.json; 05_建设动作效率分析.csv"),
        ("D11", "候选生成", "可建候选槽位/空地选择空间", "Tools/r120/r120lib/policies.py:46 _slots() (300-block road_skeleton, 每块reserved 4格+邻接1格); policies.py:195 ensure_block / 323 try_place",
         "R5 UI: CanPlaceBuilding仅做引擎合法性, 任意合法格可点; 无固定slot列表(PreviewState/点击格)", "非道路候选槽并集3459/4729=73.14%合法格; +道路骨架1200格=4659(98.52%); 1270合法格永不被任何非道路槽覆盖; seed5101 day9空1305其中outside any slot 426(32.6%); full9 33非道路仅11在Python槽列表",
         "玩家/UI可放在任意合法LAND非广场格; 并可旋转; full9 bench在(36,46)被UI拒绝是预览不匹配非引擎槽位", "不一致", "结构差异", "analyze_existing slot_probe; full9_slot_membership 11/33; efficiency seed5101 empty_decomposition: empty1305, in_any_slot879, outside426, valid_func446, valid_decor_only207, blocked_func210", "Python 0.73覆盖/交付候选探索受固定槽限制; 不能把Python'空地无法利用'归因于游戏经济或真实玩家操作; 也说明Python策略未利用完整合法空间", "是", "raw/analysis/existing.json; 05_2_空地构成与受限原因_Python策略槽位口径.csv"),
        ("D12", "策略/动作批量", "一次策略调用动作数/道路批量/批量半径", "Tools/r120/r120lib/policies.py:20-24 profiles cadence/per_call (optimizer per_call1; extreme per_call2); policies.py:948 loop per_call; features.py order_interval",
         "C#无策略层; UI一屏可见+点击确认逐一执行; ExternalCommitRoadPath一次确认批量提交但每块计动作; 无per_call概念", "策略每间隔可尝试per_call个动作; 道路路径1动作至多8块; 无鼠标移动/镜头/UI等待成本", "真实操作受可视区域/镜头平移/目录翻页/卡片点击/确认动画限制; 一个道路拖拽可批量但计N动作", "不一致", "结构差异", "full9固定计划仅51动作: 34步中bench一步preview mismatch失败; day5/7/8/9无动作; B1/C1道路pan因HUD覆盖卡死; B2/C2计划12构建/日=108 placement能完成", "Python策略动作速率/批量能力不是真实UI上限; 讨论'真实玩家每日能建多少'应使用UI实测/计划证据", "是", "raw/analysis/real.json; 03_游玩样本与实验条件.csv"),
        ("D13", "UI/驱动", "UI操作成本、预览/确认/平移失败与HUD遮挡", "无Python对应(纯模拟)",
         "R5ScenarioRunner.Full9.cs:685-727 F9RoadCellOk/F9PanToCell; 1014-1025 固定pan目标(0.32,0.55); 762-798 F9PlaceBuildStep F9FreeFrac; R5StatusOverlay.cs:105-120 Status_i图标", "无UI/无失败路径; 动作瞬时成功", "必须打开目录→翻页找卡→点卡→平移镜头→点格预览→确认; 状态图标随建筑悬浮; F9固定pan目标可能与Status_3/Status_10/KiraTownPortrait重叠导致道路步骤无限重试", "不一致(UI层)", "结构差异/测试工具缺陷", "B1: 792.2s day6 actions21, 213 road pre-card bad/212 pans命中Status_10, 停t600; C1: 787.2s day6 actions10, 458 bad/457 pans部分命中Status_3; full9: 1480.7s pass86/fail0 含1 preview mismatch(bench 36,46)", "真实经营动作量被UI时间与可点击性约束; B1/C1中止是F9驱动pan目标缺陷而非游戏拒绝; 不改变引擎规则; 后续真实基线应修驱动目标或人工操作", "是(对'真实局'样本覆盖)", "raw/real/B1_aborted_planned_balanced/collect_manifest.json; raw/real/C1_aborted_high_coverage/collect_manifest.json; raw/real/A2_full9_rerun/player.log(ZIP)"),
        ("D14", "规则/并发施工", "施工期间继续建造/并行队列", "engine.py pending heap; place允许state0并存; R120Sim",
         "ER3Engine.cs pending; Place允许施工中并存", "可并发多个施工; 无队列上限", "同; full9/B/C计划多建筑并行施工", "一致", "规则一致", "parity building_count/actions equal; B2/C2快照constructing字段派生", "无", "否", "raw/analysis/parity_full9.json; 02_真实经营逐日数据.csv"),
        ("D15", "规则/动作类型", "移动/拆除/作物切换操作计数", "engine.py:438 demolish(+1:459), 467 move(+1:490), 498 set_crop(+1:515)",
         "EconomyR3Runtime.cs:583/600 MarkActed(demolish/move); Full9 F9CropSwitch经UI计1; ER3 engine CropSwitch", "每种非quiet操作+1动作", "同规则; full9 1次crop切换在actions_paid=51内", "一致", "规则一致/使用差异", "Python baseline策略从不调用set_crop/move/demolish (policy_fails0; full9 crop1次); 作物切换时刻不确定导致parity日prod±0.5", "规则一致; Python策略未利用crop/移动/拆除是策略空间差异而非规则差异", "否", "raw/analysis/parity_full9.json; raw/analysis/efficiency.json"),
        ("D16", "指标口径", "建筑数/装饰数定义", "Tools/r1201/r1201lib/common.py summarize: final_buildings=len(buildings)含road+fountain; final_nonroad=state1非road非fountain(含scenery); RM.coverage counts分cat",
         "R5ScenarioRunner R7ExportFull9 summary: building_count含fountain+road; non_road_buildings=非road含fountain; decoration_count字段(full9=0); counts按bid全建筑", "final_nonroad full9 state=33; final_buildings=51", "building_count=51; non_road_buildings=34(含fountain); decoration_count=0但active scenery=22(flowerbed1+lamp1+big_tree20)", "不一致", "口径差异", "full9 raw summary vs Python派生: nonroad33 vs non_road34(差1=fountain); decoration_count0 vs scenery22; 历史'Python 139-141非道路 vs Unity51总建筑'跨口径", "禁止直接数值比较; 历史对比结论需统一口径重算(建议统一nonroad_nonfountain_active/功能建筑数等)", "是", "raw/analysis/existing.json; 01_指标口径字典.csv"),
        ("D17", "指标口径", "覆盖率/占用/合法可建地", "Tools/r120/r120lib/metrics.py coverage(): legal=real_map_r55 LAND非广场非reserved? 4729; occupied legal; coverage_total=occupied/legal; counts by cat",
         "Unity summary无coverage字段; engine导出经Python RM.coverage派生", "full9 coverage0.0763 occupied361/4729; 商业/住宅/生产/公共/景观按占格", "派生与Python同函数同值; 非引擎原生输出; 合法地=4729含fountain? fountain在广场外? fountain不计occupied(广场禁建)", "一致(需标注派生)", "口径差异", "full9 raw无覆盖字段; derived coverage 361/4729=0.0763; Python baseline129? coverage0.7298 occupied3451/4729", "派生口径一致可比较，但必须标注由导出状态后处理得到", "部分", "01_指标口径字典.csv; raw/analysis/real.json"),
        ("D18", "指标口径", "空地连通块/最大空块/死角格", "Tools/r120/r120lib/metrics.py empty_components/largest_empty_component/dead_corner_cells(BFS 4邻empty legal; dead=comps size<=4之和)",
         "Unity引擎/summary无此字段(仅可经导出状态Python派生)", "full9: empty4368 components2 largest4363 dead0 (大片未开发+广场/边界分割); Python baseline mean components55.5 largest153.3 dead64.7", "派生同函数; 无引擎原生定义", "一致(仅派生)", "口径差异", "full9与Python布局完全不同, 数值差异来自布局而非规则/计算; 不能把Python dead corners直接当Unity规则后果", "跨样本比较需同派生口径并说明布局差异", "部分", "01_指标口径字典.csv; 05_2_空地构成与受限原因_Python策略槽位口径.csv"),
        ("D19", "指标口径", "可用槽位/今日剩余操作/施工队列字段", "Python策略内存: policies._slots()+order_interval next_order_at; summary无直接available_slots字段; 可算",
         "Unity savegame.json/economyR3State/raw summary均无available_slots/剩余操作/施工队列独立字段; 仅actions累计+daily.actions; 施工队列需从buildings state0/finish_at派生", "可从策略状态计算但非统一输出", "需新增统一快照导出器(见00报告建议schema); 现有数据用派生", "不一致(导出缺失)", "格式差异", "B2/C2 day快照 from_state后constructing可算; full9 day每日actions可由daily取", "后续B建议第一步补统一快照字段, 否则跨引擎对齐依赖后处理", "否", "raw/analysis/real.json; 00_验收报告.md 统一快照schema"),
        ("D20", "指标口径", "失败动作/拒绝原因统计", "Python failed_actions(引擎计数)+policy_fails(策略层)分开; can_place仅bool无原因", "Unity summary.failed_actions; 引擎PlaceDenyReason返回中文原因字符串; 场景UI步骤失败(F9Fail)另记full9_report; save无deny原因计数", "full9 summary.failed_actions=0但full9_report含1个preview mismatch失败步; Python policy_fails=0/failed_actions=0", "两边都缺结构化deny_reason分桶统计; UI步骤失败与引擎拒绝不同层", "不一致(口径缺失)", "口径/格式差异", "full9_report.json步骤vs raw summary.failed_actions=0; B1/C1日志R5Full9 road pre-card bad计数非引擎deny", "需新增deny_reason_today/failed_action_log; 不能据failed_actions=0判断计划零失败", "部分", "raw/analysis/real.json; 00_验收报告.md"),
        ("D21", "经济约束/价格收入", "资金/价格/收入是否实际限制建设", "Python baseline funds leftover 37.4k(mean), wait_broke 0, saving_ticks0, wait_can_buy 115s(seed5101); AB arms",
         "Unity full9 funds3624(59.93%累计收入), actions51; B/C计划按Python计划执行，最终资金剩264/134", "Python资金大量剩余, A1_3.0 funds42.4k更高; A1_1.0 funds23.2k仍>0; wait_broke 0", "Unity full9资金剩余; bench失败为preview mismatch非资金拒绝; 计划执行中资金等待次数见日志deny统计", "一致(均非价格约束)", "结论证据", "wait_can_buy 115→213s(3.0)说明等待可买时间增而非缺钱; funds37k/3625剩余", "经济收入/价格不是主要瓶颈的现有证据; 不应先调价格/收入; 先解决口径/策略/UI/候选", "是(排除优先方向)", "raw/analysis/efficiency.json; 02_真实经营逐日数据.csv"),
    ]
    hdr = ["id", "领域", "差异项", "Python位置", "C#位置", "Python行为", "C#行为", "规则是否一致", "差异类型",
           "复现案例", "影响", "是否影响历史结论", "证据文件"]
    rows = [dict(zip(hdr, t)) for t in rows]
    write_csv("04_Python_CSharp差异矩阵.csv", hdr, rows)
    return rows


def zip_dir_entries(zpath, items):
    with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for src, arc in items:
            if os.path.exists(src):
                z.write(src, arc)


def copy_raw(samples):
    RD = os.path.join(PKG, "raw")
    RA = os.path.join(RD, "real")
    os.makedirs(RA, exist_ok=True)
    os.makedirs(os.path.join(RD, "analysis"), exist_ok=True)
    os.makedirs(os.path.join(RD, "plans"), exist_ok=True)
    os.makedirs(os.path.join(PKG, "scripts"), exist_ok=True)
    os.makedirs(os.path.join(PKG, "screenshots"), exist_ok=True)
    for f in ("existing.json", "efficiency.json", "parity_full9.json", "real.json"):
        p = os.path.join(AN, f)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(RD, "analysis", f))
    if os.path.isdir(PLANS):
        for f in sorted(os.listdir(PLANS)):
            if f.endswith(".json"):
                shutil.copy2(os.path.join(PLANS, f), os.path.join(RD, "plans", f))
    for f in sorted(os.listdir(HERE)):
        if f.endswith(".py"):
            shutil.copy2(os.path.join(HERE, f), os.path.join(PKG, "scripts", f))
    # A1 existing
    a1 = os.path.join(RA, "A1_full9_existing_r1214")
    os.makedirs(a1, exist_ok=True)
    src_base = os.path.join(BASE, "_r1214", "run", "full9")
    for f in ("r7_raw_natural_full9.json", "_run.json", "full9_report.json", "r7_snapshot.json"):
        p = os.path.join(src_base, f)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(a1, f))
    sv = os.path.join(src_base, "full9_save", "savegame.json")
    if os.path.exists(sv):
        shutil.copy2(sv, os.path.join(a1, "savegame.json"))
    zip_dir_entries(os.path.join(a1, "A1_logs_and_extra.zip"), [
        (os.path.join(src_base, "player.log"), "player.log"),
        (os.path.join(src_base, "r7_result.json"), "r7_result.json"),
        (os.path.join(src_base, "r7_battle_report.json"), "r7_battle_report.json")])
    # runs
    for name in ("A2_full9_rerun", "B2_planned_5101", "B3_planned_5102", "C2_highcov_5101", "C3_highcov_5102",
                 "B1_planned_balanced", "C1_high_coverage"):
        base = os.path.join(REAL, name)
        if not os.path.isdir(base):
            continue
        sid = SAMPLE_ID.get(name, name)
        d = os.path.join(RA, sid)
        os.makedirs(d, exist_ok=True)
        for srcf, dstf in (("collect_manifest.json", "collect_manifest.json"),
                           ("out/r7_raw_natural_full9.json", "r7_raw_natural_full9.json"),
                           ("out/result_r7_full9.json", "result_r7_full9.json"),
                           ("out/full9_report.json", "full9_report.json"),
                           ("out/_run.json", "_run.json"),
                           ("save/savegame.json", "savegame.json"),
                           ("save/savegame.json.bak", "savegame.json.bak")):
            p = os.path.join(base, srcf)
            if os.path.exists(p):
                shutil.copy2(p, os.path.join(d, dstf))
        items = []
        out = os.path.join(base, "out")
        for f in ("player.log", "r7_raw_natural_full9.json", "_run.json", "full9_report.json",
                  "result_r7_full9.json", "r7_snapshot.json", "r7_result.json", "r7_battle_report.json"):
            p = os.path.join(out, f)
            if os.path.exists(p):
                items.append((p, "out/" + f))
        sd = os.path.join(out, "save_snapshots")
        if os.path.isdir(sd):
            for f in sorted(os.listdir(sd)):
                p = os.path.join(sd, f)
                if os.path.isfile(p):
                    items.append((p, "out/save_snapshots/" + f))
        zip_dir_entries(os.path.join(d, sid + "_out_data.zip"), items)
    # raw analysis source files used by this task (large JSONs zipped)
    for src, arc in ((os.path.join(BASE, "docs", "r1221", "raw", "baseline_runs.json"), "baseline_runs.json"),
                     (os.path.join(BASE, "docs", "r1221_ab", "AB_raw_runs.json"), "AB_raw_runs.json")):
        if os.path.exists(src):
            with zipfile.ZipFile(os.path.join(RD, "analysis", arc + ".zip"), "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
                z.write(src, arc)
    for src, arc in ((os.path.join(BASE, "docs", "r1221_ab", "AB_reproducibility.md"), "AB_reproducibility.md"),):
        if os.path.exists(src):
            shutil.copy2(src, os.path.join(RD, "analysis", arc))
    return RD


def build_screenshots():
    from PIL import Image
    picks = [("A2_full9_rerun", "A_自然full9", ["full9_day1_town.png", "full9_day5_town.png", "full9_day9_town.png"]),
             ("B2_planned_5101", "B_规划", ["full9_day1_town.png", "full9_day5_town.png", "full9_day9_town.png"]),
             ("C2_highcov_5101", "C_高覆盖", ["full9_day1_town.png", "full9_day9_town.png"])]
    out = []
    for run, tag, files in picks:
        for f in files:
            p = os.path.join(REAL, run, "out", f)
            if not os.path.exists(p):
                continue
            dst = os.path.join(PKG, "screenshots", "%s_%s.webp" % (run, f.replace(".png", "")))
            try:
                im = Image.open(p).convert("RGB")
                if im.width > 1280:
                    im = im.resize((1280, int(im.height * 1280 / im.width)), Image.LANCZOS)
                im.save(dst, "WEBP", quality=85, method=4)
            except Exception:
                shutil.copy2(p, dst.replace(".webp", ".png"))
            out.append(dst)
    return out


def build_manifest(samples, real, screenshot_files):
    roots = []
    for dp, dns, fns in os.walk(PKG):
        for f in fns:
            p = os.path.join(dp, f)
            rel = os.path.relpath(p, PKG).replace("\\", "/")
            if rel in ("MANIFEST.json", "SHA256SUMS.txt"):
                continue
            roots.append(p)
    roots.sort()
    files = []
    for p in roots:
        rel = os.path.relpath(p, PKG).replace("\\", "/")
        cat = rel.split("/")[0] if "/" in rel else "report"
        files.append({"path": rel, "size": os.path.getsize(p), "sha256": sha(p), "category": cat})
    formal = {}
    for wt, label in ((BASE, "formal_worktree_11days_r117"), (ROOT, "experiment_worktree_11days_r1222a")):
        if os.path.isdir(wt):
            formal[label] = {
                "branch": git_out(["-C", wt, "rev-parse", "--abbrev-ref", "HEAD"]),
                "head": git_out(["-C", wt, "rev-parse", "HEAD"]),
                "status_short": git_out(["-C", wt, "status", "--short"]).splitlines()[:80]}
    man = {
        "schema": "r1222a-delivery-manifest-1",
        "task": "R12.2.2-A 真实经营基线采集与 Python/C# 差异审查",
        "generated_at": "2026-12-28",
        "repo": "TandyBlow/11days",
        "git_branch": git_out(["rev-parse", "--abbrev-ref", "HEAD"]),
        "git_head": git_out(["rev-parse", "HEAD"]),
        "baseline_sha": BASELINE_SHA,
        "base_branch_at_start": "experiment/r12-town-gameplay",
        "build": {"exe": os.path.join("Builds", "Windows_Unity6", "第十一日.exe"), "exe_sha256": real.get("exe_sha256"),
                  "provenance": real.get("provenance")},
        "unity_version": "6000.3.31f1",
        "samples_completed": [k for k in samples if "aborted" not in k and not k.startswith("A1")],
        "samples_historical": [k for k in samples if k.startswith("A1")],
        "samples_aborted": [k for k in samples if "aborted" in k],
        "real_save_now": L.real_save_hashes(),
        "git_state": formal,
        "file_count": len(files),
        "total_size_bytes": sum(f["size"] for f in files),
        "files": files,
    }
    mp = os.path.join(PKG, "MANIFEST.json")
    with open(mp, "w", encoding="utf-8") as f:
        json.dump(man, f, ensure_ascii=False, indent=2)
    sums = []
    for dp, dns, fns in os.walk(PKG):
        for f in fns:
            if f == "SHA256SUMS.txt":
                continue
            p = os.path.join(dp, f)
            rel = os.path.relpath(p, PKG).replace("\\", "/")
            sums.append("%s  %s" % (sha(p), rel))
    sums.sort(key=lambda z: z.split("  ", 1)[1])
    with open(os.path.join(PKG, "SHA256SUMS.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(sums) + "\n")
    return man, len(sums)


def main():
    if os.path.isdir(PKG):
        shutil.rmtree(PKG)
    os.makedirs(PKG, exist_ok=True)
    samples, real = load_samples()
    build_02(samples)
    build_03(samples, real)
    build_04()
    build_05(samples, real)
    src01 = os.path.join(DOCS, "01_指标口径字典.csv")
    if os.path.exists(src01):
        shutil.copy2(src01, os.path.join(PKG, "01_指标口径字典.csv"))
    copy_raw(samples)
    for md in ("00_验收报告.md", "06_差异案例与复现说明.md", "07_R12.2.2-B后续实验建议.md",
               "08_原始数据与截图索引.md", "09_复现说明.md"):
        p = os.path.join(DOCS, md)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(PKG, md))
    shots = build_screenshots()
    man, nsum = build_manifest(samples, real, shots)
    print("PKG", PKG)
    print("samples", {k: (v.get("final_metrics") or {}).get("actions") for k, v in samples.items()})
    print("files", man["file_count"], "bytes", man["total_size_bytes"], "sum_lines", nsum, "shots", len(shots))


if __name__ == "__main__":
    main()
