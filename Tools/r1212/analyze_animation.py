# -*- coding: utf-8 -*-
"""Per-frame and continuity audit for Art03 collapse sequences (Phase E)."""
import csv, hashlib, json, math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1212/out"
ART03 = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ARTMAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
CELL_PX = 648.0 / 1200.0 * 70.710678
ANCHOR = (324.0, 621.0)


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def load_rgba(p):
    im = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
    if im is None:
        return None, None
    ch = 1 if im.ndim == 2 else im.shape[2]
    if ch == 4:
        rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA)
    elif ch == 3:
        rgba = cv2.cvtColor(im, cv2.COLOR_BGR2RGBA)
    else:
        rgba = cv2.cvtColor(im, cv2.COLOR_GRAY2RGBA)
    return rgba, ch


def downscale_pm(rgba):
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    pm = np.concatenate([rgba[:, :, :3].astype(np.float32) * a, rgba[:, :, 3:4].astype(np.float32)], axis=2)
    w = cv2.resize(pm, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.concatenate([np.clip(rgb, 0, 255), alpha], axis=2)).astype(np.uint8)


def mask_stats(rgba, thr=128):
    m = rgba[:, :, 3] >= thr
    ys, xs = np.where(m)
    if len(xs) == 0:
        return {"area": 0, "bbox": None, "centroid": None, "margin": 0}
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
    margin = min(x0, y0, 647 - x1, 647 - y1)
    u = (xs.mean() - ANCHOR[0]) / CELL_PX
    v = (ANCHOR[1] - ys.mean()) / CELL_PX
    return {"area": int(len(xs)), "bbox": [x0, y0, x1, y1], "centroid": [round(float(u), 3), round(float(v), 3)], "margin": int(margin)}


def static_art(artman, rid, dir_, state):
    b = artman["buildings"].get(rid)
    if not b:
        return None, None
    rel = b.get("states", {}).get(dir_, {}).get(state)
    if not isinstance(rel, str):
        return None, None
    p = ART01 / rel
    return (p, rel) if p.exists() else (None, None)


def format_bbox(bb):
    return "" if not bb else ",".join(str(int(v)) for v in bb)


def diff(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean": round(float(d.mean()), 3), "max": int(d.max()), "px_gt8": int((d.max(axis=2) > 8).sum())}


def main():
    man = json.load(open(MAN, encoding="utf-8"))
    artman = json.load(open(ARTMAN, encoding="utf-8"))
    frame_rows, cont_rows, rework = [], [], []
    new_keys = []
    for rid, dirs in man["sequences"].items():
        for dir_, s in dirs.items():
            new_keys.append((rid, dir_, s))
    for rid, dir_, s in new_keys:
        seqkey = rid + "_" + dir_
        group = "r1212_new" if s.get("r1212_merged") else "preserved"
        stats = []
        hashes = []
        for fd in s["frames"]:
            p = ART03 / fd["file"]
            rel = str(p.relative_to(ROOT)).replace("\\", "/")
            exists = p.exists()
            rgba, ch = load_rgba(p) if exists else (None, None)
            h = sha(p) if exists else ""
            hashes.append(h)
            rec = {
                "sequence": seqkey, "group": group, "rid": rid, "dir": dir_, "index": fd.get("index", len(stats)),
                "file": fd["file"], "sample_frame": fd.get("frame"), "t": fd.get("t"), "duration": fd.get("duration"),
                "exists": int(exists), "decode_ok": int(rgba is not None), "size": f"{rgba.shape[1]}x{rgba.shape[0]}" if rgba is not None else "",
                "channels": ch or "", "bytes": fd.get("bytes"), "sha256": h, "manifest_sha_match": int(h == fd.get("sha256")),
            }
            if rgba is not None:
                m = mask_stats(rgba, 128)
                dust = mask_stats(rgba, 16)
                rec.update({"solid_area": m["area"], "solid_bbox": format_bbox(m["bbox"]), "solid_cx": (m["centroid"] or ["", ""])[0],
                            "solid_cy": (m["centroid"] or ["", ""])[1], "margin_alpha128": m["margin"],
                            "dust_area_alpha16": dust["area"], "dust_margin_alpha16": dust["margin"],
                            "alpha_min": int(rgba[:, :, 3].min()), "alpha_max": int(rgba[:, :, 3].max())})
                stats.append((fd, rgba, m, dust, rec))
            frame_rows.append(rec)
        row = {
            "sequence": seqkey, "group": group, "manifest_frames": len(s["frames"]), "files_present": len(stats),
            "unique_files": len(set(hashes)), "duplicate_frames": len(hashes) - len(set(hashes)),
            "duration_sum": round(sum(fd.get("duration", 0) for fd in s["frames"]), 5), "duration_seconds": s.get("durationSeconds"),
            "ppu": s.get("ppu"), "pivot": s.get("pivot"), "size_ok": int(all(sd[4]["size"] == "648x648" for sd in stats)),
        }
        # timeline / files
        ts = [fd.get("t", 0) for fd in s["frames"]]
        row["timeline_monotonic"] = int(all(ts[i] < ts[i + 1] for i in range(len(ts) - 1)))
        row["frame_count_ok"] = int(len(s["frames"]) == 33 and len(stats) == 33)
        row["all_decode_ok"] = int(len(stats) == len(s["frames"]) and all(sd[4]["decode_ok"] == 1 for sd in stats))
        row["sha_match_all"] = int(all(sd[4]["manifest_sha_match"] == 1 for sd in stats))
        row["min_margin_alpha128"] = min((sd[2]["margin"] for sd in stats), default="")
        row["min_dust_area"] = min((sd[3]["area"] for sd in stats), default="")
        if stats:
            areas = [sd[2]["area"] for sd in stats]
            row["solid_area_min"] = min(areas); row["solid_area_max"] = max(areas)
            cxs = [sd[2]["centroid"][0] if sd[2]["centroid"] else 0 for sd in stats]
            cys = [sd[2]["centroid"][1] if sd[2]["centroid"] else 0 for sd in stats]
            row["solid_cx_range_cells"] = round(max(cxs) - min(cxs), 3)
            row["solid_cy_range_cells"] = round(max(cys) - min(cys), 3)
            jumps = [math.hypot(cxs[i + 1] - cxs[i], cys[i + 1] - cys[i]) for i in range(len(stats) - 1)]
            row["max_consecutive_centroid_jump_cells"] = round(max(jumps), 3) if jumps else 0
            row["max_jump_at_frame"] = (jumps.index(max(jumps)) + 1) if jumps else ""
            # bbox growth relative to frame 0 solid bbox
            b0 = stats[0][2]["bbox"]
            exp = 0.0
            for sd in stats:
                bb = sd[2]["bbox"]
                if not bb or not b0: continue
                exp = max(exp, (b0[0] - bb[0]) / CELL_PX, (bb[2] - b0[2]) / CELL_PX, (b0[1] - bb[1]) / CELL_PX, (bb[3] - b0[3]) / CELL_PX)
            row["bbox_expansion_vs_first_cells"] = round(exp, 3)
            # downward progression / upward rebound of solid bottom & centroid
            run_min = cys[0]; rebound = 0.0
            for cy in cys[1:]:
                rebound = max(rebound, cy - run_min)
                run_min = min(run_min, cy)
            row["solid_cy_rebound_cells"] = round(max(0.0, rebound), 3)
            # first/last comparisons to static damage/ruin
            rid_static_dir = "SE" if (rid == "r53_courtyard_house" or dir_.endswith("_B")) else dir_
            if rid == "r53_courtyard_house": rid_static_dir = "SE"
            for label, idx, state in (("first", 0, "damaged"), ("last", len(stats) - 1, "ruin")):
                sf, rel = static_art(artman, rid, rid_static_dir, state)
                if sf is not None:
                    st = downscale_pm(load_rgba(sf)[0])
                    ds = diff(stats[idx][1], st)
                    row[label + "_vs_static_mean_abs"] = ds["mean"]
                    row[label + "_vs_static_px_gt8"] = ds["px_gt8"]
                    row[label + "_vs_static_bbox_centroid_delta_cells"] = round(
                        math.hypot(stats[idx][2]["centroid"][0] - mask_stats(st, 128)["centroid"][0],
                                   stats[idx][2]["centroid"][1] - mask_stats(st, 128)["centroid"][1]), 3)
                else:
                    row[label + "_vs_static_mean_abs"] = ""
                    row[label + "_vs_static_px_gt8"] = ""
                    row[label + "_vs_static_bbox_centroid_delta_cells"] = ""
        flags = []
        if not row["frame_count_ok"]: flags.append("frame_count")
        if not row["all_decode_ok"]: flags.append("decode")
        if not row["timeline_monotonic"]: flags.append("timeline_order")
        if abs(row["duration_sum"] - 2.9) > 0.005: flags.append("duration_sum")
        if row["min_margin_alpha128"] != "" and row["min_margin_alpha128"] < 2: flags.append("canvas_clip")
        if row["min_dust_area"] == 0: flags.append("blank_frame")
        if not row["sha_match_all"]: flags.append("sha_mismatch")
        if rid == "pottery_shop" and dir_ == "SE": flags.append("first_frame_damage_source_rejected")
        row["flags"] = ";".join(flags)
        cont_rows.append(row)
        if flags:
            for f in flags:
                rework.append({"sequence": seqkey, "group": group, "flag": f, "detail": ";".join(flags),
                               "recommendation": "redraw pottery damage and re-sync first frame" if f == "first_frame_damage_source_rejected" else "inspect flagged metric"})
    cols = []
    for r in frame_rows:
        for k in r:
            if k not in cols: cols.append(k)
    with open(OUT / "R1212_animation_frames.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=cols, extrasaction="ignore"); w.writeheader(); w.writerows(frame_rows)
    ccols = []
    for r in cont_rows:
        for k in r:
            if k not in ccols: ccols.append(k)
    with open(OUT / "R1212_animation_continuity.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=ccols, extrasaction="ignore"); w.writeheader(); w.writerows(cont_rows)
    if rework:
        with open(OUT / "R1212_animation_rework.csv", "w", newline="", encoding="utf-8-sig") as f:
            w = csv.DictWriter(f, fieldnames=list(rework[0].keys())); w.writeheader(); w.writerows(rework)
    else:
        with open(OUT / "R1212_animation_rework.csv", "w", newline="", encoding="utf-8-sig") as f:
            f.write("sequence,group,flag,detail,recommendation\n")
    print("frames", len(frame_rows), "sequences", len(cont_rows), "rework flags", len(rework))
    for r in cont_rows:
        print(r["sequence"], r["group"], "margin", r["min_margin_alpha128"], "jump", r.get("max_consecutive_centroid_jump_cells"),
              "exp", r.get("bbox_expansion_vs_first_cells"), "first_d", r.get("first_vs_static_mean_abs"), "last_d", r.get("last_vs_static_mean_abs"),
              "last_geo", r.get("last_vs_static_bbox_centroid_delta_cells"), "flags", r["flags"])


if __name__ == "__main__":
    main()
