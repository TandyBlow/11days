# -*- coding: utf-8 -*-
"""R8.1 Part 5: real-Player day-10 battle vs renderless DestroySimulation difference analysis."""
import collections
import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
R8 = os.path.join(ROOT, "_r8verify")
OUT = os.path.join(ROOT, "docs", "r81", "out")
FULL = os.path.join(ROOT, "_r81verify", "destroy_full")
TOWNS = ("balanced", "commercial", "garden")
LIVE = {
    "balanced": os.path.join(R8, "day10_sim", "destroy_out_live", "live_balanced_seed20261217.json"),
    "commercial": os.path.join(R8, "day10_sim", "destroy_out_live_comm", "live_commercial_seed20261217.json"),
    "garden": os.path.join(R8, "day10_sim", "destroy_out_live_garden", "live_garden_seed20261217.json"),
}
SNAP_LIVE = {
    "balanced": os.path.join(R8, "day10_sim", "snap_live", "live_balanced.json"),
    "commercial": os.path.join(R8, "day10_sim", "snap_live_comm", "live_commercial.json"),
    "garden": os.path.join(R8, "day10_sim", "snap_live_garden", "live_garden.json"),
}
KEYS = ["durationSeconds", "endTick", "endgameStart", "endgameRemainingMonsters", "residentsTotal",
        "totalSpawned", "rescued", "dissipated", "unresolved", "buildingsTotal", "buildingsDestroyed",
        "attacksLanded", "damageDealt", "windups", "retargets", "queueWaits", "maxSimultaneousAttackers",
        "kiraCasts", "repairTotal", "buildingRepairs", "cancelTargetDestroyed", "maxAttackersOnOneBuilding",
        "marksBlood", "marksAsh"]


def load(p):
    return json.load(open(p, encoding="utf-8-sig"))


def norm(e):
    return (e["type"], json.dumps({k: v for k, v in e.items() if k not in ("eventId", "t")}, sort_keys=True, ensure_ascii=False))


def main():
    out = {"keys": KEYS, "towns": {}}
    for nm in TOWNS:
        real_res = load(os.path.join(R8, nm, "battle", "r7_result.json"))
        real_rep = load(os.path.join(R8, nm, "battle", "r7_battle_report.json"))
        off_full = load(os.path.join(FULL, "r8_%s_offline_seed20261217_full.json" % nm))
        off_sum = load(os.path.join(R8, "day10_sim", "destroy_out", "r8_%s_offline_seed20261217.json" % nm))["summary"]
        live_sum = load(LIVE[nm])["summary"]
        re, oe = real_res["events"], off_full["events"]
        rs, os_ = real_res["summary"], off_sum

        def first(evs, typ):
            e = next((x for x in evs if x["type"] == typ), None)
            return None if e is None else {"t": e["t"], "building": e.get("building"), "id": e.get("id"),
                                           "cause": e.get("cause"), "hp": e.get("hp")}

        def cnt(evs, typ, tmax=10.5):
            return sum(1 for e in evs if e["type"] == typ and e["t"] <= tmax + 1e-9)

        ca = collections.Counter((e["t"],) + norm(e) for e in re if e["type"] not in
                                 ("mark", "mark_remove", "move", "wait", "kira", "start"))
        cb = collections.Counter((e["t"],) + norm(e) for e in oe if e["type"] not in
                                 ("mark", "mark_remove", "move", "wait", "kira", "start"))
        diffs = sorted((ca - cb) + (cb - ca), key=lambda x: x[0])

        def init(evs):
            return [(e["type"], json.dumps({k: v for k, v in e.items() if k != "eventId"}, sort_keys=True, ensure_ascii=False))
                    for e in evs if e["t"] == 0 and e["type"] in ("house", "deco_init", "shop_init")]

        def agg(res):
            decos = [d for d in res["decoInfo"] if d.get("kind") == "deco"]
            shops = [d for d in res["decoInfo"] if d.get("kind") != "deco"]
            s = lambda xs, k: round(sum((d.get(k, 0) or 0) for d in xs), 2)
            return {"deco_n": len(decos), "deco_triggers": s(decos, "triggers"), "deco_damage": s(decos, "damage"),
                    "deco_kills": s(decos, "kills"), "deco_rescues": s(decos, "rescues"),
                    "shop_n": len(shops), "shop_triggers": s(shops, "triggers"), "shop_rescues": s(shops, "rescues"),
                    "shop_heals": s(shops, "heals")}

        sa_snap = load(SNAP_LIVE[nm])
        so_snap = load(os.path.join(R8, "day10_sim", "snapshots", "r8_%s_offline.json" % nm))
        bdiff = sorted({k for x, y in zip(so_snap["buildings"], sa_snap["buildings"])
                        for k in set(x) | set(y) if x.get(k) != y.get(k)})
        tgt_105 = [e for e in re if e["type"] == "target" and abs(e["t"] - 10.5167) < 0.002]
        out["towns"][nm] = {
            "summary": {k: {"real": rs.get(k), "offline": os_.get(k), "live_renderless": live_sum.get(k)} for k in KEYS},
            "per_wave": {"real": rs.get("perWave"), "offline": os_.get("perWave"), "live_renderless": live_sum.get("perWave")},
            "inputs": {"seed": {"real": real_res["config"]["destruction"].get("seed", real_res["config"]["sim"]["seed"]),
                                "offline": 20261217},
                       "snapshot_id": {"real": real_rep.get("snapshot_id"), "offline": "r8_%s_offline" % nm},
                       "snapshot_semantic_diff_fields": bdiff,
                       "fixed_rate": real_res["config"]["sim"]["fixedRate"],
                       "config_diff": {"kira_enabled": {"real": real_res["config"]["kira"]["enabled"], "file": load(os.path.join(ROOT, "Assets/Resources/Day10R7/day10_r7_config.json"))["kira"]["enabled"]}}},
            "init_order_t0": {"equal": init(re) == init(oe), "n_real": len(init(re)), "n_offline": len(init(oe)),
                              "houses": sum(1 for x in init(re) if x[0] == "house"),
                              "decos": sum(1 for x in init(re) if x[0] == "deco_init"),
                              "shops": sum(1 for x in init(re) if x[0] == "shop_init")},
            "first_events": {t: {"real": first(re, t), "offline": first(oe, t)}
                             for t in ("wave", "spawn", "windup", "impact", "building_hit", "building_destroyed", "rescue", "dissipate")},
            "first_semantic_diff": {"t": diffs[0][0], "type": diffs[0][1],
                                    "events": [{"side": "offline" if (d in cb - ca) else "real", "type": d[1], "payload": json.loads(d[2])}
                                               for d in diffs[:4]]},
            "pre_10_5": {"real": {t: cnt(re, t) for t in ("building_hit", "building_destroyed", "impact", "dissipate", "rescue")},
                         "offline": {t: cnt(oe, t) for t in ("building_hit", "building_destroyed", "impact", "dissipate", "rescue")}},
            "real_retarget_at_10_5167": len(tgt_105),
            "effects": {"real": agg(real_res), "offline": agg(off_full)},
        }
        print("==", nm)
        print("  first_semantic_diff", out["towns"][nm]["first_semantic_diff"]["t"], out["towns"][nm]["first_semantic_diff"]["type"])
        print("  pre_10_5", out["towns"][nm]["pre_10_5"], "retarget@10.5167", len(tgt_105))
        print("  first", {t: (out["towns"][nm]["first_events"][t]["real"], out["towns"][nm]["first_events"][t]["offline"]) for t in ("windup", "building_hit", "building_destroyed", "rescue")})
        print("  snapshot diff fields", bdiff, "init equal", out["towns"][nm]["init_order_t0"]["equal"])
    with open(os.path.join(OUT, "battle_diff.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("wrote", os.path.join(OUT, "battle_diff.json"))


if __name__ == "__main__":
    main()
