# -*- coding: utf-8 -*-
"""R8: before (R7 baseline, ecdd4a55) vs after (R8) comparison -> docs/r8/compare.json."""
import glob
import json
import os
import subprocess
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import audit_final as AF  # noqa: E402

BASE_G = r"G:/我的云端硬盘/11days-review/R7_三座真实经营城镇_20261218_1352/原始数据"
NEW_DIR = os.path.join(ROOT, "_r8verify")
BASE_NAMES = {"A": "普通玩家", "B": "海边风景", "C": "规划者"}
NEW = {"balanced": "均衡型", "commercial": "紧凑商业型", "garden": "住宅花园型"}
BASE_SHA = "ecdd4a55"


def jload(p):
    with open(p, encoding="utf-8-sig") as f:
        return json.load(f)


def show(rev, path):
    return subprocess.check_output(["git", "-C", ROOT, "show", "%s:%s" % (rev, path)]).decode("utf-8-sig")


def params():
    cur = jload(AF.CFG_PATH)
    old = json.loads(show(BASE_SHA, "Assets/Resources/EconomyR3/r2_rec_config.json"))
    r61_cur = jload(AF.R61_PATH)
    r61_old = json.loads(show(BASE_SHA, "Assets/Resources/R61/r61_decoration_economy.json"))
    out = {"rules": {}, "buildings": {}, "r61": {}}
    for k in sorted(set(cur["rules"]) | set(old["rules"])):
        a, b = old["rules"].get(k), cur["rules"].get(k)
        if a != b:
            out["rules"][k] = {"old": a, "new": b}
    for key in ("cost", "price", "cost_ng"):
        for bid in sorted(set(cur["by_id"]) & set(old["by_id"])):
            n, o = cur["by_id"][bid].get(key), old["by_id"][bid].get(key)
            if n != o and n is not None and o is not None:
                out["buildings"].setdefault(bid, {})[key] = {"old": o, "new": n}
    for bid, d in cur["by_id"].items():
        o = old["by_id"].get(bid, {})
        for k in ("day", "ng_mult", "gift"):
            if d.get(k) != o.get(k):
                out["buildings"].setdefault(bid, {})[k] = {"old": o.get(k), "new": d.get(k)}
    for bid, d in cur["by_id"].items():
        pass
    oe = {e["id"]: e for e in r61_old["entries"]}
    for e in r61_cur["entries"]:
        o = oe.get(e["id"], {})
        if o.get("price") != e.get("price") or o.get("unlock_days") != e.get("unlock_days"):
            out["r61"][e["id"]] = {"old": {"price": o.get("price"), "unlock_days": o.get("unlock_days")},
                                   "new": {"price": e.get("price"), "unlock_days": e.get("unlock_days")}}
    return out


def base_town(t):
    d = os.path.join(BASE_G, t)
    segs = sorted(glob.glob(os.path.join(d, "report_seg*.json")),
                  key=lambda p: int("".join(c for c in os.path.basename(p) if c.isdigit())))
    el = 0.0
    log_n = log_ok = plan_n = 0
    for sp in segs:
        rep = jload(sp)
        el += rep.get("elapsed_s", 0)
        for a in rep.get("action_log", []):
            log_n += 1
            log_ok += 1 if a.get("ok") else 0
        pp = sp.replace("report_seg", "plan_seg")
        if os.path.exists(pp):
            for dy in jload(pp).get("days", []):
                plan_n += len(dy.get("actions", []))
    last = jload(segs[-1])
    e = last["engine"]
    aud = AF.audit(segs[-1], *AF.load_map(), AF.load_cfg()[1])
    bp = os.path.join(d, "battle_report_r7.json")
    bat = jload(bp) if os.path.exists(bp) else {}
    return {"label": BASE_NAMES[t], "segments": len(segs), "elapsed_s": round(el, 1), "engine": e,
            "counts_category": last.get("counts_category"), "counts_bid": last.get("counts_bid"),
            "actions_plan": plan_n, "actions_log": log_n, "actions_ok": log_ok,
            "coverage": {k: aud[k] for k in ("covered_land", "effective_buildable", "coverage_pct", "by_cat",
                                             "remaining_empty", "plaza_8x8_empty_cells", "other_whitespace")},
            "battle": bat}


def new_town(s):
    d = os.path.join(NEW_DIR, s)
    mp = os.path.join(d, "manage", "town_report_management.json")
    rep = jload(mp)
    run = jload(os.path.join(d, "manage", "_run.json"))
    pp = os.path.join(ROOT, "docs", "r8", "plans", "plan_%s.json" % s)
    plan = jload(pp)
    plan_n = sum(len(dy.get("actions", [])) for dy in plan.get("days", []))
    e = rep["engine"]
    aud = AF.audit(mp, *AF.load_map(), AF.load_cfg()[1])
    bp = os.path.join(d, "battle", "town_report_battle.json")
    bat = None
    brun = None
    if os.path.exists(bp):
        br = jload(bp)
        bat = dict(br.get("battle") or {})
        bat["ending_title"] = (br.get("ending") or {}).get("title")
        bat["battle_state"] = br.get("final")
        brun = jload(os.path.join(d, "battle", "_run.json"))
    return {"label": NEW[s], "elapsed_s": rep.get("elapsed_s"), "run_seconds": run.get("seconds"),
            "run_rc": run.get("rc"), "fails": run.get("fails"), "real_unchanged": run.get("real_unchanged"),
            "engine": e, "counts_category": rep.get("counts_category"), "counts_bid": rep.get("counts_bid"),
            "actions_plan": plan_n, "actions_log": len(rep.get("action_log", [])),
            "actions_ok": sum(1 for a in rep.get("action_log", []) if a.get("ok")),
            "shots": rep.get("shots"),
            "coverage": {k: aud[k] for k in ("covered_land", "effective_buildable", "coverage_pct", "by_cat",
                                             "remaining_empty", "plaza_8x8_empty_cells", "other_whitespace")},
            "battle": bat, "battle_run_seconds": brun.get("seconds") if brun else None,
            "battle_rc": brun.get("rc") if brun else None, "battle_fails": brun.get("fails") if brun else None,
            "battle_real_unchanged": brun.get("real_unchanged") if brun else None,
            "softlock": rep.get("softlock")}


def main():
    out = {"baseline_sha": BASE_SHA, "params": params(),
           "baseline": {t: base_town(t) for t in "ABC"},
           "new": {s: new_town(s) for s in NEW if os.path.exists(os.path.join(NEW_DIR, s, "manage", "town_report_management.json"))}}
    outp = os.path.join(ROOT, "docs", "r8", "compare.json")
    with open(outp, "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    for k in ("baseline", "new"):
        for name, r in out[k].items():
            e = r["engine"]
            c = r["coverage"]
            b = r.get("battle") or {}
            print("%-5s %-10s %-8s t=%-6s funds=%-9s pop=%-4s bld=%-4s road=%-3s cov=%4.1f%% act=%d/%d elapsed=%s battle=%s/%s/%ss" % (
                k[:5], name, r["label"], r.get("elapsed_s"), e.get("funds"), e.get("pop"), e.get("buildings"),
                r["counts_category"].get("road_tiles") if r.get("counts_category") else None,
                c["coverage_pct"], r["actions_ok"], r["actions_plan"], r.get("elapsed_s"),
                b.get("outcome"), b.get("ending"), b.get("durationSeconds")))
    print("written", outp)


if __name__ == "__main__":
    main()
