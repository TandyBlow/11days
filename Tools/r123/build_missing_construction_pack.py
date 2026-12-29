"""Build R12.3 missing-construction-art supplement pack.

Compares the 36-combo formal residential/commercial catalog (from the earlier
R12.3 originals pack) with the 20 combos delivered in R123_Construction.zip,
then copies missing originals, builds a contact sheet and CSV/README.
"""
import csv
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageFont

PACK = r"C:\UnityLibs\r123\staging\R12.3_施工美术原图"
SRC_B = r"D:\others\TapTapGameJam\11days_r123\_incoming_art_b\extracted_g\R123_Construction"
OUT = sys.argv[1] if len(sys.argv) > 1 else r"C:\UnityLibs\r123\staging\R12.3_施工美术缺失补充"

FONT = r"C:\Windows\Fonts\msyh.ttc"
FONT_B = r"C:\Windows\Fonts\msyhbd.ttc"


def main():
    os.makedirs(OUT, exist_ok=True)
    originals_out = os.path.join(OUT, "originals")
    os.makedirs(originals_out, exist_ok=True)

    with open(os.path.join(SRC_B, "sources.csv"), encoding="utf-8-sig", newline="") as f:
        sources = list(csv.DictReader(f))
    delivered_paths = set(r["path"].replace("\\", "/") for r in sources)
    delivered_stems = set(os.path.splitext(os.path.basename(p))[0] for p in delivered_paths)

    with open(os.path.join(PACK, "building_catalog.csv"), encoding="utf-8-sig", newline="") as f:
        cat = list(csv.DictReader(f))

    # Which buildings have at least one delivered combo
    delivered_bids = set()
    for row in cat:
        rp = row["resource_path"].replace("\\", "/")
        stem = os.path.splitext(os.path.basename(rp))[0]
        if rp in delivered_paths or stem in delivered_stems:
            delivered_bids.add(row["building_id"])

    missing = []
    for row in cat:
        rp = row["resource_path"].replace("\\", "/")
        stem = os.path.splitext(os.path.basename(rp))[0]
        if rp in delivered_paths or stem in delivered_stems:
            continue
        bid = row["building_id"]
        kind = "可复用已有结构" if bid in delivered_bids else "缺少素材"
        missing.append((row, kind))

    # copy originals + build contact sheet thumbnail refs
    thumbs = []
    for i, (row, kind) in enumerate(missing, 1):
        src = os.path.join(PACK, "originals", row["building_id"], row["source_file"].split("/")[-1])
        if not os.path.exists(src):
            print("WARN original missing", src)
            continue
        dst_dir = os.path.join(originals_out, row["building_id"])
        os.makedirs(dst_dir, exist_ok=True)
        dst = os.path.join(dst_dir, os.path.basename(src))
        if not os.path.exists(dst):
            shutil.copyfile(src, dst)
        thumbs.append((i, row, dst))

    # CSV
    csv_path = os.path.join(OUT, "missing_construction.csv")
    with open(csv_path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["序号", "建筑ID", "中文名称", "分类", "逻辑占地宽", "逻辑占地高", "视觉占地宽", "视觉占地高",
                    "外观变体", "变体名称", "朝向", "朝向说明", "原始素材文件名", "原图文件", "工程资源路径",
                    "像素尺寸", "缺失类型", "已有同建筑施工图", "建议阶段数", "说明"])
        for i, (row, kind) in enumerate(missing, 1):
            ref = "v1/v2 已交付（fish_shop v1_o0/v1_o1/v2_o0/v2_o1）" if row["building_id"] == "fish_shop" else (
                "v1_o1 已交付（cafe）" if row["building_id"] == "cafe" else "")
            note = ""
            if kind == "缺少素材":
                note = "无任何专属施工图，需独立制作 01-03 三阶段"
            else:
                note = "同建筑已有专属施工图，可沿用结构做配色/朝向适配（o0/o1 为分别绘制，非镜像）"
            w.writerow([i, row["building_id"], row["name_cn"], row["category"], row["logical_w"], row["logical_h"],
                        row["visual_w"], row["visual_h"], row["variant"], row["variant_name"], row["orientation"],
                        row["orientation_note"], row["source_file"], "originals/" + row["building_id"] + "/" + os.path.basename(row["source_file"]), (row["resource_path"] if row["resource_path"].startswith("Assets/") else "Assets/Resources/" + row["resource_path"]),
                        row["png_size"], kind, ref, row["suggested_stages"], note])

    # contact sheet
    cols = 4
    cell_w, cell_h = 360, 330
    rows_n = (len(thumbs) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell_w + 24, rows_n * cell_h + 24), (238, 234, 224))
    d = ImageDraw.Draw(sheet)
    try:
        f_big = ImageFont.truetype(FONT_B, 20)
        f_small = ImageFont.truetype(FONT, 15)
        f_tiny = ImageFont.truetype(FONT, 13)
    except Exception:
        f_big = f_small = f_tiny = ImageFont.load_default()
    for i, row, path in thumbs:
        idx = i - 1
        x0 = 12 + (idx % cols) * cell_w
        y0 = 12 + (idx // cols) * cell_h
        d.rectangle([x0, y0, x0 + cell_w - 14, y0 + cell_h - 14], fill=(250, 248, 242), outline=(190, 182, 166), width=2)
        im = Image.open(path).convert("RGBA")
        bbox = im.getbbox()
        if bbox:
            im = im.crop(bbox)
        scale = min((cell_w - 60) / im.width, (cell_h - 120) / im.height, 1.0)
        im2 = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.LANCZOS)
        px = x0 + (cell_w - 14 - im2.width) // 2
        py = y0 + 8 + (cell_h - 110 - im2.height) // 2
        sheet.paste(im2, (px, py), im2)
        kind = missing[idx][1]
        tag_col = (176, 62, 48) if kind == "缺少素材" else (32, 108, 140)
        d.text((x0 + 12, y0 + cell_h - 106), f"#{i} {row['name_cn']}", font=f_big, fill=(40, 36, 32))
        d.text((x0 + 12, y0 + cell_h - 80), f"{row['building_id']}  {row['orientation']} {row['variant']}", font=f_small, fill=(70, 64, 58))
        d.text((x0 + 12, y0 + cell_h - 58), f"占地 {row['logical_w']}x{row['logical_h']} → 视觉 {row['visual_w']}x{row['visual_h']}", font=f_small, fill=(70, 64, 58))
        d.text((x0 + 12, y0 + cell_h - 36), kind, font=f_small, fill=tag_col)
    sheet_path = os.path.join(OUT, "contact_sheet.png")
    sheet.save(sheet_path)

    # needs_rework.csv
    rework_rows = []
    with open(os.path.join(SRC_B, "anchors.csv"), encoding="utf-8-sig", newline="") as f:
        anch = {r["path"]: r for r in csv.DictReader(f)}
    for r in sources:
        res = r["resource"]
        if not res.startswith(("r59_", "r60_")):
            continue
        ref = anch.get(f"sprites/{res}/04_reference.png", {})
        st = anch.get(f"sprites/{res}/01.png", {})
        try:
            rb = float(ref.get("base_width_est", 0))
            sb = float(st.get("base_width_est", 0))
        except Exception:
            rb, sb = 0.0, 0.0
        if rb > 0 and sb > 0 and (rb / sb < 0.6 or rb / sb > 1.6):
            rework_rows.append([res, r["path"], "参考图锚点数据异常/比例推导异常",
                                f"04_reference base_width_est={int(rb)}，01.png base_width_est={int(sb)}，推导缩放异常（{rb / sb:.2f}x），且该资源不属于正式 16 个经营建筑目录",
                                "确认是否属于正式施工范围；若是，请按 1200px 原始对照图重新标注 reference 锚点", "待美术确认"])
        else:
            rework_rows.append([res, r["path"], "范围外素材（非正式经营目录）",
                                "R59/R60 评审资源，不在正式经营建筑配置中；施工图未接入正式运行时",
                                "如需用于对应评审运行时，请确认建筑归属与尺寸基准", "待确认"])
    # formal delivered combos: alignment/scale to be verified in-engine; list as pending check item
    with open(os.path.join(OUT, "needs_rework.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(["序号", "素材/资源", "工程资源路径", "问题类型", "证据", "建议", "状态"])
        for i, row in enumerate(rework_rows, 1):
            w.writerow([i] + row)
        w.writerow([len(rework_rows) + 1, "正式目录已交付 14 个组合（20 组中的 14 组）", "Assets/Resources/R123/Construction/",
                    "待实机校准", "按 anchors.csv 自动计算锚点与缩放（k=ref_base/stage_base），尚未逐栋实机验收；B01 商铺门窗、B02 鱼店墙体、B03 长排屋/公寓高度、B04 摊位围栏/窑身/餐厅门窗/咖啡馆底板为重点关注项",
                    "实机同机位测试后补充返修结论", "待实机检查"])
    print("missing", len(missing), "thumbs", len(thumbs), "rework", len(rework_rows))


if __name__ == "__main__":
    main()
