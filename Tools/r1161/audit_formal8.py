# -*- coding: utf-8 -*-
"""R11.6.1: engine-level audit of the 8 new formal buildings (unlock/cost/detail/move/demolish/save/day10)."""
import csv
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r8"))
from sim_core import load_data, make_sim  # noqa: E402

OUT = os.path.join(HERE, "out")
IDS = ["apartment", "orchard", "fishery", "ranch", "well", "clinic", "market", "clock_tower"]
CAT_CN = {"residence": "住宅", "commerce": "商业", "production": "生产", "public": "公共"}


def find_spot(sim, bid, avoid=None):
    d = sim.by_id[bid]
    for y in range(2, sim.h - d["h"] - 1, 2):
        for x in range(2, sim.w - d["w"] - 1, 2):
            if avoid and abs(x - avoid[0]) <= 10 and abs(y - avoid[1]) <= 10:
                continue
            if sim.can_place(bid, x, y):
                return x, y
    return None


def detail_text(sim, uid):
    r = sim.explain_building(uid)
    rows = []
    for k in ("base_income_per_min", "income_per_min", "pop", "yield", "cycle", "output_per_min", "first_cycle",
              "note", "tower_text", "effects"):
        v = r.get(k)
        if v not in (0, 0.0, None, "", []):
            rows.append("%s=%s" % (k, v))
    return "%s | %s" % (r.get("name"), "; ".join(str(x) for x in rows[:8]))


def main():
    data = load_data()
    man = list(csv.DictReader(open(os.path.join(ROOT, "Tools", "r116", "out", "R116_asset_manifest.csv"), encoding="utf-8-sig")))
    orient_by = {}
    for m in man:
        if m.get("source") == "R116_new" and m.get("mode") == "normal":
            orient_by.setdefault(m["resource_id"], set()).add(m["orientation"])
    day10 = {}
    with open(os.path.join(ROOT, "Tools", "r116", "out", "R116_day10_compatibility.csv"), encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            day10[r["id"]] = r
    rows = []
    for bid in IDS:
        d = data["by_id"][bid]
        day = int(d["day"])
        unlock_ok = True
        obs = []
        for dy in range(1, 10):
            s = make_sim(data)
            s.day = dy
            got = s.unlocked(bid)
            want = dy >= day
            if got != want:
                unlock_ok = False
            obs.append("%d:%s" % (dy, "Y" if got else "N"))
        sim = make_sim(data)
        sim.day = 9
        sim.funds = 99999.0
        cost = sim.unit_cost(bid)
        pos = find_spot(sim, bid)
        b = sim.place(bid, pos[0], pos[1], active=True) if pos else None
        detail = ""
        if b:
            sim._recompute()
            detail = detail_text(sim, b.uid)
        mv = False
        newpos = None
        if b:
            p2 = find_spot(sim, bid, avoid=pos)
            mv = bool(p2 and sim.move(b.uid, p2[0], p2[1]))
            newpos = (b.x, b.y)
        save_ok = False
        if b:
            st = sim.export_state()
            save_ok = any(x.get("bid") == bid and x.get("uid") == b.uid and x.get("x") == newpos[0]
                          and x.get("y") == newpos[1] for x in st.get("buildings", []))
        dem = False
        if b:
            before = len(sim.buildings)
            sim.demolish(b.uid)
            dem = len(sim.buildings) == before - 1 and b.uid not in sim.by_uid
        defs = sim.defense_summary() if b else {}
        tower_text = d.get("tower_text", "")
        tower = [t for t in (defs.get("towers") or []) if isinstance(t, dict) and t.get("bid") == bid]
        da = day10.get(bid, {})
        status = "通过" if (unlock_ok and b is not None and mv and dem and save_ok) else "需处理"
        rows.append({
            "id": bid, "name": d["name"], "cat": CAT_CN.get(d["cat"], d["cat"]),
            "size": "%dx%d" % (d["w"], d["h"]), "unlock_day": day,
            "unlock_curve": " ".join(obs), "unlock_ok": unlock_ok,
            "cost": cost, "cost_ng": sim.unit_cost(bid, True), "pop": d.get("pop", 0),
            "detail_text": detail,
            "place_ok": b is not None, "place_at": "%d,%d" % pos if pos else "",
            "rotate_status": ("双朝向 o0/o1 资源可用（视觉朝向，不换占地）" if len(orient_by.get(bid, ())) > 1
                              else "单朝向资源"),
            "move_ok": mv, "move_to": "%d,%d" % newpos if newpos else "",
            "demolish_ok": dem,
            "save_load_ok": save_ok,
            "day10_tower": tower_text, "day10_range": d.get("defense_range", 0),
            "day10_art_status": da.get("status_cn", ""), "day10_missing": da.get("missing_resources", ""),
            "status": status,
            "evidence": "Python econlab engine parity probe (R11.3 plaza); real UI preview path covered by r114_layouts/r114_flow",
        })
    path = os.path.join(OUT, "R1161_unlock_audit.csv")
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)
    for r in rows:
        print(r["id"], r["status"], "unlock", r["unlock_ok"], "place", r["place_ok"], "move", r["move_ok"],
              "dem", r["demolish_ok"], "save", r["save_load_ok"], "|", r["detail_text"][:70])


if __name__ == "__main__":
    main()
