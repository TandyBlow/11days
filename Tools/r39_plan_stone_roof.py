# -*- coding: utf-8 -*-
"""Stone house v2: add the left roof slope as a real plane so it is warped, not translated as residual."""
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
    # The old quad stopped at (300,272), leaving the snow-covered front half of the slope
    # to the residual pass, which only translates. Cover the whole slope instead.
    roof = next(p for p in plan["planes"] if p["name"] == "roof_main")
    roof["src_corners"][3] = [150, 215]
    os.makedirs(OUT, exist_ok=True)
    dst = os.path.join(OUT, "r03_plan_v2.json")
    json.dump(plan, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    out = os.path.join(OUT, "r03_v2.png")
    subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "vertex_assembler.py"),
                            os.path.join(ROOT, "Assets", "Sprites", "Resident_03_final.png"), dst, out])
    print(out)


if __name__ == "__main__":
    main()
