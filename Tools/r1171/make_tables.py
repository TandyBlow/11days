# -*- coding: utf-8 -*-
"""R11.7.1: build R1171_performance.csv and R1171_memory_cycles.csv from run outputs."""
import csv, json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNS = ROOT / "_r1171/runs"
OUT = ROOT / "_r1171/out"
BASE_DEL = ROOT / "_r1162b/deliver/R11.7_建筑整合与稳定性修复_20261226_0510/05_第十日性能检查"


def jload(p):
    p = Path(p)
    if not p.exists():
        return None
    return json.loads(p.read_text(encoding="utf-8-sig"))


def battle_metrics(rep):
    if not rep:
        return {}
    pf = rep.get("perf") or {}
    prep = rep.get("prep") or {}
    a = rep.get("art01") or {}
    sg = pf.get("spikes_gt100")
    if isinstance(sg, list):
        spikes = sg
        spikes_n = len(sg)
    else:
        spikes = pf.get("spikes") if isinstance(pf.get("spikes"), list) else []
        spikes_n = sg if sg is not None else len(spikes)
    m = {
        "outcome": rep.get("outcome"), "ending": rep.get("ending"), "realSeconds": rep.get("realSeconds"),
        "frames": pf.get("frames"), "avg_ms": pf.get("avg_ms"), "p95_ms": pf.get("p95_ms"), "p99_ms": pf.get("p99_ms"),
        "p50_ms": pf.get("p50_ms"), "max_ms": pf.get("max_ms"), "over_16_67ms": pf.get("over_16_67ms"),
        "over_33ms": pf.get("over_33ms", pf.get("over_33ms")), "over_50ms": pf.get("over_50ms"),
        "over_100ms": pf.get("over_100ms"), "spikes_gt100": spikes_n,
        "init_ms": pf.get("init_ms"), "cover_ms": prep.get("cover_ms"), "build_ms": prep.get("build_ms"),
        "warm_frames": prep.get("warm_frames"), "warm_max_ms": prep.get("warm_max_ms"), "prewarm_uploads": prep.get("prewarm_uploads"),
        "ws_mb": pf.get("ws_mb"), "textures_loaded": pf.get("textures_loaded"), "texture_est_mb": pf.get("texture_est_mb"),
        "art01_sprites_loaded": pf.get("art01_sprites_loaded", a.get("loadedSprites")),
        "art01_textures_loaded": pf.get("art01_textures_loaded", a.get("loadedTextures")),
        "art01_texture_est_mb": pf.get("art01_texture_est_mb", a.get("textureEstMb")),
        "gc0": pf.get("gc0"), "managed_delta_kb": pf.get("managed_delta_kb"),
        "spikes": ";".join("%s@%s" % (s.get("ms"), s.get("sim")) for s in spikes if isinstance(s, dict)),
    }
    return m


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    # T0-T8
    r = jload(RUNS / "r1171_perf/r1171_perf_report.json")
    if r:
        tps = r["timepoints"]
        t0 = tps[0]["t_ms"]
        for t in tps:
            rows.append({"section": "T0_T8_new_build", "town": "perf_full_cycle", "build": "R11.7.1", "metric": t["tp"],
                         "value": t["t_ms"], "unit": "ms_since_start", "note": "delta_from_T0=%s; %s" % (round(t["t_ms"] - t0, 1), t.get("extra"))})
        rows.append({"section": "T0_T8_new_build", "town": "perf_full_cycle", "build": "R11.7.1", "metric": "total_ms", "value": r.get("total_ms"), "unit": "ms", "note": "single continuous stopwatch"})
        for m in r["memory"]:
            rows.append({"section": "perf_memory_samples", "town": "perf_full_cycle", "build": "R11.7.1", "metric": "mem_" + m.get("phase", ""),
                         "value": "ws=%s;res=%s;used=%s;tex=%s(%sMB est);spr=%s;rt=%s(%sMB);go=%s;art01=%s/%s" % (
                             m.get("working_set_mb"), m.get("unity_reserved_mb"), m.get("unity_alloc_mb"), m.get("textures"), m.get("tex_mb_est"),
                             m.get("sprites"), m.get("rt_count"), m.get("rt_mb"), m.get("gameobjects"), m.get("art01_tex"), m.get("art01_sprites")),
                         "unit": "summary", "note": "t_ms=%s" % m.get("t_ms")})
    # battle: new vs baseline R11.7
    base_compat = jload(BASE_DEL / "after_compat_perf.json") or {}
    base_r1162 = jload(BASE_DEL / "after_full9_r1162_perf.json") or {}
    for name, base in [("day10_battle_full9_compat", base_compat), ("day10_battle_full9_r1162", base_r1162)]:
        new = battle_metrics(jload(RUNS / name / "r7_battle_report.json"))
        old = battle_metrics(base)
        for k in sorted(set(list(new.keys()) + list(old.keys()))):
            rows.append({"section": "battle_compare", "town": name, "build": "R11.7_baseline", "metric": k, "value": old.get(k), "unit": "", "note": "after_compat_perf.json/after_full9_r1162_perf.json"})
            rows.append({"section": "battle_compare", "town": name, "build": "R11.7.1", "metric": k, "value": new.get(k), "unit": "", "note": "new run"})
    for name in ["r10_town_commerce_first", "r10_town_decoration_beautify", "r10_town_natural_management", "r10_town_peripheral_residential", "r10_town_residential_dense", "collapse_show_r1161"]:
        rep = jload(RUNS / name / "r7_battle_report.json") or jload(RUNS / name / "r8_show_report.json") or {}
        res = jload(RUNS / name / ("result_r7_battle.json" if (RUNS / name / "r7_battle_report.json").exists() else "result_r7_r8.json")) or {}
        m = battle_metrics(rep) if rep else {}
        rows.append({"section": "r10_towns", "town": name, "build": "R11.7.1", "metric": "checks",
                     "value": "%s pass / %s fail" % (res.get("pass"), res.get("fail")), "unit": "",
                     "note": "outcome=%s ending=%s max=%s p99=%s spikes=%s" % (m.get("outcome"), m.get("ending"), m.get("max_ms"), m.get("p99_ms"), m.get("spikes"))})
    with open(OUT / "R1171_performance.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=["section", "town", "build", "metric", "value", "unit", "note"])
        w.writeheader(); w.writerows(rows)
    print("perf rows", len(rows))

    # memory cycles
    mrows = []
    cols = ["working_set_mb", "unity_reserved_mb", "unity_alloc_mb", "private_mb", "mono_used_mb", "mono_heap_mb",
            "gc_total_mb", "textures", "tex_mb_est", "tex_megapixels", "sprites", "rt_count", "rt_mb", "materials",
            "gameobjects", "gameobjects_active", "audioclips", "scene_count", "art01_tex", "art01_sprites", "art01_pending", "real_s", "frame"]
    for build, run in [("R11.7.1", RUNS / "r1162_cycles_r1171"), ("R11.7_baseline", RUNS / "old_cycles_r1171")]:
        rep = jload(run / "cycles_report.json")
        res = jload(run / "result_r1162_cycles.json")
        if not rep:
            continue
        for i, s in enumerate(rep["samples"]):
            row = {"build": build, "round": s.get("round", ""), "phase": s.get("phase", ""), "sample_idx": i,
                   "checks": "%s/%s" % (res.get("pass"), res.get("fail")) if res else ""}
            for c in cols:
                row[c] = s.get(c)
            row["scene"] = s.get("scene", "")
            mrows.append(row)
    with open(OUT / "R1171_memory_cycles.csv", "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=["build", "round", "phase", "sample_idx"] + cols + ["scene", "checks"])
        w.writeheader(); w.writerows(mrows)
    print("mem rows", len(mrows), "builds", sorted(set(r["build"] for r in mrows)))


if __name__ == "__main__":
    main()
