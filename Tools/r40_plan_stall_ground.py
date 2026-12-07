# -*- coding: utf-8 -*-
"""Road stall v2: ground apron plane + props clamped to the ground (their z dipped below 0)."""
from __future__ import annotations

import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLANE = os.path.join(ROOT, "ArtSource", "R38Plane")
OUT = os.path.join(ROOT, "ArtSource", "R39Planes")


def main():
    plan = json.load(open(os.path.join(PLANE, "rshop1_plan.json"), encoding="utf-8"))
    verts = {v["name"]: v for v in plan["vertices"]}
    for n, z in (("a_l", 0.004), ("a_b", 0.004), ("a_r", 0.004), ("a_f", 0.004)):
        if n not in verts:
            src = {"a_l": "g_l", "a_b": "g_b", "a_r": "g_r", "a_f": "ground_front"}[n]
            w = list(verts[src]["world"]); w[0] *= 1.075; w[1] *= 1.075; w[2] = z
            plan["vertices"].append({"name": n, "world": w})
    if not any(p["name"] == "apron" for p in plan["planes"]):
        plan["planes"].insert(0, {
            "name": "apron", "vertex_names": ["a_l", "a_b", "a_r", "a_f"],
            "src_corners": [[0, 365], [250, 245], [500, 363], [250, 475]]})
    # 道具底部原先落在 z<0（埋进地面），抬回地面
    for v in plan["vertices"]:
        if v["name"].startswith(("cart", "crate", "hand")) and v["world"][2] < 0:
            v["world"][2] = 0.002
    os.makedirs(OUT, exist_ok=True)
    dst = os.path.join(OUT, "rshop1_plan_v2.json")
    json.dump(plan, open(dst, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    out = os.path.join(OUT, "rshop1_v2.png")
    subprocess.check_call([sys.executable, os.path.join(ROOT, "Tools", "vertex_assembler.py"),
                            os.path.join(ROOT, "Assets", "Sprites", "Shop_1.png"), dst, out])
    print(out)


if __name__ == "__main__":
    main()
