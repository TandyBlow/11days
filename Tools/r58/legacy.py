# -*- coding: utf-8 -*-
"""旧建造区（R52–R57）：从 SampleScene 的 BuildableArea.points 读取，按格中心点判定。"""
import re
from config import ROOT, GRID_W, GRID_H, cell_corner_world, GRID_ORIGIN, CELL, SQRT2
from zoning import point_in_poly


def load_legacy_polygon():
    p = ROOT / "Assets/Scenes/SampleScene.unity"
    txt = p.read_text(encoding="utf-8", errors="replace")
    docs = re.split(r"(?m)^--- !u!(\d+) &(-?\d+)\s*$", txt)
    for i in range(1, len(docs), 3):
        cls, body = docs[i], docs[i + 2]
        if cls == "114" and "points:" in body:
            pts = re.findall(r"-\s*\{x:\s*([-0-9.eE]+),\s*y:\s*([-0-9.eE]+),\s*z:\s*([-0-9.eE]+)\}", body)
            if len(pts) >= 10:
                return [(float(x), float(y)) for x, y, _ in pts]
    raise RuntimeError("BuildableArea points not found")


def world_to_local(wx, wy):
    lx = (wx + 2.0 * wy) / SQRT2
    ly = (2.0 * wy - wx) / SQRT2
    return (lx - GRID_ORIGIN[0]) / CELL, (ly - GRID_ORIGIN[1]) / CELL


def old_mask(poly):
    """旧 Unity 规则：格中心在 BuildableArea 多边形内。"""
    m = [[False] * GRID_H for _ in range(GRID_W)]
    for x in range(GRID_W):
        for y in range(GRID_H):
            # 格子中心：四个角平均（等价 GetWorldPosition + halfCell）
            cs = [cell_corner_world(x, y), cell_corner_world(x + 1, y), cell_corner_world(x + 1, y + 1), cell_corner_world(x, y + 1)]
            cx = sum(c[0] for c in cs) / 4.0
            cy = sum(c[1] for c in cs) / 4.0
            # BuildableArea.IsWorldPointInside 在多边形局部空间做射线判定（点变换到对象局部）
            m[x][y] = point_in_poly(cx, cy, poly)
    return m
