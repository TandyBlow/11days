# -*- coding: utf-8 -*-
"""Collect Python-vs-Unity field comparison numbers into docs/r12222b1/_diff_tables.md."""
import glob
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402
import snapshot as S  # noqa: E402

SAMPLES = ["B_plan_01", "B_plan_02", "C_plan_01", "C_plan_02", "parity_full9"]


def probe_start_compare():
    p = os.path.join(L.RAW, "probe_06", "out", "r1222b1", "snapshot_day01_start.json")
    if not os.path.exists(p):
        return None
    u = L.load_json(p)
    sim = L.new_sim()
    while sim.t < u["t"] and sim.day == u["day"]:
        sim._tick(None)
    py = S.python_snapshot(sim, action_log=u["action_log"])
    return S.compare_snapshots(u, py)


def main():
    lines = ["# Python vs Unity 字段对比数据（自动生成）", ""]
    pc = probe_start_compare()
    if pc:
        lines.append("- probe_06 day01_start (day=%s t=%s): checked=%d diffs=%d skipped=%s" % (
            L.load_json(os.path.join(L.RAW, "probe_06", "out", "r1222b1", "snapshot_day01_start.json"))["day"],
            L.load_json(os.path.join(L.RAW, "probe_06", "out", "r1222b1", "snapshot_day01_start.json"))["t"],
            pc["checked"], pc["diff_count"], pc.get("skipped")))
    lines.append("")
    for n in SAMPLES:
        rp = os.path.join(L.DOCS, "replay", n, "replay_report.json")
        if not os.path.exists(rp):
            continue
        rep = L.load_json(rp)
        lines.append("## %s" % n)
        lines.append("")
        lines.append("| snapshot | unity day/t | checked | diffs | ok |")
        lines.append("|---|---|---:|---:|---|")
        for tag, v in rep["snapshots"].items():
            lines.append("| %s | %s/%s | %s | %s | %s |" % (tag, v.get("unity_day"), v.get("unity_t"),
                                                            v.get("checked"), v.get("diff_count"), v.get("ok")))
        lines.append("")
        lines.append("applied=%s failed=%s uid_mismatch=%s notes=%s" % (rep.get("applied_actions"), rep.get("failed_actions"),
                                                                        rep.get("uid_mismatch"), rep.get("replay_notes")))
        lines.append("")
    lines.append("## raw-save recompute (verify)")
    lines.append("")
    lines.append("| sample | day | save t/day | ticks fwd | funds(save) | funds(py@end) | ok | split_only | diffs |")
    lines.append("|---|---:|---|---:|---:|---:|---|---|---|")
    for n in SAMPLES:
        vp = os.path.join(L.DOCS, "verify", n + ".json")
        if not os.path.exists(vp):
            continue
        v = L.load_json(vp)["checks"]["daily_state_recomputed_from_raw_save"]["days"]
        for r in v:
            save = r.get("save") or {}
            py = r.get("py") or {}
            ok = r.get("ok") or r.get("split_rng_only")
            nd = len(r.get("diffs") or [])
            lines.append("| %s | %s | %s/%s | %s | %s | %s | %s | %s | %s |" % (
                n, r.get("day"), save.get("t"), save.get("day"), r.get("ticks_forward", 0), save.get("funds"),
                py.get("money"), ok, r.get("split_rng_only", False), ("%d income-split fields" % nd) if nd else "[]"))
    out = os.path.join(L.DOCS, "_diff_tables.md")
    with open(out, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines[:80]))


if __name__ == "__main__":
    main()
