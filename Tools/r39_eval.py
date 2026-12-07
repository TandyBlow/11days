# -*- coding: utf-8 -*-
"""Round 39 experiment evaluation: projection, mask behaviour, seed stability, game-scale sheet."""
from __future__ import annotations

import glob
import json
import os
import re
import subprocess
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INP = os.path.join(ROOT, "ArtSource", "R39Inpaint")
OUT = os.path.join(ROOT, "ArtSource", "R39Research")


def accept(path):
    sys.path.insert(0, os.path.join(ROOT, "Tools"))
    import accept_building
    r = accept_building.accept(path, 4, 4)
    return {"raw": r, "pass": r["pass"], "width_state": r["width_state"],
            "dark": r["pixels"]["dark_opaque_px"], "holes": r["pixels"]["enclosed_holes_px"],
            "left": r["lines"]["left_seg"]["angle"] if r["lines"]["left_seg"] else None,
            "right": r["lines"]["right_seg"]["angle"] if r["lines"]["right_seg"] else None}


def main():
    runs = [json.loads(l) for l in open(os.path.join(INP, "runs.jsonl"), encoding="utf-8") if l.strip()]
    rows = []
    for r in runs:
        p = os.path.join(INP, r["tag"] + ".png")
        if not os.path.exists(p):
            continue
        a = accept(p)
        rows.append(dict(tag=r["tag"], name=r["name"], mask=r["mask"], variant=r["variant"],
                         seed=r["seed"], denoise=r.get("params", {}).get("denoise"), seconds=r.get("seconds"),
                         out_of_mask_mean=r.get("out_of_mask_mean"), out_of_mask_max=r.get("out_of_mask_max"),
                         **a))
    os.makedirs(OUT, exist_ok=True)
    json.dump(rows, open(os.path.join(OUT, "matrix.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # stability: pairwise mean abs diff inside the mask between seeds
    stab = []
    for name, mask in (("Resident_02_final", "deck"), ("Resident_03_final", "roof")):
        for var in ("A", "B", "C", "D"):
            tags = sorted(t for t in (r["tag"] for r in rows) if t.startswith("r39_%s_%s_%s" %
                          ("hut" if name.startswith("Resident_02") else "stone", mask, var)))
            if len(tags) < 2:
                continue
            arrs = [np.array(Image.open(os.path.join(INP, t + ".png")).convert("RGB")).astype(int) for t in tags]
            h = min(a.shape[0] for a in arrs); w = min(a.shape[1] for a in arrs)
            arrs = [a[:h, :w] for a in arrs]
            ds = [np.abs(arrs[i] - arrs[j]).mean() for i in range(len(arrs)) for j in range(i + 1, len(arrs))]
            stab.append({"name": name, "variant": var, "seeds": len(tags), "mean_abs": round(float(np.mean(ds)), 2)})
    json.dump(stab, open(os.path.join(OUT, "stability.json"), "w", encoding="utf-8"), indent=1)
    print(json.dumps({"rows": len(rows), "stability": stab}, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
