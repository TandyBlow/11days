# -*- coding: utf-8 -*-
"""R45-R R0 v3 评审局部修正：西壁/西北顶点收进海岸线，补右下岸两组岩体，加置信度。"""
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
V3 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v3")
P = os.path.join(V3, "regions_v3_raw.json")

with open(P, encoding="utf-8") as f:
    d = json.load(f)

faces = {r["id"]: r for r in d["rock_faces"]}
faces["west_upper"]["points"] = [[218, 392], [245, 384], [268, 398], [248, 430], [240, 460], [240, 510], [252, 530], [232, 545], [212, 528], [207, 500], [206, 460], [207, 425]]
faces["west_upper"]["certainty"] = "west rim wall left of the flower garden; right edge follows the garden, left edge on the coast +-6 px"
faces["west_lower"]["points"] = [[208, 556], [240, 540], [270, 555], [310, 590], [335, 625], [320, 650], [285, 662], [250, 668], [230, 660], [218, 640], [212, 615], [208, 590], [206, 570]]
faces["west_lower"]["certainty"] = "lower west mass against the beach; left edge on the coast +-5 px"
faces["east_tower"]["certainty"] = "candidate tower mass; connection to east_boulders uncertain (shadow seam only)"
faces["east_boulders"]["certainty"] = "candidate boulder group; connection to the tower uncertain"

for r in d["vegetation"]:
    if r["id"] == "veg_nw_cap":
        r["points"] = [[305, 375], [400, 385], [500, 357], [590, 335], [600, 330], [600, 240], [600, 165], [560, 150], [520, 210], [480, 242], [440, 256], [400, 264], [350, 270], [305, 270]]

lines = {l["id"]: l for l in d["lines"]}
lines["westlower_top"]["points"] = [[208, 556], [240, 540], [270, 555], [305, 588]]
lines["westlower_top"]["certainty"] = "garden/rock boundary +-6 px"

for l in d["lines"]:
    lid = l["id"]
    if lid.startswith(("north_seam", "bedding")) or lid == "boulders_seam":
        l["confidence"] = "uncertain"
        l["certainty"] += "; real crack vs shadow unresolved"
    elif lid.startswith("terrace_edge"):
        l["confidence"] = "inferred"
    else:
        l["confidence"] = "observed"
for r in d["rock_faces"]:
    r["confidence"] = "observed"
d["rock_faces"].append({
    "id": "shore_rock_a",
    "points": [[880, 800], [897, 790], [917, 790], [928, 796], [932, 812], [930, 828], [918, 838], [898, 841], [884, 834], [876, 818], [875, 806]],
    "certainty": "lower-right shore rock group 2 (smaller, right), visible edges +-6 px, shadow side +-8 px",
    "confidence": "observed",
})
d["rock_faces"].append({
    "id": "shore_rock_b",
    "points": [[796, 803], [822, 798], [850, 798], [860, 806], [866, 822], [868, 842], [862, 862], [842, 866], [815, 866], [793, 858], [781, 846], [787, 832], [793, 826], [796, 812]],
    "certainty": "lower-right shore rock group 1 (large, left), visible edges +-6 px, shadow side +-10 px",
    "confidence": "observed",
})
for r in d["vegetation"]:
    r["confidence"] = "observed"
for r in d["buildable"]:
    r["confidence"] = "inferred"

with open(P, "w", encoding="utf-8") as f:
    json.dump(d, f, ensure_ascii=False, separators=(",", ":"))
print("patched", len(d["rock_faces"]), "rock faces,", len(d["lines"]), "lines")
