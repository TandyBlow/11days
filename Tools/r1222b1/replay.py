# -*- coding: utf-8 -*-
"""Replay a Unity r1222b1 run in the Python econlab Sim and diff snapshots field by field."""
import argparse
import glob
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402
import snapshot as S  # noqa: E402


# Replay mirrors Unity cadence: every place/move/demolish refreshes the route graph
# (Unity recomputes accessible for all buildings on any placement; Python only when dirty_routes).


def engine_actions(log):
    by_t = {}
    notes = []
    for r in log:
        if r.get("actor") != "engine":
            continue
        t = int(r["t"])
        typ = r["action_type"]
        if typ in ("building_place", "road_block_place"):
            if int(r.get("rot") or 0) % 2 != 0:
                notes.append("rot=%s skipped uid=%s bid=%s" % (r.get("rot"), r.get("uid"), r.get("bid")))
                continue
            rec = ("place", r.get("uid"), r["bid"], r["x"], r["y"])
        elif typ == "move":
            rec = ("move", r.get("uid"), r["x"], r["y"])
        elif typ == "demolish":
            rec = ("demolish", r.get("uid"))
        elif typ == "crop_switch":
            rec = ("crop", r.get("uid"), str(r.get("detail") or "").split("->")[-1])
        else:
            continue
        by_t.setdefault(t, []).append((r["seq"], rec))
    for t in by_t:
        by_t[t].sort()
    return by_t, notes


class Replay:
    def __init__(self, by_t):
        self.by_t = by_t
        self.log = []
        self.applied = 0
        self.failed = 0
        self.uid_mismatch = 0

    def act(self, sim):
        t = int(sim.t)
        for seq, rec in self.by_t.get(t, []):
            kind = rec[0]
            ok = False
            if kind == "place":
                _, uid, bid, x, y = rec
                b = sim.place(bid, x, y)
                ok = b is not None
                if ok and uid is not None and b.uid != uid:
                    self.uid_mismatch += 1
                    self.log.append({"seq": seq, "t": t, "kind": "uid_mismatch", "unity_uid": uid, "py_uid": b.uid})
            elif kind == "move":
                _, uid, x, y = rec
                ok = sim.move(int(uid), int(x), int(y))
            elif kind == "demolish":
                ok = sim.demolish(int(rec[1])) > 0
            elif kind == "crop":
                ok = sim.set_crop(int(rec[1]), rec[2])
            if ok:
                self.applied += 1
                if kind in ("place", "move", "demolish"):
                    sim.dirty_routes = True
            else:
                self.failed += 1
                self.log.append({"seq": seq, "t": t, "kind": kind, "rec": list(rec[1:])})


def replay_run(out_dir, dest_dir=None):
    snap_dir = os.path.join(out_dir, "r1222b1")
    files = sorted(glob.glob(os.path.join(snap_dir, "snapshot_*.json")))
    targets = []
    for f in files:
        tag = os.path.basename(f)[len("snapshot_"):-len(".json")]
        u = L.load_json(f)
        targets.append((u["t"], u["day"], tag, u))
    targets.sort(key=lambda z: (z[0], z[1]))
    action_log = L.load_json(os.path.join(snap_dir, "action_log.json"))
    by_t, notes = engine_actions(action_log["action_log"])
    # Unity intro places the tutorial at engine tick t0 (varies 0/1); road finish_at == placement tick.
    tut_t = 0
    if targets:
        tut_t = int(next((b.get("finish_at", 0) for b in (targets[0][3].get("buildings") or [])
                          if b.get("uid") == 2 and b.get("bid") == "road"), 0) or 0)
    sim = L.new_sim(tutorial=False)
    if targets:
        while sim.t < tut_t and sim.t < targets[0][0]:
            sim._tick(None)
    L.place_tutorial(sim)
    rp = Replay(by_t)
    reports = {}
    ti = 0
    guard = 0
    while ti < len(targets) and guard < 5000:
        guard += 1
        ut, uday, tag, u = targets[ti]
        if sim.t == ut and sim.day == uday:
            py = S.python_snapshot(sim, action_log=u.get("action_log"), run_id=u.get("run_id", ""),
                                   build_sha=u.get("build_sha"), git_head=u.get("git_head"),
                                   generated_at="python-replay t=%d" % sim.t)
            cmp_ = S.compare_snapshots(u, py)
            errs_py = S.validate_snapshot(py, strict_driver=False)
            reports[tag] = {"unity_day": uday, "unity_t": ut, "python_day": py["day"], "python_t": py["t"],
                            "ok": cmp_["ok"], "checked": cmp_["checked"], "diff_count": cmp_["diff_count"],
                            "diffs": cmp_["diffs"][:30], "python_schema_errors": errs_py}
            if dest_dir:
                L.dump_json(os.path.join(dest_dir, "py_snapshot_%s.json" % tag), py)
            ti += 1
            continue
        if sim.t > ut or (sim.t == ut and sim.day > uday):
            reports[tag] = {"unity_day": uday, "unity_t": ut, "python_day": sim.day, "python_t": sim.t,
                            "ok": False, "error": "target state unreachable (passed)"}
            ti += 1
            continue
        if sim.t >= 1080:
            reports[tag] = {"unity_day": uday, "unity_t": ut, "python_day": sim.day, "python_t": sim.t,
                            "ok": False, "error": "sim reached t=1080 before target"}
            ti += 1
            continue
        sim._tick(rp)
    sim._finalize_game()
    report = {"out_dir": out_dir, "snapshots": reports, "replay_notes": notes,
              "applied_actions": rp.applied, "failed_actions": rp.failed, "uid_mismatch": rp.uid_mismatch,
              "replay_log_head": rp.log[:40],
              "python_final": {"funds": round(sim.funds, 4), "stock": round(sim.stock, 4), "pop": sim.total_pop(),
                               "buildings": len(sim.buildings), "actions": sim.actions}}
    if dest_dir:
        L.dump_json(os.path.join(dest_dir, "replay_report.json"), report)
    return report


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out_dir", help="Unity run out dir (contains r1222b1/snapshot_*.json)")
    ap.add_argument("--dest", default="")
    a = ap.parse_args()
    dest = a.dest or os.path.join(L.DOCS, "replay", os.path.basename(os.path.dirname(os.path.abspath(a.out_dir))))
    rep = replay_run(a.out_dir, dest)
    brief = {tag: {k: v[k] for k in ("ok", "diff_count", "unity_day", "unity_t", "python_day", "python_t") if k in v}
             for tag, v in rep["snapshots"].items()}
    print(json.dumps({"brief": brief, "applied": rep["applied_actions"], "failed": rep["failed_actions"],
                      "uid_mismatch": rep["uid_mismatch"], "notes": rep["replay_notes"][:5]}, ensure_ascii=False))
    bad = [tag for tag, v in rep["snapshots"].items() if not v.get("ok")]
    sys.exit(0 if not bad else 1)


if __name__ == "__main__":
    main()
