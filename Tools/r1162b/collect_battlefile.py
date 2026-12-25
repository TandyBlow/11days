# -*- coding: utf-8 -*-
"""Collect Day-10 battle experiments launched from snapshot files (paired + layout)."""
import csv, json, math, os
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RUNS = os.path.join(ROOT, "_r1162b", "runs")
OUT = os.path.join(HERE, "out")
SPEC = os.path.join(ROOT, "_r1162b", "specs", "battlefile.json")
LAY = os.path.join(ROOT, "_r1162b", "layoutpairs", "manifest.json")


def rj(p):
    if not os.path.exists(p):
        return None
    return json.load(open(p, encoding="utf-8-sig"))


def cfg():
    c = rj(os.path.join(ROOT, "Assets/Resources/EconomyR3/r2_rec_config.json"))
    return {b["id"]: b for b in c["buildings"]}


def main():
    spec = rj(SPEC)
    lay = rj(LAY) or {}
    CFG = cfg()
    rows = []
    for sp in spec:
        name = sp["name"]
        snap_path = sp["args"][sp["args"].index("-r7snapfile") + 1]
        d = os.path.join(RUNS, name)
        br = rj(os.path.join(d, "r7_battle_report.json"))
        rr = rj(os.path.join(d, "r7_result.json"))
        bt = rj(os.path.join(d, "town_report_battle.json"))
        snap = rj(snap_path)
        row = {"name": name, "snapshot_file": snap_path, "has_report": br is not None and bt is not None}
        if br is None or bt is None or snap is None:
            rows.append(row)
            continue
        if name.startswith("pair_"):
            tag = name[5:]
            row["experiment_kind"] = "budget_pair" if tag.startswith("budget_") else "paired_replacement"
            row["experiment_group"] = tag.rsplit("_", 1)[0]
            row["arm"] = tag.rsplit("_", 1)[1]
        elif name.startswith("lpair_"):
            tag = name[6:]
            row["experiment_kind"] = "layout_pair"
            meta = (lay.get(tag) or {}).get("meta") or snap.get("pairMeta") or {}
            row["experiment_group"] = meta.get("pair", tag)
            row["arm"] = tag
            for k in ("meanDistAll", "meanDistFunctional", "meanDistDefense", "meanDistNonDefense", "roadTiles", "buildings", "nonadjacentFallback"):
                row["meta_" + k] = meta.get(k)
        sb = snap.get("buildings") or []
        kinds = Counter(b.get("kind") for b in sb)
        nonroad = [b for b in sb if b.get("kind") != "road"]
        road_objs = [b for b in sb if b.get("kind") == "road"]
        road_cells = sum(int(b.get("w", 1)) * int(b.get("h", 1)) for b in road_objs)
        defs = [b.get("defId") or b.get("id") for b in nonroad]
        def_public = sum(1 for x in defs if x in ("well", "clinic", "market", "clock_tower", "lookout"))
        def_cap = 0
        for b in nonroad:
            c = CFG.get(b.get("defId") or b.get("id")) or CFG.get(b.get("baseId") or "") or {}
            if int(c.get("defense_range", 0) or 0) > 0:
                def_cap += 1
        plaza = snap.get("plaza") or {}
        pcells = plaza.get("cells") if isinstance(plaza, dict) else None
        row.update({
            "snapshot_id": snap.get("id"), "snapshot_title": snap.get("title"), "snapshot_note": snap.get("note"),
            "population_snapshot": snap.get("populationTotal"), "snapshot_buildings": len(sb),
            "snapshot_nonroad": len(nonroad), "snapshot_residence": kinds.get("residence", 0),
            "snapshot_shop": kinds.get("shop", 0), "snapshot_other": kinds.get("other", 0),
            "snapshot_decoration": kinds.get("decoration", 0), "snapshot_road_objects": len(road_objs),
            "snapshot_road_cells": road_cells, "defense_public": def_public, "defense_capable": def_cap,
            "plaza_cells_count": len(pcells) if pcells is not None else 0,
            "pair_plaza_overlap": len(snap.get("pairPlazaOverlap") or []),
            "has_heart": snap.get("hasHeartOfSea"),
            "bid_counts": json.dumps(dict(Counter(defs)), ensure_ascii=False),
        })
        samples = (rr or {}).get("samples") or []
        events = (rr or {}).get("events") or []
        ev_by = defaultdict(list)
        for e in events:
            ev_by[e.get("type")].append(e)
        first_fh = min([e.get("t", 0) for e in ev_by.get("fountain_hit", [])], default=None)
        first_bd = min([e.get("t", 0) for e in ev_by.get("building_destroyed", [])], default=None)
        first_spawn = min([e.get("t", 0) for e in ev_by.get("spawn", [])], default=None)
        peak_att = max([s.get("fountainAttackers", 0) or 0 for s in samples], default=br.get("fountainAttackersMax"))
        grid = Counter()
        for e in ev_by.get("building_destroyed", []):
            grid[int(e.get("t", 0) // 10) * 10] += 1
        dur = br.get("durationSeconds", 105) or 105
        per10 = [grid.get(k, 0) for k in range(0, int(math.ceil(dur / 10.0)) * 10, 10)]
        maxhp = br.get("fountainMaxHp") or 200
        art01 = br.get("art01") or {}
        art03 = br.get("art03") or {}
        lw = br.get("layoutWarnings") or []
        row.update({
            "attackable_buildings": br.get("buildingsTotal"), "buildings_destroyed": br.get("buildingsDestroyed"),
            "buildings_survived": br.get("buildingsSurvived"),
            "residences_total": br.get("residencesTotal"), "residences_destroyed": br.get("residencesDestroyed"),
            "shops_total": br.get("shopsTotal"), "shops_destroyed": br.get("shopsDestroyed"),
            "per_category_json": json.dumps(br.get("perCategory") or [], ensure_ascii=False),
            "deco_kills": sum(int(x.get("kills", 0) or 0) for x in (br.get("perDecoShop") or [])),
            "deco_triggers": sum(int(x.get("triggers", 0) or 0) for x in (br.get("perDecoShop") or [])),
            "deco_damage": sum(int(x.get("damage", 0) or 0) for x in (br.get("perDecoShop") or [])),
            "outcome": br.get("outcome"), "ending": br.get("ending"), "outcome_reason": br.get("outcomeReason"),
            "duration_s": dur, "dawn_seconds": br.get("dawnSeconds"),
            "fountain_hp": br.get("fountainHp"), "fountain_hp_frac": round((br.get("fountainHp") or 0) / maxhp, 3),
            "fountain_max": maxhp, "fountain_destroyed": br.get("fountainDestroyed"), "fountain_stage": br.get("fountainStage"),
            "fountain_attackers_max_report": br.get("fountainAttackersMax"), "fountain_attackers_peak_samples": peak_att,
            "first_spawn_s": first_spawn, "first_fountain_hit_s": first_fh, "first_building_destroyed_s": first_bd,
            "destruction_per_10s": "|".join(str(v) for v in per10),
            "residents_total": br.get("residentsTotal"), "reachable_residents": br.get("reachableResidents"),
            "stranded_residents": br.get("strandedResidents"), "stranded_during_battle": br.get("strandedDuringBattle"),
            "rescued": br.get("rescued"), "dissipated": br.get("dissipated"), "attacks_landed": br.get("attacksLanded"),
            "wave_count": br.get("waveCount"), "kira_casts": br.get("kiraCasts"), "kira_rescued": br.get("kiraRescued"),
            "max_resident_views": br.get("max_resident_views"), "max_fx": br.get("max_fx"),
            "layout_warnings": len(lw), "layout_warnings_text": json.dumps(lw, ensure_ascii=False)[:600],
            "warnings": len(br.get("warnings") or []), "warnings_text": json.dumps(br.get("warnings") or [], ensure_ascii=False)[:400],
            "blocked_houses": len(br.get("blockedHouses") or []), "anomalies": len(br.get("anomalies") or []),
            "stall_counts": json.dumps(br.get("stallCounts") or {}, ensure_ascii=False)[:300],
            "art01_unbound": len(art01.get("unboundIds") or []) if isinstance(art01, dict) else None,
            "art01_unbound_ids": ",".join(art01.get("unboundIds") or []) if isinstance(art01, dict) else "",
            "art03_missing": len(art03.get("missing") or []) if isinstance(art03, dict) else None,
            "real_seconds": br.get("realSeconds"), "speed_at_end": br.get("speed_at_end"),
            "ending_title": ((bt.get("ending") or {}).get("title")),
            "ending_neutral": ((bt.get("ending") or {}).get("neutral")),
            "perf_json": json.dumps(br.get("perf") or {}, ensure_ascii=False)[:400],
        })
        rows.append(row)
    if not rows:
        print("no rows")
        return
    keys = []
    for r in rows:
        for k in r:
            if k not in keys:
                keys.append(k)
    p = os.path.join(OUT, "R1162B_配对实验_战斗.csv")
    with open(p, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=keys)
        w.writeheader()
        for r in rows:
            w.writerow(r)
    json.dump(rows, open(os.path.join(OUT, "battlefile_collected.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    ok = [r for r in rows if r.get("has_report")]
    print("battlefile rows", len(rows), "with report", len(ok))
    for r in ok:
        print(" ", r["name"], r.get("outcome"), r.get("ending"), "hp", r.get("fountain_hp"), "dur", r.get("duration_s"), "destr", r.get("buildings_destroyed"), "/", r.get("attackable_buildings"))


if __name__ == "__main__":
    main()
