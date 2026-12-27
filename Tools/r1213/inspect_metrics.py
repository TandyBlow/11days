import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"
ms = json.loads((EXT / "metrics.json").read_text(encoding="utf-8-sig"))
print("metric keys:")
allk = sorted({k for r in ms for k in r["metrics"].keys()})
print(allk)
for r in ms:
    m = r["metrics"]
    keep = {k: m.get(k) for k in ("input_file", "formal_normal", "logical_w", "logical_h", "open_stall", "ground_werr_pct", "ground_derr_pct", "ground_center_err", "ground_overflow", "ground_iou", "ground_front_shift_cells", "wall_worst_deg", "wall_orientation", "base_edge_worst_deg", "bbox_height_ratio", "alpha_area_ratio", "inter_alpha_iou", "orb_h_inliers", "white_edge_px", "dark_edge_px", "dark_edge_ratio", "floating_suspect", "grounded_component_ratio", "ruin_ground_area_ratio", "ruin_inside_fraction", "ruin_center_err", "ruin_adjacent_overlap_cells2", "ruin_overflow_max", "blank_base_suspect", "intact_roof_suspect", "residual_normal_silhouette", "component_count", "large_component_count", "ungrounded_component_count", "ungrounded_component_px", "alpha_px", "normal_alpha_px")}
    print(r["id"], r["path"], "reasons", r["reasons"], "insufficient", r["insufficient"])
    print("  ", keep)
    print("  basis", r["basis"])
print("=== doorQA")
dq = json.loads((EXT / "doorQA.json").read_text(encoding="utf-8-sig"))
for x in dq:
    print(x)
