# -*- coding: utf-8 -*-
"""Compare Unity R3 player results against Python real-map fixtures.

Usage:
  compare_realmap.py FIXTURE RESULT [--out report.json] [--label NAME]
  compare_realmap.py --pair RESULT_A RESULT_B [--out report.json]
"""
import io
import json
import os
import sys

TICK_TOL = 0.0011      # tick_log is rounded to 3 decimals on both sides
STRICT_TOL = 1e-6      # daily / summary values match exactly
FINAL_TOL = 0.0051     # summary final_* rounded to 2 decimals
TICK_FIELDS = ["t", "funds", "stock", "pop", "gross_res", "gross_shop", "life_short", "unsold", "buildings"]


class Cmp:
    def __init__(self, tol, limit=12):
        self.tol = tol
        self.limit = limit
        self.checked = 0
        self.max_diff = 0.0
        self.max_path = ""
        self.mismatches = []
        self.gt_small = 0

    def num(self, a, b, path):
        self.checked += 1
        d = abs(float(a) - float(b))
        if d > 1e-9:
            self.gt_small += 1
        if d > self.max_diff:
            self.max_diff = d
            self.max_path = path
        if d > self.tol + 1e-9 and len(self.mismatches) < self.limit:
            self.mismatches.append({"path": path, "expected": a, "actual": b, "diff": d})

    def walk(self, a, b, path):
        if isinstance(a, bool) or isinstance(b, bool):
            self.checked += 1
            if bool(a) != bool(b) and len(self.mismatches) < self.limit:
                self.mismatches.append({"path": path, "expected": a, "actual": b})
            return
        if isinstance(a, (int, float)) and isinstance(b, (int, float)):
            self.num(a, b, path)
            return
        if isinstance(a, dict) and isinstance(b, dict):
            for k in sorted(set(a.keys()) | set(b.keys())):
                p = path + "." + k
                if k not in a or k not in b:
                    if len(self.mismatches) < self.limit:
                        self.mismatches.append({"path": p, "expected": a.get(k, "<missing>"), "actual": b.get(k, "<missing>")})
                    continue
                self.walk(a[k], b[k], p)
            return
        if isinstance(a, list) and isinstance(b, list):
            if len(a) != len(b):
                if len(self.mismatches) < self.limit:
                    self.mismatches.append({"path": path + ".len", "expected": len(a), "actual": len(b)})
            for i in range(min(len(a), len(b))):
                self.walk(a[i], b[i], "%s[%d]" % (path, i))
            return
        self.checked += 1
        if a != b and len(self.mismatches) < self.limit:
            self.mismatches.append({"path": path, "expected": a, "actual": b})

    def report(self, tol):
        return {
            "tolerance": tol,
            "checked": self.checked,
            "max_abs_diff": self.max_diff,
            "max_abs_path": self.max_path,
            "diffs_gt_1e-9": self.gt_small,
            "mismatch_count": len(self.mismatches),
            "mismatches": self.mismatches,
            "passed": len(self.mismatches) == 0,
        }


def load(p):
    return json.load(io.open(p, encoding="utf-8"))


def compare_fixture(fixture_path, result_path):
    fx = load(fixture_path)
    res = load(result_path)
    exp = fx.get("expected") or {}
    out = {"fixture": os.path.basename(fixture_path), "result": os.path.basename(result_path),
           "scenario": res.get("scenario"), "fixture_name": res.get("fixture"),
           "result_pass": res.get("pass"), "result_fail": res.get("fail"),
           "result_checks": res.get("checks"), "sections": {}}
    ok = True
    errors = []

    exp_ticks = exp.get("ticks") or []
    act_ticks = res.get("tick_log") or []
    exp_by_t = {int(r[0]): r for r in exp_ticks}
    tc = Cmp(TICK_TOL)
    ts = []
    for r in act_ticks:
        t = int(r[0])
        ts.append(t)
        if t not in exp_by_t:
            tc.mismatches.append({"path": "tick_log.t=%d" % t, "expected": "<absent in fixture>", "actual": t})
            continue
        if len(r) != len(exp_by_t[t]):
            tc.mismatches.append({"path": "tick_log.t=%d.len" % t, "expected": len(exp_by_t[t]), "actual": len(r)})
            continue
        for i, v in enumerate(r):
            tc.num(exp_by_t[t][i], v, "tick[t=%d].%s" % (t, TICK_FIELDS[i] if i < len(TICK_FIELDS) else str(i)))
    contiguous = all(ts[i] + 1 == ts[i + 1] for i in range(len(ts) - 1))
    if not contiguous:
        tc.mismatches.append({"path": "tick_log.contiguous", "expected": True, "actual": ts[:3] + ["..."] + ts[-3:]})
    if not ts:
        tc.mismatches.append({"path": "tick_log", "expected": "non-empty", "actual": "empty"})
    full = res.get("summary") is not None
    out["partial"] = not full
    restore_at = fx.get("restore_at")
    allowed_first = [0] + ([int(restore_at)] if restore_at is not None else [])
    last_expected = len(exp_ticks) - 1
    if ts:
        if ts[0] not in allowed_first:
            tc.mismatches.append({"path": "tick_log.first_t", "expected": allowed_first, "actual": ts[0]})
        if full and ts[-1] != last_expected:
            tc.mismatches.append({"path": "tick_log.last_t", "expected": last_expected, "actual": ts[-1]})
        if not full and int(eng_t := int((res.get("engine") or {}).get("t", -1))) != ts[-1] + 1:
            tc.mismatches.append({"path": "tick_log.last_vs_engine_t", "expected": ts[-1] + 1, "actual": eng_t})
        for t in range(ts[0], ts[-1] + 1):
            if t not in exp_by_t:
                tc.mismatches.append({"path": "tick_log.missing", "expected": t, "actual": None})
                break
    rep = tc.report(TICK_TOL)
    rep["rows"] = len(ts)
    rep["t_first"] = ts[0] if ts else None
    rep["t_last"] = ts[-1] if ts else None
    out["sections"]["ticks"] = rep
    ok = ok and rep["passed"]

    exp_daily = exp.get("daily") or []
    act_daily = res.get("daily") or []
    dc = Cmp(STRICT_TOL)
    exp_days = {int(d["day"]): d for d in exp_daily}
    act_days = set()
    for d in act_daily:
        day = int(d.get("day", -1))
        act_days.add(day)
        if day not in exp_days:
            dc.mismatches.append({"path": "daily.day=%d" % day, "expected": "<absent>", "actual": day})
            continue
        dc.walk(exp_days[day], d, "daily[day=%d]" % day)
    if full:
        for day in sorted(exp_days):
            if day not in act_days:
                dc.mismatches.append({"path": "daily.day=%d" % day, "expected": "present", "actual": "missing"})
    drep = dc.report(STRICT_TOL)
    drep["rows"] = len(act_daily)
    out["sections"]["daily"] = drep
    ok = ok and drep["passed"]

    if res.get("summary") is not None or (exp.get("summary") is not None and out.get("require_full")):
        sc = Cmp(STRICT_TOL)
        sc.walk(exp.get("summary") or {}, res.get("summary") or {}, "summary")
        srep = sc.report(STRICT_TOL)
        out["sections"]["summary"] = srep
        ok = ok and srep["passed"] and res.get("summary") is not None

    eng = res.get("engine") or {}
    ec = Cmp(TICK_TOL)
    if full:
        s = exp.get("summary") or {}
        if int(eng.get("t", -1)) != int(fx.get("ticks", -1)):
            ec.mismatches.append({"path": "engine.t", "expected": fx.get("ticks"), "actual": eng.get("t")})
        exp_day = int(fx.get("ticks", 0)) // 120 + 1
        if int(eng.get("day", -1)) != exp_day:
            ec.mismatches.append({"path": "engine.day", "expected": exp_day, "actual": eng.get("day")})
        ec.tol = FINAL_TOL
        ec.num(s.get("final_funds", 0), eng.get("funds", 0), "engine.funds_vs_summary")
        ec.num(s.get("final_stock", 0), eng.get("stock", 0), "engine.stock_vs_summary")
        if int(eng.get("pop", -1)) != int(s.get("final_pop", -2)):
            ec.mismatches.append({"path": "engine.pop", "expected": s.get("final_pop"), "actual": eng.get("pop")})
    else:
        t = int(eng.get("t", -1))
        row_t = t - 1
        if row_t in exp_by_t:
            row = exp_by_t[row_t]
            ec.tol = TICK_TOL
            ec.num(row[1], eng.get("funds", 0), "engine.funds@t=%d" % row_t)
            ec.num(row[2], eng.get("stock", 0), "engine.stock@t=%d" % row_t)
            if int(eng.get("pop", -1)) != int(row[3]):
                ec.mismatches.append({"path": "engine.pop@t=%d" % row_t, "expected": row[3], "actual": eng.get("pop")})
            if int(eng.get("buildings", -1)) != int(row[8]):
                ec.mismatches.append({"path": "engine.buildings@t=%d" % row_t, "expected": row[8], "actual": eng.get("buildings")})
            exp_day = t // 120 + 1
            if int(eng.get("day", -1)) != exp_day:
                ec.mismatches.append({"path": "engine.day", "expected": exp_day, "actual": eng.get("day")})
        else:
            ec.mismatches.append({"path": "engine.t", "expected": "<t-1 in fixture ticks>", "actual": t})
    erep = ec.report(ec.tol)
    out["sections"]["engine"] = erep
    ok = ok and erep["passed"]

    rs = fx.get("restore_state")
    restored = (res.get("extra") or {}).get("restored_state")
    if rs is not None and restored is not None:
        rc = Cmp(STRICT_TOL)
        rc.num(rs.get("t", 0), restored.get("t", -1), "restore.t")
        rc.num(rs.get("day", 0), restored.get("day", -1), "restore.day")
        rc.num(rs.get("funds", 0), restored.get("funds", 0), "restore.funds")
        rc.num(rs.get("stock", 0), restored.get("stock", 0), "restore.stock")
        if len(rs.get("buildings") or []) != int(restored.get("buildings", -1)):
            rc.mismatches.append({"path": "restore.buildings", "expected": len(rs.get("buildings") or []),
                                  "actual": restored.get("buildings")})
        rrep = rc.report(STRICT_TOL)
        out["sections"]["restored_state"] = rrep
        ok = ok and rrep["passed"]

    saved = (res.get("extra") or {}).get("saved_state_summary")
    if saved is not None and rs is not None and int(fx.get("restore_at", -1)) == int(saved.get("t", -2)):
        sv = Cmp(STRICT_TOL)
        sv.num(rs.get("t", 0), saved.get("t", -1), "saved.t")
        sv.num(rs.get("day", 0), saved.get("day", -1), "saved.day")
        sv.num(rs.get("funds", 0), saved.get("funds", 0), "saved.funds")
        sv.num(rs.get("stock", 0), saved.get("stock", 0), "saved.stock")
        if len(rs.get("buildings") or []) != int(saved.get("buildings", -1)):
            sv.mismatches.append({"path": "saved.buildings", "expected": len(rs.get("buildings") or []),
                                  "actual": saved.get("buildings")})
        srep2 = sv.report(STRICT_TOL)
        out["sections"]["saved_state"] = srep2
        ok = ok and srep2["passed"]

    if res.get("map_mismatches") not in (0, None):
        errors.append("map_mismatches=%s" % res.get("map_mismatches"))
    if res.get("fail"):
        errors.append("player checks failed: %s" % res.get("fail"))
    out["errors"] = errors
    ok = ok and not errors
    out["passed"] = ok
    return out


def compare_pair(a_path, b_path):
    a = load(a_path)
    b = load(b_path)
    out = {"pair": [os.path.basename(a_path), os.path.basename(b_path)], "sections": {}}
    ok = True
    tc = Cmp(1e-9)
    tl_a = a.get("tick_log") or []
    tl_b = b.get("tick_log") or []
    tc.walk(tl_a, tl_b, "tick_log")
    out["sections"]["ticks"] = tc.report(1e-9)
    ok = ok and out["sections"]["ticks"]["passed"]
    dc = Cmp(1e-9)
    dc.walk(a.get("daily") or [], b.get("daily") or [], "daily")
    out["sections"]["daily"] = dc.report(1e-9)
    ok = ok and out["sections"]["daily"]["passed"]
    sc = Cmp(1e-9)
    if a.get("summary") or b.get("summary"):
        sc.walk(a.get("summary") or {}, b.get("summary") or {}, "summary")
        out["sections"]["summary"] = sc.report(1e-9)
        ok = ok and out["sections"]["summary"]["passed"]
    ec = Cmp(1e-6)
    ec.walk(a.get("engine") or {}, b.get("engine") or {}, "engine")
    out["sections"]["engine"] = ec.report(1e-6)
    ok = ok and out["sections"]["engine"]["passed"]
    out["passed"] = ok
    return out


def main():
    argv = sys.argv[1:]
    out_path = None
    label = None
    pair = False
    args = []
    i = 0
    while i < len(argv):
        if argv[i] == "--out":
            out_path = argv[i + 1]; i += 2
        elif argv[i] == "--label":
            label = argv[i + 1]; i += 2
        elif argv[i] == "--pair":
            pair = True; i += 1
        else:
            args.append(argv[i]); i += 1
    if pair:
        if len(args) != 2:
            raise SystemExit("usage: compare_realmap.py --pair A.json B.json [--out report.json]")
        rep = compare_pair(args[0], args[1])
    else:
        if len(args) != 2:
            raise SystemExit("usage: compare_realmap.py FIXTURE RESULT [--out report.json]")
        rep = compare_fixture(args[0], args[1])
    if label:
        rep["label"] = label
    if out_path:
        d = os.path.dirname(os.path.abspath(out_path))
        if d and not os.path.isdir(d):
            os.makedirs(d)
        io.open(out_path, "w", encoding="utf-8").write(json.dumps(rep, ensure_ascii=False, indent=1))
    print(("[OK] " if rep.get("passed") else "[FAIL] ") + (label or ""))
    for name, sec in rep["sections"].items():
        print("  %-15s %s checked=%d max_diff=%.6g diffs>1e-9=%d mismatches=%d %s" % (
            name, "PASS" if sec["passed"] else "FAIL", sec["checked"], sec["max_abs_diff"],
            sec["diffs_gt_1e-9"], sec["mismatch_count"], sec.get("max_abs_path", "")))
        for m in sec["mismatches"][:4]:
            print("      !", json.dumps(m, ensure_ascii=False)[:220])
    for e in rep.get("errors", []):
        print("  error:", e)
    sys.exit(0 if rep.get("passed") else 1)


if __name__ == "__main__":
    main()
