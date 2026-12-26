# -*- coding: utf-8 -*-
"""Generate M1 combo example and counter-example layouts (offline, for review evidence)."""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

from r120lib import baseline, combos, config, metrics, policies  # noqa: E402

OUT = os.path.join(ROOT, "_r120", "full", "metrics", "combo_cases")


def _prep():
    cfg = config.load_config()["m1"]
    cfg = dict(cfg)
    cfg["trigger"] = "C"
    cfg["stack_mode"] = "independent_cap"
    return cfg


def _new_sim():
    sim = policies.make_r120_sim(flags={"m1": True},
                                 params={"m1": {"trigger": "C", "stack_mode": "independent_cap"}})
    baseline.place_tutorial(sim)
    sim.t = 8 * int(sim.rules["day_seconds"])
    sim.day = 9
    sim.funds += 20000
    st = policies.TownStrategy("combo")
    st.bind(sim)
    st.built_blocks = policies.infer_built_blocks(sim)
    return sim, st


def _place(sim, st, bid, mode="compact", anchor=None, tries=60):
    before = sum(1 for b in sim.buildings if b.bid == bid)
    for _ in range(tries):
        st.try_place(sim, bid, mode, anchor=anchor)
        if sum(1 for b in sim.buildings if b.bid == bid) > before:
            return True
    return False


def _finalize(sim):
    for b in sim.buildings:
        if not b.is_road and b.bid != "fountain":
            b.state = 1
    sim.dirty = True
    sim._recompute()


def _rect(b):
    return [b.x, b.y, b.w, b.h]


def _build(combo, counter=False):
    sim, st = _new_sim()
    members = combo["members"]
    ok_all = True
    anchor = None
    if not counter:
        for m in members:
            if not _place(sim, st, m, "compact" if anchor is None else "near", anchor):
                ok_all = False
                break
            bs = [b for b in sim.buildings if b.bid == m and b.state in (0, 1)]
            if bs:
                anchor = _rect(bs[-1])
    else:
        for i, m in enumerate(members):
            if i == 0:
                if not _place(sim, st, m, "compact"):
                    ok_all = False
                    break
            else:
                sl = [s for s in (policies._slots().get(m) or []) if s.get("adj")]
                if not sl:
                    ok_all = False
                    break
                far = sl[-1]
                for _ in range(80):
                    if any(bi in st.built_blocks for bi in far["adj"]):
                        break
                    if not st.ensure_block(sim, far["adj"][0], max_new=40):
                        break
                if not _place(sim, st, m, "near", (far["x"], far["y"], far["w"], far["h"])):
                    ok_all = False
                    break
    _finalize(sim)
    cfg = _prep()
    cfg["c_dist"] = 24
    res = combos.detect_combos(sim, cfg)
    inst = [x for x in res["instances"] if x["combo"] == combo["id"]]
    blds = [{"bid": b.bid, "x": b.x, "y": b.y, "w": b.w, "h": b.h}
            for b in sim.buildings if not b.is_road and b.bid != "fountain"]
    return {"placed": ok_all, "instances": len(inst), "buildings": blds, "sim": sim}


def _stack_case():
    sim, st = _new_sim()
    anchor = None
    for _rep in range(4):
        for m in ("farm", "ranch", "market"):
            _place(sim, st, m, "compact" if anchor is None else "near", anchor)
        if anchor is None:
            f0 = next((b for b in sim.buildings if b.bid == "farm"), None)
            if f0 is not None:
                anchor = _rect(f0)
    _finalize(sim)
    out = {}
    for mode in ("repeat", "independent_cap", "diminish"):
        cfg = _prep()
        cfg["stack_mode"] = mode
        res = combos.detect_combos(sim, cfg)
        out[mode] = {"instances": len(res["instances"]),
                     "combos": [x["combo"] for x in res["instances"]]}
    return out, sim


def main():
    os.makedirs(OUT, exist_ok=True)
    cases = []
    png_ids = {"afternoon_garden", "cozy_community", "country_market", "music_plaza"}
    for c in combos.COMBO_DEFS:
        ex = _build(c, counter=False)
        ct = _build(c, counter=True)
        row = {"combo": c["id"], "name": c["name"], "members": c["members"], "rewards": c["rewards"],
               "example": {"placed": ex["placed"], "instances": ex["instances"], "buildings": ex["buildings"]},
               "counterexample": {"placed": ct["placed"], "instances": ct["instances"], "buildings": ct["buildings"]}}
        cases.append(row)
        if c["id"] in png_ids:
            metrics.render_category_map(ex["sim"], os.path.join(OUT, c["id"] + "_example.png"),
                                        title="M1 combo example: " + c["id"])
            metrics.render_category_map(ct["sim"], os.path.join(OUT, c["id"] + "_counter.png"),
                                        title="M1 combo counterexample (far apart): " + c["id"])
    stack, ssim = _stack_case()
    metrics.render_category_map(ssim, os.path.join(OUT, "stack_repeat_cluster.png"),
                                title="M1 stacking test: 4x farm/ranch/market clustered")
    out = {"schema": "r120-combo-cases-1", "trigger": "C", "c_dist_examples": 24,
           "c_dist_default": _prep()["c_dist"],
           "stack_mode": "independent_cap", "cases": cases, "stack_cluster": stack,
           "note": "Illustrative layouts built with ample Day-9 funds; not full 9-day economy runs."}
    with open(os.path.join(OUT, "combo_cases.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("combo cases", len(cases), "stack", stack,
          "examples ok", sum(1 for x in cases if x["example"]["instances"] > 0),
          "counters zero", sum(1 for x in cases if x["counterexample"]["instances"] == 0))


if __name__ == "__main__":
    main()
