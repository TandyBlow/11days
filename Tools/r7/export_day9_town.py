# -*- coding: utf-8 -*-
"""独立导出 R7 第九日城镇数据：正式经营原始快照 -> 标准 r7-day9-town-1；Town60/Town100 -> debug 布局记录。"""
import argparse
import hashlib
import json
import os
from collections import Counter, deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CFG = ROOT / "Assets/Resources/EconomyR3/r2_rec_config.json"
DECO = ROOT / "Assets/Resources/R61/r61_decoration_economy.json"
R61_TEMP_VERSION = "temp-20261217"


def load(p):
    with open(p, encoding="utf-8-sig") as f:
        return json.load(f)


def sha256(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def defs():
    out = {}
    c = load(CFG)
    for b in c.get("buildings", []):
        out[b["id"]] = {
            "name": b.get("name", b["id"]), "cat": b.get("cat", ""), "unlock_day": b.get("day", 1),
            "w": b.get("w", 1), "h": b.get("h", 1), "cost": b.get("cost", 0), "cost_ng": b.get("cost_ng", b.get("cost", 0)),
            "pop": b.get("pop", 0), "income": b.get("income", 0), "sales": b.get("sales", 0), "price": b.get("price", 0),
            "defense_range": b.get("defense_range", 0), "tower_dur": b.get("tower_dur", 0),
            "tower_dmg": b.get("tower_dmg", 0), "tower_range": b.get("tower_range", 0),
            "tower_interval": b.get("tower_interval", 0), "tower_text": b.get("tower_text", ""),
            "no_tower": bool(b.get("no_tower", False)), "r61": False, "group": None,
        }
    d = load(DECO)
    for e in d.get("entries", []):
        out[e["id"]] = {
            "name": e.get("name", e["id"]), "cat": "scenery", "unlock_day": e.get("unlock_day", 1),
            "w": e.get("w", 1), "h": e.get("h", 1), "cost": e.get("price", 0), "cost_ng": e.get("price", 0),
            "pop": 0, "income": 0, "sales": 0, "price": 0,
            "defense_range": 0, "tower_dur": 0, "tower_dmg": 0, "tower_range": 0,
            "tower_interval": 0, "tower_text": "", "no_tower": True,
            "r61": True, "group": e.get("group"), "swap_footprint": bool(e.get("swap_footprint", False)),
            "autotile": bool(e.get("autotile", False)), "price_temp": e.get("price", 0),
        }
    return out


def road_components(cells):
    cellset = set((int(x), int(y)) for x, y in cells)
    seen = set()
    comps = []
    for c in sorted(cellset):
        if c in seen:
            continue
        dq = deque([c]); seen.add(c); n = 0
        while dq:
            x, y = dq.popleft(); n += 1
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if (nx, ny) in cellset and (nx, ny) not in seen:
                    seen.add((nx, ny)); dq.append((nx, ny))
        comps.append({"cells": n, "start": list(c)})
    comps.sort(key=lambda z: -z["cells"])
    return comps


def export_raw(raw_path, out_path, def_map):
    raw = load(raw_path)
    eng = raw.get("engine") or {}
    blds = eng.get("buildings") or []
    rows = []
    road_cells = []
    counts = Counter()
    deco_spend = 0.0
    non_road = 0
    for b in blds:
        bid = b.get("bid", "")
        d = def_map.get(bid, {})
        x, y = int(b.get("x", 0)), int(b.get("y", 0))
        w, h = int(b.get("w", d.get("w", 1))), int(b.get("h", d.get("h", 1)))
        rot = int(b.get("rot", 0))
        is_road = d.get("cat") == "road"
        cat = d.get("cat", "unknown")
        counts[cat] += 1
        if is_road:
            for yy in range(y, y + h):
                for xx in range(x, x + w):
                    road_cells.append([xx, yy])
        else:
            non_road += 1
        if bid.startswith("r61_"):
            deco_spend += float(b.get("paid", 0) or 0)
        rows.append({
            "uid": b.get("uid"), "id": bid, "name": d.get("name", bid), "category": cat,
            "x": x, "y": y, "w": w, "h": h, "rot": rot, "state": b.get("state", 1),
            "is_road": is_road, "is_true": bool(b.get("is_true", False)),
            "is_gift": bool(b.get("is_gift", False)), "paid": b.get("paid", 0),
            "income_total": b.get("income_total", 0), "day_income": b.get("day_income", 0),
            "accessible": b.get("accessible"), "r61_decoration": bid.startswith("r61_"),
            "group": d.get("group"), "unlock_day": d.get("unlock_day"),
            "def": {
                "pop_base": d.get("pop", 0), "income_per_min": d.get("income", 0),
                "sales_per_min": d.get("sales", 0), "price": d.get("price", 0),
                "defense_range": d.get("defense_range", 0), "tower_dur": d.get("tower_dur", 0),
                "tower_dmg": d.get("tower_dmg", 0), "tower_range": d.get("tower_range", 0),
                "tower_interval": d.get("tower_interval", 0), "tower_text": d.get("tower_text", ""),
                "no_tower": d.get("no_tower", False),
            },
        })
    rows.sort(key=lambda r: (r["uid"] if r["uid"] is not None else -1))
    road_cells.sort()
    comps = road_components(road_cells)
    flow = raw.get("flow") or eng.get("flow") or {}
    summary = raw.get("summary") or {}
    meta = raw.get("meta") or {}
    source_kind = raw.get("source_kind", "formal_engine_simulation")
    is_real_ui = source_kind == "formal_ui_full_run"
    bcount = len(rows)
    econ = {
        "day": 9, "engine_day_after": eng.get("day", raw.get("engine_day")),
        "t": eng.get("t", raw.get("t")), "playthrough": eng.get("playthrough", 1),
        "funds": eng.get("funds"), "stock": eng.get("stock"),
        "population": summary.get("population"),
        "building_count_total": bcount, "building_count_non_road": non_road,
        "residence_count": counts.get("residence", 0), "commerce_count": counts.get("commerce", 0),
        "production_count": counts.get("production", 0), "public_count": counts.get("public", 0),
        "scenery_count": counts.get("scenery", 0), "road_building_count": counts.get("road", 0),
        "decoration_count": sum(1 for r in rows if r["r61_decoration"]),
        "decoration_spend": deco_spend,
        "road_cells": len(road_cells), "road_length_cells": len(road_cells),
        "road_components": len(comps), "road_connected": len(comps) <= 1,
        "cumulative_income": flow.get("income_res", 0) + flow.get("income_shop", 0),
        "cumulative_income_res": flow.get("income_res", 0),
        "cumulative_income_shop": flow.get("income_shop", 0),
        "cumulative_spend": flow.get("spend", 0), "cumulative_refund": flow.get("refund", 0),
        "cumulative_goods_in": flow.get("goods_in", 0), "cumulative_goods_sold": flow.get("goods_sold", 0),
        "cumulative_goods_life": flow.get("goods_life", 0), "cumulative_goods_waste": flow.get("goods_waste", 0),
        "actions_paid": eng.get("actions"), "failed_actions": eng.get("failed_actions"),
        "daily_count": len(raw.get("daily") or []),
        "daily": raw.get("daily") or [],
    }
    out = {
        "schema": "r7-day9-town-1", "field_guide": "docs/r7/r7_day9_field_guide.md",
        "source": {
            "kind": "formal_save" if is_real_ui else "formal_engine_simulation",
            "origin": source_kind, "is_real_ui_full_run": is_real_ui,
            "is_formal_economy_rules": True, "is_debug_layout": False,
            "strategy": raw.get("strategy"), "raw_file": Path(raw_path).name,
            "raw_sha256": sha256(raw_path),
            "summary": "真实正式流程隔离存档运行结果（自然经营）" if is_real_ui else "正式 R3 经济引擎逐 tick 真实经营模拟；每次放置/扣款/建造/结算均通过 ER3Engine.Place/Tick，无资金/人口/建筑直接改写",
            "method": meta.get("method"),
            "no_direct_edits": meta.get("no_direct_edits", True),
            "map_hash": meta.get("map_hash"), "config_version": meta.get("config_version"),
            "decoration_config": meta.get("decoration_config", R61_TEMP_VERSION),
        },
        "economy": econ,
        "roads": {"cells": road_cells, "components": comps},
        "buildings": rows,
        "daily": raw.get("daily") or [],
        "process": {
            "action_count": len(raw.get("actions_log") or []),
            "actions": raw.get("actions_log") or [],
            "day_log": raw.get("day_log") or [],
            "meta": meta,
        },
    }
    Path(out_path).parent.mkdir(parents=True, exist_ok=True)
    Path(out_path).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    return out


def export_debug(town_dir, out_path, label):
    town = Path(town_dir)
    layout = load(town / "layout.json")
    validation = load(town / "validation.json") if (town / "validation.json").exists() else {}
    rows = layout.get("buildings") or []
    names = Counter(r.get("buildingName", "") for r in rows)
    out = {
        "schema": "r7-day9-town-1", "field_guide": "docs/r7/r7_day9_field_guide.md",
        "source": {
            "kind": "debug_layout", "origin": "shared_town_sample", "is_real_ui_full_run": False,
            "is_formal_economy_rules": False, "is_debug_layout": True,
            "label": label, "layout_dir": town.name,
            "layout_sha256": sha256(town / "layout.json"),
            "summary": "共享城镇调试布局（非正式经营存档、非第九日经济快照，仅作 R7 大规模布局参考）",
        },
        "economy": {
            "day": None, "formal_economy": False,
            "building_count_total": len(rows),
            "debug_layout_count": validation.get("counts", {}),
            "validation_ok": validation.get("ok"),
            "validation_errors": validation.get("errors", []),
            "road": validation.get("road", {}),
            "fountain": validation.get("fountain", {}),
            "note": "debug layout has no funds/population/income values; not to be mixed into formal snapshots",
        },
        "roads": validation.get("road", {}),
        "building_name_counts": dict(sorted(names.items())),
        "buildings_debug": rows,
        "validation": validation,
    }
    Path(out_path).parent.mkdir(parents=True, exist_ok=True)
    Path(out_path).write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--input", default="")
    ap.add_argument("--output", default="")
    ap.add_argument("--batch", default="")
    ap.add_argument("--out-dir", default="")
    ap.add_argument("--debug-town60", default="")
    ap.add_argument("--debug-town100", default="")
    a = ap.parse_args()
    def_map = defs()
    if a.input:
        if not a.output:
            raise SystemExit("--output required with --input")
        r = export_raw(a.input, a.output, def_map)
        print(json.dumps({"out": a.output, "kind": r["source"]["kind"], "buildings": r["economy"]["building_count_total"],
                          "pop": r["economy"].get("population"), "road_cells": r["economy"]["road_cells"],
                          "decor": r["economy"]["decoration_count"]}, ensure_ascii=False))
        return
    if not a.batch or not a.out_dir:
        raise SystemExit("use --input/--output or --batch DIR --out-dir DIR")
    out_dir = Path(a.out_dir); out_dir.mkdir(parents=True, exist_ok=True)
    manifest = {"schema": "r7-day9-export-manifest-1", "files": {}, "formal": [], "debug": []}
    for p in sorted(Path(a.batch).glob("r7_raw_*.json")):
        name = p.stem.replace("r7_raw_", "")
        outp = out_dir / ("formal_" + name + ".json")
        r = export_raw(p, outp, def_map)
        manifest["files"][outp.name] = sha256(outp)
        manifest["formal"].append({"file": outp.name, "name": name, "source_kind": r["source"]["kind"],
                                   "buildings": r["economy"]["building_count_total"], "pop": r["economy"].get("population"),
                                   "road_cells": r["economy"]["road_cells"], "decor": r["economy"]["decoration_count"],
                                   "decor_spend": r["economy"]["decoration_spend"],
                                   "income": r["economy"]["cumulative_income"]})
        print(outp.name, r["source"]["kind"], "b=", r["economy"]["building_count_total"],
              "pop=", r["economy"].get("population"), "decor=", r["economy"]["decoration_count"])
    for key, src in (("Town60", a.debug_town60), ("Town100", a.debug_town100)):
        if not src:
            continue
        outp = out_dir / ("debug_" + key + ".json")
        r = export_debug(src, outp, key)
        manifest["files"][outp.name] = sha256(outp)
        manifest["debug"].append({"file": outp.name, "layout_items": len(r.get("buildings_debug") or []),
                                  "validation_ok": r["economy"].get("validation_ok")})
        print(outp.name, "debug layout items=", len(r.get("buildings_debug") or []))
    (out_dir / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
