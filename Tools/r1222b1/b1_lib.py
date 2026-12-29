# -*- coding: utf-8 -*-
"""R12.2.2-B1 shared paths and helpers (worktree-local build, Python engine access)."""
import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
WT = os.path.dirname(os.path.dirname(HERE))
BASE = r"D:\others\TapTapGameJam\11days_r117"
EXE = os.path.join(WT, "Builds", "Windows_Unity6", "第十一日.exe")
PROV = os.path.join(WT, "Builds", "Windows_Unity6", "第十一日.provenance.json")
ISO = os.path.join(WT, "Tools", "r1162b", "iso_runner.py")
RAW = os.path.join(WT, "_r1222b1")
PLANS = os.path.join(HERE, "plans")
DOCS = os.path.join(WT, "docs", "r12222b1")
REAL_SAVE_DIR = os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日")
REAL_SAVE = os.path.join(REAL_SAVE_DIR, "savegame.json")
TARGET_ROAD_X = list(range(29, 40, 2))
SCHEMA = "r1222b1-snapshot-1"

for _p in (os.path.join(WT, "Tools", "r120"), os.path.join(WT, "Tools", "r1201"),
           os.path.join(WT, "Tools", "r8"), os.path.join(WT, "Tools", "EconomyR3"),
           os.path.join(BASE, "Tools", "r1221")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r1201lib import common as C  # noqa: E402
from r120lib import baseline  # noqa: E402
from econlab.engine import Sim  # noqa: E402
from r1221lib import overrides  # noqa: E402
import econlab.maps as MP  # noqa: E402

_MAP = baseline.load_map()
_ORIG_MAKE_MAP = MP.make_map
_MP_PATCHED = False


def patch_maps():
    """Unity exports map kind unity_sample_scene; map it to the formal R55 layout."""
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


def real_save_info():
    return {"path": REAL_SAVE, "exists": os.path.isfile(REAL_SAVE),
            "size": os.path.getsize(REAL_SAVE) if os.path.isfile(REAL_SAVE) else None,
            "sha256": sha256(REAL_SAVE)}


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


def new_sim(tutorial=True):
    sim_data, pol, ctx = overrides.build_context({})
    sim = C.make_sim(config="B1", data=sim_data, tutorial=tutorial)
    sim.rules["order_interval"] = 0.0
    return sim


def place_tutorial(sim):
    baseline.place_tutorial(sim)


def state_to_sim(state):
    """Build a Sim from a Unity ER3Engine export state (econlab-state-2)."""
    patch_maps()
    sim_data = C.config_spec("B1")[2]
    sim = Sim.from_state(state, sim_data)
    if getattr(sim, "summary_data", None) is None:
        sim._finalize_game()
    return sim
