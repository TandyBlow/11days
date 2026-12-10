# -*- coding: utf-8 -*-
"""Write r2_inputs/inputs.json listing all R4.1 r2 deliverable files."""
import json
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R2 = os.path.join("ArtSource", "R45Evidence", "R4.1", "r2_inputs")
R2ABS = os.path.join(ROOT, R2)

FILES = [
    ("rockA_polygon.json", "Hand-traced matte polygon for boulder A on the 720x900 3x crop canvas; repaint contact segments and band width included"),
    ("rockA_cutout.png", "RGBA cutout of boulder A; alpha = polygon matte; only visible rock pixels, sea/cliff/vegetation/grass excluded"),
    ("rockA_cutout_wbg.png", "Boulder A cutout composited on white"),
    ("rockA_repaint_mask.png", "Inpaint mask for boulder A (white = mask): vegetation/grass band over the rock contacts, 36 px at 3x, visible rock unmasked"),
    ("rockA_repaint.png", "SDXL inpaint completion of rock A (sd_xl_inpainting_0.1, dpmpp_2m/karras, 26 steps, seed 412, cfg 6.5); vegetation over the rock replaced by rock continuation"),
    ("rockB_polygon.json", "Hand-traced matte polygons for bedded mass B (main shelf/face + lower protrusion) on the 780x1110 3x crop canvas; repaint contact segments included"),
    ("rockB_cutout.png", "RGBA cutout of bedded mass B; alpha = two polygon mattes; only visible rock pixels, vegetation/sea/grass excluded"),
    ("rockB_cutout_wbg.png", "Bedded mass B cutout composited on white"),
    ("rockB_repaint_mask.png", "Inpaint mask for B (white = mask): vegetation clump over the bedded face plus 30 px contact band and protrusion ring, visible rock unmasked"),
    ("rockB_repaint.png", "SDXL inpaint completion of B (seed 412, cfg 6.5); vegetation over the bedded face replaced by rock. Attempt 2 (seed 777, cfg 7.5, rock-heavy prompt) produced a pale horizontal artifact band on the right face and was not kept"),
    ("photos/rockA_ref_45406670.jpg", "Control photo A: massive Navajo Sandstone talus block with broad slanted top and wide fracture face; author James St. John, CC BY 2.0"),
    ("photos/rockB_ref_60349554.jpg", "Control photo B: bedded sandstone cliff face with horizontal strata and erosion grooves; author James St. John, CC BY 2.0"),
    ("photos/sources.json", "Photo provenance: Commons page URL, download URL, author, license, license URL, why chosen"),
]


def main():
    entries = []
    for rel, desc in FILES:
        p = os.path.join(R2ABS, rel)
        size = os.path.getsize(p)
        try:
            im = Image.open(p)
            dims = list(im.size)
            fmt = im.format
        except Exception:
            dims = None
            fmt = "json"
        entries.append({
            "path": (R2 + "/" + rel).replace("\\", "/"),
            "description": desc,
            "format": fmt,
            "dimensions": dims,
            "size_bytes": size,
        })
    out = {
        "task": "R4.1 r2 TripoSR input preparation (concept rock samples A and B)",
        "generated": "2026-12-10",
        "source_crops": {
            "rockA": "ArtSource/R45Evidence/R4.1/crops/rockA_topright_3x.png (from concept.png rect x840-1080 y220-520, 3x)",
            "rockB": "ArtSource/R45Evidence/R4.1/crops/rockB_west_bedding_3x.png (from concept.png rect x180-440 y350-720, 3x)",
        },
        "env": "ArtSource/R45Evidence/R4.1/r2_env (uv venv, pillow + numpy only)",
        "scripts": [
            "Tools/r45r_r41_r2_grid.py",
            "Tools/r45r_r41_r2_zoom.py",
            "Tools/r45r_r41_r2_matte.py",
            "Tools/r45r_r41_r2_repaint.py",
            "Tools/r45r_r41_r2_checkdiff.py",
            "Tools/r45r_r41_r2_photos.py",
            "Tools/r45r_r41_r2_manifest.py",
        ],
        "notes": [
            "Masks/repaint are computed on the 3x crop canvas; coordinates in the polygon JSONs are pixels on that canvas.",
            "Repaint locality check (mean |diff| 0-255): rockA inside 9.8 / outside 3.8; rockB inside 28.7 / outside 5.5.",
            "Debug artifacts (grids, zooms, overlays, diffs, Commons thumbnails) are under r2_inputs/_work/ and are not deliverables.",
            "Photos downloaded from Wikimedia Commons (CC BY 2.0, attribution in photos/sources.json).",
        ],
        "files": entries,
    }
    with open(os.path.join(R2ABS, "inputs.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=1)
    print("wrote", os.path.join(R2ABS, "inputs.json"))
    for e in entries:
        print("%-34s %-14s %s %8d B" % (os.path.basename(e["path"]), e["dimensions"], e["format"], e["size_bytes"]))


if __name__ == "__main__":
    main()
