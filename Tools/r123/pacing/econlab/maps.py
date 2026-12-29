"""三类独立合成地图：紧凑、狭长海岸、道路绕行。格码 0=陆地 1=浅滩 2=海/水 3=障碍。"""
import hashlib
import math
import random
from collections import deque

LAND, SHALLOW, SEA, ROCK = 0, 1, 2, 3

MAP_KINDS = ("compact", "narrow_coast", "road_detour")
MAP_LABELS = {"compact": "紧凑", "narrow_coast": "狭长海岸", "road_detour": "道路绕行"}

# 喷泉左下角固定锚点（8x8）
FOUNTAIN_POS = {"compact": (22, 30), "narrow_coast": (10, 52), "road_detour": (14, 38)}


class GameMap:
    def __init__(self, kind, seed, w, h, cells, fountain_pos):
        self.kind = kind
        self.seed = seed
        self.w = w
        self.h = h
        self.cells = cells  # flat list length w*h, index y*w+x
        self.fountain_pos = fountain_pos
        self.terrain_hash = hashlib.sha1(bytes(cells)).hexdigest()[:12]
        self.water_dist = self._calc_water_dist()

    def _calc_water_dist(self):
        w, h, cells = self.w, self.h, self.cells
        INF = 255
        dist = bytearray([INF]) * (w * h)
        dq = deque()
        for i, c in enumerate(cells):
            if c == SEA or c == SHALLOW:
                dist[i] = 0
                dq.append(i)
        while dq:
            i = dq.popleft()
            d = dist[i] + 1
            if d >= INF:
                continue
            x = i % w
            y = i // w
            if x > 0 and dist[i - 1] > d:
                dist[i - 1] = d
                dq.append(i - 1)
            if x + 1 < w and dist[i + 1] > d:
                dist[i + 1] = d
                dq.append(i + 1)
            if y > 0 and dist[i - w] > d:
                dist[i - w] = d
                dq.append(i - w)
            if y + 1 < h and dist[i + w] > d:
                dist[i + w] = d
                dq.append(i + w)
        return dist

    def coast_dist(self, x, y, bw, bh):
        w = self.w
        d = 255
        for yy in range(y, y + bh):
            base = yy * w
            for xx in range(x, x + bw):
                v = self.water_dist[base + xx]
                if v < d:
                    d = v
                    if d == 0:
                        return 0
        return d

    def rle(self):
        out = []
        for c in self.cells:
            if out and out[-1][0] == c:
                out[-1][1] += 1
            else:
                out.append([c, 1])
        return out


def _fill(cells, w, x, y, bw, bh, code):
    for yy in range(y, y + bh):
        base = yy * w
        for xx in range(x, x + bw):
            cells[base + xx] = code


def _stamp_rock(cells, w, h, x, y, bw, bh):
    for yy in range(max(0, y), min(h, y + bh)):
        base = yy * w
        for xx in range(max(0, x), min(w, x + bw)):
            cells[base + xx] = ROCK


def _reserved(x, y, bw, bh, rect):
    rx, ry, rw, rh = rect
    return not (x + bw <= rx or x >= rx + rw or y + bh <= ry or y >= ry + rh)


def _gen_compact(seed):
    rng = random.Random(f"compact:{seed}")
    w = h = 72
    cells = [LAND] * (w * h)
    phase = rng.uniform(0, 2 * math.pi)
    amp = rng.uniform(2.0, 3.6)
    wave = rng.uniform(13.0, 19.0)
    base_shore = 61.0
    shallow_w = rng.randint(2, 4)
    for y in range(h):
        sx = int(base_shore + amp * math.sin(2 * math.pi * y / wave + phase))
        sx = max(54, min(66, sx))
        for x in range(sx - shallow_w, sx):
            cells[y * w + x] = SHALLOW
        for x in range(sx, w):
            cells[y * w + x] = SEA
    fx, fy = FOUNTAIN_POS["compact"]
    reserve = (fx - 6, fy - 6, 30, 26)
    n_rocks = rng.randint(2, 4)
    for _ in range(n_rocks):
        bw = rng.randint(2, 4)
        bh = rng.randint(2, 4)
        for _try in range(30):
            x = rng.randint(2, 50)
            y = rng.randint(3, h - 6)
            if _reserved(x, y, bw, bh, reserve):
                continue
            if _reserved(x, y, bw, bh, (fx, fy, 8, 8)):
                continue
            _stamp_rock(cells, w, h, x, y, bw, bh)
            break
    return w, h, cells


def _gen_narrow_coast(seed):
    rng = random.Random(f"narrow_coast:{seed}")
    w, h = 38, 116
    cells = [LAND] * (w * h)
    phase = rng.uniform(0, 2 * math.pi)
    amp = rng.uniform(1.6, 2.8)
    wave = rng.uniform(16.0, 26.0)
    base_shore = 28.0
    shallow_w = rng.randint(2, 4)
    for y in range(h):
        sx = int(base_shore + amp * math.sin(2 * math.pi * y / wave + phase))
        sx = max(24, min(32, sx))
        for x in range(sx - shallow_w, sx):
            cells[y * w + x] = SHALLOW
        for x in range(sx, w):
            cells[y * w + x] = SEA
    fx, fy = FOUNTAIN_POS["narrow_coast"]
    reserve = (fx - 4, fy - 6, 24, 22)
    n_rocks = rng.randint(2, 3)
    for _ in range(n_rocks):
        bw = rng.randint(2, 3)
        bh = rng.randint(2, 3)
        for _try in range(30):
            x = rng.randint(2, 18)
            y = rng.randint(4, h - 8)
            if _reserved(x, y, bw, bh, reserve):
                continue
            _stamp_rock(cells, w, h, x, y, bw, bh)
            break
    return w, h, cells


def _gen_road_detour(seed):
    rng = random.Random(f"road_detour:{seed}")
    w = h = 84
    cells = [LAND] * (w * h)
    # 东侧海岸
    phase = rng.uniform(0, 2 * math.pi)
    amp = rng.uniform(2.0, 3.4)
    wave = rng.uniform(14.0, 20.0)
    shallow_w = rng.randint(2, 4)
    for y in range(h):
        sx = int(78 + amp * math.sin(2 * math.pi * y / wave + phase))
        sx = max(74, min(82, sx))
        for x in range(sx - shallow_w, sx):
            cells[y * w + x] = SHALLOW
        for x in range(sx, w):
            cells[y * w + x] = SEA
    # 南北向河道，留 1-2 处陆桥
    cx0 = rng.uniform(44.0, 50.0)
    rphase = rng.uniform(0, 2 * math.pi)
    ramp = rng.uniform(2.0, 4.0)
    bridges = []
    n_bridge = rng.randint(1, 2)
    for _ in range(n_bridge):
        for _try in range(40):
            by = rng.randint(10, h - 22)
            bw = rng.randint(7, 10)
            if all(abs(by - b[0]) > 26 for b in bridges):
                bridges.append((by, bw))
                break
    for y in range(h):
        cx = cx0 + ramp * math.sin(2 * math.pi * y / 40.0 + rphase)
        width = rng.choice((6, 7, 8))
        x0 = int(cx - width / 2)
        if any(by <= y < by + bw for by, bw in bridges):
            continue
        for x in range(max(0, x0), min(w, x0 + width)):
            cells[y * w + x] = SEA
        if x0 - 1 >= 0:
            cells[y * w + x0 - 1] = SHALLOW
        if x0 + width < w:
            cells[y * w + x0 + width] = SHALLOW
    fx, fy = FOUNTAIN_POS["road_detour"]
    reserve = (fx - 4, fy - 6, 22, 24)
    for _ in range(rng.randint(2, 4)):
        bw = rng.randint(2, 4)
        bh = rng.randint(2, 4)
        for _try in range(30):
            x = rng.randint(2, 34)
            y = rng.randint(4, h - 8)
            if _reserved(x, y, bw, bh, reserve):
                continue
            _stamp_rock(cells, w, h, x, y, bw, bh)
            break
    return w, h, cells


_GEN = {"compact": _gen_compact, "narrow_coast": _gen_narrow_coast, "road_detour": _gen_road_detour}


def make_map(kind, seed):
    w, h, cells = _GEN[kind](seed)
    return GameMap(kind, seed, w, h, cells, FOUNTAIN_POS[kind])


def load_real_map(path):
    """Load real_map_r55.json (RLE) as GameMap."""
    import io
    import json
    d = json.load(io.open(path, encoding="utf-8"))
    w, h = int(d["w"]), int(d["h"])
    cells = []
    for code, n in d["rle"]:
        cells.extend([int(code)] * int(n))
    if len(cells) != w * h:
        raise ValueError("real map rle length mismatch")
    m = GameMap(d.get("kind", "real"), int(d.get("seed", 0)), w, h, cells,
                (int(d["fountain"][0]), int(d["fountain"][1])))
    if d.get("terrain_hash"):
        m.terrain_hash = d["terrain_hash"]
    return m


def describe_seeds(seeds):
    rows = []
    for kind in MAP_KINDS:
        for s in seeds:
            m = make_map(kind, s)
            rows.append({"map": kind, "map_label": MAP_LABELS[kind], "seed": s,
                         "w": m.w, "h": m.h, "terrain_hash": m.terrain_hash})
    return rows
