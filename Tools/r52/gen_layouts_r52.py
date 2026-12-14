# -*- coding: utf-8 -*-
"""R52 town layout generator on the legal buildable grid (100x130, new grass polygon).
Outputs FreeBuildLayout JSON files (version 1) loadable by BuildManager.LoadLayoutPreset."""
import json
import math
import sys
from pathlib import Path
import numpy as np

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
AUD = ROOT / "_simshots/r52/audit"
OUT = ROOT / "_simshots/r52/layouts"
GW, GH, CS = 100, 130, 0.2
ORIGIN = (-4.10, -12.422)
C45 = 0.70710678

SIZES = {
    "Resident_01": 4, "Resident_02": 4, "Resident_03": 4, "Resident_04": 4, "Resident_05": 4, "Resident_06": 4,
    "Commercial_01": 4, "Commercial_02": 4, "Commercial_03": 4, "Commercial_04": 4, "Commercial_05": 4, "Commercial_06": 4,
    "FarmLand_01": 4, "Road_01": 2, "Decoration_01": 2, "Decoration_02": 8, "Decoration_03": 8, "Decoration_04": 4,
}

ZONES = {
    "Resident_01": [(-0.55, 0.05), (-0.32, -0.40)],
    "Resident_02": [(-0.45, 0.22), (-0.25, -0.25)],
    "Resident_03": [(-0.58, -0.15), (-0.40, 0.45)],
    "Resident_05": [(-0.15, -0.50), (-0.66, 0.30)],
    "Resident_06": [(-0.20, 0.25), (0.05, -0.45)],
    "Resident_04": [(0.05, 0.40)],
    "Commercial_01": [(0.15, -0.15), (0.35, -0.30)],
    "Commercial_02": [(0.05, 0.05), (0.20, -0.20)],
    "Commercial_03": [(0.40, 0.05), (0.30, -0.10)],
    "Commercial_04": [(0.70, -0.05)],
    "Commercial_05": [(0.50, -0.45)],
    "Commercial_06": [(0.30, 0.30), (0.45, 0.15)],
    "FarmLand_01": [(-0.50, 0.60), (-0.15, 0.70), (-0.60, 0.35), (0.20, 0.65)],
    "Decoration_02": [(0.05, -0.05)],
    "Decoration_03": [(0.45, 0.40), (0.50, 0.25)],
    "Decoration_04": [(0.15, -0.75), (-0.72, -0.35)],
    "Decoration_01": [(0.0, 0.0)],
}

POLY = np.array(json.load(open(AUD / "concept01_grass_polygon.json", encoding="utf-8"))["polygon_simplified_world"], dtype=np.float64)


def cell_world(x, y):
    lx = ORIGIN[0] + (x + 0.5) * CS
    ly = ORIGIN[1] + (y + 0.5) * CS
    return lx * C45 - ly * C45, (lx * C45 + ly * C45) * 0.5


def module_world(i, j):
    return cell_world(2 * i + 1, 2 * j + 1)


def point_in_poly(px, py, poly):
    inside = np.zeros(len(px), dtype=bool)
    n = len(poly)
    for k in range(n):
        x1, y1 = poly[k]
        x2, y2 = poly[(k + 1) % n]
        cond = ((y1 > py) != (y2 > py))
        xint = (x2 - x1) * (py - y1) / (y2 - y1 + 1e-12) + x1
        inside ^= cond & (px < xint)
    return inside


def build_masks():
    xs, ys, wx, wy = [], [], [], []
    for y in range(GH):
        for x in range(GW):
            px, py = cell_world(x, y)
            xs.append(x); ys.append(y); wx.append(px); wy.append(py)
    inside = point_in_poly(np.array(wx), np.array(wy), POLY).reshape(GH, GW)  # [y][x]
    MW, MH = GW // 2, GH // 2
    valid = np.zeros((MH, MW), dtype=bool)
    for j in range(MH):
        for i in range(MW):
            valid[j, i] = inside[2 * j:2 * j + 2, 2 * i:2 * i + 2].all()
    return inside, valid


CELL_B, VALID_M = build_masks()
BUILD_CELLS = int(CELL_B.sum())
BX = [(cell_world(x, y)) for y in range(GH) for x in range(GW) if CELL_B[y, x]]
BX = np.array(BX)
BB_CX = (BX[:, 0].min() + BX[:, 0].max()) / 2
BB_CY = (BX[:, 1].min() + BX[:, 1].max()) / 2
BB_HX = (BX[:, 0].max() - BX[:, 0].min()) / 2
BB_HY = (BX[:, 1].max() - BX[:, 1].min()) / 2


def norm_uv(world):
    return (world[0] - BB_CX) / BB_HX, (world[1] - BB_CY) / BB_HY


# ---------------------------------------------------------------- layout state
class Town:
    def __init__(self, seed=1):
        self.rng = np.random.RandomState(seed)
        self.occ = np.zeros((GH // 2, GW // 2), dtype=bool)
        self.road = np.zeros((GH // 2, GW // 2), dtype=bool)
        self.items = []  # (name, x, y, w, h)

    def can_block(self, i, j, mw, mh, need_free=True):
        if i < 0 or j < 0 or i + mw > GW // 2 or j + mh > GH // 2:
            return False
        if not VALID_M[j:j + mh, i:i + mw].all():
            return False
        if need_free and self.occ[j:j + mh, i:i + mw].any():
            return False
        return True

    def add(self, name, i, j):
        s = SIZES[name]
        m = s // 2
        self.occ[j:j + m, i:i + m] = True
        if name == "Road_01":
            self.road[j, i] = True
        self.items.append((name, 2 * i, 2 * j, s, s))
        return m

    def add_cell(self, name, x, y):
        s = SIZES[name]
        return self.add(name, x // 2, y // 2)

    def road_adjacent(self, i, j, mw, mh):
        for dj in range(-1, mh + 1):
            for di in range(-1, mw + 1):
                if 0 <= di < mw and 0 <= dj < mh:
                    continue
                ii, jj = i + di, j + dj
                if 0 <= ii < GW // 2 and 0 <= jj < GH // 2 and self.road[jj, ii]:
                    # only 4-neighbour (not diagonal)
                    if (di in (-1, mw) and 0 <= dj < mh) or (dj in (-1, mh) and 0 <= di < mw):
                        return True
        return False

    def coverage(self):
        return float(self.occ.sum()) * 4.0 / BUILD_CELLS

    def counts(self):
        d = {}
        for (n, x, y, w, h) in self.items:
            d[n] = d.get(n, 0) + 1
        return d

    def nonroad(self):
        return sum(1 for it in self.items if it[0] != "Road_01")


def road_lattice(town, rows, cols, window=None):
    MW, MH = GW // 2, GH // 2
    w = window or (0, 0, MW - 1, MH - 1)
    for j in rows:
        if not (w[1] <= j <= w[3]):
            continue
        for i in range(w[0], w[2] + 1):
            if town.can_block(i, j, 1, 1) and VALID_M[j, i]:
                town.add("Road_01", i, j)
    for i in cols:
        if not (w[0] <= i <= w[2]):
            continue
        for j in range(w[1], w[3] + 1):
            if town.can_block(i, j, 1, 1) and VALID_M[j, i]:
                town.add("Road_01", i, j)
    # keep largest connected component
    keep_largest_road_component(town)


def keep_largest_road_component(town):
    MW, MH = GW // 2, GH // 2
    road = town.road
    seen = np.zeros_like(road)
    comps = []
    for j in range(MH):
        for i in range(MW):
            if road[j, i] and not seen[j, i]:
                stack = [(i, j)]; seen[j, i] = True; comp = []
                while stack:
                    a, b = stack.pop(); comp.append((a, b))
                    for da, db in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        na, nb = a + da, b + db
                        if 0 <= na < MW and 0 <= nb < MH and road[nb, na] and not seen[nb, na]:
                            seen[nb, na] = True; stack.append((na, nb))
                comps.append(comp)
    if not comps:
        return
    comps.sort(key=len, reverse=True)
    drop = set()
    for c in comps[1:]:
        drop.update(c)
    if not drop:
        return
    # rebuild without dropped roads
    town.items = [it for it in town.items if not (it[0] == "Road_01" and (it[1] // 2, it[2] // 2) in drop)]
    for (a, b) in drop:
        road[b, a] = False
        town.occ[b, a] = False


def candidates_for(town, mw, mh, require_road=True):
    MW, MH = GW // 2, GH // 2
    out = []
    for j in range(0, MH - mh + 1):
        for i in range(0, MW - mw + 1):
            if not town.can_block(i, j, mw, mh):
                continue
            if require_road and not town.road_adjacent(i, j, mw, mh):
                continue
            out.append((i, j))
    return out


def affinity(name, i, j):
    w = module_world(i, j)
    u, v = norm_uv(w)
    zones = ZONES.get(name, [(0.0, 0.0)])
    best = 1e9
    for (zu, zv) in zones:
        best = min(best, (u - zu) ** 2 + (v - zv) ** 2)
    return math.exp(-best / (2 * 0.26 ** 2))


def place_building(town, name, noise=0.35, pick=None, require_road=True):
    m = SIZES[name] // 2
    cands = candidates_for(town, m, m, require_road)
    if not cands:
        return None
    if pick is not None:
        def key(c):
            return pick(c)
        best = min(cands, key=key)
        # require close to target if constrained
        town.add(name, best[0], best[1])
        return best
    scored = []
    for (i, j) in cands:
        s = affinity(name, i, j) + town.rng.uniform(0, noise)
        scored.append((s, i, j))
    scored.sort(reverse=True)
    s, i, j = scored[0]
    town.add(name, i, j)
    return (i, j)


def place_near(town, name, target_world, max_dist=100.0, require_road=True):
    m = SIZES[name] // 2
    cands = candidates_for(town, m, m, require_road)
    if not cands:
        return None
    def d(c):
        w = module_world(c[0] + m / 2 - 0.5, c[1] + m / 2 - 0.5)
        return (w[0] - target_world[0]) ** 2 + (w[1] - target_world[1]) ** 2
    cands2 = [c for c in cands if d(c) <= max_dist ** 2] or cands
    best = min(cands2, key=d)
    town.add(name, best[0], best[1])
    return best


def place_deco01(town, count, near_world=None, spread=8.0):
    placed = 0
    tries = 0
    MW, MH = GW // 2, GH // 2
    while placed < count and tries < 4000:
        tries += 1
        i = town.rng.randint(0, MW)
        j = town.rng.randint(0, MH)
        if not town.can_block(i, j, 1, 1):
            continue
        if not town.road_adjacent(i, j, 1, 1):
            # allow next to buildings
            near_b = False
            for dj in (-1, 0, 1):
                for di in (-1, 0, 1):
                    ii, jj = i + di, j + dj
                    if 0 <= ii < MW and 0 <= jj < MH and town.occ[jj, ii] and not town.road[jj, ii]:
                        near_b = True
            if not near_b:
                continue
        if near_world is not None:
            w = module_world(i, j)
            if (w[0] - near_world[0]) ** 2 + (w[1] - near_world[1]) ** 2 > spread ** 2:
                continue
        town.add("Decoration_01", i, j)
        placed += 1
    return placed


def world_of_uv(u, v):
    return BB_CX + u * BB_HX, BB_CY + v * BB_HY


# ---------------------------------------------------------------- layout specs
def lattice_rows_cols(valid_rows, spacing, offset=0):
    return [r for r in valid_rows if (r - offset) % spacing == 0]


def make_layout(name, seed, rows, cols, window, quotas, specials=None, order=None, deco01=10, road_extra=None, max_place_tries=1):
    """specials: list of (building, target_world_or_None, max_dist). order: list of (building, count)."""
    town = Town(seed)
    road_lattice(town, rows, cols, window)
    if road_extra:
        for (seg_kind, a, b) in road_extra:
            # seg_kind 'x' -> row a from col b0..b1 (b=(b0,b1)); 'y' -> col a from row b0..b1
            if seg_kind == "x":
                for i in range(b[0], b[1] + 1):
                    if window[0] <= i <= window[2] and window[1] <= a <= window[3] and town.can_block(i, a, 1, 1) and VALID_M[a, i]:
                        town.add("Road_01", i, a)
            else:
                for j in range(b[0], b[1] + 1):
                    if window[0] <= a <= window[2] and window[1] <= j <= window[3] and town.can_block(a, j, 1, 1) and VALID_M[j, a]:
                        town.add("Road_01", a, j)
        keep_largest_road_component(town)
    sp_counts = {}
    for (b, target, md) in (specials or []):
        ok = place_building(town, b, noise=0.2) if target is None else place_near(town, b, target, md)
        if ok is not None:
            sp_counts[b] = sp_counts.get(b, 0) + 1
    for (b, cnt) in (order or []):
        if b == "Decoration_01":
            continue
        for _ in range(max(0, cnt - sp_counts.get(b, 0))):
            place_building(town, b, noise=0.45)
    if deco01:
        place_deco01(town, deco01)
    return town


def valid_bounds():
    ys, xs = np.where(VALID_M)
    return int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())


def quotas_order(spec):
    """spec: dict building->count, ordered with rare/important first."""
    priority = ["Decoration_02", "Decoration_03", "Resident_04", "Commercial_06", "Commercial_05", "Commercial_04",
                "Resident_01", "Resident_02", "Resident_03", "Resident_05", "Resident_06",
                "Commercial_02", "Commercial_03", "Commercial_01", "FarmLand_01", "Decoration_04", "Decoration_01"]
    return [(k, spec[k]) for k in priority if spec.get(k, 0) > 0]


def build_town_json(town):
    bs = []
    for (name, x, y, w, h) in town.items:
        st = {"buildingName": name, "gridX": x, "gridY": y, "currentState": 3, "timer": 10.0,
              "stockCounter": 0, "cropType": 1, "constructionStage": -1, "rotation": 0}
        if name.startswith("Commercial"):
            st["stockCounter"] = 40
        if name == "FarmLand_01":
            st["cropType"] = 2
            st["currentState"] = 2 if (x + y) % 2 == 0 else 3
        bs.append(st)
    return {"version": 1, "buildings": bs}


def verify(town):
    seen = np.zeros((GH, GW), dtype=bool)
    for (name, x, y, w, h) in town.items:
        for yy in range(y, y + h):
            for xx in range(x, x + w):
                assert 0 <= xx < GW and 0 <= yy < GH, f"oob {name} {x},{y}"
                assert CELL_B[yy, xx], f"not buildable {name} at {x},{y} cell {xx},{yy}"
                assert not seen[yy, xx], f"overlap {name} at {x},{y} cell {xx},{yy}"
                seen[yy, xx] = True
    return True


def write_layout(name, town, meta):
    verify(town)
    OUT.mkdir(parents=True, exist_ok=True)
    d = build_town_json(town)
    p = OUT / f"{name}.json"
    p.write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
    c = town.counts()
    info = {"name": name, "seed": meta.get("seed"), "nonroad": town.nonroad(), "roads": c.get("Road_01", 0),
            "coverage": round(town.coverage(), 3), "counts": c, **{k: v for k, v in meta.items() if k != "seed"}}
    print(f"{name}: nonroad={info['nonroad']} roads={info['roads']} cov={info['coverage']:.2f} {c}", flush=True)
    return info


def main():
    x0, y0, x1, y1 = valid_bounds()
    print("build cells", BUILD_CELLS, "valid modules", int(VALID_M.sum()), "module bounds x", x0, x1, "y", y0, y1)
    print("world bbox", round(BX[:, 0].min(), 2), round(BX[:, 0].max(), 2), round(BX[:, 1].min(), 2), round(BX[:, 1].max(), 2))
    OUT.mkdir(parents=True, exist_ok=True)
    summary = []

    # reference town: lattice streets, curated zone placement
    rows = [r for r in range(y0 + 2, y1 - 1) if (r - (y0 + 2)) % 6 == 0]
    cols = [c for c in range(x0 + 2, x1 - 1) if (c - (x0 + 2)) % 6 == 0]
    ref_quotas = {
        "Resident_01": 5, "Resident_02": 5, "Resident_03": 4, "Resident_04": 1, "Resident_05": 3, "Resident_06": 2,
        "Commercial_01": 2, "Commercial_02": 2, "Commercial_03": 2, "Commercial_04": 1, "Commercial_05": 1, "Commercial_06": 2,
        "FarmLand_01": 4, "Decoration_02": 1, "Decoration_03": 1, "Decoration_04": 1,
    }
    specials = [
        ("Decoration_02", world_of_uv(0.05, -0.05), 4.0),
        ("Resident_04", world_of_uv(0.05, 0.40), 4.0),
        ("Decoration_03", world_of_uv(0.45, 0.40), 4.0),
        ("Commercial_06", world_of_uv(0.30, 0.28), 4.0),
        ("Commercial_05", world_of_uv(0.50, -0.45), 5.0),
        ("Commercial_04", world_of_uv(0.70, -0.05), 5.0),
        ("Decoration_04", world_of_uv(0.15, -0.75), 5.0),
    ]
    town = make_layout("ref_town", 5201, rows, cols, (x0, y0, x1, y1), ref_quotas,
                       specials=specials, order=quotas_order(ref_quotas), deco01=14)
    summary.append(write_layout("ref_town", town, {"seed": 5201, "target": 52}))

    # tiers using a window around the plaza
    plaza_uv = (0.05, -0.05)
    pw = world_of_uv(*plaza_uv)
    # module coords of plaza center
    # inverse: search nearest module
    best = None
    for j in range(y0, y1 + 1):
        for i in range(x0, x1 + 1):
            if VALID_M[j, i]:
                w = module_world(i, j)
                d = (w[0] - pw[0]) ** 2 + (w[1] - pw[1]) ** 2
                if best is None or d < best[0]:
                    best = (d, i, j)
    _, pi, pj = best
    print("plaza module", pi, pj)

    def tier(name, seed, half_w, spacing, quotas, deco01, specials_sel=None):
        wx0, wy0, wx1, wy1 = max(x0, pi - half_w), max(y0, pj - half_w), min(x1, pi + half_w), min(y1, pj + half_w)
        rws = [r for r in range(wy0, wy1 + 1) if (r - wy0) % spacing == 0]
        cls = [c for c in range(wx0, wx1 + 1) if (c - wx0) % spacing == 0]
        sp = [s for s in (specials_sel if specials_sel is not None else specials[:1] + specials[1:3])]
        t = make_layout(name, seed, rws, cls, (wx0, wy0, wx1, wy1), quotas, specials=sp,
                        order=quotas_order(quotas), deco01=deco01)
        return write_layout(name, t, {"seed": seed, "target": sum(v for k, v in quotas.items() if k != "Decoration_01") + deco01})

    summary.append(tier("initial_10", 5101, 8, 5, {
        "Resident_01": 2, "Resident_02": 1, "Resident_03": 1, "Commercial_01": 1, "Commercial_02": 1,
        "FarmLand_01": 1, "Decoration_02": 1}, 2,
        specials_sel=[("Decoration_02", world_of_uv(*plaza_uv), 4.5)]))
    summary.append(tier("mid_25", 5102, 13, 6, {
        "Resident_01": 4, "Resident_02": 3, "Resident_03": 3, "Resident_05": 1,
        "Commercial_01": 1, "Commercial_02": 2, "Commercial_03": 1, "Commercial_04": 1,
        "FarmLand_01": 2, "Decoration_02": 1}, 6,
        specials_sel=[("Decoration_02", world_of_uv(*plaza_uv), 4.5), ("Resident_04", world_of_uv(0.05, 0.40), 5.0)]))
    mature = dict(ref_quotas)
    summary.append(write_layout("mature_52", town, {"seed": 5201, "target": 52, "alias_of": "ref_town"}))

    dense_q = {
        "Resident_01": 8, "Resident_02": 8, "Resident_03": 6, "Resident_04": 1, "Resident_05": 4, "Resident_06": 4,
        "Commercial_01": 5, "Commercial_02": 4, "Commercial_03": 4, "Commercial_04": 2, "Commercial_05": 2, "Commercial_06": 3,
        "FarmLand_01": 7, "Decoration_02": 1, "Decoration_03": 1, "Decoration_04": 1,
    }
    dense = make_layout("dense_80", 5301, rows, cols, (x0, y0, x1, y1), dense_q,
                        specials=specials, order=quotas_order(dense_q), deco01=14)
    summary.append(write_layout("dense_80", dense, {"seed": 5301, "target": 80}))

    # 20 random legal layouts
    kinds_res = ["Resident_01", "Resident_02", "Resident_03", "Resident_05", "Resident_06"]
    kinds_com = ["Commercial_01", "Commercial_02", "Commercial_03", "Commercial_04", "Commercial_05", "Commercial_06"]
    for idx in range(1, 21):
        seed = 6000 + idx
        rng = np.random.RandomState(seed)
        spacing = int(rng.choice([5, 5, 6, 6, 7]))
        ox = int(rng.randint(0, spacing)); oy = int(rng.randint(0, spacing))
        rws = [r for r in range(y0, y1 + 1) if (r - y0 - oy) % spacing == 0]
        cls = [c for c in range(x0, x1 + 1) if (c - x0 - ox) % spacing == 0]
        # randomly drop some streets (keep at least 2 each) for variety
        keep_r = [r for k, r in enumerate(rws) if k == 0 or k == len(rws) - 1 or rng.rand() > 0.12]
        keep_c = [c for k, c in enumerate(cls) if k == 0 or k == len(cls) - 1 or rng.rand() > 0.12]
        target = int(rng.randint(50, 78))
        n_res = int(target * rng.uniform(0.48, 0.58))
        n_com = int(target * rng.uniform(0.24, 0.32))
        n_farm = int(rng.randint(2, 6))
        n_special_deco = 2 if rng.rand() < 0.6 else 3
        n_deco01 = int(rng.randint(8, 16))
        q = {}
        # distribute
        pl = list(rng.permutation(kinds_res)); cl = list(rng.permutation(kinds_com))
        left = n_res; k = 0
        while left > 0 and k < 400:
            nm = pl[k % len(pl)]
            lim = 6 if nm in ("Resident_05", "Resident_06") else 9
            if q.get(nm, 0) < lim:
                q[nm] = q.get(nm, 0) + 1; left -= 1
            k += 1
        com_cap = {"Commercial_04": 2, "Commercial_05": 2, "Commercial_06": 2}
        left = n_com; k = 0
        while left > 0 and k < 400:
            nm = cl[k % len(cl)]
            if q.get(nm, 0) < com_cap.get(nm, 5):
                q[nm] = q.get(nm, 0) + 1; left -= 1
            k += 1
        q["FarmLand_01"] = n_farm
        deco_pool = ["Decoration_02", "Decoration_03", "Decoration_04"]
        rng.shuffle(deco_pool)
        for k in range(n_special_deco):
            nm = deco_pool[k % 3]
            if q.get(nm, 0) == 0:
                q[nm] = 1
        sp = []
        if q.get("Decoration_02"):
            ju = float(rng.uniform(-0.15, 0.15)); jv = float(rng.uniform(-0.15, 0.1))
            sp.append(("Decoration_02", world_of_uv(0.05 + ju, -0.05 + jv), 6.0))
        if q.get("Resident_04") and rng.rand() < 0.5:
            sp.append(("Resident_04", world_of_uv(float(rng.uniform(-0.1, 0.2)), 0.4), 6.0))
        if q.get("Decoration_03"):
            sp.append(("Decoration_03", world_of_uv(float(rng.uniform(0.2, 0.55)), float(rng.uniform(0.15, 0.45))), 7.0))
        if q.get("Decoration_04"):
            sp.append(("Decoration_04", world_of_uv(float(rng.uniform(-0.3, 0.4)), float(rng.uniform(-0.85, -0.5))), 8.0))
        t = make_layout(f"random_{idx:02d}", seed, keep_r, keep_c, (x0, y0, x1, y1), q,
                        specials=sp, order=quotas_order(q), deco01=n_deco01)
        summary.append(write_layout(f"random_{idx:02d}", t, {"seed": seed, "target": target, "spacing": spacing}))

    (OUT / "summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")
    (OUT / "index.txt").write_text("\n".join(s["name"] for s in summary) + "\n", encoding="utf-8")
    print("total layouts", len(summary))


if __name__ == "__main__":
    main()
