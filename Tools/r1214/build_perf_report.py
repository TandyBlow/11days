# -*- coding: utf-8 -*-
"""R12.1.4: combine 3-group perf data, spike attribution, title/cache resident, and normal battle stats."""
import csv, json, pathlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PERF = ROOT / "_r1214/run/perf"
OUT = ROOT / "_r1214/out"
PARITY = ROOT / "_r1214/run/parity/parity_summary.json"


def readj(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


def classify(s):
    work = float(s.get("work_ms") or s.get("frame_ms") or 0)
    sync = float(s.get("sync_load_main_ms") or 0)
    dec = float(s.get("decode_main_ms") or 0)
    pref = float(s.get("prefetch_request_main_ms") or 0)
    readm = float(s.get("read_main_ms") or 0)
    if sync > work * 0.45 or (s.get("sync_fallbacks") or 0) > 0 and sync > 40:
        return "main_thread_sync_load_fallback"
    if s.get("label") == "inject":
        if pref > 10 or s.get("requests"):
            return "inject_requests_and_fx_residual_go_creation"
        return "inject_fx_residual_go_creation"
    if dec > work * 0.35:
        return "main_thread_decode_or_sync_fallback"
    if readm > work * 0.25:
        return "main_thread_read_or_probe"
    return "other"


def spike_rows():
    rows = []
    # old build: per-phase aggregate only
    for r in range(1, 6):
        p = PERF / "old" / ("r%d" % r) / "r1212_perf.json"
        if not p.exists():
            continue
        d = readj(p)
        for ph in d.get("phases", []):
            if not isinstance(ph, dict) or "frame_ms" not in ph:
                continue
            fm = ph["frame_ms"]
            if (fm.get("over_100") or 0) <= 0:
                continue
            ld = ph.get("loads") or {}
            rows.append({"group": "old_R12.1.3", "mode": "cold" if ph.get("label") == "first_use" else "repeat",
                         "n": ph.get("label"), "round": "r%d" % r, "source": ph.get("label"),
                         "frame_ms": fm.get("max"), "work_ms": "", "read_main_ms": "", "decode_main_ms": "",
                         "sync_load_main_ms": "", "upload_main_ms": "", "sprite_create_main_ms": "", "fit_main_ms": "",
                         "pump_main_ms": "", "evict_main_ms": "", "prefetch_request_main_ms": "", "gc0": "",
                         "alloc_bytes": "", "loads": ld.get("phase_loads"), "sync_fallbacks": ld.get("sync_fallbacks"),
                         "tasks_started": ld.get("tasks_started"), "requests": "",
                         "cause": "old_R12.1.3_phase_max_over100_harness_no_per_frame_ops"})
    # unopt / opt per spike
    for group, tags in (("unopt", "unopt"), ("opt", "opt")):
        base = PERF / tags
        for n in (1, 4, 8, 16):
            for r in range(1, 6):
                p = base / ("cold_n%d_r%d" % (n, r)) / "r1214_perf.json"
                if p.exists():
                    d = readj(p)
                    for b in d.get("rounds", []):
                        for s in b.get("spikes_over_100") or []:
                            rows.append(spike_dict(group, "cold", n, "cold_n%d_r%d" % (n, r), b.get("label"), s))
            p = base / ("repeat_n%d" % n) / "r1214_perf.json"
            if p.exists():
                d = readj(p)
                for b in d.get("rounds", []):
                    for s in b.get("spikes_over_100") or []:
                        rows.append(spike_dict(group, "repeat", n, "repeat_n%d" % n, b.get("label"), s))
                for b in d.get("title_cycles") or []:
                    for s in b.get("spikes_over_100") or []:
                        rows.append(spike_dict(group, "title", n, "repeat_n%d" % n, "title_%s" % b.get("cycle"), s))
    return rows


def spike_dict(group, mode, n, rnd, label, s):
    return {
        "group": group, "mode": mode, "n": n, "round": rnd, "source": "%s:%s" % (label, s.get("label")),
        "frame_ms": s.get("frame_ms"), "work_ms": s.get("work_ms"), "read_main_ms": s.get("read_main_ms"),
        "decode_main_ms": s.get("decode_main_ms"), "sync_load_main_ms": s.get("sync_load_main_ms"),
        "upload_main_ms": s.get("upload_main_ms"), "sprite_create_main_ms": s.get("sprite_create_main_ms"),
        "fit_main_ms": s.get("fit_main_ms"), "pump_main_ms": s.get("pump_main_ms"), "evict_main_ms": s.get("evict_main_ms"),
        "prefetch_request_main_ms": s.get("prefetch_request_main_ms"),
        "gc0": s.get("gc0"), "alloc_bytes": s.get("alloc_bytes"), "loads": s.get("loads"),
        "sync_fallbacks": s.get("sync_fallbacks"), "tasks_started": s.get("tasks_started"), "requests": s.get("requests"),
        "cause": classify(s),
    }


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    data = {"schema": "r1214-perf-3groups-1"}
    for tag in ("old", "unopt", "opt"):
        p = PERF / tag / "summary.json"
        data[tag] = readj(p) if p.exists() else None
    rows = spike_rows()
    cols = ["group", "mode", "n", "round", "source", "frame_ms", "work_ms", "read_main_ms", "decode_main_ms",
            "sync_load_main_ms", "upload_main_ms", "sprite_create_main_ms", "fit_main_ms", "pump_main_ms",
            "evict_main_ms", "prefetch_request_main_ms", "gc0", "alloc_bytes", "loads", "sync_fallbacks",
            "tasks_started", "requests", "cause"]
    with open(OUT / "R1214_perf_spikes.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore")
        w.writeheader()
        w.writerows(rows)
    counts = {}
    for r in rows:
        counts.setdefault(r["group"], {"total": 0, "by_cause": {}})
        counts[r["group"]]["total"] += 1
        counts[r["group"]]["by_cause"][r["cause"]] = counts[r["group"]]["by_cause"].get(r["cause"], 0) + 1
    data["spikes_over_100"] = counts
    data["spike_rows"] = len(rows)
    if PARITY.exists():
        data["normal_battle"] = readj(PARITY)
    # compact markdown table
    lines = ["# R12.1.4 性能三组对照（1600x900，test_r1212_inspect，每项 5 轮/进程）", "",
             "| 组 | 项 | 轮数 | p50 | p95 | p99 | 峰值 | >100ms帧 | 同步回退 |", "|---|---|---:|---:|---:|---:|---:|---:|---:|"]
    for tag, label in (("old", "旧 R12.1.3 构建"), ("unopt", "新动画未优化"), ("opt", "新动画已优化")):
        s = data.get(tag) or {}
        for mode in ("cold", "repeat"):
            for k, v in (s.get(mode) or {}).items():
                if not isinstance(v, dict) or "rounds" not in v:
                    continue
                rs = v["rounds"]
                p50 = v.get("p50") or v.get("frame_ms")
                def mid(x):
                    return x.get("median") if isinstance(x, dict) else x
                if tag == "old":
                    # old summary stores p99/max aggs; p50/p95 per round
                    p50s = [r["frame_ms"].get("p50") for r in rs]
                    p95s = [r["frame_ms"].get("p95") for r in rs]
                    p50m = sorted(p50s)[len(p50s)//2]; p95m = sorted(p95s)[len(p95s)//2]
                    over = sum((r["frame_ms"].get("over_100") or 0) for r in rs)
                    fb = sum((r.get("loads") or {}).get("sync_fallbacks") or 0 for r in rs)
                else:
                    p50m = (v.get("p50") or {}).get("median"); p95m = (v.get("p95") or {}).get("median")
                    over = v.get("over_100_total"); fb = sum((r.get("loads") or {}).get("sync_fallbacks") or 0 for r in rs)
                pk = v.get("peak") or v.get("max") or {}
                p9 = v.get("p99") or {}
                p9txt = "%s/%s" % (p9.get("median"), p9.get("max")) if isinstance(p9, dict) and p9.get("max") != p9.get("median") else mid(p9)
                pktxt = "%s/%s" % (pk.get("median"), pk.get("max")) if isinstance(pk, dict) and pk.get("max") != pk.get("median") else mid(pk)
                lines.append("| %s | %s/%s | %d | %s | %s | %s | %s | %s | %s |" % (
                    label, mode, k, v.get("round_count", len(rs)), p50m, p95m, p9txt, pktxt, over, fb))
    lines += ["", "## 标题/缓存驻留（优化组）", ""]
    for n in (1, 4, 8, 16):
        rv = ((data.get("opt") or {}).get("repeat") or {}).get("n%d" % n)
        if not rv:
            continue
        lines.append("- n%d: title_scene=%s title_live_textures=%s title_live_bytes=%s title_ws_mb=%s title_managed_mb=%s title_cycles=%d" % (
            n, rv.get("title_end_scene"), rv.get("title_end_live_textures"), rv.get("title_end_live_bytes"),
            rv.get("title_end_ws_mb"), rv.get("title_end_managed_mb"), len(rv.get("title_cycles") or [])))
    lines += ["", "## >100ms 帧归因", "", "```", json.dumps(counts, ensure_ascii=False, indent=1), "```"]
    (OUT / "R1214_perf_3groups.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    (OUT / "R1214_perf_3groups.md").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(json.dumps({"spike_rows": len(rows), "counts": counts}, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
