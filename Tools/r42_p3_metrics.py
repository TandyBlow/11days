# -*- coding: utf-8 -*-
"""R42 P3: project an R38 plan, draw its line/edge annotations and measure the acceptance angles."""
from __future__ import annotations

import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H = 640, 752
REF = (26.565, 153.435)


def angle(dx, dy):
    a = math.degrees(math.atan2(-dy, dx)) % 180.0
    return a


def err(a, ref):
    d = abs(a - ref)
    return min(d, 180.0 - d)


def main():
    d = sys.argv[-1]
    meta = json.load(open(os.path.join(d, "camera.json"), encoding="utf-8"))
    M = np.array(meta["camera_matrix_world"], dtype=float).reshape(4, 4)
    inv = np.linalg.inv(M)
    PPU = float(meta.get("pixels_per_unit", 500.0))
    foot = float(meta.get("footprint_world", 0.8))
    kind = meta.get("kind", "building")
    FOOT = foot * (2 ** 0.5) * PPU
    verts = {v["name"]: np.array(v["world"], dtype=float) for v in meta["vertices"]}

    def project(p):
        q = inv @ np.array([p[0], p[1], p[2], 1.0])
        return W * 0.5 + q[0] * PPU, H * 0.5 - q[1] * PPU

    xy = {k: project(v) for k, v in verts.items()}
    ground = [k for k, v in verts.items()
              if abs(v[2]) < 1e-4 and abs(abs(v[0]) - foot / 2) < 1e-3
              and abs(abs(v[1]) - foot / 2) < 1e-3]
    if len(ground) < 4:
        ground = [k for k, v in verts.items() if abs(v[2]) < 1e-4]
    gx = [xy[k][0] for k in ground]
    gy = [xy[k][1] for k in ground]
    width = (max(gx) - min(gx)) if gx else 0.0
    front = max(ground, key=lambda k: xy[k][1]) if ground else None
    anchor = xy[front] if front else (W / 2, H - 1)
    ground_center_world = np.mean([verts[k] for k in ground], axis=0) if ground else np.zeros(3)
    ground_center = project(ground_center_world)
    grid_center = project(np.array([0.0, 0.0, 0.0]))

    edges = set()
    for p in meta["planes"]:
        ns = p.get("vertex_names", [])
        for i in range(len(ns)):
            a, b = ns[i], ns[(i + 1) % len(ns)]
            if a in verts and b in verts:
                edges.add(tuple(sorted((a, b))))

    horiz, vert = [], []
    for a, b in sorted(edges):
        va, vb = verts[a], verts[b]
        length = float(np.linalg.norm(vb - va))
        if length < 0.03:
            continue
        if abs(va[2] - vb[2]) < 1e-4 and (abs(va[0] - vb[0]) < 1e-3 or abs(va[1] - vb[1]) < 1e-3):
            x1, y1 = xy[a]; x2, y2 = xy[b]
            if abs(x2 - x1) + abs(y2 - y1) < 1e-6:
                continue
            aa = angle(x2 - x1, y2 - y1)
            horiz.append({"edge": [a, b], "screen_angle": round(aa, 3),
                          "error_to_26_565": round(err(aa, REF[0]), 3),
                          "error_to_153_435": round(err(aa, REF[1]), 3),
                          "error": round(min(err(aa, REF[0]), err(aa, REF[1])), 3)})
        if abs(va[0] - vb[0]) < 1e-3 and abs(va[1] - vb[1]) < 1e-3 and abs(va[2] - vb[2]) > 0.03:
            x1, y1 = xy[a]; x2, y2 = xy[b]
            if abs(x2 - x1) < 0.75:
                vert.append({"edge": [a, b], "screen_angle": 90.0, "error": round(abs(x2 - x1), 3)})

    max_h = max((e["error"] for e in horiz), default=0.0)
    max_v = max((e["error"] for e in vert), default=0.0)
    width_err = abs(width - FOOT) / FOOT * 100.0
    anchor_err = math.hypot(ground_center[0] - grid_center[0], ground_center[1] - grid_center[1])
    ok = (len(horiz) > 0 and (kind == "ground" or len(vert) > 0)
          and max_h <= 2.0 and max_v <= 1.0
          and width_err <= 2.0 and anchor_err <= 2.0)

    # line art for ControlNet: black edges on white
    line = Image.new("RGB", (W, H), (255, 255, 255))
    dl = ImageDraw.Draw(line)
    for a, b in edges:
        dl.line([xy[a], xy[b]], fill=(0, 0, 0), width=2)
    line.save(os.path.join(d, "line.png"))

    # annotated structural edges over the block render
    base = Image.open(os.path.join(d, "block.png")).convert("RGBA")
    bg = Image.new("RGBA", base.size, (236, 232, 220, 255))
    bg.alpha_composite(base)
    ann = bg.convert("RGB")
    da = ImageDraw.Draw(ann)
    for e in horiz:
        a, b = e["edge"]
        da.line([xy[a], xy[b]], fill=(200, 30, 20), width=3)
    for e in vert:
        a, b = e["edge"]
        da.line([xy[a], xy[b]], fill=(20, 70, 200), width=3)
    font = ImageFont.load_default(20)
    da.rectangle([6, 6, 440, 118], fill=(0, 0, 0))
    da.text((12, 10), f"horizontal edges {len(horiz)}  max err {max_h:.2f} deg (<=2)", fill=(255, 220, 200), font=font)
    da.text((12, 36), f"vertical edges {len(vert)}  max err {max_v:.2f} deg (<=1)", fill=(200, 220, 255), font=font)
    da.text((12, 62), f"base width {width:.2f} px  err {width_err:.2f}% (<=2)", fill=(255, 255, 255), font=font)
    da.text((12, 88), f"grid-center err {anchor_err:.2f} px (<=2)", fill=(255, 255, 255), font=font)
    da.line([(anchor[0] - 14, anchor[1]), (anchor[0] + 14, anchor[1])], fill=(255, 255, 0), width=2)
    da.line([(anchor[0], anchor[1] - 14), (anchor[0], anchor[1] + 14)], fill=(255, 255, 0), width=2)
    ann.save(os.path.join(d, "edges.png"))

    res = {
        "name": meta.get("name"), "plan": meta.get("plan"),
        "kind": kind, "footprint_world": foot,
        "vertical_applicable": kind != "ground",
        "canvas": [W, H], "pixels_per_unit": PPU,
        "ground_corners": {k: [round(xy[k][0], 2), round(xy[k][1], 2)] for k in ground},
        "front_corner": front,
        "ground_anchor_px": [round(anchor[0], 2), round(anchor[1], 2)],
        "ground_center_px": [round(ground_center[0], 2), round(ground_center[1], 2)],
        "grid_center_px": [round(grid_center[0], 2), round(grid_center[1], 2)],
        "anchor_error_to_grid_center_px": round(anchor_err, 3),
        "footprint_width_px": round(width, 2),
        "footprint_width_ref_px": round(FOOT, 2),
        "footprint_width_error_pct": round(width_err, 3),
        "horizontal_edges": horiz,
        "vertical_edges": vert,
        "max_horizontal_error_deg": round(max_h, 3),
        "max_vertical_error_deg": round(max_v, 3),
        "pass": bool(ok),
    }
    json.dump(res, open(os.path.join(d, "metrics.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print(json.dumps(res, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
