# -*- coding: utf-8 -*-
"""Phase 8: adversarial strategies (>=33) and automated multi-objective strategy search."""
import copy
import io
import json
import os
import random
import sys
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

from r1201lib import common as C  # noqa: E402

PHASE8_DIR = os.path.join(C.WORK, "phase8")
FN = "r1201lib.econ2:run_econ_job"

SEEDS = {"train": [1101, 1102, 1103], "valid": [2201, 2202, 2203], "holdout": [3301, 3302, 3303]}
SEARCH_N = 12000
SEARCH_VALID_SEEDS = [2201, 2202, 2203]
SEARCH_HOLDOUT_SEEDS = [3301, 3302, 3303]
OBJ = [
    ("final_funds", "max"), ("total_income", "max"), ("net_assets", "max"), ("final_pop", "max"),
    ("coverage_total", "max"), ("effective_served", "max"), ("memory_events", "max"),
    ("memory_diversity", "max"), ("final_buildings", "max"), ("richness", "max"),
    ("actions_low", "min"), ("waiting_low", "min"), ("idle_low", "min"), ("defense_cover", "max"),
]


def adv_specs():
    """>=33 adversarial / experience / behaviour strategies."""
    S = []

    def add(name, base, skill="optimizer", playthrough=1, params=None, mode=None, opts=None,
            label="", needs=False):
        S.append({"name": name, "base": base, "skill": skill, "playthrough": playthrough,
                  "params": params, "mode": mode, "opts": opts, "label": label, "needs": needs})

    add("first_time_player", "balanced", "first_time", 1, label="首次游玩（不知规则，会犯错）")
    add("novice_first_time", "balanced", "novice", 1, label="新手节奏（只看相邻两类别）")
    add("low_frequency_cadence3", "balanced", "optimizer", 1, params={"cadence": 3}, label="低频操作（每3次机会动1次）")
    add("low_frequency_cadence5", "balanced", "optimizer", 1, params={"cadence": 5}, label="超低频操作")
    add("balanced", "balanced", label="均衡")
    add("high_pop_residential", "residence", label="高人口住宅集中")
    add("commercial_concentrated", "commercial", label="商业集中")
    add("agriculture_concentrated", "agriculture", label="农业集中")
    add("cheap_repeat", "cheap_spam", label="廉价重复")
    add("high_density", "compact", label="高密度")
    add("low_density", "organic", label="低密度随机")
    add("dispersed", "organic", "optimizer", params={"cadence": 2}, label="分散随机")
    add("multi_center", "expansion", label="多中心扩张")
    add("single_center", "compact", "optimizer", params={"cadence": 1}, label="单中心紧凑")
    add("beautify_first", "beautify", label="美化优先")
    add("combo_first", "combo", label="组合优先")
    add("needs_first", "balanced", label="需求优先", needs=True)
    add("memory_first", "beautify", "optimizer", label="记忆优先（美化+运营记录）")
    add("defense_first", "defense", label="防御优先")
    add("mixed", "mixed_city", label="混合")
    add("only_needs", "balanced", mode="only_needs", needs=True, label="只做街区需求")
    add("continuous_moving", "balanced", mode="move_loop", label="持续移动建筑")
    add("repeated_same_combo", "combo", "optimizer", params={"cadence": 1}, label="重复同一组合")
    add("zero_residence", "balanced", mode="restricted", opts={"banned_cats": ["residence"]}, label="零住宅")
    add("few_residences", "balanced", mode="restricted", opts={"max_residences": 3}, label="仅3栋住宅")
    add("no_commerce", "balanced", mode="restricted", opts={"banned_cats": ["commerce"]}, label="无商业")
    add("no_agriculture", "balanced", mode="restricted", opts={"banned_cats": ["production"]}, label="无农业")
    add("no_defense_towers", "balanced", mode="restricted", opts={"banned_cats": ["scenery"], "banned_bids": ["lookout", "clock_tower"]}, label="无防御塔/景观点")
    add("no_any_defense", "balanced", mode="restricted", opts={"banned_cats": ["public", "scenery"]}, label="无任何公共/防御")
    add("day9_mass_demolish_50", "balanced", mode="demolish50", label="第九日集中拆50%住宅")
    add("day9_mass_demolish_90", "balanced", mode="demolish90", label="第九日集中拆90%住宅")
    add("day9_road_change", "balanced", mode="road_change", label="第九日集中改路")
    add("day9_defense_build", "balanced", mode="defense_build", label="第九日集中补防御")
    add("ng_plus_knowing", "balanced", "optimizer", 2, label="二周目知规则")
    add("first_time_not_knowing_rules", "mixed_city", "first_time", 1, label="首次游玩+混合（不知规则）")
    add("premium", "premium", label="高价优先")
    add("redevelopment", "redevelopment", label="再开发")
    add("road_exploit", "road_exploit", label="道路铺设策略")
    add("no_development", "balanced", mode="idle", label="不发展（空过）")
    add("district_focus", "district", label="街区聚焦")
    add("extreme_fast", "balanced", "extreme", label="极限手速（每次2动作）")
    return S


def _job(spec, config_name, base_config, mods, seed, **extra):
    j = {"job_id": extra.pop("job_id", None), "config_name": config_name, "base_config": base_config,
         "mods": mods, "strategy": {k: spec.get(k) for k in ("name", "base", "skill", "playthrough", "params", "mode", "opts") if spec.get(k) is not None},
         "seed": seed}
    j["strategy"]["seed"] = extra.pop("strat_seed", seed)
    j.update(extra)
    return j


def main_jobs():
    jobs = []
    for sp in adv_specs():
        for split, seeds in SEEDS.items():
            for sd in seeds:
                mods = {"needs": True} if sp.get("needs") else {}
                j = _job(sp, "B1", "B1", mods, sd, job_id="adv_%s_%s_%d" % (sp["name"], split, sd),
                         split=split, tag="adv", group="main", measure_memory=True)
                jobs.append(j)
    return jobs


def gen_candidates(n):
    rng = random.Random(20261226)
    bases = ["balanced", "residence", "commercial", "agriculture", "compact", "beautify", "defense",
             "organic", "expansion", "mixed_city", "premium", "district", "combo", "redevelopment",
             "cheap_spam", "road_exploit"]
    skills = ["optimizer", "optimizer", "optimizer", "optimizer", "novice", "first_time", "ng_defender", "extreme"]
    cats = ["residence", "commerce", "production", "public", "scenery"]
    out = []
    for i in range(n):
        base = rng.choice(bases)
        skill = rng.choice(skills)
        pt = 2 if rng.random() < 0.15 else 1
        cadence = rng.choice([1, 1, 1, 2, 3])
        per_call = rng.choice([1, 1, 1, 2])
        r = rng.random()
        mode = None
        opts = None
        needs = False
        if r < 0.60:
            mode = None
        elif r < 0.78:
            mode = "restricted"
            opts = {}
            if rng.random() < 0.5:
                k = rng.choice([1, 1, 2])
                opts["banned_cats"] = sorted(rng.sample(cats, k))
            if rng.random() < 0.4:
                opts["max_residences"] = rng.choice([2, 3, 5, 8, 12])
        elif r < 0.88:
            mode = "move_loop"
        elif r < 0.94:
            mode = rng.choice(["demolish50", "demolish90", "road_change", "defense_build"])
        elif r < 0.985:
            mode = "only_needs"
            needs = True
        else:
            mode = "idle"
        if rng.random() < 0.10:
            needs = True
        sp = {"name": "srch_%05d" % i, "base": base, "skill": skill, "playthrough": pt,
              "params": {"cadence": cadence, "per_call": per_call}, "mode": mode, "opts": opts}
        sim_seed = 5000 + i
        out.append({"cand_id": "srch_%05d" % i, "strategy": sp, "seed": sim_seed, "needs": needs})
    return out


def search_jobs(cands):
    jobs = []
    for c in cands:
        mods = {"needs": True} if c["needs"] else {}
        j = _job(c["strategy"], "B1", "B1", mods, c["seed"], job_id="%s_tr" % c["cand_id"], cand_id=c["cand_id"],
                 split="search", tag="search", group="search", measure_memory=True)
        for sd in SEEDS["train"][1:]:
            pass
        jobs.append(j)
    return jobs


def validation_jobs(selected, split, seeds):
    jobs = []
    for c, why in selected:
        mods = {"needs": True} if c.get("needs") else {}
        for sd in seeds:
            j = _job(c["strategy"], "B1", "B1", mods, sd, job_id="%s_%s_%d" % (c["cand_id"], split, sd),
                     cand_id=c["cand_id"], split=split, tag="search", group=split, why=why, measure_memory=True)
            j["cand_id"] = c["cand_id"]
            jobs.append(j)
    return jobs


def metric(r, key):
    if key == "actions_low":
        return r.get("actions")
    if key == "waiting_low":
        return r.get("waiting_ticks")
    if key == "idle_low":
        return r.get("idle_ticks")
    return r.get(key)


def _mean(vals):
    vals = [float(v) for v in vals if v is not None]
    return sum(vals) / len(vals) if vals else None


def run_phase8(workers=18, search_n=SEARCH_N):
    C.ensure_dir(PHASE8_DIR)
    # 1) named adversarial strategies
    jobs = main_jobs()
    print("[phase8] main jobs", len(jobs), flush=True)
    rows_main = C.run_jobs("phase8_main", jobs, FN, workers=workers, log_every=100)
    # 2) random search
    cands = gen_candidates(search_n)
    cand_map = {c["cand_id"]: c for c in cands}
    C.jdump(os.path.join(PHASE8_DIR, "candidates.json"), cand_map)
    sj = search_jobs(cands)
    print("[phase8] search jobs", len(sj), flush=True)
    rows_s = C.run_jobs("phase8_search", sj, FN, workers=workers, log_every=200)
    valid_s = [r for r in rows_s if r.get("valid")]
    by_c = defaultdict(dict)
    for r in valid_s:
        by_c[r.get("cand_id")][r.get("seed")] = r
    # 3) validation selection: top 5 per objective on search seed
    sel = []
    for key, sense in OBJ:
        pool = [r for r in valid_s if metric(r, key) is not None]
        pool.sort(key=lambda r: metric(r, key), reverse=(sense == "max"))
        seen = set()
        for r in pool:
            cid = r.get("cand_id")
            if cid in seen:
                continue
            seen.add(cid)
            sel.append((cand_map[cid], key))
            if len(seen) >= 5:
                break
    uniq = {}
    for c, why in sel:
        uniq.setdefault(c["cand_id"], (c, set()))[1].add(why)
    sel_u = [(c, ",".join(sorted(whys))) for c, whys in uniq.values()]
    vj = validation_jobs(sel_u, "valid", SEARCH_VALID_SEEDS)
    print("[phase8] validation jobs", len(vj), flush=True)
    rows_v = C.run_jobs("phase8_valid", vj, FN, workers=workers, log_every=50)
    # 4) holdout: top 3 per objective by validation mean
    vm = defaultdict(lambda: defaultdict(list))
    for r in rows_v:
        if r.get("valid"):
            vm[r.get("cand_id")][r.get("seed")].append(r)
    val_rows = [r for r in rows_v if r.get("valid")]
    hs = []
    for key, sense in OBJ:
        agg = defaultdict(list)
        for r in val_rows:
            v = metric(r, key)
            if v is not None:
                agg[r.get("cand_id")].append(v)
        ranked = [(c, _mean(vs)) for c, vs in agg.items() if vs]
        ranked.sort(key=lambda kv: kv[1], reverse=(sense == "max"))
        for c, mv in ranked[:3]:
            hs.append((cand_map[c], key))
    h_u = {}
    for c, why in hs:
        h_u.setdefault(c["cand_id"], (c, set()))[1].add(why)
    hj = validation_jobs([(c, ",".join(sorted(w))) for c, w in h_u.values()], "holdout", SEARCH_HOLDOUT_SEEDS)
    print("[phase8] holdout jobs", len(hj), flush=True)
    rows_h = C.run_jobs("phase8_holdout", hj, FN, workers=workers, log_every=50)
    write_outputs(rows_main, rows_s, rows_v, rows_h, cand_map)
    return {"main": len(rows_main), "search": len(rows_s), "valid_search": len(valid_s),
            "validation": len(rows_v), "holdout": len(rows_h)}


def write_outputs(rows_main, rows_s, rows_v, rows_h, cand_map):
    C.write_csv(os.path.join(C.RESULTS, "R1201_adversarial.csv"), rows_main)
    # per-objective tops for main strategies (train/valid/holdout)
    top_rows = []
    for key, sense in OBJ:
        for split in ("train", "valid", "holdout"):
            pool = [r for r in rows_main if r.get("valid") and r.get("split") == split and metric(r, key) is not None]
            agg = defaultdict(list)
            for r in pool:
                agg[r.get("strategy_name")].append(metric(r, key))
            ranked = sorted([(k, _mean(v)) for k, v in agg.items()], key=lambda kv: kv[1], reverse=(sense == "max"))
            for rank, (name, val) in enumerate(ranked[:3], 1):
                top_rows.append({"objective": key, "sense": sense, "split": split, "rank": rank,
                                 "strategy": name, "mean_value": round(val, 3)})
    C.write_csv(os.path.join(C.RESULTS, "R1201_adversarial_objectives.csv"), top_rows)
    # search summary: finalists
    fin = []
    v_by = defaultdict(dict)
    for r in rows_v:
        if r.get("valid"):
            v_by[r.get("cand_id")][r.get("seed")] = r
    h_by = defaultdict(dict)
    for r in rows_h:
        if r.get("valid"):
            h_by[r.get("cand_id")][r.get("seed")] = r
    for cid, seeds in v_by.items():
        c = cand_map.get(cid, {})
        for key, sense in OBJ:
            vals = [metric(r, key) for r in seeds.values() if metric(r, key) is not None]
            hvals = [metric(r, key) for r in h_by.get(cid, {}).values() if metric(r, key) is not None]
            if vals:
                fin.append({"cand_id": cid, "objective": key, "strategy": json.dumps(c.get("strategy"), ensure_ascii=False),
                            "needs": c.get("needs"), "valid_mean": round(_mean(vals), 3), "valid_n": len(vals),
                            "holdout_mean": round(_mean(hvals), 3) if hvals else None, "holdout_n": len(hvals)})
    C.write_csv(os.path.join(C.RESULTS, "R1201_adversarial_search.csv"), fin)
    valid_s = [r for r in rows_s if r.get("valid")]
    lines = ["# R12.0.1 Phase 8：对抗策略与自动搜索（摘要）", ""]
    lines.append("命名对抗策略 %d 个（每策略 train/valid/holdout 各 3 种子 = %d 局）；随机参数搜索 %d 局（1 种子），"
                 "验证 %d 局，留出 %d 局。搜索空间：16 个基础策略 × 5 技能档 × 节奏/每次动作数 × 限制/移动/第九日改动/只做需求/空过模式 × 二周目。"
                 % (len(set(r.get("strategy_name") for r in rows_main)), len(rows_main), len(rows_s), len(rows_v), len(rows_h)))
    lines.append("")
    lines.append("有效局：主评估 %d/%d，搜索 %d/%d，验证 %d/%d，留出 %d/%d。" % (
        sum(1 for r in rows_main if r.get("valid")), len(rows_main), sum(1 for r in rows_s if r.get("valid")), len(rows_s),
        sum(1 for r in rows_v if r.get("valid")), len(rows_v), sum(1 for r in rows_h if r.get("valid")), len(rows_h)))
    lines.append("")
    lines.append("## 命名策略按目标前三（训练集）")
    lines.append("")
    lines.append("| 目标 | 方向 | 第1 | 第2 | 第3 |")
    lines.append("|---|---|---|---|---|")
    for key, sense in OBJ:
        rs = [t for t in top_rows if t["objective"] == key and t["split"] == "train"]
        cells = ["%s (%.1f)" % (t["strategy"], t["mean_value"]) for t in rs]
        lines.append("| %s | %s | %s | %s | %s |" % (key, sense, *(cells + ["", "", ""])[:3]))
    lines.append("")
    lines.append("## 留出最终候选（按目标）")
    lines.append("")
    lines.append("| 目标 | 候选 | 验证均值 | 留出均值 | 配置要点 |")
    lines.append("|---|---|---:|---:|---|")
    shown = set()
    for key, sense in OBJ:
        best = None
        for f in fin:
            if f["objective"] != key or f["holdout_mean"] is None:
                continue
            if best is None or (f["holdout_mean"] > best["holdout_mean"] if sense == "max" else f["holdout_mean"] < best["holdout_mean"]):
                best = f
        if best:
            lines.append("| %s | %s | %.2f | %.2f | %s |" % (key, best["cand_id"], best["valid_mean"], best["holdout_mean"], best["strategy"][:160]))
    lines.append("")
    io.open(os.path.join(C.RESULTS, "R1201_adversarial_summary.md"), "w", encoding="utf-8", newline="\n").write("\n".join(lines))
