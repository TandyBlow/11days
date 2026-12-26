# -*- coding: utf-8 -*-
"""Count valid economy simulations and battles actually produced by R12.0.1."""
import csv
import io
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RES = os.path.join(ROOT, "Tools", "r1201", "results")
WORK = os.path.join(ROOT, "_r1201")


def _jsonl(path):
    out = []
    if not os.path.exists(path):
        return out
    for line in io.open(path, encoding="utf-8", errors="replace"):
        line = line.strip()
        if not line:
            continue
        try:
            out.append(json.loads(line))
        except Exception:
            pass
    return out


def _csv(path):
    if not os.path.exists(path):
        return []
    return list(csv.DictReader(io.open(path, encoding="utf-8-sig", errors="replace")))


def _valid_rows(rows):
    n = 0
    for r in rows:
        v = r.get("valid")
        if v is True or v == "True" or v == 1 or r.get("error") in (None, ""):
            if r.get("error") not in (None, "None", "") and "valid" not in r:
                continue
            n += 1
    return n


def main():
    out = {"economy": {}, "battles": {}, "notes": []}
    p0 = _csv(os.path.join(RES, "R1201_phase0_runs.csv"))
    out["economy"]["phase0"] = {"rows": len(p0), "valid": len(p0),
                                "note": "B0/B1/B1_r120_orig 各 16 策略×3 种子 + 3 种子基线；见基线复核"}
    for name, phase in [("phase1", "phase1"), ("phase2", "phase2"), ("phase5", "phase5"),
                        ("phase4_audit", "phase4_audit"), ("phase4_agri", "phase4_agri")]:
        rows = _jsonl(os.path.join(WORK, phase, "rows.jsonl"))
        valid = sum(1 for r in rows if r.get("valid") is True or r.get("error") in (None, ""))
        out["economy"][name] = {"rows": len(rows), "valid": valid}
    p3 = _jsonl(os.path.join(WORK, "phase3", "rows.jsonl"))
    out["economy"]["phase3_partial_continuations"] = {
        "rows": len(p3), "valid": sum(1 for r in p3 if "state_id" in r),
        "note": "从中间状态继续到第9日的变体对照，非完整九日新建城镇，单列"}
    p4m = _csv(os.path.join(RES, "R1201_building_marginal.csv"))
    p4s = _csv(os.path.join(RES, "R1201_building_substitution.csv"))
    p4o = _csv(os.path.join(RES, "R1201_building_orientations.csv"))
    out["economy"]["phase4_extra"] = {"marginal_rows": len(p4m), "substitution_rows": len(p4s),
                                      "orientation_rows": len(p4o)}
    total_full = out["economy"]["phase0"]["valid"]
    for k in ("phase1", "phase2", "phase5", "phase4_audit", "phase4_agri"):
        total_full += out["economy"][k]["valid"]
    for k in ("phase8_main", "phase8_search", "phase8_valid", "phase8_holdout", "phase9_econ"):
        rows = _jsonl(os.path.join(WORK, k, "rows.jsonl"))
        valid = sum(1 for r in rows if r.get("valid") is True)
        out["economy"][k] = {"rows": len(rows), "valid": valid, "invalid": len(rows) - valid}
        total_full += valid
    out["economy"]["total_full_nine_day_valid"] = total_full
    out["economy"]["total_including_phase3"] = total_full + out["economy"]["phase3_partial_continuations"]["valid"]
    # battles
    for name, phase in [("phase6", "phase6"), ("phase7", "phase7")]:
        rows = _jsonl(os.path.join(WORK, phase, "rows.jsonl"))
        out["battles"][name] = {"rows": len(rows), "valid": sum(1 for r in rows if r.get("error") in (None, ""))}
    p9 = []
    p9p = os.path.join(WORK, "phase9", "battle_rows.jsonl")
    if os.path.exists(p9p):
        p9 = _jsonl(p9p)
    out["battles"]["phase9"] = {"rows": len(p9),
                                "valid": sum(1 for r in p9 if r.get("error") in (None, "") and r.get("outcome") in ("normal", "survived", "bad", "stalled", "invalid", "timeout"))}
    out["battles"]["total_valid"] = sum(v.get("valid", 0) for v in out["battles"].values() if isinstance(v, dict))
    io.open(os.path.join(RES, "R1201_样本统计.json"), "w", encoding="utf-8", newline="\n").write(
        json.dumps(out, ensure_ascii=False, indent=1))
    print(json.dumps(out, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
