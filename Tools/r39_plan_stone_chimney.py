# -*- coding: utf-8 -*-
"""Stone house v4: chimney planes cover the whole stack + cap as a trapezoid (was a cut rectangle)."""
from __future__ import annotations

import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")
OUT = os.path.join(ROOT, "ArtSource", "R39Planes")


def main():
    plan = json.load(open(os.path.join(PLANE, "r03_plan.json"), encoding="utf-8"))
    by = {p["name"]: p for p in plan["planes"]}
    by["chimney_small"]["src_corners"] = [[130, 158], [192, 158], [206, 78], [118, 78]]
    by["chimney_big"]["src_corners"] = [[235, 122], [300, 122], [320, 20], [222, 20]]
    verts = {v["name"]: v for v in plan["vertices"]}
    for a, b, s in (("cs3", "cs2", 0.02), ("cb3", "cb2", 0.02)):
        va, vb = verts[a]["world"], verts[b]["world"]
        va[0] += -s; va[1] += s
        vb[0] += s; vb[1] += -s
    os.makedirs(OUT, exist_ok=True)
    dst = os.path.join(OUT, "r03_plan_v4.json")
    json.dump(plan, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    out = os.path.join(OUT, "r03_v4.png")
    subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "vertex_assembler.py"),
                            os.path.join(ROOT, "Assets", "Sprites", "Resident_03_final.png"), dst, out])
    print(out)


if __name__ == "__main__":
    main()
