# -*- coding: utf-8 -*-
"""R11.6.1: build frame spikes + memory audit CSVs from battle/perf run reports."""
import csv
import glob
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(HERE, "out")
RUNS = os.path.join(ROOT, "_r1161", "runs")
BASE_RUNS = os.path.join(ROOT, "_r116", "runs")

SPIKE_COLS = ["row_type", "run", "build", "frames", "avg_ms", "p50_ms", "p95_ms", "p99_ms", "p999_ms", "max_ms",
              "over_16_67", "over_33_33", "over_50", "over_100", "over_500", "init_ms", "ws_mb",
              "frame", "real_s", "ms", "sim", "views", "fx", "collapsing", "art01_tex", "art03_tex",
              "steps", "paused", "sim_ms", "world_ms", "hud_ms", "cam_ms", "debug_ms", "note"]


def jload(p):
    try:
        return json.load(open(p, encoding="utf-8-sig"))
    except Exception:
        return None


def perf_rows(run, build, rep_path, note=""):
    r = jload(rep_path)
    if not r or "perf" not in r:
        return []
    p = r["perf"]
    rows = [{
        "row_type": "run_summary", "run": run, "build": build, "frames": p.get("frames"), "avg_ms": p.get("avg_ms"),
        "p50_ms": p.get("p50_ms"), "p95_ms": p.get("raw_p95_ms", p.get("p95_ms")), "p99_ms": p.get("raw_p99_ms", p.get("p99_ms")),
        "p999_ms": p.get("raw_p999_ms"), "max_ms": p.get("raw_max_ms", p.get("max_ms")),
        "over_16_67": p.get("over_16_67ms"), "over_33_33": p.get("over_33_33ms", p.get("over_33ms")),
        "over_50": p.get("over_50ms"), "over_100": p.get("over_100ms"), "over_500": p.get("over_500ms"),
        "init_ms": p.get("init_ms"), "ws_mb": p.get("ws_mb"), "note": note,
    }]
    for s in p.get("spikes_gt100") or []:
        row = {k: s.get(k) for k in ("frame", "real_s", "ms", "sim", "views", "fx", "collapsing", "art01_tex",
                                      "art03_tex", "steps", "paused", "sim_ms", "world_ms", "hud_ms", "cam_ms", "debug_ms")}
        row.update({"row_type": "spike", "run": run, "build": build, "frames": p.get("frames"), "avg_ms": p.get("avg_ms"),
                    "max_ms": p.get("raw_max_ms", p.get("max_ms")), "ws_mb": p.get("ws_mb")})
        rows.append(row)
    return rows


def main():
    rows = []
    rows += perf_rows("day10_battle_full9", "R11.6_before", os.path.join(BASE_RUNS, "day10_battle_full9", "r7_battle_report.json"),
                      "baseline R11.6 report has no per-spike detail")
    rows += perf_rows("day10_battle_full9_preclamp_shots", "R11.6.1_preclamp", os.path.join(RUNS, "day10_battle_full9_preclamp", "r7_battle_report.json"),
                      "with R7Shot screenshots, before catch-up clamp")
    for i in range(1, 6):
        rows += perf_rows("perf_battle_noshot_%d" % i, "R11.6.1_preclamp",
                          os.path.join(RUNS, "perf_battle_noshot_%d" % i, "r7_battle_report.json"),
                          "shot-free, fixture formal_natural_full9, speed 2, before catch-up clamp")
    for i in range(1, 4):
        rows += perf_rows("perf_battle_clamp_%d" % i, "R11.6.1",
                          os.path.join(RUNS, "perf_battle_clamp_%d" % i, "r7_battle_report.json"),
                          "shot-free, after catch-up clamp")
    rows += perf_rows("day10_battle_full9", "R11.6.1", os.path.join(RUNS, "day10_battle_full9", "r7_battle_report.json"),
                      "with R7Shot screenshots, after catch-up clamp")
    path = os.path.join(OUT, "R1161_frame_spikes.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=SPIKE_COLS)
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in SPIKE_COLS})

    mem = []
    for build, base in (("R11.6_before", os.path.join(BASE_RUNS, "r116_perf", "r116_perf_report.json")),
                        ("R11.6.1", os.path.join(RUNS, "r116_perf", "r116_perf_report.json"))):
        d = jload(base)
        if not d:
            continue
        row = {"build": build, "source": "r116_perf", "first_frame_s": d.get("first_frame_s"),
               "baseline_textures": d["baseline"].get("textures"), "baseline_texture_mb": d["baseline"].get("texture_mb"),
               "baseline_alloc_mb": d["baseline"].get("allocated_mb"), "baseline_mono_mb": d["baseline"].get("mono_mb"),
               "catalog_items": d["catalog_load"].get("items"), "catalog_total_ms": d["catalog_load"].get("total_ms"),
               "catalog_textures": d["catalog_load"].get("state", {}).get("textures"),
               "catalog_texture_mb": d["catalog_load"].get("state", {}).get("texture_mb"),
               "dense_frames": d["dense_render"].get("frames"), "dense_avg_ms": d["dense_render"].get("avg_ms"),
               "dense_max_ms": d["dense_render"].get("max_ms"),
               "place_ms": d["build_demolish"].get("place_ms"), "place_frame_ms": d["build_demolish"].get("place_frame_ms"),
               "demolish_ms": d["build_demolish"].get("demolish_ms"), "save_ms": d["save_reload"].get("save_ms"),
               "save_bytes": d["save_reload"].get("save_after_bytes"),
               "final_textures": d["final"].get("textures"), "final_texture_mb": d["final"].get("texture_mb"),
               "final_alloc_mb": d["final"].get("allocated_mb"), "final_mono_mb": d["final"].get("mono_mb"),
               "note": "dense town 92 buildings; texture figures are Unity profiler estimates"}
        mem.append(row)
    for run, build, base in (("day10_battle_full9", "R11.6_before", os.path.join(BASE_RUNS, "day10_battle_full9", "r7_battle_report.json")),
                             ("day10_battle_full9_preclamp_shots", "R11.6.1_preclamp", os.path.join(RUNS, "day10_battle_full9_preclamp", "r7_battle_report.json")),
                             ("day10_battle_full9", "R11.6.1", os.path.join(RUNS, "day10_battle_full9", "r7_battle_report.json")),
                             ("perf_battle_noshot_1", "R11.6.1_preclamp", os.path.join(RUNS, "perf_battle_noshot_1", "r7_battle_report.json")),
                             ("perf_battle_clamp_1", "R11.6.1", os.path.join(RUNS, "perf_battle_clamp_1", "r7_battle_report.json"))):
        r = jload(base)
        if not r:
            continue
        p = r.get("perf", {})
        a1 = r.get("art01", {})
        a3 = r.get("art03", {})
        mem.append({"build": build, "source": run, "baseline_textures": p.get("textures_loaded"),
                    "baseline_texture_mb": p.get("texture_est_mb"), "baseline_alloc_mb": None,
                    "baseline_mono_mb": p.get("managed_delta_kb"),
                    "catalog_items": None, "catalog_total_ms": None,
                    "final_textures": p.get("textures_loaded"), "final_texture_mb": p.get("texture_est_mb"),
                    "final_alloc_mb": None, "final_mono_mb": None,
                    "art01_textures": a1.get("loadedTextures"), "art01_texture_mb": a1.get("textureEstMb"),
                    "art03_peak_textures": a3.get("peakTextures"), "art03_peak_mb": a3.get("peakMb"),
                    "art03_loaded_textures": a3.get("loadedTextures"), "art03_total_loads": a3.get("totalLoads"),
                    "art03_evictions": a3.get("evictions"),
                    "day10_ws_mb": p.get("ws_mb"), "day10_sprites": p.get("sprites_loaded"),
                    "note": "day10 battle report"})
    mcols = []
    for r in mem:
        for k in r:
            if k not in mcols:
                mcols.append(k)
    path = os.path.join(OUT, "R1161_memory_audit.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=mcols)
        w.writeheader()
        for r in mem:
            w.writerow(r)
    print("frame rows", len(rows), "mem rows", len(mem))


if __name__ == "__main__":
    main()
