# -*- coding: utf-8 -*-
"""R12.1.3 pottery collapse A/B/C audit against formal damaged/ruin and old sequence."""
import hashlib
import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"
CM = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
AR = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
OUT = ROOT / "_r1213/audit/pottery"
OUT.mkdir(parents=True, exist_ok=True)
DEST = ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_destruction/destroy"


def load(p, size=None):
    im = Image.open(p).convert("RGBA")
    if size:
        im = im.resize(size, Image.LANCZOS)
    return im


def comp(im):
    bg = Image.new("RGBA", im.size, (245, 245, 240, 255))
    return Image.alpha_composite(bg, im).convert("RGB")


def rgba(im):
    return np.array(im)


def mask_stats(a):
    m = a[:, :, 3] >= 128
    ys, xs = np.where(m)
    if len(xs) == 0:
        return {"alpha_px": 0}
    return {"alpha_px": int(m.sum()), "bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
            "cx": round(float(xs.mean()), 2), "cy": round(float(ys.mean()), 2),
            "top": int(ys.min()), "bottom": int(ys.max())}


def diff_stats(a, b):
    if a.shape != b.shape:
        return {"shape_mismatch": [list(a.shape), list(b.shape)]}
    ma = a[:, :, 3] >= 128
    mb = b[:, :, 3] >= 128
    inter = int((ma & mb).sum()); uni = int((ma | mb).sum())
    rgb = np.abs(a[:, :, :3].astype(np.int16) - b[:, :, :3].astype(np.int16)).max(axis=2)
    both = ma & mb
    changed = (rgb > 20) & (both | (ma != mb))
    return {
        "alpha_iou": round(inter / max(1, uni), 4),
        "alpha_changed_px": int((ma != mb).sum()),
        "rgb_changed_px": int(changed.sum()),
        "changed_ratio": round(float(changed.sum()) / max(1, int((ma | mb).sum())), 4),
        "rgb_mae_both": round(float(rgb[both].mean()) if both.any() else 0.0, 2),
    }


def main():
    cm = json.loads(CM.read_text(encoding="utf-8-sig"))
    sd = cm["sequences"]["pottery_shop"]["SE"]
    frames = sd["frames"]
    print("pottery sd keys", list(sd.keys()), "frames", len(frames))
    orig_paths = [AR / f["file"] for f in frames]
    A = [load(p) for p in orig_paths]
    new1 = load(EXT / "animation/0001.png")
    new2 = load(EXT / "Optional/0011.png")
    size = A[0].size
    new1 = new1.resize(size, Image.LANCZOS)
    new2 = new2.resize(size, Image.LANCZOS)
    B = [new1] + [A[1]] + A[2:]
    C = [new1, new2] + A[2:]
    fdam = load(DEST / "d10_destroy_pottery_shop_damaged_SE_000.png", size)
    fruin = load(DEST / "d10_destroy_pottery_shop_ruin_SE_000.png", size)
    # save sheet: rows
    tiles = [("A f0", A[0]), ("A f1", A[1]), ("A f2", A[2]), ("A f3", A[3]), ("A f10", A[10]), ("A f20", A[20]), ("A f31", A[31]), ("A f32", A[32]),
             ("B f0 new1", B[0]), ("B f1 old A1", B[1]), ("B f2 A2", B[2]), ("C f0 new1", C[0]), ("C f1 opt0011", C[1]), ("C f2 A2", C[2]),
             ("formal damaged", fdam), ("formal ruin", fruin)]
    W, H = 360, 360
    cols = 4
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (W * cols, H * rows), (230, 230, 225))
    dr = ImageDraw.Draw(sheet)
    for i, (label, im) in enumerate(tiles):
        t = comp(im).resize((W, H), Image.LANCZOS)
        x, y = (i % cols) * W, (i // cols) * H
        sheet.paste(t, (x, y))
        dr.rectangle([x + 3, y + 3, x + 210, y + 24], fill=(20, 20, 20))
        dr.text((x + 8, y + 7), label, fill=(255, 255, 255))
    sheet.save(OUT / "pottery_sheet.jpg", quality=90)
    # metric comparisons
    ra = [rgba(x) for x in A]
    rb = [rgba(x) for x in B]
    rc = [rgba(x) for x in C]
    rd = rgba(fdam); rr = rgba(fruin)
    rec = {"schema": "r1213-pottery-audit-1", "size": list(size), "duration": sd.get("durationSeconds"),
           "frameCount": len(frames), "timing": [(f["frame"], f["t"], f["duration"]) for f in frames[:4]],
           "A_f0_vs_formal_damaged": diff_stats(ra[0], rd),
           "A_f31_vs_A_f32": diff_stats(ra[31], ra[32]),
           "A_f32_vs_formal_ruin": diff_stats(ra[32], rr),
           "new1_vs_A_f0": diff_stats(rb[0], ra[0]),
           "new1_vs_formal_damaged": diff_stats(rb[0], rd),
           "A_f1_vs_formal_damaged": diff_stats(ra[1], rd),
           "opt0011_vs_A_f1": diff_stats(rc[1], ra[1]),
           "opt0011_vs_new1": diff_stats(rc[1], rb[0]),
           "B_f1_vs_new1": diff_stats(rb[1], rb[0]),
           "B_f2_vs_B_f1": diff_stats(rb[2], rb[1]),
           "C_f2_vs_C_f1": diff_stats(rc[2], rc[1]),
           "new1_vs_A_f2": diff_stats(rb[0], ra[2]),
           "opt0011_vs_A_f2": diff_stats(rc[1], ra[2]),
           "A_f0_f1_f2_vs_formal_damaged": [diff_stats(ra[i], rd) for i in range(3)],
           "stats_A_first": [mask_stats(ra[i]) for i in (0, 1, 2, 3)],
           "stats_B_first": [mask_stats(rb[i]) for i in (0, 1, 2)],
           "stats_C_first": [mask_stats(rc[i]) for i in (0, 1, 2)],
           "stats_formal": {"damaged": mask_stats(rd), "ruin": mask_stats(rr), "end": mask_stats(ra[32])},
           }
    # all frame step diffs for jump detection (A and C)
    rec["A_step_changed"] = [diff_stats(ra[i], ra[i + 1])["changed_ratio"] for i in range(len(ra) - 1)]
    rec["C_step_changed"] = [diff_stats(rc[i], rc[i + 1])["changed_ratio"] for i in range(len(rc) - 1)]
    rec["B_step_changed"] = [diff_stats(rb[i], rb[i + 1])["changed_ratio"] for i in range(len(rb) - 1)]
    # formal damaged is 1200; save comparison crops formal and new1 side-by-side
    fs = Image.new("RGB", (720 * 2, 720), (240, 240, 235))
    fs.paste(comp(fdam).resize((720, 720), Image.LANCZOS), (0, 0))
    fs.paste(comp(new1).resize((720, 720), Image.LANCZOS), (720, 0))
    fs.save(OUT / "formal_damaged_vs_new1.jpg", quality=90)
    (OUT / "R1213_pottery_audit.json").write_text(json.dumps(rec, ensure_ascii=False, indent=2), encoding="utf-8")
    for k in ("A_f0_vs_formal_damaged", "A_f32_vs_formal_ruin", "new1_vs_A_f0", "new1_vs_formal_damaged",
              "A_f1_vs_formal_damaged", "opt0011_vs_A_f1", "opt0011_vs_new1", "B_f1_vs_new1", "B_f2_vs_B_f1",
              "C_f2_vs_C_f1", "new1_vs_A_f2", "opt0011_vs_A_f2"):
        print(k, rec[k])
    print("A steps", rec["A_step_changed"][:6], "max", max(rec["A_step_changed"]))
    print("B steps", rec["B_step_changed"][:6], "max", max(rec["B_step_changed"]))
    print("C steps", rec["C_step_changed"][:6], "max", max(rec["C_step_changed"]))
    print("stats A", rec["stats_A_first"])
    print("stats formal", rec["stats_formal"])


if __name__ == "__main__":
    main()
