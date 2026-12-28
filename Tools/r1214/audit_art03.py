# -*- coding: utf-8 -*-
"""R12.1.4 independent Art03 audit: hashes, static alignment, adjacent jump detection and visual metrics."""
import csv, hashlib, json
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
INP = ROOT / "_r1214/inputs"
OUT = ROOT / "_r1214/audit"
ART01 = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
ARTROOT = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
RIDS = ["bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house"]


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def load_rgba(p):
    im = Image.open(p)
    if im.mode != "RGBA":
        im = im.convert("RGBA")
    return np.asarray(im, dtype=np.uint8)


def pm(rgba):
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    return np.concatenate([rgba[:, :, :3].astype(np.float32) * a, rgba[:, :, 3:4].astype(np.float32)], axis=2)


def downscale_pm(path):
    im = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if im is None:
        raise RuntimeError("decode failed " + str(path))
    if im.shape[2] == 3:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2BGRA)
    rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba[:, :, 3:4] / 255.0
    pmv = np.concatenate([rgba[:, :, :3] * a, rgba[:, :, 3:4]], axis=2)
    w = cv2.resize(pmv, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.concatenate([np.clip(rgb, 0, 255), alpha], axis=2)).astype(np.uint8)


def diff_stats(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean_abs": round(float(d.mean()), 4), "max": int(d.max()),
            "px_gt8": int((d.max(axis=2) > 8).sum()),
            "px_gt24": int((d.max(axis=2) > 24).sum())}


def delta(a, b):
    pa, pb = pm(a), pm(b)
    d = np.abs(pa - pb)
    return {"rgb_pm_mean": round(float(d[:, :, :3].mean()), 4),
            "rgb_pm_max": round(float(d[:, :, :3].max()), 2),
            "alpha_mean": round(float(d[:, :, 3].mean()), 4),
            "weighted": round(float((d[:, :, :3].sum(axis=2) * (a[:, :, 3].astype(np.float32) / 255.0)).mean()), 3)}


def metrics(a):
    al = a[:, :, 3]
    mask = al >= 128
    ys, xs = np.where(mask)
    if len(xs) == 0:
        return {"opaque": 0}
    w = al.astype(np.float64)
    cx = float((np.arange(a.shape[1])[None, :] * w).sum() / w.sum())
    cy = float((np.arange(a.shape[0])[:, None] * w).sum() / w.sum())
    return {"opaque": int(mask.sum()), "bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
            "centroid": [round(cx, 2), round(cy, 2)]}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    art = json.loads(ART01.read_text(encoding="utf-8-sig"))
    report = {"schema": "r1214-art03-audit-1", "batches": {}, "buildings": {}}
    for batch in ("A", "B"):
        cand = json.loads((INP / batch / "candidate.json").read_text(encoding="utf-8-sig"))
        brep = {"keys": [], "frame_hash_mismatch": [], "bad_size": [], "edge_touch": []}
        for rid, dirs in cand["sequences"].items():
            if rid not in RIDS:
                continue
            s = dirs["SE"]; key = rid + "_SE"
            brep["keys"].append(key)
            for f in s["frames"]:
                p = INP / batch / "Art03" / f["file"]
                if sha(p) != f["sha256"]:
                    brep["frame_hash_mismatch"].append(f["file"])
                im = Image.open(p)
                if im.size != (648, 648) or im.mode != "RGBA":
                    brep["bad_size"].append((f["file"], im.size, im.mode))
                a = np.asarray(im.convert("RGBA"))
                ys, xs = np.where(a[:, :, 3] >= 128)
                if len(xs) and (xs.min() <= 0 or ys.min() <= 0 or xs.max() >= 647 or ys.max() >= 647):
                    brep["edge_touch"].append(f["file"])
        report["batches"][batch] = brep

    for rid in RIDS:
        batch = "A" if rid in ("bakery", "garden_cabin", "stall") else "B"
        cand = json.loads((INP / batch / "candidate.json").read_text(encoding="utf-8-sig"))
        s = cand["sequences"][rid]["SE"]; frames = s["frames"]
        arrs = [load_rgba(INP / batch / "Art03" / f["file"]) for f in frames]
        states = art["buildings"][rid]["states"]["SE"]
        formal_dmg = downscale_pm(ARTROOT / states["damaged"])
        formal_ruin = downscale_pm(ARTROOT / states["ruin"])
        rec = {
            "batch": batch, "rid": rid, "dir": "SE", "frame_count": len(frames),
            "duration": s["durationSeconds"], "ppu": s["ppu"], "pivot": s["pivot"],
            "schedule_ok": all(abs(frames[i]["t"] - frames[i - 1]["t"] - frames[i - 1]["duration"]) < 2e-3 for i in range(1, len(frames))),
            "first_vs_formal_damaged_raw": diff_stats(arrs[0], formal_dmg),
            "last_vs_formal_ruin_raw": diff_stats(arrs[-1], formal_ruin),
            "frame_metrics": [metrics(a) for a in arrs],
        }
        deltas = []
        for i in range(1, len(arrs)):
            d = delta(arrs[i - 1], arrs[i])
            d.update({"from_idx": i - 1, "to_idx": i, "from_frame": frames[i - 1]["frame"], "to_frame": frames[i]["frame"],
                      "t": frames[i]["t"]})
            deltas.append(d)
        rec["deltas"] = deltas
        rec["top_deltas"] = sorted(deltas, key=lambda x: x["rgb_pm_mean"], reverse=True)[:5]
        rec["first_step"] = deltas[0]
        rec["last_step"] = deltas[-1]
        hold_last = [i for i in range(1, len(frames)) if frames[i]["sha256"] == frames[-1]["sha256"]]
        rec["ruin_hold_indices"] = hold_last
        synced = list(arrs)
        synced[0] = formal_dmg
        for i in hold_last:
            synced[i] = formal_ruin
        rec["first_step_synced"] = delta(synced[0], synced[1])
        rec["last_pre_hold_step_synced"] = delta(synced[hold_last[0] - 1], synced[hold_last[0]])
        rec["post_sync_top_deltas"] = sorted(
            [dict(delta(synced[i - 1], synced[i]), from_idx=i - 1, to_idx=i, from_frame=frames[i - 1]["frame"], to_frame=frames[i]["frame"], t=frames[i]["t"])
             for i in range(1, len(frames))], key=lambda x: x["rgb_pm_mean"], reverse=True)[:5]
        report["buildings"][rid] = rec

    (OUT / "R1214_art03_audit.json").write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    for rid, r in report["buildings"].items():
        m0 = r["frame_metrics"][0]; ml = r["frame_metrics"][-1]
        print(rid, "first/full delta", r["first_vs_formal_damaged_raw"], "last/full", r["last_vs_formal_ruin_raw"])
        print("   first_step", r["first_step"]["rgb_pm_mean"], "top1", r["top_deltas"][0]["from_frame"], "->", r["top_deltas"][0]["to_frame"], r["top_deltas"][0]["rgb_pm_mean"],
              "top2", r["top_deltas"][1]["from_frame"], "->", r["top_deltas"][1]["to_frame"], r["top_deltas"][1]["rgb_pm_mean"])
        print("   sync first_step", r["first_step_synced"]["rgb_pm_mean"], "post top", [(x["from_frame"], x["to_frame"], x["rgb_pm_mean"]) for x in r["post_sync_top_deltas"][:3]])
        print("   bbox0", m0.get("bbox"), "centroid0", m0.get("centroid"), "bboxLast", ml.get("bbox"), "centroidLast", ml.get("centroid"), "opaque", m0.get("opaque"), "->", ml.get("opaque"))
    print("batches", json.dumps(report["batches"], ensure_ascii=False))


if __name__ == "__main__":
    main()
