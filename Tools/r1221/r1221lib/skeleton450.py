# -*- coding: utf-8 -*-
"""Generate deterministic 450-block road skeleton from the existing 300-block skeleton (B1 experiment only)."""
import heapq
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
R1221 = os.path.dirname(HERE)
TOOLS = os.path.dirname(R1221)
ROOT = os.path.dirname(TOOLS)
for _p in (os.path.join(TOOLS, "r120"), os.path.join(TOOLS, "r8"), os.path.join(TOOLS, "EconomyR3")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from r120lib import baseline  # noqa: E402

BASE_PATH = os.path.join(TOOLS, "r120", "config", "road_skeleton.json")
OUT_PATH = os.path.join(R1221, "config", "road_skeleton_450.json")
TARGET_BLOCKS = 450


def load_base():
    with open(BASE_PATH, encoding="utf-8") as f:
        data = json.load(f)
    return [(int(b["x"]), int(b["y"])) for b in data["blocks"]], [int(b["parent"]) for b in data["blocks"]]


def _valid_block(blocks_cells, x, y):
    return not any((x + dx, y + dy) in blocks_cells for dx in (0, 1) for dy in (0, 1))


def generate(target=TARGET_BLOCKS):
    base_blocks, base_parents = load_base()
    m = baseline.load_map()
    W, H, cells = m.w, m.h, m.cells
    plaza = set(baseline.PLAZA_CELLS)
    occupied = set()
    for rx, ry in base_blocks:
        for dx in (0, 1):
            for dy in (0, 1):
                occupied.add((rx + dx, ry + dy))

    def valid(x, y):
        if x < 0 or y < 0 or x + 2 > W or y + 2 > H:
            return False
        for yy in range(y, y + 2):
            base = yy * W
            for xx in range(x, x + 2):
                if cells[base + xx] != 0 or (xx, yy) in plaza or (xx, yy) in occupied:
                    return False
        return True

    blocks = list(base_blocks)
    parents = list(base_parents)
    heap = []

    def push_neighbors(idx):
        bx, by = blocks[idx]
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            nx, ny = bx + dx, by + dy
            if valid(nx, ny):
                # Distance to fountain rect keeps the extra blocks close to the existing town.
                gx = max(0, max(nx, 27) - min(nx + 2, 35))
                gy = max(0, max(ny, 52) - min(ny + 2, 60))
                heapq.heappush(heap, (math.hypot(gx, gy), nx, ny, idx))

    for i in range(len(blocks)):
        push_neighbors(i)
    while len(blocks) < target and heap:
        _d, x, y, parent = heapq.heappop(heap)
        if not valid(x, y):
            continue
        for yy in range(y, y + 2):
            for xx in range(x, x + 2):
                occupied.add((xx, yy))
        idx = len(blocks)
        blocks.append((x, y))
        parents.append(parent)
        push_neighbors(idx)
    if len(blocks) < target:
        raise RuntimeError("only generated %d/%d blocks" % (len(blocks), target))
    for i, p in enumerate(parents):
        if i > 0 and (p < 0 or p >= i):
            raise RuntimeError("bad parent at block %d: %s" % (i, p))
    return blocks, parents


def write(path=OUT_PATH):
    blocks, parents = generate()
    data = {
        "schema": "r120-road-skeleton-1",
        "source": "R12.2.1 extension of 300-block skeleton; deterministic BFS frontier",
        "blocks": [{"x": x, "y": y, "parent": p} for (x, y), p in zip(blocks, parents)],
    }
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False)
    return path, len(blocks)


if __name__ == "__main__":
    path, n = write()
    print("wrote %s blocks=%d" % (path, n))
