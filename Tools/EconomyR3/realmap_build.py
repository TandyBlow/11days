"""Build the EconomyR3 terrain map from the real SampleScene grid, buildable polygon and island mask.

Output is an ER3Map JSON (rle cells, fountain position, terrain_hash) consumed by both the Unity
runtime and the Python parity replay. Classification:
  LAND    = cell center inside the scene BuildableArea polygon
  ROCK    = non-buildable cell whose island-mask alpha > 128 (cliffs / beach / painted land)
  SHALLOW = water cell whose 4-neighbour BFS distance to non-water is <= SHALLOW_BAND
  SEA     = remaining water cells
"""
import hashlib
import json
import math
import os
import re
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
SCENE = os.path.join(ROOT, "Assets", "Scenes", "SampleScene.unity")
MASK = os.path.join(ROOT, "Assets", "Resources", "IslandR52", "island_r52_mask.png")
OUT_LOCAL = os.path.join(HERE, "out", "real_map.json")
OUT_RES = os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "real_map_r55.json")

W, H, CELL = 100, 130, 0.2
GRID_ORIGIN = (-4.10, -12.422)
# island_draw_1 position + island_r52_plate.png (5476x4740 @ 200 px/unit)
PLATE_CENTER = (2.92, 0.69)
PLATE_W, PLATE_H = 5476 / 200.0, 4740 / 200.0
X0, X1 = PLATE_CENTER[0] - PLATE_W / 2, PLATE_CENTER[0] + PLATE_W / 2
Y0, Y1 = PLATE_CENTER[1] - PLATE_H / 2, PLATE_CENTER[1] + PLATE_H / 2
FOUNTAIN = (27, 52)
SHALLOW_BAND = 4


def load_polygon():
    s = open(SCENE, encoding="utf-8", errors="ignore").read().replace("\r\n", "\n")
    part = [x for x in s.split("--- !u!") if x.startswith("114 &529922247")][0]
    return [(float(a), float(b)) for a, b in re.findall(r"- \{x: ([^,]+), y: ([^,]+), z: [^}]+\}", part)]


def inside(poly, px, py):
    c = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if ((yi > py) != (yj > py)) and px < (xj - xi) * (py - yi) / (yj - yi) + xi:
            c = not c
        j = i
    return c


def cell_center(cx, cy):
    lx = (cx + 0.5) * CELL + GRID_ORIGIN[0]
    ly = (cy + 0.5) * CELL + GRID_ORIGIN[1]
    k = math.sqrt(0.5)
    # Scene chain: BuildManager Rz45, parent scale (1, 0.5, 1) applied after rotation.
    return (lx - ly) * k, 0.5 * (lx + ly) * k


def build():
    poly = load_polygon()
    mask = Image.open(MASK)
    mw, mh = mask.size
    alpha = mask.split()[3].load()

    def alpha_at(wx, wy):
        u = (wx - X0) / (X1 - X0)
        v = (wy - Y0) / (Y1 - Y0)
        if not (0 <= u < 1 and 0 <= v < 1):
            return 0
        # Matches Texture2D.GetPixels32 bottom-up rows + ER3RealMap.AlphaAtWorld.
        return alpha[int(u * (mw - 1)), (mh - 1) - int(v * (mh - 1))]

    # 0 LAND, 1 SHALLOW, 2 SEA, 3 ROCK
    cells = [2] * (W * H)
    for cy in range(H):
        for cx in range(W):
            wx, wy = cell_center(cx, cy)
            i = cy * W + cx
            if inside(poly, wx, wy):
                cells[i] = 0
            elif alpha_at(wx, wy) > 128:
                cells[i] = 3
    # shallow band: BFS from all non-water cells
    from collections import deque
    dist = [-1] * (W * H)
    dq = deque()
    for i, c in enumerate(cells):
        if c != 2:
            dist[i] = 0
            dq.append(i)
    while dq:
        i = dq.popleft()
        if dist[i] >= SHALLOW_BAND:
            continue
        x, y = i % W, i // W
        for j in ((i - 1 if x > 0 else -1), (i + 1 if x + 1 < W else -1),
                  (i - W if y > 0 else -1), (i + W if y + 1 < H else -1)):
            if j >= 0 and dist[j] < 0:
                dist[j] = dist[i] + 1
                dq.append(j)
    for i, c in enumerate(cells):
        if c == 2 and dist[i] >= 0 and dist[i] <= SHALLOW_BAND:
            cells[i] = 1
    rle = []
    for c in cells:
        if rle and rle[-1][0] == c:
            rle[-1][1] += 1
        else:
            rle.append([c, 1])
    th = hashlib.sha1(bytes(cells)).hexdigest()[:12]
    return {
        "kind": "unity_sample_scene",
        "seed": 0,
        "w": W, "h": H,
        "rle": rle,
        "fountain": [FOUNTAIN[0], FOUNTAIN[1]],
        "terrain_hash": th,
        "meta": {
            "source_scene": "Assets/Scenes/SampleScene.unity",
            "source_mask": "Assets/Resources/IslandR52/island_r52_mask.png",
            "plate_rect": [X0, X1, Y0, Y1],
            "shallow_band": SHALLOW_BAND,
            "counts": {str(k): sum(1 for c in cells if c == k) for k in range(4)},
        },
    }


def main():
    m = build()
    os.makedirs(os.path.dirname(OUT_LOCAL), exist_ok=True)
    for path in (OUT_LOCAL, OUT_RES):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(m, f, ensure_ascii=False, separators=(",", ":"))
    print("terrain_hash", m["terrain_hash"], "counts", m["meta"]["counts"])
    # feasibility: every building placeable on the real map (no road / adjacency requirement)
    sys.path.insert(0, HERE)
    from econlab import data as edata, versions
    from econlab.engine import Sim
    from econlab.maps import GameMap
    import tempfile
    write_map = GameMap.__new__(GameMap)
    write_map.kind = m["kind"]; write_map.seed = 0; write_map.w = W; write_map.h = H
    write_map.cells = [c for c in [0] * 0]
    cells = bytearray()
    for code, n in m["rle"]:
        cells.extend([code] * n)
    write_map.cells = list(cells)
    write_map.fountain_pos = FOUNTAIN
    write_map.terrain_hash = m["terrain_hash"]
    write_map.water_dist = write_map._calc_water_dist()
    data = edata.make_data(versions.get_overrides("r2_rec"))
    sim = Sim(write_map, data, playthrough=2)
    sim.free_mode = True
    missing = []
    examples = {}
    for b in data["buildings"]:
        bid = b["id"]
        if bid == "fountain":
            continue
        found = None
        for y in range(H):
            for x in range(W):
                if sim.can_place(bid, x, y):
                    found = (x, y)
                    break
            if found:
                break
        if found is None:
            missing.append(bid)
        else:
            examples[bid] = found
    print("placeable", len(examples), "missing", missing)
    for bid in ("stilt_house", "fishery", "villa", "harbor_hut", "heart_of_sea", "coastal_restaurant", "road"):
        print(" ", bid, examples.get(bid))
    # fountain footprint cells
    fx, fy = FOUNTAIN
    fcells = {cells[yy * W + xx] for yy in range(fy, fy + 8) for xx in range(fx, fx + 8)}
    print("fountain footprint cell codes", fcells)
    print("fountain can_place", sim.can_place("fountain", fx, fy))


if __name__ == "__main__":
    main()
