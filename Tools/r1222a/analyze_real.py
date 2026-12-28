# -*- coding: utf-8 -*-
"""Phase B: assemble real Unity isolated-save samples, daily metrics and conditions."""
import collections
import csv
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402

OUT = os.path.join(L.RAW, "analysis")
os.makedirs(OUT, exist_ok=True)
DOCS = L.DOCS
os.makedirs(DOCS, exist_ok=True)
LEGAL = len(L.C.legal_cells()[2])
REAL = os.path.join(L.RAW, "real")
PROV = os.path.join(L.BASE, "Builds", "Windows_Unity6", "第十一日.provenance.json")


def state_access(sim):
    if getattr(sim, "summary_data", None) is None:
        sim._finalize_game()
    res = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "residence"]
    com = [b for b in sim.buildings if b.state == 1 and b.d["cat"] == "commerce"]
    return {
        "res_active": len(res), "res_accessible": sum(1 for b in res if b.accessible),
        "res_inaccessible": sum(1 for b in res if not b.accessible),
        "com_active": len(com), "com_accessible": sum(1 for b in com if b.accessible),
        "constructing": sum(1 for b in sim.buildings if b.state == 0),
    }


def log_deny_counts(out_dir):
    p = os.path.join(out_dir, "player.log")
    if not os.path.exists(p):
        return {}
    pats = ["wait-funds", "preview mismatch", "preview invalid", "confirm no effect", "no auto slot",
            "road after pan", "road pre-card bad", "road post-card cell bad", "road path mismatch",
            "road no valid cells", "road: no build button", "card not found", "locked",
            "no card center", "card click no placement", "deny:", "FAILED ", "engine deny"]
    cnt = collections.Counter()
    with open(p, encoding="utf-8", errors="replace") as f:
        for line in f:
            if "[R5Full9]" not in line:
                continue
            for pat in pats:
                if pat in line:
                    cnt[pat] += 1
            if "deny:" in line:
                i = line.find("deny:")
                cnt["deny:" + line[i + 5:i + 30].strip().split(" ")[0]] += 0
    return dict(cnt)


def snapshot_index(man):
    out = []
    for r in man.get("snapshots", []):
        out.append({k: r.get(k) for k in ("seq", "file", "source", "sha256", "day", "money", "engine_t",
                                          "engine_day", "funds", "stock", "buildings", "actions", "next_uid", "real_time")})
    return out


def day_end_snapshots(base, man):
    out_saves = os.path.join(base, "out", "save_snapshots")
    by_day = {}
    for r in sorted(man.get("snapshots", []), key=lambda z: z.get("seq", 0)):
        if not r.get("has_engine") and r.get("engine_t") is None:
            continue
        ed = r.get("engine_day")
        file = r.get("file")
        if ed is None or not file:
            continue
        p = os.path.join(out_saves, file)
        if not os.path.exists(p):
            continue
        if ed not in by_day or (r.get("engine_t") or -1) >= (by_day[ed].get("engine_t") or -1):
            by_day[ed] = r
    return by_day


def sample_detail(base, name):
    man = L.load_json(os.path.join(base, "collect_manifest.json"))
    out_dir = os.path.join(base, "out")
    raw_path = os.path.join(out_dir, "r7_raw_natural_full9.json")
    raw = L.load_json(raw_path) if os.path.exists(raw_path) else None
    rec = {"name": name, "manifest": man, "raw_summary": raw.get("summary") if raw else None,
           "raw_meta": raw.get("meta") if raw else None, "daily_official": raw.get("daily") if raw else [],
           "snapshot_index": snapshot_index(man), "deny_log_counts": log_deny_counts(out_dir)}
    final_state = raw["engine"] if raw else None
    if final_state is None:
        snaps = man.get("snapshots") or []
        if snaps:
            p = os.path.join(out_dir, "save_snapshots", snaps[-1]["file"])
            if os.path.exists(p):
                try:
                    _, final_state = L.parse_save_file(p)
                except Exception:
                    final_state = None
    if final_state:
        sim = L.state_to_sim(final_state)
        rec["final_metrics"] = L.sim_metrics(sim)
        rec["final_access"] = state_access(sim)
    by_day = day_end_snapshots(base, man)
    day_snaps = {}
    for d, r in sorted(by_day.items()):
        p = os.path.join(out_dir, "save_snapshots", r["file"])
        try:
            _, eng = L.parse_save_file(p)
            if not eng:
                continue
            sim = L.state_to_sim(eng)
            m = L.sim_metrics(sim)
            m.update(state_access(sim))
            m["snapshot_t"] = r.get("engine_t")
            m["snapshot_file"] = r.get("file")
            day_snaps[str(d)] = m
        except Exception as e:
            day_snaps[str(d)] = {"error": str(e), "snapshot_file": r.get("file")}
    rec["day_end_snapshots"] = day_snaps
    rec["snap_day_counts"] = dict(sorted(collections.Counter(
        str(r.get("engine_day")) for r in man.get("snapshots", []) if r.get("engine_day") is not None).items()))
    return rec


def existing_full9_sample():
    raw_path = os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json")
    raw = L.load_json(raw_path)
    run = L.load_json(os.path.join(L.BASE, "_r1214", "run", "full9", "_run.json"))
    sim = L.state_to_sim(raw["engine"])
    m = L.sim_metrics(sim)
    m.update(state_access(sim))
    return {"name": "A1_full9_existing_r1214", "raw_path": raw_path, "raw_sha256": L.sha256(raw_path),
            "run_manifest": run, "raw_summary": raw.get("summary"), "raw_meta": raw.get("meta"),
            "daily_official": raw.get("daily"), "final_metrics": m,
            "day_end_snapshots": {"9": dict(m, snapshot_t=raw["engine"]["t"], snapshot_file="r7_raw_natural_full9.json:engine")},
            "note": "R12.1.4 既有 natural full9 记录复核（formal UI，固定 Full9Plan）"}


def main():
    prov = L.load_json(PROV) if os.path.exists(PROV) else {}
    samples = {"A1_full9_existing_r1214": existing_full9_sample()}
    for n in ("A2_full9_rerun", "B2_planned_5101", "B3_planned_5102", "C2_highcov_5101",
              "C3_highcov_5102", "B1_planned_balanced", "C1_high_coverage"):
        b = os.path.join(REAL, n)
        if os.path.exists(os.path.join(b, "collect_manifest.json")):
            raw_ok = os.path.exists(os.path.join(b, "out", "r7_raw_natural_full9.json"))
            if raw_ok or True:
                samples[n] = sample_detail(b, n)
    out = {"provenance": prov, "exe_sha256": L.sha256(L.EXE), "samples": samples}
    L.dump_json(os.path.join(OUT, "real.json"), out)
    for n, s in samples.items():
        fs = s.get("final_metrics") or {}
        print(n, "final:", {k: fs.get(k) for k in ("coverage_total", "occupied", "building_count_total", "functional_active",
                                                   "scenery_active", "nonroad_nonfountain_active", "road_cells", "pop", "funds",
                                                   "actions", "empty_components", "dead_corner_cells", "legal_buildable")},
              "snap_days:", list((s.get("day_end_snapshots") or {}).keys())[:12],
              "deny:", s.get("deny_log_counts"))


if __name__ == "__main__":
    main()
