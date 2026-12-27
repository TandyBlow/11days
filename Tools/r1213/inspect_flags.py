import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
vf = json.loads((ROOT / "Assets/Resources/R115/visual_fit.json").read_text(encoding="utf-8"))
by = {e["id"]: e for e in vf["entries"]}
for e in vf.get("variants", []): by[e["id"]] = e
for k in ("bakery", "stall", "r54_bakery", "Sprite_Commercial_01", "apartment", "r60_flower_cart", "r60_vegetable_stall"):
    print("VF", k, "present", k in by, json.dumps(by.get(k, {}), ensure_ascii=False)[:700])
rows = list(csv.DictReader(open(ROOT / "_r1213/audit/static/R1213_static_audit.csv", encoding="utf-8-sig")))
for r in rows:
    if r["req_id"] in ("R04", "R10", "R20", "R21", "R22", "R03", "R11"):
        print("ROW", r["req_id"], r["sprite"], r["state"], r["verdict"], "extra", r["extra_review_flags"],
              "alpha_ext", r["alpha_extension_ratio"], "ring_w", r["edge_ring_white_px"], "ring_d", r["edge_ring_dark_px"],
              "feat_res", r["feature_h_residual_px"], "body_delta", r["main_body_centroid_delta_cells"],
              "W", r["ground_werr_pct"], "D", r["ground_derr_pct"], "ground_W", r["ground_W"], "ground_D", r["ground_D"],
              "edge_ret", r["visible_edge_retention"], "chg", r["changed_pixel_fraction"])
metrics = json.loads((ROOT / "_r1213/ext_day10/metrics.json").read_text(encoding="utf-8-sig"))
for m in metrics:
    if m["id"] in ("R20", "R21", "R04", "R10"):
        mm = m["metrics"]
        print("EXT", m["id"], {k: mm.get(k) for k in ("ground_W", "ground_D", "ground_werr_pct", "ground_derr_pct", "vf_scale", "vf_du", "vf_dv", "ground_poly" ) if k in mm}, "keys", [k for k in mm if "poly" in k or "fit" in k or "vf" in k])
