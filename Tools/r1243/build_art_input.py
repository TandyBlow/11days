# -*- coding: utf-8 -*-
"""Collect missing construction stage inputs into art_input.zip (no fake stages)."""
import csv, hashlib, json, os, shutil, sys, zipfile
from PIL import Image, ImageDraw

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
TASK = r"G:\我的云端硬盘\11days-review\02_开发任务"
ORIG = os.path.join(TASK, "R12.3_施工美术原图", "originals")
ORIG2 = os.path.join(TASK, "R12.3_施工美术缺失补充", "originals")
FOOT = os.path.join(TASK, "R12.3_施工美术原图", "footprint")
OUT = os.path.join(ROOT, "_r1243art", "art_input")
ZIP = os.path.join(ROOT, "_r1243art", "art_input.zip")
CONSTR = os.path.join(ROOT, "Assets", "Resources", "R123", "Construction")

ENTRIES = [
    ("row_house", "", "row_house/Sprite_Resident_04_01.png", "footprint_06_row_house.jpg", ["04"], "row_house"),
    ("garden_cabin", "", "garden_cabin/r54_green_house_6x6.png", "footprint_02_garden_cabin.jpg", ["04"], "garden_cabin"),
    ("bakery", "", "bakery/r54_bakery_6x6.png", "footprint_10_bakery.jpg", ["04"], "bakery"),
    ("apartment", "", "apartment/apartment.png", "footprint_08_apartment.jpg", ["04"], "apartment"),
    ("coastal_restaurant", "", "coastal_restaurant/Sprite_Commercial_06_01.png", "footprint_16_coastal_restaurant.jpg", ["04", "05"], "coastal_restaurant"),
    ("courtyard_house", "", "courtyard_house/r53_warp04_8x8.png", "footprint_05_courtyard_house.jpg", ["04", "05"], "courtyard_house"),
    ("villa", "", "villa/r54_garden_house_8x8.png", "footprint_07_villa.jpg", ["04", "05"], "villa"),
]
for v in ("v0_o0", "v0_o1", "v1_o0", "v1_o1", "v2_o0", "v2_o1"):
    vv = v.replace("_", "_")
    ENTRIES.append(("cafe", v, "cafe/r56_cafe_%s.png" % vv, "footprint_14_cafe.jpg", ["04"], "cafe/" + vv))


def find_orig(rel):
    for root in (ORIG, ORIG2):
        p = os.path.join(root, rel)
        if os.path.exists(p):
            return p
    return None


def floor_diamond(w, h, size):
    W, H = size
    fw, fh = w, h
    dw = min(W * 0.72, H * 0.8 * 2.0 * (fw / max(fw + fh, 1.0)))
    dw = max(dw, 80)
    dh = dw * 0.5
    cx = W * 0.5
    by = H * (1.0 - 0.0417)
    tx = cx - (fw - fh) * 0.0
    top = by - dh
    pts = [(cx, by), (cx + dw * 0.5, top + dh * 0.5), (cx, top), (cx - dw * 0.5, top + dh * 0.5)]
    return pts, (cx, by)


def main():
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    os.makedirs(OUT)
    cfg = json.load(open(os.path.join(ROOT, "Assets", "Resources", "R123", "construction_config.json"), encoding="utf-8-sig"))
    wmap = json.load(open(os.path.join(ROOT, "Assets", "Resources", "EconomyR3", "watercolor_building_map.json"), encoding="utf-8-sig"))
    vis = {e["id"]: (int(e.get("visualWidth", 4)), int(e.get("visualHeight", 4))) for e in wmap.get("entries", [])}
    rows = []
    for bid, var, orig_rel, foot_name, need, stage_dir in ENTRIES:
        key = bid + ("_" + var if var else "")
        dst = os.path.join(OUT, "missing", key)
        os.makedirs(os.path.join(dst, "stages"), exist_ok=True)
        os.makedirs(os.path.join(dst, "grid"), exist_ok=True)
        op = find_orig(orig_rel)
        entry = cfg["variants"][bid][var] if var else cfg["buildings"][bid]
        sdir = os.path.join(CONSTR, stage_dir)
        stages = {}
        for n in ("01", "02", "03"):
            sp = os.path.join(sdir, n + ".png")
            if not os.path.exists(sp):
                raise RuntimeError("missing adjacent stage " + sp)
            shutil.copyfile(sp, os.path.join(dst, "stages", n + ".png"))
            if n == "03":
                im = Image.open(sp)
                anchor = entry["sprites"][-1]
                stages[n] = {"path": os.path.relpath(sp, ROOT).replace("\\", "/"),
                             "size": [im.width, im.height], "anchor": anchor.get("anchor"),
                             "scale": anchor.get("scale"), "ref_base_width": entry.get("ref_base_width")}
        targets = ["Assets/Resources/R123/Construction/%s/%s.png" % (stage_dir, n) for n in need]
        rec = {
            "building_id": bid, "variant": var or None, "stage_dir": stage_dir,
            "missing_states": need, "target_paths": targets,
            "template_03": stages["03"],
            "construction_config_entry": entry,
            "logical_footprint": [entry.get("ref_base_width")],
            "visual_footprint_wh": list(vis.get(bid, (4, 4))),
            "required_before_config_update": {
                "sprites_append": targets, "stages_value": 4 if need == ["04"] else 5,
                "rules_note": "4/5段由 manual.stage_area_rules 与运行时 build_stages 决定；不得复制03冒充04/05"
            },
            "status": "missing_not_delivered",
        }
        ow, oh = vis.get(bid, (4, 4))
        if op:
            shutil.copyfile(op, os.path.join(dst, "original.png"))
            im = Image.open(op).convert("RGBA")
            dr = ImageDraw.Draw(im, "RGBA")
            pts, anchor = floor_diamond(ow, oh, im.size)
            dr.polygon(pts, fill=(255, 60, 60, 36), outline=(230, 30, 30, 230))
            cx, by = anchor
            dr.ellipse((cx - 7, by - 7, cx + 7, by + 7), fill=(30, 120, 255, 240))
            for k in range(1, max(ow, oh) + 1):
                t = k / float(max(ow, oh))
                dr.line([(cx - im.width * 0.36 * t, by - im.height * 0.18 * t), (cx + im.width * 0.36 * (1 - t), by - im.height * 0.18 * (1 - t))], fill=(230, 30, 30, 110), width=2)
            im.save(os.path.join(dst, "grid", "overlay_grid.png"))
            rec["original"] = os.path.relpath(op, TASK).replace("\\", "/")
        fp = os.path.join(FOOT, foot_name)
        if os.path.exists(fp):
            ext = os.path.splitext(foot_name)[1]
            shutil.copyfile(fp, os.path.join(dst, "grid", "footprint_reference" + ext))
        json.dump(rec, open(os.path.join(dst, "target.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=2)
        rows.append({"key": key, "building_id": bid, "variant": var, "missing_states": "|".join(need),
                     "target_paths": "|".join(targets), "template_03_size": "x".join(map(str, stages["03"]["size"])),
                     "template_anchor": stages["03"]["anchor"], "template_scale": stages["03"]["scale"],
                     "original": rec.get("original", ""), "status": "missing_not_delivered"})

    with open(os.path.join(OUT, "missing_list.csv"), "w", encoding="utf-8-sig", newline="") as f:
        wr = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        wr.writeheader()
        wr.writerows(rows)
    readme = """# R12.4.3 缺图绘制输入包（art_input）

本包只收集缺图所需的原画、网格参考、相邻阶段 01–03 和尺寸锚点，**没有生成或接入 04/05 阶段图**。
`construction_config.json` 的 4/5 段逻辑保留，但 04/05 仍缺失，不得用复制 03 的方式冒充。

## 缺少的建筑施工阶段图（16 项）

| 建筑/变体 | 缺失文件 | 03 模板画布 | anchor | scale |
|---|---|---|---|---|
"""
    for r in rows:
        readme += "| %s | %s | %s | %s | %s |\n" % (r["key"], r["missing_states"], r["template_03_size"], r["template_anchor"], r["template_scale"])
    readme += """
## 每个子目录内容

- `original.png`：该建筑/变体正式水彩原画（不覆盖原画）。
- `stages/01.png`–`03.png`：现有相邻阶段，作为画布、PPU、画风与接地锚点模板。
- `grid/overlay_grid.png`：原画 1200×1200 上的视觉占地菱形与锚点参考。
- `grid/footprint_reference.jpg`：R12.3 原始占地网格参考。
- `target.json`：确切缺失路径、construction_config 条目、所需 stages 值、尺寸/锚点/scale。

## 8 个正式目录占位条目核查

`watercolor_building_map.json` 已将 `well / apartment / clock_tower / ranch / orchard / fishery / clinic / market`
映射到 `Assets/Resources/R116/Prefabs/<id>`；正式原画来自云盘
`R11.6-D_八项建筑补绘_20261225/R116D.zip`（sha 见 assets.md）。包内 `notes/formal_placeholders.md` 记录核查口径。
运行时可见性由 R12.4.3 场景 `r1243_art` 输出核对。
"""
    os.makedirs(os.path.join(OUT, "notes"), exist_ok=True)
    open(os.path.join(OUT, "README.md"), "w", encoding="utf-8").write(readme)
    open(os.path.join(OUT, "notes", "formal_placeholders.md"), "w", encoding="utf-8").write(
        "# 正式目录 8 个旧占位条目\n\n"
        "map 映射: R116/Prefabs/{well,apartment,clock_tower,ranch,orchard,fishery,clinic,market}\n"
        "原画来源: R11.6-D_八项建筑补绘_20261225/R116D.zip\n"
        "本轮不删除、不改经济/占地；运行时逐项检查是否可见占位。若仍为占位则登记为未交付。\n")
    if os.path.exists(ZIP):
        os.remove(ZIP)
    with zipfile.ZipFile(ZIP, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for base, _, files in os.walk(OUT):
            for fn in files:
                fp = os.path.join(base, fn)
                z.write(fp, os.path.relpath(fp, OUT).replace("\\", "/"))
    total = sum(os.path.getsize(os.path.join(b, f)) for b, _, fs in os.walk(OUT) for f in fs)
    print("files", sum(len(fs) for _, _, fs in os.walk(OUT)), "raw_mb", round(total / 1048576, 2),
          "zip_mb", round(os.path.getsize(ZIP) / 1048576, 2))


if __name__ == "__main__":
    main()
