# -*- coding: utf-8 -*-
"""Stage R12.1.3 delivery media: webp conversion of runtime shots and audit copies."""
import json, shutil, sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
NAME = (ROOT / "_r1213/delivery_final/_current.txt").read_text(encoding="utf-8-sig").strip()
D = ROOT / "_r1213/delivery_final" / NAME


def webp(src, dst, q=86, maxlen=1600):
    dst.parent.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGB")
    if max(im.size) > maxlen:
        r = maxlen / max(im.size)
        im = im.resize((round(im.size[0] * r), round(im.size[1] * r)), Image.LANCZOS)
    im.save(dst, "WEBP", quality=q, method=4)


def copy(src, dst):
    if not src.exists():
        print("missing", src)
        return
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def main():
    # 01 asset audit
    copy(ROOT / "_r1213/work/R1213_asset_audit.csv", D / "01_素材审计/R1213_asset_audit.csv")
    copy(ROOT / "_r1213/work/R1213_asset_audit_summary.json", D / "01_素材审计/R1213_asset_audit_summary.json")
    copy(ROOT / "_r1213/work/contact.png", D / "01_素材审计/R1213_asset_audit_contact.png")

    # 12 day10 audit
    a12 = D / "12_第十日返修素材审计"
    for f in ("_r1213/audit/static/R1213_static_audit.csv", "_r1213/audit/static/R1213_static_audit_summary.json",
              "_r1213/out/R1213_day10_asset_mapping.csv", "_r1213/out/R1213_day10_install_log.csv",
              "_r1213/out/R1213_day10_install_summary.json", "_r1213/out/R1213_pottery_install.json",
              "_r1213/out/R1213_r73_house_mapping.csv", "_r1213/out/R1213_r73_socket_alignment.json",
              "_r1213/audit/r73/R1213_r73_audit.json", "_r1213/audit/r73/R1213_r73_door_audit.csv",
              "_r1213/audit/r73/21_base_r53_warp04_sheet.jpg", "_r1213/audit/warp04/warp04_sheet.jpg",
              "_r1213/audit/pottery/R1213_pottery_audit.json", "_r1213/day10_input_extract.json"):
        copy(ROOT / f, a12 / Path(f).name)
    for i in range(1, 24):
        sub = "R%02d" % i
        for fn in ("sheet.jpg", "alpha_overlay.png", "diff_heatmap.png", "ground_grid_overlay.png"):
            p = ROOT / "_r1213/audit/static" / sub / fn
            if p.exists():
                copy(p, a12 / "cards" / sub / fn)
    # R73 per-key sheets and old/new open compared
    for p in sorted((ROOT / "_r1213/audit/r73").glob("*.jpg")):
        copy(p, a12 / "r73" / p.name)

    # 13 static runtime screenshots (all 23 items, webp)
    sroot = ROOT / "_r1213/run/shots/images/static"
    for p in sorted(sroot.glob("*.png")):
        webp(p, D / "13_受损与废墟实机对照/runtime_webp" / (p.stem + ".webp"))
    for p in sorted((ROOT / "_r1213/run/shots/images/town").glob("*.png")):
        webp(p, D / "13_受损与废墟实机对照/town_webp" / (p.stem + ".webp"))
    copy(ROOT / "_r1213/run/shots/r1213_shots.json", D / "13_受损与废墟实机对照/r1213_shots.json")

    # 14 house door/runtime shots (all 85 webp) + evidence json (trimmed full json)
    hroot = ROOT / "_r1213/run/houses/shots/houses"
    for p in sorted(hroot.glob("*.png")):
        webp(p, D / "14_住宅开门与出生/runtime_webp" / (p.stem + ".webp"))
    copy(ROOT / "_r1213/run/houses/r1213_houses.json", D / "14_住宅开门与出生/r1213_houses.json")
    copy(ROOT / "_r1213/run/houses/result_r1213_houses.json", D / "14_住宅开门与出生/result_r1213_houses.json")
    copy(ROOT / "_r1213/run/houses/_run.json", D / "14_住宅开门与出生/_run.json")

    # 15 pottery: keyframe sheet + audit images
    p15 = D / "15_陶艺店倒塌连续性"
    for f in ("_r1213/audit/pottery/pottery_sheet.jpg", "_r1213/audit/pottery/pottery_first_compare.png",
              "_r1213/audit/pottery/formal_damaged_vs_new1.jpg", "_r1213/audit/pottery/R1213_pottery_audit.json",
              "_r1213/out/R1213_pottery_install.json", "_r1213/run/day10/r1213_day10.json"):
        copy(ROOT / f, p15 / Path(f).name)
    frames = sorted((ROOT / "Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE").glob("0*.png"))
    picks = [frames[0], frames[1], frames[2], frames[10], frames[16], frames[22], frames[28], frames[29], frames[32]]
    if picks:
        ims = [Image.open(p).convert("RGBA") for p in picks]
        w, h = ims[0].size
        sheet = Image.new("RGB", (w * 3, h * 3), (240, 236, 224))
        for i, im in enumerate(ims):
            bg = Image.new("RGB", im.size, (240, 236, 224))
            bg.paste(im, (0, 0), im)
            sheet.paste(bg, ((i % 3) * w, (i // 3) * h))
        sheet.save(p15 / "pottery_keyframes_0001_0174.jpg", quality=90)

    # 16 dense / gallery
    for p in sorted((ROOT / "_r1213/run/dense/images/dense").glob("*.png")):
        webp(p, D / "16_高密度战斗视觉/dense_webp" / (p.stem + ".webp"))
    copy(ROOT / "_r1213/run/dense/r1213_dense.json", D / "16_高密度战斗视觉/r1213_dense.json")
    copy(ROOT / "_r1213/run/dense/_run.json", D / "16_高密度战斗视觉/_run.json")
    for p in sorted((ROOT / "_r1213/run/r73gallery/gal").glob("*.jpg"))[:0]:
        pass

    # 18 33-frame pottery input pack
    p18 = D / "18_剩余外部美术需求/pottery_remake_input_33frames"
    for p in frames:
        copy(p, p18 / p.name)
    copy(ROOT / "Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE/0001.png", p18 / "0001.png")
    print("staged", D)


if __name__ == "__main__":
    main()
