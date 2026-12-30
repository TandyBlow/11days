# -*- coding: utf-8 -*-
"""R12.3.5 stats alignment audit: explains old full9 daily.actions=0 and duplicate snapshots."""
import argparse
import collections
import csv
import io
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
ENGINE = os.path.join(ROOT, "Assets", "Scripts", "EconomyR3", "ER3Engine.cs")
FIXTURE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fixtures", "old_full9_balance")


def find_package():
    default = r"G:\我的云端硬盘\11days-review\02_开发任务"
    if os.path.isdir(default):
        for n in os.listdir(default):
            if n.startswith("R12.3.4"):
                return os.path.join(default, n)
    return ""


def read_csv(path):
    with io.open(path, encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def source_evidence():
    lines = open(ENGINE, encoding="utf-8").read().splitlines()
    start = None
    for i, l in enumerate(lines, 1):
        if "void ManualActionCount(" in l:
            start = i
            break
    body = []
    if start:
        for j in range(start - 1, min(start + 35, len(lines))):
            body.append({"line": j + 1, "text": lines[j].rstrip()})
    has_dsinc = any('DsInc("actions")' in b["text"] for b in body)
    return {"definition_line": start, "body": body, "manual_action_count_increments_day_actions": has_dsinc,
            "place_road_increment_day_actions": 'DsInc("actions")' in "\n".join(lines[540:720])}


def audit_dir(data_dir, strategy):
    daily = read_csv(os.path.join(data_dir, "daily.csv"))
    actions_path = os.path.join(data_dir, "full9_actions.csv")
    snaps_path = os.path.join(data_dir, "snapshots.csv")
    actions = read_csv(actions_path) if os.path.exists(actions_path) else []
    snaps = read_csv(snaps_path) if os.path.exists(snaps_path) else []
    act_by_day = collections.Counter(int(float(a["day"])) for a in actions)
    act_code_by_day = collections.defaultdict(collections.Counter)
    for a in actions:
        act_code_by_day[int(float(a["day"]))][a.get("code", "")] += 1
    daily_rows = []
    mismatch_days = []
    for r in daily:
        d = int(float(r["day"]))
        uia = act_by_day.get(d, 0)
        row = {"strategy": strategy, "day": d, "engine_daily_actions": int(float(r.get("actions", 0) or 0)),
               "ui_action_rows": uia, "ui_codes": dict(act_code_by_day.get(d, {})),
               "funds": r.get("funds"), "gross_income": r.get("gross_income")}
        daily_rows.append(row)
        if row["engine_daily_actions"] == 0 and uia > 0:
            mismatch_days.append(d)
    total_engine = sum(r["engine_daily_actions"] for r in daily_rows)
    total_ui = sum(r["ui_action_rows"] for r in daily_rows)
    # duplicate snapshots: old end snapshot captured after gm.day changed
    dup_pairs = []
    by_tag = {s.get("tag", ""): s for s in snaps}
    for s in snaps:
        tag = s.get("tag", "")
        if not tag.endswith("_end"):
            continue
        d = int(tag[3:5])
        nxt = by_tag.get("day%02d_start" % (d + 1))
        if not nxt:
            continue
        same = all(str(s.get(k)) == str(nxt.get(k)) for k in ("engine_day", "funds", "pop", "buildings"))
        dup_pairs.append({"end_tag": tag, "end_day": s.get("day"), "end_engine_day": s.get("engine_day"),
                          "end_t": s.get("t"), "next_start_tag": nxt.get("tag"), "next_start_day": nxt.get("day"),
                          "next_start_t": nxt.get("t"), "same_state": same,
                          "end_funds": s.get("funds"), "next_start_funds": nxt.get("funds")})
    failed = [a for a in actions if str(a.get("ok")).lower() == "false"]
    failed_samples = [{k: a.get(k) for k in ("real_s", "day", "t", "uid", "bid", "code", "ok", "funds", "stock", "toast", "speed")} for a in failed[:15]]
    boundary_failed = []
    for a in failed:
        day = int(float(a["day"]))
        t = float(a["t"]) if a.get("t") not in ("", None) else None
        if t is not None and ((t % 120) <= 4 or (t % 120) >= 115):
            boundary_failed.append(a)
    return {
        "strategy": strategy, "daily": daily_rows,
        "mismatch_days_engine_zero_but_ui_actions": mismatch_days,
        "total_engine_daily_actions": total_engine, "total_ui_action_rows": total_ui,
        "actions_ok": sum(1 for a in actions if str(a.get("ok")).lower() != "false"),
        "actions_failed": len(failed), "failed_samples": failed_samples,
        "failed_near_day_boundary": len(boundary_failed),
        "snapshot_rows": len(snaps), "snapshot_tags": [s.get("tag") for s in snaps],
        "end_start_duplicate_pairs": dup_pairs,
        "end_start_duplicate_count": sum(1 for p in dup_pairs if p["same_state"]),
        "has_day09_pre_end": any("day09" in (t or "") and "pre" in (t or "") for t in (s.get("tag") for s in snaps)),
        "day09_end_snapshot": [s for s in snaps if s.get("tag") == "day09_end"],
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--package", default="")
    ap.add_argument("--fixture", default=FIXTURE)
    ap.add_argument("--out", default=os.path.join(ROOT, "_r123verify", "pacing", "full9_stats_alignment.json"))
    a = ap.parse_args()
    pkg = a.package or find_package()
    report = {"schema": "r1235-full9-stats-alignment-1", "engine": source_evidence(),
              "old_package": pkg, "strategies": {}, "new_runner_contract": {}}
    for st in ("balance", "residence", "commerce"):
        d = os.path.join(pkg, "data", "full9", st) if pkg else ""
        if not d or not os.path.isdir(d):
            d = a.fixture
        if not os.path.isdir(d):
            continue
        report["strategies"][st] = audit_dir(d, st)
    # new runner source contract checks
    rp = os.path.join(ROOT, "Assets", "Scripts", "MobileUIR5", "R5ScenarioRunner.R123Full9.cs")
    src = open(rp, encoding="utf-8").read()
    report["new_runner_contract"] = {
        "source": rp,
        "has_fixed_queue": "queues" in src and "qIdx" in src,
        "has_road_tries_limit": "roadTries" in src,
        "has_casual_planning": "casual_planning" in src,
        "has_day09_pre_end": "day09_pre_end" in src,
        "has_day10_enter": "day10_enter" in src,
        "has_action_id": "action_id" in src,
        "has_stall_reasons": "stall_reasons" in src,
        "has_category_stats": all(k in src for k in ("road_cells", "fountain", "decoration", "farm", "residential", "commercial", "other")),
        "has_daily_alignment": "daily commands align with action log" in src,
        "has_boundary_check": "failed actions did not move state" in src,
    }
    os.makedirs(os.path.dirname(a.out), exist_ok=True)
    io.open(a.out, "w", encoding="utf-8").write(json.dumps(report, ensure_ascii=False, indent=1))
    print("engine ManualActionCount line", report["engine"]["definition_line"],
          "increments_day_actions", report["engine"]["manual_action_count_increments_day_actions"])
    for st, r in report["strategies"].items():
        print(st, "days engine0/ui>0", r["mismatch_days_engine_zero_but_ui_actions"],
              "engine_total", r["total_engine_daily_actions"], "ui_total", r["total_ui_action_rows"],
              "failed", r["actions_failed"], "dup_end_start", r["end_start_duplicate_count"],
              "has_pre9", r["has_day09_pre_end"])
    print("new runner", report["new_runner_contract"])


if __name__ == "__main__":
    main()
