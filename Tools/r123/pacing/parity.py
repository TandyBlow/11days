# -*- coding: utf-8 -*-
"""State-by-state parity: real ER3Engine (compiled C# harness) vs pacing Python simulator."""
import csv
import io
import json
import math
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
sys.path.insert(0, HERE)
from econlab import data as pdata, maps  # noqa: E402
from econlab.engine import Sim  # noqa: E402

HARNESS = os.path.join(HERE, "cs_harness", "bin", "Release", "net10.0", "PacingHarness.exe")
CFG = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r2_rec_config.json")
R12 = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "r12_rules.json")
REAL_MAP = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")
OUT = os.environ.get("R123_PARITY_OUT") or os.path.join(ROOT, "_r123verify", "pacing")


def synthetic_map(w=70, h=90, water_cols=None):
    cells = []
    for y in range(h):
        for x in range(w):
            if water_cols and x >= water_cols[0]:
                cells.append(2 if x >= water_cols[0] + 2 else 1)
            else:
                cells.append(0)
    rle = []
    for c in cells:
        if rle and rle[-1][0] == c:
            rle[-1][1] += 1
        else:
            rle.append([c, 1])
    return {"kind": "parity_grid", "seed": 0, "w": w, "h": h, "rle": rle,
            "fountain": [27, 52]}


def _norm_bool(v):
    return bool(v)


def _num(v):
    if v is None:
        return None
    return float(v)


def dump_state(sim):
    blds = []
    for b in sim.buildings:
        bb = b.b or {}
        blds.append({
            "uid": b.uid, "bid": b.bid, "x": b.x, "y": b.y, "w": b.w, "h": b.h,
            "state": b.state, "finish_at": _num(b.finish_at), "paid": _num(b.paid),
            "down_until": _num(b.down_until), "accessible": _norm_bool(b.accessible),
            "next_yield": _num(b.next_yield),
            "shortage_t": _num(b.shortage_t), "shortage_active": _norm_bool(b.shortage_active),
            "build_stage": b.build_stage, "build_stages": b.build_stages,
            "stage_until": _num(b.stage_until),
            "crop": b.crop or "", "crop_phase": b.crop_phase, "ripe_at": _num(b.ripe_at),
            "shop_phase": b.shop_phase, "lot_goods": _num(b.lot_goods),
            "open_at": _num(b.open_at), "pending_income": _num(b.pending_income),
            "next_income_at": _num(b.next_income_at), "income_ready": _norm_bool(b.income_ready),
            "income_total": _num(b.income_total), "day_income": _num(b.day_income),
            "bpop": _num(bb.get("pop", 0.0)), "income_ps": _num(bb.get("income_ps", 0.0)),
            "life_ps": _num(bb.get("life_ps", 0.0)), "demand_ps": _num(bb.get("demand_ps", 0.0)),
            "goods_ps": _num(bb.get("goods_ps", 0.0)),
            "price": _num(bb.get("price", 0.0)), "sales_ps": _num(bb.get("sales_ps", 0.0)),
            "dist": _num(bb.get("dist", 0.0)), "night_mult": _num(bb.get("night_mult", 1.0)),
            "refund": _norm_bool(bb.get("refund", False)),
            "yield": _num(bb.get("yield", 0.0)), "cycle": _num(bb.get("cycle", 0.0)),
            "first": _num(bb.get("first", 0.0)), "mult": _num(bb.get("mult", 1.0)),
            "effects": sorted(b.effects),
        })
    combos = []
    for ci in sim.combo_instances:
        combos.append({"combo": ci["combo"], "uids": list(ci["uids"]), "metric": ci["metric"]})
    return {
        "t": sim.t, "day": sim.day, "funds": _num(sim.funds), "stock": _num(sim.stock),
        "cap": _num(sim.cap), "pop": sim.total_pop(), "actions": sim.actions,
        "failed_actions": sim.failed_actions,
        "stats_actions": dict(sim.stats_actions),
        "buildings": blds, "combos": combos,
        "combo_cap_bonus": _num(sim.combo_cap_bonus),
        "day_stats": _clean(sim.day_stats),
        "daily": [_clean(r) for r in sim.daily],
        "flow": _clean(sim.flow),
    }


def _clean(v):
    if isinstance(v, dict):
        return {k: _clean(x) for k, x in v.items()}
    if isinstance(v, list):
        return [_clean(x) for x in v]
    if isinstance(v, bool):
        return v
    if isinstance(v, (int, float)):
        return float(v)
    return v


def run_csharp(scn, spec, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    sp = os.path.join(out_dir, "spec.json")
    op = os.path.join(out_dir, "csharp_out.json")
    io.open(sp, "w", encoding="utf-8").write(json.dumps(spec, ensure_ascii=False, indent=1))
    r = subprocess.run([HARNESS, "--spec", sp, "--out", op], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0:
        raise RuntimeError("harness failed %s: %s %s" % (scn, r.stdout, r.stderr))
    return json.load(io.open(op, encoding="utf-8"))


def run_python(spec):
    d = pdata.load_game_config(spec["config"], spec.get("r12"), manual_override=bool(spec.get("manual")))
    if "map" in spec and spec.get("map") is not None:
        mp = dict(spec["map"])
        import hashlib
        cells = []
        for c, n in mp["rle"]:
            cells.extend([int(c)] * int(n))
        gm = maps.GameMap(mp.get("kind", "fixture"), int(mp.get("seed", 0)), int(mp["w"]), int(mp["h"]),
                          cells, (int(mp["fountain"][0]), int(mp["fountain"][1])))
    else:
        gm = maps.load_real_map(spec["map_file"])
    sim = Sim(gm, d, playthrough=int(spec.get("playthrough", 1)),
              ledger=bool(spec.get("ledger", False)), manual=bool(spec.get("manual", False)))
    sim.free_mode = bool(spec.get("free_mode", False))
    setup = spec.get("setup")
    if setup:
        if "funds" in setup:
            sim.funds = float(setup["funds"])
        if "stock" in setup:
            sim.stock = float(setup["stock"])
        sim.day_stats["start_funds"] = sim.funds
        sim.day_stats["start_stock"] = sim.stock
    ticks = int(spec.get("ticks", 0))
    actions = spec.get("actions") or []
    by_t = {}
    max_t = 0
    for a in actions:
        at = int(a.get("t", 0))
        by_t.setdefault(at, []).append(a)
        max_t = max(max_t, at + 1)
    ticks = max(ticks, max_t)
    log = []
    captures = []
    cap_set = set(int(x) for x in (spec.get("capture_after_ticks") or []))
    cap_every = bool(spec.get("capture_every_tick"))
    while sim.t < ticks:
        t = sim.t
        for a in by_t.get(t, []):
            op = a["op"]
            entry = {"t": sim.t, "op": op}
            if op == "tick":
                n = int(a.get("n", 1))
                for _k in range(n):
                    if sim.t >= ticks:
                        break
                    sim._tick(None)
                    if cap_every or (sim.t - 1) in cap_set:
                        captures.append({"after_tick": sim.t - 1, "state": dump_state(sim)})
                continue
            if op == "save_load":
                entry["ok"] = True
                entry["fields"] = 0
                if a.get("capture"):
                    entry["state"] = dump_state(sim)
                log.append(entry)
                continue
            if op == "place":
                b = sim.place(a["bid"], int(a["x"]), int(a["y"]),
                              free=bool(a.get("free", False)), crop=a.get("crop"),
                              quiet=bool(a.get("quiet", False)), active=bool(a.get("active", False)),
                              is_true=bool(a.get("is_true", False)))
                entry["uid"] = b.uid if b is not None else None
            elif op == "road_path":
                entry["n"] = sim.build_road_path([(int(p[0]), int(p[1])) for p in a["pts"]], quiet=bool(a.get("quiet", False)))
            elif op == "advance":
                entry["res"] = sim.advance_stage(int(a["uid"]))
            elif op == "plant":
                entry["res"] = sim.plant(int(a["uid"]), a.get("crop"))
            elif op == "harvest":
                entry["res"] = sim.harvest(int(a["uid"]))
            elif op == "restock":
                entry["res"] = sim.restock(int(a["uid"]))
            elif op == "collect":
                entry["res"] = sim.collect(int(a["uid"]))
            elif op == "do":
                entry["res"] = sim.do_action(int(a["uid"]), a.get("action"))
            elif op == "manual_state":
                entry["res"] = sim.manual_state_of(int(a["uid"]))
            elif op == "move":
                entry["ok"] = sim.move(int(a["uid"]), int(a["x"]), int(a["y"]),
                                       quiet=bool(a.get("quiet", False)))
            elif op == "demolish":
                entry["refund"] = sim.demolish(int(a["uid"]), quiet=bool(a.get("quiet", False)))
            elif op == "set_crop":
                entry["ok"] = sim.set_crop(int(a["uid"]), a["crop"], quiet=bool(a.get("quiet", False)))
            elif op == "capture":
                pass
            else:
                raise ValueError("unknown op " + op)
            if a.get("capture"):
                entry["state"] = dump_state(sim)
            log.append(entry)
        sim._tick(None)
        if cap_every or t in cap_set:
            captures.append({"after_tick": t, "state": dump_state(sim)})
    return {"action_log": log, "captures": captures, "final": dump_state(sim)}


class Comparator:
    def __init__(self, tol=2e-6):
        self.tol = tol
        self.checked = 0
        self.mismatches = []
        self.max_diff = 0.0
        self.max_path = ""
        self.fields_compared = set()

    def num(self, a, b, path):
        self.checked += 1
        self.fields_compared.add(path.split("[")[0])
        if a is None or b is None:
            if a is not b:
                self._mis(path, a, b)
            return
        d = abs(float(a) - float(b))
        if d > self.max_diff:
            self.max_diff = d
            self.max_path = path
        if d > self.tol + 1e-9 * max(1.0, abs(float(a))):
            self._mis(path, a, b, d)

    def eq(self, a, b, path):
        self.checked += 1
        self.fields_compared.add(path.split("[")[0])
        if a != b:
            self._mis(path, a, b)

    def _mis(self, path, a, b, d=None):
        if len(self.mismatches) < 40:
            m = {"path": path, "expected": a, "actual": b}
            if d is not None:
                m["diff"] = d
            self.mismatches.append(m)

    def walk(self, a, b, path):
        if isinstance(a, bool) or isinstance(b, bool):
            self.eq(bool(a), bool(b), path)
            return
        if isinstance(a, (int, float)) and isinstance(b, (int, float)):
            self.num(a, b, path)
            return
        if isinstance(a, dict) and isinstance(b, dict):
            for k in sorted(set(a) | set(b)):
                if k not in a or k not in b:
                    self._mis(path + "." + k, a.get(k, "<missing>"), b.get(k, "<missing>"))
                    continue
                self.walk(a[k], b[k], path + "." + k)
            return
        if isinstance(a, list) and isinstance(b, list):
            if len(a) != len(b):
                self._mis(path + ".len", len(a), len(b))
            for i in range(min(len(a), len(b))):
                self.walk(a[i], b[i], "%s[%d]" % (path, i))
            return
        if isinstance(a, str) and isinstance(b, str):
            self.eq(a, b, path)
            return
        if a is None or b is None:
            if a is not b:
                self._mis(path, a, b)
            return
        self.eq(a, b, path)


def compare_scenario(name, spec):
    out_dir = os.path.join(OUT, "parity_tmp", name)
    cs = run_csharp(name, spec, out_dir)
    py = run_python(spec)
    cmp = Comparator()
    # action log results
    for i, (ca, pa) in enumerate(zip(cs["action_log"], py["action_log"])):
        for k in ("t", "op", "uid", "n", "ok", "refund"):
            if k in ca or k in pa:
                cmp.walk(ca.get(k), pa.get(k), "action[%d].%s" % (i, k))
        if "res" in ca or "res" in pa:
            cr = dict(ca.get("res") or {})
            pr = dict(pa.get("res") or {})
            if "res" in ca and "res" in pa:
                cmp.walk(cr, pr, "action[%d].res" % i)
    # captures
    if len(cs["captures"]) != len(py["captures"]):
        cmp._mis("captures.len", len(cs["captures"]), len(py["captures"]))
    else:
        for i, (cc, pc) in enumerate(zip(cs["captures"], py["captures"])):
            cmp.walk(cc["state"], pc["state"], "capture[%s]" % cc["after_tick"])
    cmp.walk(cs["final"], py["final"], "final")
    return {"name": name, "checked": cmp.checked, "max_abs_diff": cmp.max_diff,
            "max_abs_path": cmp.max_path, "mismatch_count": len(cmp.mismatches),
            "mismatches": cmp.mismatches,
            "fields_compared": sorted(cmp.fields_compared),
            "passed": len(cmp.mismatches) == 0}


def main():
    import scenarios
    only = sys.argv[1:] or None
    os.makedirs(OUT, exist_ok=True)
    results = []
    states_rows = []
    for name, spec in scenarios.ALL.items():
        if only and name not in only:
            continue
        rep = compare_scenario(name, spec)
        rep["spec_summary"] = {
            "manual": bool(spec.get("manual")), "ticks": int(spec.get("ticks", 0)),
            "actions": len(spec.get("actions") or []),
            "map": "synthetic" if spec.get("map") else os.path.basename(spec.get("map_file", "")),
            "r12": bool(spec.get("r12")),
        }
        results.append(rep)
        states_rows.append({
            "scenario": name, "ticks": int(spec.get("ticks", 0)),
            "actions": len(spec.get("actions") or []),
            "captures": len(rep.get("mismatches", [])) and None or None,
            "compared_fields": rep["checked"], "max_abs_diff": rep["max_abs_diff"],
            "mismatch_count": rep["mismatch_count"], "passed": rep["passed"],
        })
        print(("PASS " if rep["passed"] else "FAIL ") + name +
              " checked=%d max_diff=%.3g mismatches=%d" % (rep["checked"], rep["max_abs_diff"], rep["mismatch_count"]))
        for m in rep["mismatches"][:8]:
            print("   ", json.dumps(m, ensure_ascii=False)[:260])
    report = {
        "schema": "r123-pacing-parity-report-2",
        "method": "real ER3Engine C# compiled via dotnet (r2_rec_config + r12_rules + manual=true) vs Python pacing simulator",
        "engine_files": [
            "Assets/Scripts/EconomyR3/ER3Engine.cs",
            "Assets/Scripts/EconomyR3/ER3EngineBuffs.cs",
            "Assets/Scripts/EconomyR3/ER3EngineR12.cs",
            "Assets/Scripts/EconomyR3/ER3EngineR121Cache.cs",
            "Assets/Scripts/EconomyR3/ER3EngineR121Plan.cs",
            "Assets/Scripts/EconomyR3/ER3EngineR12Preview.cs",
            "Assets/Scripts/EconomyR3/ER3State.cs",
            "Assets/Scripts/EconomyR3/ER3Data.cs",
            "Assets/Scripts/EconomyR3/ER3Map.cs",
            "Assets/Scripts/EconomyR3/ER3Json.cs",
            "Assets/Scripts/EconomyR3/ER3R12Rules.cs",
            "Tools/r123/pacing/cs_harness/FountainZoneStub.cs",
        ],
        "notes": [
            "R12.3.5 baseline includes fa226a31 (day2 start_stock = stock + open shop lot_goods; stages_by_bid=3).",
            "Pre-fix reproducibility: Python econlab lacked start_stock shop_lots carry; s09 failed start_stock 120 vs 112 (8 open lot goods).",
            "load: C# executes ExportState->ER3Json->FromState and compares StateOf before/after; Python treats save_load as identity reference.",
            "speed/pause: tick op advances n ticks per step (3x style); same-tick actions model no-tick pause gaps.",
        ],
        "tolerance": 2e-6,
        "summary": {
            "total": len(results),
            "passed": sum(1 for r in results if r["passed"]),
            "failed": sum(1 for r in results if not r["passed"]),
            "total_checked_fields": sum(r["checked"] for r in results),
            "max_abs_diff": max([r["max_abs_diff"] for r in results] or [0.0]),
        },
        "scenarios": results,
    }
    io.open(os.path.join(OUT, "parity_report.json"), "w", encoding="utf-8").write(
        json.dumps(report, ensure_ascii=False, indent=1))
    with io.open(os.path.join(OUT, "parity_states.csv"), "w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["scenario", "manual", "r12", "ticks", "actions",
                                          "compared_fields", "max_abs_diff", "mismatch_count", "passed"])
        w.writeheader()
        for rep in results:
            ss = rep["spec_summary"]
            w.writerow({"scenario": rep["name"], "manual": ss["manual"], "r12": ss["r12"],
                        "ticks": ss["ticks"], "actions": ss["actions"],
                        "compared_fields": rep["checked"], "max_abs_diff": rep["max_abs_diff"],
                        "mismatch_count": rep["mismatch_count"], "passed": rep["passed"]})
    print("TOTAL %d passed %d failed %d" % (
        report["summary"]["total"], report["summary"]["passed"], report["summary"]["failed"]))
    return 0 if report["summary"]["failed"] == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
