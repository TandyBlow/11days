# -*- coding: utf-8 -*-
"""Project destination plane polygons onto the R39Out frame and save masks for material repair."""
from __future__ import annotations

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import vertex_assembler as VA  # noqa: E402

OUT = os.path.join(ROOT, "ArtSource", "R39Masks")

EXCLUDE = {"Resident_01_final": ["chimney_l", "chimney_r"],
           "Resident_03_final": ["chimney_small", "chimney_big"]}
JOBS = {
    "Resident_01_final": ("r01_plan_v2.json", "matte/r01.png", ["roof_pale", "roof_blue", "roof_back_l", "roof_back_r"], "roof"),
    "Shop_4": ("r04_plan_v3.json", "matte/r04_fish.png", ["awning_top", "valance_l", "valance_r", "counter_top", "counter_board_fl", "counter_board_fr"], "stall"),
    "Resident_03_final": ("r03_plan.json", "r03_v4.png", ["roof_main"], "roofv4"),
}


def bbox(im):
    a = np.array(im.getchannel("A")) > 128
    ys, xs = np.nonzero(a)
    return int(xs.min()), int(ys.min())


def build(name, mask_name):
    plan_file, matte, planes, _ = JOBS[name]
    plan = json.load(open(os.path.join(ROOT, "ArtSource", "R38Plane", plan_file), encoding="utf-8"))
    verts = {v["name"]: np.array(v["world"], float) for v in plan["vertices"]}
    base_name = next((n for n in verts if "ground_front" in n), "gf")
    base = verts[base_name]
    W, H = plan["canvas"]
    ox, oy = W / 2.0, H - 1.0 - float(plan.get("ground_offset_y", 0))
    asm = Image.open(os.path.join(ROOT, "ArtSource", "R39Planes", matte)).convert("RGBA")
    out = Image.open(os.path.join(ROOT, "ArtSource", "R39Out", name + ".png")).convert("RGBA")
    ax, ay = bbox(asm)
    bx, by = bbox(out)
    dx, dy = bx - ax, by - ay
    mask = Image.new("L", out.size, 0)
    d = ImageDraw.Draw(mask)
    for pl in plan["planes"]:
        if pl["name"] not in planes:
            continue
        pts = []
        for n in pl["vertex_names"]:
            q = VA.project(verts[n], base)
            pts.append((float(q[0] + ox + dx), float(q[1] + oy + dy)))
        d.polygon(pts, fill=255)
    for pl in plan["planes"]:
        if pl["name"] not in EXCLUDE.get(name, []):
            continue
        pts = []
        for n in pl["vertex_names"]:
            q = VA.project(verts[n], base)
            pts.append((float(q[0] + ox + dx), float(q[1] + oy + dy)))
        d.polygon(pts, fill=0)
    arr = np.array(mask)
    alpha = np.array(out.getchannel("A"))
    arr[alpha < 200] = 0
    os.makedirs(OUT, exist_ok=True)
    p = os.path.join(OUT, "%s__%s.png" % (name, mask_name))
    Image.fromarray(arr, "L").save(p)
    prev = np.array(out.convert("RGB")).copy()
    prev[arr > 128] = (prev[arr > 128] * 0.5 + np.array([255, 40, 40]) * 0.5).astype(np.uint8)
    Image.fromarray(prev).save(os.path.join(OUT, "%s__%s_preview.png" % (name, mask_name)))
    print("mask", p, "px", int((arr > 128).sum()), "offset", dx, dy)


if __name__ == "__main__":
    for n in (sys.argv[1:] or JOBS):
        build(n, JOBS[n][3])
