# -*- coding: utf-8 -*-
"""R12.1.4 performance matrix: old R12.1.3 build, new unoptimized, new optimized (cold/repeat 1/4/8/16, 5 rounds)."""
import argparse, json, statistics, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ISO = ROOT / "Tools/r1162b/iso_runner.py"
OUT = ROOT / "_r1214/run/perf"
EXES = {
    "old": ROOT / "Builds/Windows_Unity6_R12.1.3/第十一日.exe",
    "unopt": ROOT / "Builds/Windows_Unity6/第十一日.exe",
    "opt": ROOT / "Builds/Windows_Unity6/第十一日.exe",
}
FIXTURE = "test_r1212_inspect"


def run(cmd, timeout):
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
    return p, round(time.time() - t0, 1)


def launch(scenario, exe, out, save, timeout, args):
    cmd = [sys.executable, str(ISO), scenario, "--exe", str(exe), "--out", str(out), "--save", str(save),
           "--width", "1600", "--height", "900", "--timeout", str(timeout), "--no-mutex", "--"] + args
    p, sec = run(cmd, timeout + 90)
    fp = out / ("r1212_perf.json" if scenario == "r1212_perf" else "r1214_perf.json")
    ok = p.returncode == 0 and fp.exists()
    print(json.dumps({"scenario": scenario, "out": str(out.relative_to(ROOT)), "rc": p.returncode, "seconds": sec, "ok": ok}, ensure_ascii=False), flush=True)
    if not ok:
        tail = (p.stdout or "")[-400:] + (p.stderr or "")[-400:]
        print("TAIL", tail, flush=True)
    return ok


def run_old(tag, exe, processes):
    base = OUT / tag
    for i in range(1, processes + 1):
        launch("r1212_perf", exe, base / ("r%d" % i), ROOT / "_r1214/run/perf_saves" / tag / ("r%d" % i), 240, ["-r7Town", FIXTURE])


def run_new(tag, exe, ns, rounds, cycles, cold_reps, timeout):
    base = OUT / tag
    for n in ns:
        for r in range(1, cold_reps + 1):
            launch("r1214_perf", exe, base / ("cold_n%d_r%d" % (n, r)), ROOT / "_r1214/run/perf_saves" / tag / ("cold_n%d_r%d" % (n, r)),
                   timeout, ["-r7Town", FIXTURE, "-r1214mode", "cold", "-r1214n", str(n), "-r1214rounds", "1", "-r1214cycles", "0",
                             "-r1214group", tag])
        launch("r1214_perf", exe, base / ("repeat_n%d" % n), ROOT / "_r1214/run/perf_saves" / tag / ("repeat_n%d" % n),
               timeout, ["-r7Town", FIXTURE, "-r1214mode", "repeat", "-r1214n", str(n), "-r1214rounds", str(rounds),
                         "-r1214cycles", str(cycles), "-r1214group", tag])


def stats_vals(block, key="frame_ms"):
    d = block.get(key) or {}
    return {k: d.get(k) for k in ("n", "avg", "p50", "p95", "p99", "max", "over_50", "over_100", "over_25")}


def round_summary(block):
    loads = block.get("loads") or {}
    tex = block.get("textures") or {}
    mem = block.get("memory") or {}
    stalls = block.get("stalls") or {}
    return {
        "label": block.get("label"), "targets": block.get("targets"), "sequence_targets": block.get("sequence_targets"),
        "frame_ms": stats_vals(block), "unity_frame_ms": stats_vals(block, "unity_frame_ms"), "work_ms": stats_vals(block, "work_ms"), "inject_ms": block.get("inject_ms"),
        "completed": block.get("completed"), "completed_at_ms": block.get("completed_at_ms"),
        "spikes_over_100": len(block.get("spikes_over_100") or []),
        "spikes": block.get("spikes_over_100") or [],
        "loads": {k: loads.get(k) for k in ("phase_loads", "phase_load_ms", "phase_max_load_ms", "async_decodes", "sync_fallbacks",
                                            "round_sync_suppressed", "round_frame_misses", "pending_tasks", "tasks_started")},
        "ops": block.get("ops"), "stalls": {k: stalls.get(k) for k in ("stall_frames", "stall_ms", "stall_max_ms", "first_frame_wait_ms_max", "first_frame_wait_ms_avg")},
        "textures": {k: tex.get(k) for k in ("loaded_at_start", "art03_loaded_at_end", "art03_bytes_at_end", "art03_peak_textures", "art03_peak_bytes", "art03_evictions_phase")},
        "memory": {k: mem.get(k) for k in ("ws_before_mb", "ws_after_mb", "managed_after_mb", "gc0", "gc1", "gc2", "main_thread_alloc_bytes")},
    }


def agg(vals, key):
    xs = [v for v in vals if isinstance(v, (int, float))]
    if not xs:
        return None
    return {"min": min(xs), "median": round(statistics.median(xs), 2), "max": max(xs)}


def aggregate(tag, base, is_new):
    out = {"schema": "r1214-perf-matrix-1", "group": tag, "fixture": FIXTURE, "cold": {}, "repeat": {}, "cycles": [], "processes": []}
    if not is_new:
        for i in range(1, 6):
            fp = base / ("r%d" % i) / "r1212_perf.json"
            if not fp.exists():
                continue
            d = json.loads(fp.read_text(encoding="utf-8-sig"))
            out["processes"].append({"round": i, "distinct_keys": d.get("distinct_sequence_keys"), "keys": d.get("sequence_keys"),
                                     "total_seconds": d.get("total_seconds"), "device": d.get("device")})
            for ph in d.get("phases", []):
                lab = ph.get("label")
                if "frame_ms" not in ph:
                    continue
                rec = {
                    "frame_ms": stats_vals(ph), "targets": ph.get("targets"), "sequence_targets": ph.get("sequence_targets"),
                    "completed_runs": ph.get("completed_runs"), "runs": ph.get("runs"),
                    "spikes_over_100": (ph.get("frame_ms") or {}).get("over_100"),
                    "loads": ph.get("loads"), "textures": ph.get("textures"), "memory": ph.get("memory"),
                }
                key = "cold" if lab == "first_use" else "repeat"
                out[key].setdefault(lab, []).append(rec)
            for c in d.get("cycles") or []:
                out["cycles"].append({"round": i, **c})
        # summarize
        for kind in ("cold", "repeat"):
            for lab, rows in out[kind].items():
                out[kind][lab] = {"rounds": rows, "round_count": len(rows),
                                  "p99": agg([r["frame_ms"].get("p99") for r in rows], "p99"),
                                  "max": agg([r["frame_ms"].get("max") for r in rows], "max")}
        (base / "summary.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
        print("OLD SUMMARY", {k: {lab: (v["round_count"], v["p99"], v["max"]) for lab, v in out[k].items()} for k in ("cold", "repeat")}, flush=True)
        return out

    for n in (1, 4, 8, 16):
        cold_rows = []
        for r in range(1, 6):
            fp = base / ("cold_n%d_r%d" % (n, r)) / "r1214_perf.json"
            if fp.exists():
                d = json.loads(fp.read_text(encoding="utf-8-sig"))
                out["processes"].append({"kind": "cold", "n": n, "round": r, "distinct_keys": d.get("distinct_sequence_keys"),
                                         "sequence_buildings": d.get("sequence_buildings"), "targets": d.get("targets"),
                                         "sequence_targets": d.get("sequence_targets"), "init_ms": d.get("init_ms"),
                                         "sync_suppressed_capable": d.get("sync_suppressed_capable"), "device": d.get("device")})
                for b in d.get("rounds") or []:
                    cold_rows.append(round_summary(b))
        if cold_rows:
            out["cold"]["n%d" % n] = {"rounds": cold_rows, "round_count": len(cold_rows),
                                      "p50": agg([r["frame_ms"].get("p50") for r in cold_rows], "p50"),
                                      "unity_p99": agg([(r.get("unity_frame_ms") or {}).get("p99") for r in cold_rows], "p99"),
                                      "p95": agg([r["frame_ms"].get("p95") for r in cold_rows], "p95"),
                                      "p99": agg([r["frame_ms"].get("p99") for r in cold_rows], "p99"),
                                      "peak": agg([r["frame_ms"].get("max") for r in cold_rows], "max"),
                                      "over_100_total": sum(r["frame_ms"].get("over_100") or 0 for r in cold_rows),
                                      "spikes_total": sum(r["spikes_over_100"] for r in cold_rows),
                                      "inject_max": agg([r["inject_ms"] for r in cold_rows], "inject")}
        fp = base / ("repeat_n%d" % n) / "r1214_perf.json"
        if fp.exists():
            d = json.loads(fp.read_text(encoding="utf-8-sig"))
            rows = [round_summary(b) for b in d.get("rounds") or []]
            out["processes"].append({"kind": "repeat", "n": n, "distinct_keys": d.get("distinct_sequence_keys"),
                                     "sequence_buildings": d.get("sequence_buildings"), "targets": d.get("targets"),
                                     "sequence_targets": d.get("sequence_targets"), "init_ms": d.get("init_ms"),
                                     "sync_suppressed_capable": d.get("sync_suppressed_capable"), "device": d.get("device")})
            out["repeat"]["n%d" % n] = {"rounds": rows, "round_count": len(rows), "warmup": round_summary(d.get("warmup") or {}),
                                        "p50": agg([r["frame_ms"].get("p50") for r in rows], "p50"),
                                        "p95": agg([r["frame_ms"].get("p95") for r in rows], "p95"),
                                        "p99": agg([r["frame_ms"].get("p99") for r in rows], "p99"),
                                        "peak": agg([r["frame_ms"].get("max") for r in rows], "max"),
                                        "over_100_total": sum(r["frame_ms"].get("over_100") or 0 for r in rows),
                                        "spikes_total": sum(r["spikes_over_100"] for r in rows),
                                        "inject_max": agg([r["inject_ms"] for r in rows], "inject"),
                                        "cycles": d.get("cycles") or [],
                                        "title_cycles": d.get("title_cycles") or [],
                                        "title_end_scene": d.get("title_end_scene"),
                                        "title_end_live_textures": d.get("title_end_live_textures"),
                                        "title_end_live_bytes": d.get("title_end_live_bytes"),
                                        "title_end_ws_mb": d.get("title_end_ws_mb"),
                                        "title_end_managed_mb": d.get("title_end_managed_mb")}
            for c in d.get("cycles") or []:
                out["cycles"].append({"n": n, **c})
    (base / "summary.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print("NEW SUMMARY", tag, {k: {n: (v["round_count"], v["p99"], v["peak"], v["over_100_total"]) for n, v in out[k].items()} for k in ("cold", "repeat")}, flush=True)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("action", choices=["old", "unopt", "opt", "aggregate"])
    ap.add_argument("--exe", default="")
    ap.add_argument("--tag", default="")
    ap.add_argument("--processes", type=int, default=5)
    ap.add_argument("--ns", default="1,4,8,16")
    ap.add_argument("--rounds", type=int, default=5)
    ap.add_argument("--cycles", type=int, default=3)
    ap.add_argument("--cold-reps", type=int, default=5)
    ap.add_argument("--timeout", type=int, default=150)
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    if a.action == "aggregate":
        for tag, is_new in (("old", False), ("unopt", True), ("opt", True)):
            base = OUT / tag
            if base.exists():
                aggregate(tag, base, is_new)
        return
    tag = a.tag or a.action
    exe = Path(a.exe) if a.exe else EXES[a.action]
    if a.action == "old":
        if not exe.exists():
            print("MISSING EXE", exe)
            sys.exit(1)
        run_old(tag, exe, a.processes)
        aggregate(tag, OUT / tag, False)
    else:
        if not exe.exists():
            print("MISSING EXE", exe)
            sys.exit(1)
        ns = [int(x) for x in a.ns.split(",") if x.strip()]
        run_new(tag, exe, ns, a.rounds, a.cycles, a.cold_reps, a.timeout)
        aggregate(tag, OUT / tag, True)


if __name__ == "__main__":
    main()
