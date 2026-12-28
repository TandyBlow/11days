# -*- coding: utf-8 -*-
"""Phase C: replay Unity full9 placement sequence in Python engine at recorded timestamps."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import r1222a_lib as L  # noqa: E402
sys.path.insert(0, os.path.join(L.BASE, "Tools", "r1221"))
from r120lib import baseline  # noqa: E402

OUT = os.path.join(L.RAW, "analysis")
os.makedirs(OUT, exist_ok=True)


def unity_actions(raw):
    state = raw["engine"]
    data = L.C.config_spec("B1")[2]
    acts = []
    crop_actions = []
    for b in sorted(state["buildings"], key=lambda z: z["uid"]):
        bid = b["bid"]
        if bid == "fountain" or b["uid"] <= 4:
            continue
        d = data["by_id"][bid]
        bt = float(data["rules"]["stall_build_time"] if d.get("fast_build") else data["rules"]["build_time"])
        t_place = float(b["finish_at"]) - (bt if d["cat"] != "road" else 0.0)
        if bid == "farm":
            crop = b.get("crop") or d.get("crop", "wheat")
            default_crop = d.get("crop", "wheat")
            acts.append({"t": int(t_place), "kind": "place", "uid": b["uid"], "bid": bid, "x": b["x"], "y": b["y"], "crop": default_crop})
            if crop != default_crop:
                crop_actions.append({"uid": b["uid"], "crop": crop, "x": b["x"], "y": b["y"]})
        else:
            acts.append({"t": int(t_place), "kind": "place", "uid": b["uid"], "bid": bid, "x": b["x"], "y": b["y"]})
    return acts, crop_actions


class Replay:
    def __init__(self, acts, crops, crop_t):
        self.by_t = {}
        for a in acts:
            self.by_t.setdefault(a["t"], []).append(a)
        self.crops = crops
        self.crop_t = crop_t
        self.log = []
        self.applied = 0

    def act(self, sim):
        t = int(sim.t)
        for a in self.by_t.get(t, []):
            b = sim.place(a["bid"], a["x"], a["y"], crop=a.get("crop"))
            ok = b is not None
            if ok:
                self.applied += 1
            self.log.append({"t": t, "action": "place", "bid": a["bid"], "x": a["x"], "y": a["y"], "uid": a["uid"], "ok": ok})
        if self.crop_t is not None and t == self.crop_t:
            for c in self.crops:
                ok = sim.set_crop(c["uid"], c["crop"])
                self.log.append({"t": t, "action": "set_crop", "uid": c["uid"], "crop": c["crop"], "ok": ok})


def replay(acts, crops, crop_t):
    sim_data = L.C.config_spec("B1")[2]
    sim = L.C.make_sim(config="B1", data=sim_data)
    sim.rules["order_interval"] = 0.0
    rp = Replay(acts, crops, crop_t)
    while sim.t < 1080:
        sim._tick(rp)
    sim._finalize_game()
    return sim, rp


def close(a, b, tol=1e-6):
    if isinstance(a, (int, float)) and isinstance(b, (int, float)):
        return abs(float(a) - float(b)) <= tol * max(1.0, abs(float(a)), abs(float(b)))
    return a == b


MAP = [("funds", "final_funds"), ("stock", "final_stock"), ("population", "final_pop"),
       ("building_count", "final_buildings"), ("cumulative_income", "total_income"),
       ("cumulative_income_res", "income_res"), ("cumulative_income_shop", "income_shop"),
       ("cumulative_spend", "total_spend"), ("cumulative_refund", "total_refund"),
       ("actions_paid", "actions"), ("failed_actions", "failed_actions")]
DAILY_KEYS = ("funds", "gross_income", "gross_res", "gross_shop", "spend", "pop", "stock", "sold",
              "unsold", "life_short", "life", "prod", "waste", "actions", "building_count")


def compare(sim, raw):
    u = raw["summary"]
    py = sim.summary_data
    out = {}
    for uk, pk in MAP:
        if uk in u and pk in py:
            out[uk] = {"unity": u[uk], "python": py[pk], "diff": round(float(py[pk]) - float(u[uk]), 6)}
    out["counts_equal"] = (u.get("counts") == (py.get("final_counts") or {}))
    daily_diffs = []
    tot = {"unity": {}, "python": {}}
    for ud, pd in zip(raw["daily"], sim.daily):
        for k in DAILY_KEYS:
            if k in ud and k in pd:
                tot["unity"][k] = tot["unity"].get(k, 0.0) + float(ud[k])
                tot["python"][k] = tot["python"].get(k, 0.0) + float(pd[k])
                if abs(float(ud[k]) - float(pd[k])) > 1e-4 * max(1.0, abs(float(ud[k]))):
                    daily_diffs.append({"day": ud["day"], "key": k, "unity": ud[k], "python": pd[k],
                                        "diff": round(float(pd[k]) - float(ud[k]), 6)})
    out["daily_diff_count"] = len(daily_diffs)
    out["daily_diffs_head"] = daily_diffs[:40]
    out["daily_totals"] = tot
    return out


def main():
    raw = L.load_json(os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json"))
    acts, crops = unity_actions(raw)
    init = L.C.make_sim(config="B1", data=L.C.config_spec("B1")[2])
    uinit = [b for b in raw["engine"]["buildings"] if b["uid"] <= 4]
    init_check = [(b["uid"], b["bid"], b["x"], b["y"]) for b in sorted(uinit, key=lambda z: z["uid"])] == \
                 [(b.uid, b.bid, b.x, b.y) for b in init.buildings]
    place_times = sorted(set(a["t"] for a in acts))
    print("actions:", len(acts), "place_times:", place_times[:12], "...", place_times[-6:], "crop_actions:", crops)
    print("init uids 1-4 match:", init_check)
    cand_t = [None] + list(range(148, 181)) if crops else [None]
    best = None
    trials = []
    for ct in cand_t:
        sim, rp = replay(acts, crops, ct)
        cmp_ = compare(sim, raw)
        score = 0.0
        for k in ("funds", "stock", "cumulative_income", "cumulative_income_res", "cumulative_income_shop", "actions_paid"):
            if k in cmp_ and "diff" in cmp_[k]:
                score += abs(cmp_[k]["diff"]) * (1000.0 if k == "actions_paid" else 1.0)
        for k in ("prod", "sold", "life", "waste", "stock"):
            score += abs(cmp_["daily_totals"]["python"].get(k, 0.0) - cmp_["daily_totals"]["unity"].get(k, 0.0))
        trials.append({"crop_t": ct, "score": round(score, 6), "applied": rp.applied,
                       "funds_diff": cmp_.get("funds", {}).get("diff"),
                       "stock_diff": cmp_.get("stock", {}).get("diff"),
                       "actions_diff": cmp_.get("actions_paid", {}).get("diff"),
                       "prod_diff": round(cmp_["daily_totals"]["python"].get("prod", 0.0) - cmp_["daily_totals"]["unity"].get("prod", 0.0), 4),
                       "sold_diff": round(cmp_["daily_totals"]["python"].get("sold", 0.0) - cmp_["daily_totals"]["unity"].get("sold", 0.0), 4),
                       "income_diff": round((cmp_["daily_totals"]["python"].get("gross_income", 0.0) - cmp_["daily_totals"]["unity"].get("gross_income", 0.0)), 4),
                       "daily_diff_count": cmp_["daily_diff_count"]})
        if best is None or score < best[0]:
            best = (score, ct, sim, rp, cmp_)
    score, ct, sim, rp, cmp_ = best
    print("best crop_t:", ct, "score:", score)
    print(json.dumps({k: cmp_[k] for k in cmp_ if k != "daily_diffs_head"}, ensure_ascii=False)[:1800])
    print("daily_diffs_head:", json.dumps(cmp_.get("daily_diffs_head", [])[:16], ensure_ascii=False))
    out = {"unity_raw": os.path.join(L.BASE, "_r1214", "run", "full9", "r7_raw_natural_full9.json"),
           "init_tutorial_match": init_check, "actions_n": len(acts), "crop_actions": crops,
           "place_times": place_times, "crop_trials": trials, "best_crop_t": ct,
           "compare": cmp_, "replay_log_tail": rp.log[-10:], "replay_actions_py": sim.actions,
           "replay_applied": rp.applied}
    L.dump_json(os.path.join(OUT, "parity_full9.json"), out)


if __name__ == "__main__":
    main()
