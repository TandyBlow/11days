"""Generate fixed replay fixtures on the real SampleScene terrain map (real_map_r55.json).

Same case schema as synthetic fixtures, replayed in the Unity player by EconomyR3Verifier.
All actions are recorded at exact engine ticks; road anchors follow the even 2x2 lattice.
"""
import copy
import json
import os
import sys
from collections import deque

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

import gen_fixtures
import gen_place
from econlab import data as edata, versions, fountain_zone as fz
from econlab.engine import Sim
from econlab.maps import GameMap

DATA = gen_fixtures.DATA
ROAD_COST = gen_fixtures.ROAD_COST
REAL_MAP = os.path.join(HERE, "out", "real_map.json")
OUTDIR = os.path.join(HERE, "fixtures", "realmap")


def load_real_map():
    m = json.load(open(REAL_MAP, encoding="utf-8"))
    cells = []
    for code, n in m["rle"]:
        cells.extend([code] * n)
    gm = GameMap("unity_sample_scene", 0, m["w"], m["h"], cells, tuple(m["fountain"]))
    gm.terrain_hash = m["terrain_hash"]
    return gm


class RealCase:
    def __init__(self, name, desc, playthrough=1, fps=False):
        self.name = name
        self.desc = desc
        self.m = load_real_map()
        self.playthrough = playthrough
        self.fps = fps
        self.sim = Sim(self.m, DATA, playthrough=playthrough, init_fountain=True)
        self.sim.tick_log = []
        self.sim.snapshot_days = True
        self.actions = []
        self.restore_at = None
        self.restore_state = None
        self.setup = {}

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
        if not self.sim.move(uid, x, y):
            raise RuntimeError(f"{self.name}: move failed uid={uid} -> {x},{y} t={self.sim.t}")
        self.actions.append({"t": self.sim.t, "op": "move", "uid": int(uid), "x": int(x), "y": int(y)})

    def demolish(self, uid):
        if uid not in self.sim.by_uid:
            raise RuntimeError(f"{self.name}: demolish missing uid={uid}")
        self.sim.demolish(uid)
        self.actions.append({"t": self.sim.t, "op": "demolish", "uid": int(uid)})

    def set_crop(self, uid, crop):
        if not self.sim.set_crop(uid, crop):
            raise RuntimeError(f"{self.name}: set_crop failed uid={uid} crop={crop} t={self.sim.t}")
        self.actions.append({"t": self.sim.t, "op": "set_crop", "uid": int(uid), "crop": crop})

    def tick(self):
        self.sim._tick(None)

    def run(self, n):
        for _ in range(n):
            self.tick()

    def checkpoint(self):
        state = self.sim.export_state()
        self.restore_at = int(self.sim.t)
        self.restore_state = copy.deepcopy(state)
        import econlab.maps as emaps
        orig_make = emaps.make_map
        real = self.m
        emaps.make_map = lambda kind, seed: real if kind == "unity_sample_scene" else orig_make(kind, seed)
        try:
            restored = Sim.from_state(state, DATA)
        finally:
            emaps.make_map = orig_make
        restored.tick_log = self.sim.tick_log
        restored.snapshot_days = True
        self.sim = restored

    def to_dict(self):
        sim = self.sim
        exp = {"ticks": sim.tick_log, "daily": sim.daily}
        full = sim.t == int(DATA["rules"]["days"]) * int(DATA["rules"]["day_seconds"])
        if full:
            exp["summary"] = sim._finalize_game()
        out = {
            "schema": "economy-r3-realcase-1",
            "name": self.name,
            "desc": self.desc,
            "config": "r2_rec",
            "map": {"kind": self.m.kind, "seed": 0, "w": self.m.w, "h": self.m.h,
                    "rle": self.m.rle(), "fountain": list(self.m.fountain_pos),
                    "terrain_hash": self.m.terrain_hash},
            "playthrough": self.playthrough,
            "free_mode": False,
            "ticks": int(sim.t),
            "actions": self.actions,
            "expected": exp,
        }
        if full:
            out["summary"] = True
        if self.setup:
            out["setup"] = self.setup
        if self.fps:
            out["fps_check"] = True
        if self.restore_at is not None:
            out["restore_at"] = self.restore_at
            out["restore_state"] = self.restore_state
        return out


def anchor_ok(m, ax, ay):
    W, H = m.w, m.h
    fx, fy = m.fountain_pos
    fw = fh = 8
    if ax < 0 or ay < 0 or ax + 2 > W or ay + 2 > H:
        return False
    if not (ax + 2 <= fx or ax >= fx + fw or ay + 2 <= fy or ay >= fy + fh):
        return False
    if fz.hits_plaza(ax, ay, 2, 2):
        return False
    return all(m.cells[(ay + dy) * W + ax + dx] == 0 for dx in (0, 1) for dy in (0, 1))


ROWS = {6, 18, 34, 50, 66, 82, 94, 110}
COLS = {6, 22, 38, 54, 70, 86}


def find_base_anchor(m):
    W, H = m.w, m.h
    hits = []
    for ay in range(0, H - 1, 2):
        for ax in range(0, W - 1, 2):
            if not anchor_ok(m, ax, ay):
                continue
            if any(fz.is_adjacent_to_plaza(ax + dx, ay + dy) for dx in (0, 1) for dy in (0, 1)):
                hits.append((ax, ay))
    for ax, ay in hits:
        if ay in ROWS or ax in COLS:
            return (ax, ay)
    raise RuntimeError("no fountain-touching road anchor on street grid")


def build_planned(case):
    m = case.m
    W, H = m.w, m.h
    base = find_base_anchor(m)
    fx, fy = m.fountain_pos
    base_cells = {(base[0] + dx, base[1] + dy) for dx in (0, 1) for dy in (0, 1)}
    fcells = {(fx + dx, fy + dy) for dx in range(8) for dy in range(8)}
    assert not (base_cells & fcells)
    # anchor lattice component
    comp = {base}
    q = deque([base])
    while q:
        ax, ay = q.popleft()
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            nb = (ax + dx, ay + dy)
            if nb not in comp and anchor_ok(m, *nb):
                comp.add(nb)
                q.append(nb)
    # sparse street lines (16-cell spacing) inside the component
    cand = {a for a in comp if a[1] in ROWS or a[0] in COLS}
    planned = {base}
    q = deque([base])
    while q:
        ax, ay = q.popleft()
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            nb = (ax + dx, ay + dy)
            if nb in cand and nb not in planned:
                planned.add(nb)
                q.append(nb)
    # connect required anchors (e.g. shallow-house spur) to the planned network
    for req in [(28, 12)]:
        if req in comp and req not in planned:
            prev = {req: None}
            qq = deque([req])
            hit = None
            while qq and hit is None:
                cur = qq.popleft()
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
                    nb = (cur[0] + dx, cur[1] + dy)
                    if nb not in comp or nb in prev:
                        continue
                    prev[nb] = cur
                    if nb in planned:
                        hit = nb
                        break
                    qq.append(nb)
            if hit is not None:
                cur = hit
                while cur is not None:
                    planned.add(cur)
                    cur = prev[cur]
    case.planned = planned
    case.planned_cells = {(ax + dx, ay + dy) for ax, ay in planned for dx in (0, 1) for dy in (0, 1)}
    gen_fixtures.BASE = base
    gen_fixtures.BASE_CELLS = base_cells
    gen_place.BASE = base
    gen_place.BASE_CELLS = base_cells
    print(f"[realmap] base={base} component={len(comp)} planned={len(planned)} reserved_cells={len(case.planned_cells)}")
    return base


def run_real(name, desc, items, total_ticks, playthrough=1, fps=False, restore_at_day=None, restore_at_tick=None):
    case = RealCase(name, desc, playthrough=playthrough, fps=fps)
    build_planned(case)
    items = copy.deepcopy(items)
    state = {"done": [False] * len(items), "i": 0}
    if restore_at_day is not None or restore_at_tick is not None:
        stop = (restore_at_day - 1) * 120 if restore_at_day is not None else restore_at_tick
        gen_place.run_policy(case, items, stop, state=state)
        case.checkpoint()
    gen_place.run_policy(case, items, total_ticks, state=state)
    return case


def real_p1_items():
    # R8: cheaper economy reaches the D6 coast villa later on the real map; drop villa and its dependents.
    from gen_games import p1_items
    return [it for it in p1_items() if it["bid"] != "villa" and it.get("target") != "villa"]


def real_p2_items():
    from gen_games import p2_items
    items = [it for it in p2_items() if it.get("t", 0) < 480]
    items.append({"t": 0, "bid": "farm", "mode": "fountain", "road": False})
    items.append({"t": 960, "bid": "heart_of_sea", "mode": "near", "target": "harbor_hut", "max_dist": 18, "road": False})
    return items


def run_all32():
    from econlab.engine import rect_dist
    case = RealCase("real_all32", "real map: NG+ day-7 all 32 building types, 4 crops, true versions, move and crop switch", playthrough=2)
    build_planned(case)
    sim = case.sim
    sim.funds = 60000.0
    sim.stock = 200.0
    sim.day_stats["start_funds"] = sim.funds
    sim.day_stats["start_stock"] = sim.stock
    sim._min_entry = sim._calc_min_entry()
    case.setup = {"funds": 60000.0, "stock": 200.0}
    case.run(720)
    order = []
    for d in DATA["buildings"]:
        bid = d["id"]
        if bid in ("fountain", "road"):
            continue
        order.append(bid)
    farms = {"farm": ["wheat", "carrot", "tomato", "pumpkin"]}
    farm_uids = []
    lamp_uid = None
    built = []
    for bid in order:
        if bid == "farm":
            for crop in farms["farm"]:
                b = gen_place.place_best(case, bid, "fountain", {"crop": crop})
                if b in (None, "skip"):
                    raise RuntimeError("farm place failed")
                farm_uids.append(b.uid)
                built.append(bid)
            continue
        mode = "fountain"
        opts = {}
        if bid == "stilt_house":
            mode = "shallow"
        elif bid == "fishery":
            mode = "fishery"
            opts["road"] = False
        elif bid in ("harbor_hut", "villa", "coastal_restaurant"):
            mode = "coast"
        if bid in ("garden_cabin", "stall", "harbor_hut", "stone_house"):
            opts["is_true"] = True
        try:
            b = gen_place.place_best(case, bid, mode, dict(opts))
        except RuntimeError:
            b = gen_place.place_best(case, bid, mode, dict(opts, road=False))
        if b == "skip":
            raise RuntimeError(f"{bid} skipped")
        if b is None:
            raise RuntimeError(f"{bid} place returned None t={sim.t}")
        built.append(bid)
        if bid == "lamp":
            lamp_uid = b.uid
    # second lamp for move check
    b2 = gen_place.place_best(case, "lamp", "fountain", {"road": False})
    if b2 in (None, "skip"):
        raise RuntimeError("second lamp failed")
    case.run(60)
    case.set_crop(farm_uids[0], "pumpkin")
    case.set_crop(farm_uids[2], "wheat")
    # move the first lamp to another valid land cell
    mv = None
    for y in range(sim.h):
        for x in range(sim.w):
            if sim.by_uid[lamp_uid].x == x and sim.by_uid[lamp_uid].y == y:
                continue
            if sim.can_place("lamp", x, y, ignore_uid=lamp_uid):
                mv = (x, y)
                break
        if mv:
            break
    if mv is None:
        # fallback: swap with a freshly demolished spot
        pass
    else:
        case.move(lamp_uid, mv[0], mv[1])
    case.run(1080 - sim.t)
    return case


def main():
    from gen_games import p1_items
    os.makedirs(OUTDIR, exist_ok=True)
    cases = [
        run_real("real_p1_9day", "real SampleScene map: scripted 9-day P1", real_p1_items(), 1080, playthrough=1, fps=True),
        run_real("real_p2_9day", "real SampleScene map: scripted 9-day NG+ normal/true mix + heart_of_sea", real_p2_items(), 1080, playthrough=2, fps=True),
        run_real("real_save_restore", "real map: save/restore at day-4 start t=360", real_p1_items(), 1080, playthrough=1, restore_at_day=4),
        run_real("real_save_mid", "real map: save/restore mid-day-5 t=500", real_p1_items(), 1080, playthrough=1, restore_at_tick=500),
        run_all32(),
    ]
    for c in cases:
        d = c.to_dict()
        d["expected"]["summary"] = d["expected"].get("summary")
        p = os.path.join(OUTDIR, c.name + ".json")
        with open(p, "w", encoding="utf-8") as f:
            json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
        acts = d["actions"]
        tvals = sorted(set(a["t"] for a in acts))
        ids = {b["id"] for b in DATA["buildings"]}
        built = sorted({a["bid"] for a in acts if a["op"] == "place" and a["bid"] != "road"})
        daily = d["expected"]["daily"]
        print(f"{c.name}: actions={len(acts)} ticks={d['ticks']} action_t={tvals[:12]}{'...' if len(tvals)>12 else ''}")
        print(f"  built_types={len(built)}/32 missing={sorted(ids - set(built) - {'fountain'})}")
        print(f"  daily_last={daily[-1] if daily else None}")
        print(f"  final funds={d['expected']['ticks'][-1][1]} stock={d['expected']['ticks'][-1][2]} pop={d['expected']['ticks'][-1][3]}")


if __name__ == "__main__":
    main()
