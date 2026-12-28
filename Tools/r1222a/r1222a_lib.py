# -*- coding: utf-8 -*-
"""R12.2.2-A shared paths, state loading and metric helpers."""
import hashlib
import json
import os
import sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
WT = os.path.dirname(os.path.dirname(HERE))
BASE = r"D:\others\TapTapGameJam\11days_r117"
EXE = os.path.join(BASE, "Builds", "Windows_Unity6", "第十一日.exe")
ISO = os.path.join(WT, "Tools", "r1162b", "iso_runner.py")
RAW = os.path.join(WT, "_r1222a")
DOCS = os.path.join(WT, "docs", "r1222a")
REAL_SAVE_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")

for _p in (os.path.join(WT, "Tools", "r120"), os.path.join(WT, "Tools", "r1201"),
           os.path.join(WT, "Tools", "r8"), os.path.join(WT, "Tools", "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r1201lib import common as C  # noqa: E402
from r120lib import baseline, metrics as RM  # noqa: E402
from econlab.engine import Sim  # noqa: E402
import econlab.maps as MP  # noqa: E402

_ORIG_MAKE_MAP = MP.make_map
_MAP = baseline.load_map()
_MP_PATCHED = False


def patch_maps():
    global _MP_PATCHED
    if _MP_PATCHED:
        return
    def _make_map(kind, seed):
        if kind == "unity_sample_scene":
            return _MAP
        return _ORIG_MAKE_MAP(kind, seed)
    MP.make_map = _make_map
    _MP_PATCHED = True


def sha256(path):
    if not path or not os.path.exists(path):
        return None
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def load_json(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def dump_json(path, obj):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, indent=1)


def real_save_hashes():
    out = {}
    if os.path.isdir(REAL_SAVE_DIR):
        for n in sorted(os.listdir(REAL_SAVE_DIR)):
            p = os.path.join(REAL_SAVE_DIR, n)
            if os.path.isfile(p):
                out[n] = {"size": os.path.getsize(p), "sha256": sha256(p)}
    return out


def parse_save_file(path):
    d = load_json(path)
    eng = None
    raw = d.get("economyR3State")
    if isinstance(raw, str) and raw:
        try:
            eng = json.loads(raw).get("engine")
        except Exception:
            eng = None
    elif isinstance(raw, dict):
        eng = raw.get("engine")
    return d, eng


def save_summary(path):
    try:
        d, eng = parse_save_file(path)
    except Exception as e:
        return {"error": str(e), "sha256": sha256(path), "size": os.path.getsize(path)}
    info = {"sha256": sha256(path), "size": os.path.getsize(path), "day": d.get("day"),
            "money": d.get("money"), "has_engine": eng is not None}
    if eng:
        info.update({"engine_t": eng.get("t"), "engine_day": eng.get("day"),
                     "funds": eng.get("funds"), "stock": eng.get("stock"),
                     "buildings": len(eng.get("buildings") or []), "actions": eng.get("actions"),
                     "next_uid": eng.get("next_uid")})
    return info


def state_to_sim(state):
    patch_maps()
    data = C.config_spec("B1")[2]
    sim = Sim.from_state(state, data)
    if getattr(sim, "summary_data", None) is None:
        sim._finalize_game()
    return sim


def sim_metrics(sim):
    if getattr(sim, "summary_data", None) is None:
        sim._finalize_game()
    s = C.summarize(sim, full=False)
    cov = RM.coverage(sim)
    active = [b for b in sim.buildings if b.state == 1 and not b.is_road and b.bid != "fountain"]
    func_cat = ("residence", "commerce", "production", "public")
    func = [b for b in active if b.d["cat"] in func_cat]
    cat_b = Counter(b.d["cat"] for b in active)
    cat_cells = Counter()
    W = sim.w
    legal = set(C.legal_cells()[2])
    for b in sim.buildings:
        for yy in range(b.y, b.y + b.h):
            for xx in range(b.x, b.x + b.w):
                if yy * W + xx in legal:
                    cat_cells[b.d["cat"]] += 1
    out = {
        "day": sim.day, "t": sim.t,
        "funds": round(float(sim.funds), 4), "stock": round(float(sim.stock), 4),
        "pop": int(sim.total_pop()),
        "total_income": s["total_income"], "income_res": s["income_res"], "income_shop": s["income_shop"],
        "total_spend": s["total_spend"], "total_refund": s["total_refund"],
        "actions": s["actions"], "failed_actions": s["failed_actions"],
        "building_count_total": len(sim.buildings),
        "nonroad_nonfountain_active": int(s["final_nonroad"]),
        "functional_active": len(func),
        "scenery_active": cat_b.get("scenery", 0),
        "residence_active": cat_b.get("residence", 0),
        "commerce_active": cat_b.get("commerce", 0),
        "production_active": cat_b.get("production", 0),
        "public_active": cat_b.get("public", 0),
        "road_blocks": sum(1 for b in sim.buildings if b.is_road),
        "road_cells": int(cov["counts"].get("road", 0)),
        "legal_buildable": cov["legal_buildable"],
        "occupied": cov["occupied"], "coverage_total": cov["coverage_total"],
        "coverage_functional": cov["coverage_functional"],
        "empty": cov["empty"], "empty_components": cov["empty_components"],
        "largest_empty_component": cov["largest_empty_component"],
        "dead_corner_cells": cov["dead_corner_cells"],
        "isolated_dead_corners": cov["isolated_dead_corners"],
        "legal_cells_by_cat": dict(cat_cells),
        "active_counts_by_bid": dict(Counter(b.bid for b in active)),
        "active_counts_all_by_bid": dict(Counter(b.bid for b in sim.buildings)),
        "constructing": sum(1 for b in sim.buildings if b.state == 0),
        "richness": len(set(b.bid for b in active)),
        "first_build_day": dict(s.get("first_build_day") or {}),
    }
    return out
