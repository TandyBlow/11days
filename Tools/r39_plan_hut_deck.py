# -*- coding: utf-8 -*-
"""Hut deck v7: floor quad stops at the plank edge; the fascia is its own vertical plane pair."""
from __future__ import annotations

import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")
OUT = os.path.join(ROOT, "ArtSource", "R39Planes")
FASCIA_Z = 0.058  # 25px at 500px/unit and the 2:1 vertical factor


def main():
    plan = json.load(open(os.path.join(PLANE, "r02_plan_v6.json"), encoding="utf-8"))
    verts = {v["name"]: v for v in plan["vertices"]}
    deck = next(p for p in plan["planes"] if p["name"] == "deck")
    # floor front corner: the fascia top edge, 25px above the old quad corner
    deck["src_corners"][3] = [240, 510]
    for name, ref, z in (("dl_b", "dl", 0.4 - FASCIA_Z), ("df_b", "df", 0.4 - FASCIA_Z), ("dr_b", "dr", 0.4 - FASCIA_Z)):
        w = list(verts[ref]["world"])
        w[2] = z
        plan["vertices"].append({"name": name, "world": w})
    i = next(i for i, p in enumerate(plan["planes"]) if p["name"] == "deck")
    plan["planes"][i + 1:i + 1] = [
        {"name": "deck_fascia_l", "vertex_names": ["dl", "df", "df_b", "dl_b"],
         "src_corners": [[46, 424], [240, 510], [240, 534], [46, 448]]},
        {"name": "deck_fascia_r", "vertex_names": ["df", "dr", "dr_b", "df_b"],
         "src_corners": [[240, 510], [452, 436], [452, 460], [240, 534]]},
    ]
    os.makedirs(OUT, exist_ok=True)
    dst = os.path.join(OUT, "r02_plan_v7.json")
    json.dump(plan, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    out = os.path.join(OUT, "r02_v11.png")
    subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "vertex_assembler.py"),
                            os.path.join(ROOT, "Assets", "Sprites", "Resident_02_final.png"), dst, out])
    print(out)


if __name__ == "__main__":
    main()
