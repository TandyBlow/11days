# -*- coding: utf-8 -*-
"""Acceptance checks for the four R12.2.2-B1 samples: roads, plan positions, day completeness, raw-save recompute."""
import argparse
import glob
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402
import analyze as AN  # noqa: E402
import snapshot as S  # noqa: E402

REAL_SAVE_BASELINE = "a355f7b7003df2d392e14273ed0b6f580c38175e63bd3ab8de935c2aa3b6f339"


def plan_records(plan_path):
    d = L.load_json(plan_path)
    recs = []
    for part in d["full9"].split(";"):
        f = part.split(",")
        if len(f) != 5:
            continue
        recs.append({"t": int(f[0]), "bid": f[1], "x": int(f[2]), "y": int(f[3]), "rot": int(f[4])})
    return recs


def load_saves(base):
    rows = []
    for p in sorted(glob.glob(os.path.join(base, "save_snapshots", "*.json"))):
        try:
            d, eng = L.parse_save_file(p)
        except Exception as e:
            rows.append({"file": os.path.basename(p), "error": str(e)})
            continue
        rows.append({"file": os.path.basename(p), "sha256": L.sha256(p), "top_day": d.get("day"),
                     "top_money": d.get("money"), "top_pop": d.get("population"),
                     "placed": len(d.get("placedBuildings") or []),
                     "t": eng.get("t") if eng else None, "day": eng.get("day") if eng else None,
                     "funds": eng.get("funds") if eng else None,
                     "n_buildings": len(eng.get("buildings") or []) if eng else None})
    return rows


def recompute_from_save(save_path, unity_snap):
    d, eng = L.parse_save_file(save_path)
    sim = L.state_to_sim(eng)
    sim.dirty_routes = True
    ticks = 0
    while (sim.t < unity_snap["t"] or sim.day < unity_snap["day"]) and ticks < 5000:
        sim._tick(None)
        ticks += 1
    py = S.python_snapshot(sim, action_log=None)
    cmp_ = S.compare_snapshots(unity_snap, py)
    paths = [x.get("path", "") for x in cmp_["diffs"]]
    # Forward ticks from a mid-day save can reshuffle the per-shop income split (RNG stream not in save).
    split_only = bool(paths) and all(p.endswith(".income_total") or p.endswith(".day_income") for p in paths)
    return {"ok": cmp_["ok"], "split_rng_only": split_only, "checked": cmp_["checked"], "diff_count": cmp_["diff_count"],
            "diffs": [x.get("path") for x in cmp_["diffs"][:20]],
            "diff_detail": cmp_["diffs"][:8],
            "ticks_forward": ticks,
            "save_engine": {"t": eng.get("t"), "day": eng.get("day"), "funds": round(float(eng.get("funds", 0.0)), 4),
                            "buildings": len(eng.get("buildings") or [])},
            "save_top": {"day": d.get("day"), "money": d.get("money"), "population": d.get("population")},
            "py": {"day": py["day"], "t": py["t"], "money": py["money"], "population": py["population"],
                   "buildings": len(py["buildings"])}}


def verify_sample(name, base):
    man = L.load_json(os.path.join(base, "collect_manifest.json"))
    out = os.path.join(base, "out")
    snaps, log = AN.snap_files(out)
    plan_path = man.get("plan")
    recs = plan_records(plan_path) if plan_path and os.path.exists(plan_path) else []
    saves = load_saves(base)
    checks = {}

    checks["run_completed"] = {"ok": man.get("rc") == 0 and (man.get("result_pass_fail") or {}).get("fail") == 0,
                               "rc": man.get("rc"), "result": man.get("result_pass_fail"), "seconds": man.get("seconds")}
    checks["fresh_save_and_real_save_safe"] = {
        "ok": bool((man.get("env") or {}).get("fresh_save")) and bool(man.get("real_save_unchanged"))
              and (man.get("real_save_before") or {}).get("sha256") == REAL_SAVE_BASELINE
              and (man.get("real_save_after") or {}).get("sha256") == REAL_SAVE_BASELINE
              and len(saves) > 0,
        "fresh_save": (man.get("env") or {}).get("fresh_save"),
        "real_save_before": (man.get("real_save_before") or {}).get("sha256"),
        "real_save_after": (man.get("real_save_after") or {}).get("sha256"),
        "save_snapshots": len(saves)}

    day_rows = []
    for d in range(1, 10):
        tag = "day%02d_end" % d
        s = snaps.get(tag)
        day_rows.append({"day": d, "tag": tag, "present": s is not None,
                         "snapshot_day": s["day"] if s else None, "snapshot_t": s["t"] if s else None,
                         "expect_day": d + 1, "expect_t": 120 * d})
    checks["full_day1_to_day9"] = {
        "ok": all(r["present"] and r["snapshot_day"] == r["expect_day"] and r["snapshot_t"] == r["expect_t"] for r in day_rows)
              and (man.get("raw_summary") or {}).get("daily_n") == 9,
        "days": day_rows, "raw_daily_n": (man.get("raw_summary") or {}).get("daily_n")}

    final = snaps.get("final_pre_battle")
    road_rows = []
    for tag in ("day01_end", "day02_end", "final_pre_battle"):
        s = snaps.get(tag)
        if s is None:
            continue
        rr = AN.road_region(s)
        road_rows.append({"tag": tag, "covers_target": rr["covers_target"], "blocks_x29_39": rr["road_blocks_at_y44_x29_39"],
                          "min_x": rr["min_x_y44"], "max_x": rr["max_x_y44"]})
    checks["roads_reach_x29_39"] = {
        "ok": bool(road_rows) and all(r["covers_target"] and r["blocks_x29_39"] == [29, 31, 33, 35, 37, 39] for r in road_rows),
        "rows": road_rows}

    plan_build = [(r["bid"], r["x"], r["y"]) for r in recs if r["bid"] != "road"]
    plan_roads = [(r["x"], r["y"]) for r in recs if r["bid"] == "road"]
    if not plan_path:
        checks["plan_positions"] = {"ok": True, "skipped": "no plan (autoSlot regression run)"}
    elif final is not None:
        got_build = sorted((b["bid"], b["x"], b["y"]) for b in final["buildings"] if b["uid"] > 4 and b["bid"] != "road")
        got_roads = sorted((r["x"], r["y"]) for r in final["roads"])
        missing_b = sorted(set(plan_build) - set(got_build))
        extra_b = sorted(set(got_build) - set(plan_build))
        missing_r = sorted(set(plan_roads) - set(got_roads))
        checks["plan_positions"] = {
            "ok": not missing_b and not extra_b and not missing_r and len(got_build) == len(plan_build),
            "plan_nonroad": len(plan_build), "got_nonroad": len(got_build),
            "missing_buildings": missing_b[:40], "extra_buildings": extra_b[:20],
            "missing_roads": missing_r[:20], "plan_roads": len(plan_roads), "got_roads_matching": len(set(plan_roads) & set(got_roads))}
    else:
        checks["plan_positions"] = {"ok": False, "error": "no final_pre_battle snapshot"}

    save_rows = []
    save_paths = sorted(glob.glob(os.path.join(base, "save_snapshots", "*.json")))
    for d in range(1, 10):
        s = snaps.get("day%02d_end" % d)
        if s is None:
            save_rows.append({"day": d, "ok": False, "error": "no snapshot"})
            continue
        cands = [x for x in saves if x.get("t") == s["t"] and x.get("day") == s["day"]]
        exact = True
        if not cands:
            # Latest raw save at or before the day boundary (day 9 has no boundary save before battle).
            near = [x for x in saves if x.get("t") is not None and x["t"] <= s["t"] and x["day"] <= s["day"]
                    and 0 <= s["t"] - x["t"] <= 130]
            near.sort(key=lambda x: (-x["t"], -x["day"]))
            cands = near[:1]
            exact = False
        if not cands:
            save_rows.append({"day": d, "snapshot_day": s["day"], "snapshot_t": s["t"], "ok": False,
                              "error": "no save snapshot at day boundary"})
            continue
        sv = cands[0]
        p = os.path.join(base, "save_snapshots", sv["file"])
        rec = recompute_from_save(p, s)
        rec.update({"day": d, "save_file": sv["file"], "exact_time_match": exact,
                    "boundary_gap_ticks": int(s["t"]) - int(sv["t"])})
        save_rows.append(rec)
    checks["daily_state_recomputed_from_raw_save"] = {
        "ok": all(r.get("ok") or r.get("split_rng_only") for r in save_rows) and len(save_rows) == 9,
        "all_exact": all(r.get("exact_time_match", False) for r in save_rows),
        "days": [{"day": r.get("day"), "ok": r.get("ok"), "split_rng_only": r.get("split_rng_only", False),
                  "exact": r.get("exact_time_match"), "ticks_forward": r.get("ticks_forward"),
                  "save": r.get("save_engine"), "py": r.get("py"), "diffs": r.get("diffs"), "error": r.get("error")}
                 for r in save_rows]}

    actions_ok = False
    drag_detail = None
    if log is not None:
        al = log.get("action_log") or []
        drags = [r for r in al if r["actor"] == "player" and r["action_type"] == "road_path_drag" and r["success"]]
        blocks = [r for r in al if r["actor"] == "engine" and r["action_type"] == "road_block_place"]
        target_blocks = [r for r in blocks if r["y"] == 44 and r["x"] in L.TARGET_ROAD_X]
        drag_ids = {r["ui_op_id"] for r in drags}
        same_op = all(r["ui_op_id"] in drag_ids for r in target_blocks)
        failed = [r for r in al if not r["success"]]
        actions_ok = len(target_blocks) == 6 and same_op and len(blocks) >= 6
        drag_detail = {"player_road_drags": len(drags), "engine_road_blocks": len(blocks),
                       "target_blocks_x29_39": sorted((r["x"], r["y"]) for r in target_blocks),
                       "target_blocks_share_drag_op": same_op, "failed_actions": len(failed),
                       "failed_head": [(r["actor"], r["action_type"], r["deny_layer"], r["deny_reason"]) for r in failed[:6]]}
    checks["player_vs_engine_separable"] = {"ok": actions_ok, "detail": drag_detail}

    schema_errs = {}
    for tag, s in snaps.items():
        e = S.validate_snapshot(s)
        if e:
            schema_errs[tag] = e[:5]
    checks["snapshot_schema"] = {"ok": not schema_errs and bool(snaps), "errors": schema_errs, "files": sorted(snaps.keys())}

    rp = os.path.join(L.DOCS, "replay", name, "replay_report.json")
    if os.path.exists(rp):
        rep = L.load_json(rp)
        bad = {t: v.get("diff_count", "err") for t, v in rep["snapshots"].items() if not v.get("ok")}
        checks["python_replay_parity"] = {"ok": not bad, "snapshots": {t: {"ok": v.get("ok"), "diff_count": v.get("diff_count"),
                                                                           "diffs": [d.get("path") for d in (v.get("diffs") or [])[:8]]}
                                                                        for t, v in rep["snapshots"].items()},
                                          "applied": rep.get("applied_actions"), "failed": rep.get("failed_actions"),
                                          "uid_mismatch": rep.get("uid_mismatch"), "notes": rep.get("replay_notes")}
    else:
        checks["python_replay_parity"] = {"ok": False, "error": "replay_report.json missing"}

    valid = all(c["ok"] for c in checks.values())
    return {"sample": name, "valid": valid, "checks": checks,
            "failed_checks": [k for k, v in checks.items() if not v["ok"]],
            "collect": {"exe_sha256": man.get("exe_sha256"), "game_dll_sha256": man.get("game_dll_sha256"),
                        "git_head": man.get("git_head_arg"), "plan": os.path.basename(plan_path or ""),
                        "plan_sha256": man.get("plan_sha256"), "seconds": man.get("seconds")}}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--samples", default="B_plan_01,B_plan_02,C_plan_01,C_plan_02")
    ap.add_argument("--out", default=os.path.join(L.DOCS, "verify"))
    a = ap.parse_args()
    results = []
    for n in [x for x in a.samples.split(",") if x]:
        base = os.path.join(L.RAW, "real", n)
        if not os.path.exists(os.path.join(base, "collect_manifest.json")):
            results.append({"sample": n, "valid": False, "error": "missing run"})
            continue
        r = verify_sample(n, base)
        L.dump_json(os.path.join(a.out, n + ".json"), r)
        results.append(r)
        print(n, "valid=", r["valid"], "failed=", r["failed_checks"])
    L.dump_json(os.path.join(a.out, "summary.json"), {"results": [{"sample": r["sample"], "valid": r["valid"],
                                                                   "failed_checks": r.get("failed_checks")} for r in results],
                                                      "all_valid": all(r["valid"] for r in results),
                                                      "real_save_now": L.real_save_info()})
    sys.exit(0 if all(r["valid"] for r in results) else 1)


if __name__ == "__main__":
    main()
