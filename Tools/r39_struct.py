# -*- coding: utf-8 -*-
"""Structure lineart for experiment C: correct target-plane geometry, not the deformed candidate."""
from __future__ import annotations

import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import vertex_assembler as VA  # noqa: E402

OUT = os.path.join(ROOT, "ArtSource", "R39Struct")
PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")

JOBS = {
    "Resident_02_final": {"plan": "r02_plan_v6.json", "assembled": "r02_v10.png", "planes": ["deck"]},
    "Resident_03_final": {"plan": "r03_plan.json", "assembled": "r03_assembled_filled.png", "planes": ["roof_main"]},
}


def bbox(im: Image.Image):
    a = np.array(im.getchannel("A")) > 128
    ys, xs = np.nonzero(a)
    return int(xs.min()), int(ys.min())


def plan_points(plan, name):
    verts = {v["name"]: np.array(v["world"], float) for v in plan["vertices"]}
    base = verts["gf"]
    W, H = plan["canvas"]
    ox, oy = W / 2.0, H - 1.0 - float(plan.get("ground_offset_y", 0))
    out = {}
    for n in name:
        q = VA.project(verts[n], base)
        out[n] = (float(q[0] + ox), float(q[1] + oy))
    return out


def build(name: str) -> str:
    cfg = JOBS[name]
    plan = json.load(open(os.path.join(PLANE, cfg["plan"]), encoding="utf-8"))
    asm = Image.open(os.path.join(PLANE, cfg["assembled"])).convert("RGBA")
    r39 = Image.open(os.path.join(ROOT, "ArtSource", "R39Out", name + ".png")).convert("RGBA")
    ax, ay = bbox(asm)
    bx, by = bbox(r39)
    dx, dy = bx - ax, by - ay
    dst = Image.new("RGB", r39.size, (255, 255, 255))
    d = ImageDraw.Draw(dst)
    for pl in plan["planes"]:
        if pl["name"] not in cfg["planes"]:
            continue
        pts = plan_points(plan, pl["vertex_names"])
        q = [(pts[n][0] + dx, pts[n][1] + dy) for n in pl["vertex_names"]]
        d.line(q + [q[0]], fill=(0, 0, 0), width=2)
        if pl["name"] == "deck":
            # planks parallel to the dr->df edge
            dr, df = pts["dr"], pts["df"]
            dl, db = pts["dl"], pts["db"]
            for t in np.linspace(0.08, 0.92, 11):
                p0 = (dl[0] + (df[0] - dl[0]) * t + dx, dl[1] + (df[1] - dl[1]) * t + dy)
                p1 = (db[0] + (dr[0] - db[0]) * t + dx, db[1] + (dr[1] - db[1]) * t + dy)
                d.line([p0, p1], fill=(0, 0, 0), width=1)
        if pl["name"] == "roof_main":
            r0, r1, e1, e0 = (pts[n] for n in ("r0", "r1", "e1", "e0"))
            for t in np.linspace(0.08, 0.92, 8):
                p0 = (r0[0] + (e0[0] - r0[0]) * t + dx, r0[1] + (e0[1] - r0[1]) * t + dy)
                p1 = (r1[0] + (e1[0] - r1[0]) * t + dx, r1[1] + (e1[1] - r1[1]) * t + dy)
                d.line([p0, p1], fill=(0, 0, 0), width=1)
    # chimney boxes from the source rectangles' projected plan rects (billboards)
    for pl in plan["planes"]:
        if pl["name"].startswith("chimney"):
            pts = plan_points(plan, pl["vertex_names"])
            q = [(pts[n][0] + dx, pts[n][1] + dy) for n in pl["vertex_names"]]
            d.line(q + [q[0]], fill=(0, 0, 0), width=2)
    os.makedirs(OUT, exist_ok=True)
    dst.save(os.path.join(OUT, "%s_deck.png" % name) if "deck" in cfg["planes"] else os.path.join(OUT, "%s_roof.png" % name))
    print("struct", name, "offset", dx, dy, "canvas", r39.size)
    return OUT


if __name__ == "__main__":
    for n in (sys.argv[1:] or JOBS):
        build(n)
