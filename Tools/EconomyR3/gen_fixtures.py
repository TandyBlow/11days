"""Generate fixed replay fixtures from the reference Python r2_rec engine."""
import copy
import json
import os
import sys
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

from econlab import data as edata, versions, maps  # noqa: E402
from econlab.engine import Sim, rect_dist, shared_edge  # noqa: E402

DATA = edata.make_data(versions.get_overrides("r2_rec"))
OUTDIR = os.path.join(HERE, "fixtures", "cases")
DAY_SEC = int(DATA["rules"]["day_seconds"])
DAYS = int(DATA["rules"]["days"])
BASE = (22, 28)
BASE_CELLS = {(22, 28), (23, 28), (22, 29), (23, 29)}
ROAD_COST = DATA["by_id"]["road"]["cost"]


def rect_overlaps(a, b):
    return not (a[0] + a[2] <= b[0] or a[0] >= b[0] + b[2] or a[1] + a[3] <= b[1] or a[1] >= b[1] + b[3])


def rect_hits_base(x, y, w, h):
    return any(x <= bx < x + w and y <= by < y + h for bx, by in BASE_CELLS)


class Case:
    def __init__(self, name, desc, kind="compact", seed=7, playthrough=1, free_mode=False,
                 funds=None, stock=None, fps=False):
        self.name = name
        self.desc = desc
        self.kind = kind
        self.seed = seed
        self.playthrough = playthrough
        self.free_mode = free_mode
        self.m = maps.make_map(kind, seed)
        self.sim = Sim(self.m, DATA, playthrough=playthrough, init_fountain=True)
        self.sim.tick_log = []
        self.actions = []
        self.setup = {}
        self.restore_at = None
        self.restore_state = None
        self.fps = fps
        if free_mode:
            self.sim.free_mode = True
        if funds is not None:
            self.sim.funds = float(funds)
            self.sim.day_stats["start_funds"] = self.sim.funds
            self.setup["funds"] = float(funds)
        if stock is not None:
            self.sim.stock = float(stock)
            self.sim.day_stats["start_stock"] = self.sim.stock
            self.setup["stock"] = float(stock)
        if stock is not None or funds is not None or free_mode:
            self.sim._min_entry = self.sim._calc_min_entry()

    def place(self, bid, x, y, is_true=False, crop=None):
        sim = self.sim
        b = sim.place(bid, x, y, is_true=is_true, crop=crop)
        if b is None:
            raise RuntimeError(f"{self.name}: place failed {bid} true={is_true} at {x},{y} t={sim.t}")
        a = {"t": sim.t, "op": "place", "bid": bid, "x": int(x), "y": int(y)}
        if is_true:
            a["is_true"] = True
        if crop:
            a["crop"] = crop
        self.actions.append(a)
        return b

    def move(self, uid, x, y):
        sim = self.sim
        if not sim.move(uid, x, y):
            raise RuntimeError(f"{self.name}: move failed uid={uid} -> {x},{y} t={sim.t}")
        self.actions.append({"t": sim.t, "op": "move", "uid": int(uid), "x": int(x), "y": int(y)})

    def demolish(self, uid):
        sim = self.sim
        if uid not in sim.by_uid:
            raise RuntimeError(f"{self.name}: demolish missing uid={uid}")
        sim.demolish(uid)
        self.actions.append({"t": sim.t, "op": "demolish", "uid": int(uid)})

    def set_crop(self, uid, crop):
        sim = self.sim
        if not sim.set_crop(uid, crop):
            raise RuntimeError(f"{self.name}: set_crop failed uid={uid} crop={crop} t={sim.t}")
        self.actions.append({"t": sim.t, "op": "set_crop", "uid": int(uid), "crop": crop})

    def road_path(self, pts):
        sim = self.sim
        n = sim.build_road_path(pts)
        if n != len(pts):
            raise RuntimeError(f"{self.name}: road_path partial {n}/{len(pts)}")
        self.actions.append({"t": sim.t, "op": "road_path", "points": [[int(x), int(y)] for x, y in pts]})

    def tick(self):
        self.sim._tick(None)

    def run(self, n):
        for _ in range(n):
            self.tick()

    def checkpoint(self):
        state = self.sim.export_state()
        self.restore_at = int(self.sim.t)
        self.restore_state = copy.deepcopy(state)
        restored = Sim.from_state(state, DATA)
        restored.tick_log = self.sim.tick_log
        self.sim = restored

    def to_dict(self):
        sim = self.sim
        exp = {"ticks": sim.tick_log, "daily": sim.daily}
        full = sim.t == DAYS * DAY_SEC
        if full:
            exp["summary"] = sim._finalize_game()
        out = {
            "schema": "economy-r3-case-1",
            "name": self.name,
            "desc": self.desc,
            "config": "r2_rec",
            "map": {"kind": self.kind, "seed": self.seed, "w": self.m.w, "h": self.m.h,
                    "rle": self.m.rle(), "fountain": list(maps.FOUNTAIN_POS[self.kind]),
                    "terrain_hash": self.m.terrain_hash},
            "playthrough": self.playthrough,
            "free_mode": bool(self.free_mode),
            "ticks": int(sim.t),
            "actions": self.actions,
            "expected": exp,
        }
        if self.setup:
            out["setup"] = self.setup
        if full:
            out["summary"] = True
        if self.fps:
            out["fps_check"] = True
        if self.restore_at is not None:
            out["restore_at"] = self.restore_at
            out["restore_state"] = self.restore_state
        return out
