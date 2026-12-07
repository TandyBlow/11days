# -*- coding: utf-8 -*-
"""Tower v4: near-edge parapets as planes; their crenellation band was left to the translated residual."""
from __future__ import annotations

import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")
OUT = os.path.join(ROOT, "ArtSource", "R39Planes")


def main():
    plan = json.load(open(os.path.join(PLANE, "tower_plan.json"), encoding="utf-8"))
    if not any(v["name"] == "ptf" for v in plan["vertices"]):
        plan["vertices"].append({"name": "ptf", "world": [0.4, 0.4, 1.015]})
    if not any(p["name"] == "near_left_parapet" for p in plan["planes"]):
        i = next(i for i, p in enumerate(plan["planes"]) if p["name"] == "deck")
        plan["planes"][i + 1:i + 1] = [
            {"name": "near_left_parapet", "vertex_names": ["wl", "wf", "ptf", "ptl"],
             "src_corners": [[46, 112], [260, 194], [260, 216], [46, 134]]},
            {"name": "near_right_parapet", "vertex_names": ["wf", "wr", "ptr", "ptf"],
             "src_corners": [[260, 194], [476, 120], [476, 142], [260, 216]]},
        ]
    os.makedirs(OUT, exist_ok=True)
    dst = os.path.join(OUT, "tower_plan_v4.json")
    json.dump(plan, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    out = os.path.join(OUT, "tower_v4.png")
    subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "vertex_assembler.py"),
                            os.path.join(ROOT, "Assets", "Sprites", "Resident_04_final.png"), dst, out])
    print(out)


if __name__ == "__main__":
    main()
