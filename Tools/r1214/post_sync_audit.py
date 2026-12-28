# -*- coding: utf-8 -*-
"""Post-install Art03 audit on installed frames: premultiplied deltas, endpoints vs formal static, contact sheets."""
import csv, hashlib, json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1214/audit"
ART03 = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
RIDS = ["bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house"]


def downscale_pm(path):
    im = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if im.shape[2] == 3:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2BGRA)
    rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba[:, :, 3:4] / 255.0
    pm = np.concatenate([rgba[:, :, :3] * a, rgba[:, :, 3:4]], axis=2)
    w = cv2.resize(pm, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.clip(np.concatenate([rgb, alpha], axis=2), 0, 255)).astype(np.uint8)


def pm(rgba):
    a = rgba[:, :, 3:4].astype(np.float32) / 255.0
    return np.concatenate([rgba[:, :, :3].astype(np.float32) * a, rgba[:, :, 3:4].astype(np.float32)], axis=2)


def delta(a, b):
    d = np.abs(pm(a) - pm(b))
    return {"rgb_pm_mean": round(float(d[:, :, :3].mean()), 4),
            "weighted": round(float((d[:, :, :3].sum(axis=2) * (a[:, :, 3].astype(np.float32) / 255.0)).mean()), 3)}


def diff_stats(a, b):
    d = np.abs(a.astype(np.int16) - b.astype(np.int16))
    return {"mean_abs": round(float(d.mean()), 4), "max": int(d.max()), "px_gt8": int((d.max(axis=2) > 8).sum())}


def on_white(rgba, size=324):
    im = Image.fromarray(rgba, "RGBA")
    bg = Image.new("RGBA", im.size, (255, 255, 255, 255))
    bg.alpha_composite(im)
    return bg.convert("RGB").resize((size, size), Image.LANCZOS)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    art = json.loads((ROOT / "Assets/Resources/Day10R7/art01_manifest.json").read_text(encoding="utf-8-sig"))
    man = json.loads(MAN.read_text(encoding="utf-8-sig"))
    rep = {"schema": "r1214-post-sync-audit-1", "buildings": {}}
    cdir = OUT / "contacts_installed"
    cdir.mkdir(parents=True, exist_ok=True)
    for rid in RIDS:
        s = man["sequences"][rid]["SE"]
        arrs = [cv2.cvtColor(cv2.imread(str(ART03 / f["file"]), cv2.IMREAD_UNCHANGED), cv2.COLOR_BGRA2RGBA) for f in s["frames"]]
        states = art["buildings"][rid]["states"]["SE"]
        dmg = downscale_pm(ART01 / states["damaged"])
        ruin = downscale_pm(ART01 / states["ruin"])
        hold = [i for i in range(1, 33) if s["frames"][i]["sha256"] == s["frames"][-1]["sha256"]]
        deltas = [dict(delta(arrs[i - 1], arrs[i]), from_idx=i - 1, to_idx=i,
                       from_frame=s["frames"][i - 1]["frame"], to_frame=s["frames"][i]["frame"],
                       t=s["frames"][i]["t"]) for i in range(1, 33)]
        rec = {
            "first_vs_formal_damaged": diff_stats(arrs[0], dmg),
            "last_vs_formal_ruin": diff_stats(arrs[-1], ruin),
            "all_ruin_holds_equal_last": all(arrs[i].tobytes() == arrs[-1].tobytes() for i in hold),
            "first_step": deltas[0], "last_pre_hold_step": deltas[hold[0] - 1],
            "ruin_hold_from_idx": hold[0] - 1,
            "top_deltas": sorted(deltas, key=lambda x: x["rgb_pm_mean"], reverse=True)[:5],
            "max_delta_after_hold": max(d["rgb_pm_mean"] for d in deltas[hold[0]:]) if hold else None,
        }
        # largest non-adjacent jump check: top deltas frame numbers
        rep["buildings"][rid] = rec
        idxs = [("formal damaged", dmg), ("f0 synced", arrs[0]), ("f1", arrs[1]), ("f10", arrs[10]),
                ("f20", arrs[20]), ("f27", arrs[27]), ("f28 ruin hold", arrs[28]), ("formal ruin", ruin)]
        w, h, lab = 324, 324, 22
        sheet = Image.new("RGB", (w * len(idxs), h + lab), (245, 245, 245))
        dr = ImageDraw.Draw(sheet)
        for k, (name, a) in enumerate(idxs):
            sheet.paste(on_white(a), (k * w, lab))
            fr = s["frames"][int(name[1:])]["frame"] if name.startswith("f") and name[1:].isdigit() else ""
            dr.text((k * w + 6, 4), name + ((" x" + str(fr)) if fr else ""), fill=(20, 20, 20))
        sheet.save(cdir / (rid + ".jpg"), quality=88)
        print(rid, "first_vs_dmg", rec["first_vs_formal_damaged"], "last_vs_ruin", rec["last_vs_formal_ruin"],
              "first_step", rec["first_step"]["rgb_pm_mean"], "last_pre_hold", rec["last_pre_hold_step"]["rgb_pm_mean"],
              "top", [(x["from_frame"], x["to_frame"], x["rgb_pm_mean"]) for x in rec["top_deltas"][:3]],
              "max_after_hold", rec["max_delta_after_hold"])
    (OUT / "R1214_post_sync_audit.json").write_text(json.dumps(rep, ensure_ascii=False, indent=1), encoding="utf-8")
    with open(OUT / "R1214_jump_audit.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=["rid", "rank", "from_frame", "to_frame", "from_idx", "to_idx", "t", "rgb_pm_mean", "weighted"])
        w.writeheader()
        for rid, r in rep["buildings"].items():
            for rank, d in enumerate(r["top_deltas"], 1):
                w.writerow(dict(rid=rid, rank=rank, **d))


if __name__ == "__main__":
    main()
