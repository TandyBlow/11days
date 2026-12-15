# -*- coding: utf-8 -*-
"""Assemble the offline R56 review package (Chinese index.html, shots, sprites, sources)."""
import glob
import html
import json
import math
import shutil
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import ROOT, WORK, SPR, ICONS, CLOUD, SRC_CLOUD, SHOPS, VARIANTS, GRID_ANGLE, HALF_CELL_PX

FINAL = ROOT / "_simshots/r56/final"
INTERACT = ROOT / "_simshots/r56/interact"
REC = ROOT / "_simshots/r56/record_final"
MET = WORK / "out"
REV = CLOUD / "R56_商业街评审"
FONT = "C:/Windows/Fonts/msyhbd.ttc"
LABELS = {
    "ridge": "屋脊", "roof_rake_left": "主屋顶左山墙", "eave_left": "左屋檐", "eave_right": "右屋檐",
    "eave_beam_left": "左檐梁", "wall_base_left": "左墙脚", "wall_base_right": "右墙脚",
    "threshold": "门槛", "window_frame": "窗框", "window_sill": "窗台",
}
FEAT_ORDER = ["ridge", "roof_rake_left", "eave_left", "eave_right", "eave_beam_left",
              "wall_base_left", "wall_base_right", "threshold", "window_frame", "window_sill"]

SHOP_SHOTS = {
    "01": "single_r56_flower_shop", "02": "single_r56_cafe", "03": "single_r56_fish_shop",
    "04": "single_r56_fruit_shop", "05": "single_r56_grocery", "06": "single_r56_bookstore",
}
VARIANT_NAMES = {
    "01": ["基础原画", "蓝紫花系", "暖红花系"],
    "02": ["基础原画", "青绿条纹", "靛蓝条纹"],
    "03": ["基础原画", "翡翠暖帘", "茜色暖帘"],
    "04": ["基础原画", "青绿条纹", "莓红条纹"],
    "05": ["基础原画", "赤陶窗板", "橄榄窗板"],
    "06": ["基础原画", "玫瑰紫藤", "天蓝紫藤"],
}


def font(sz):
    try:
        return ImageFont.truetype(FONT, sz)
    except Exception:
        return ImageFont.load_default()


def ensure_dir(p):
    p.mkdir(parents=True, exist_ok=True)


def save_jpg(src, dst, quality=87, max_w=None):
    im = Image.open(src).convert("RGB")
    if max_w and im.width > max_w:
        im = im.resize((max_w, round(im.height * max_w / im.width)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality)


def fit_cell(im, w, h, bg=(245, 242, 233)):
    im = im.convert("RGBA")
    im.thumbnail((w, h), Image.LANCZOS)
    cell = Image.new("RGB", (w, h), bg)
    cell.paste(im, ((w - im.width) // 2, (h - im.height) // 2), im if im.mode == "RGBA" else None)
    return cell


def composite_on(im, bg=(245, 242, 233)):
    b = Image.new("RGBA", im.size, bg + (255,))
    return Image.alpha_composite(b, im.convert("RGBA"))


def crop_alpha(im, pad=26):
    im = im.convert("RGBA")
    bb = im.getbbox()
    if bb:
        im = im.crop((max(0, bb[0] - pad), max(0, bb[1] - pad), min(im.width, bb[2] + pad), min(im.height, bb[3] + pad)))
    return im


def load_meta(name):
    return json.loads((MET / name).read_text(encoding="utf-8"))


def threshold_uv(features):
    th = next((r for r in features if r["name"] == "threshold"), None)
    if th is None:
        th = next(r for r in features if r["name"] == "wall_base_right")
    cx = (th["p0"][0] + th["p1"][0]) / 2.0
    cy = (th["p0"][1] + th["p1"][1]) / 2.0
    s = (1150.0 - cy) / (HALF_CELL_PX * 0.5)
    d = (cx - 600.0) / HALF_CELL_PX
    return (s + d) / 2.0, (s - d) / 2.0


def build_compare_sheets():
    ensure_dir(REV / "buildings")
    for key, cfg in SHOPS.items():
        tag = cfg["tag"]
        orig = Image.open(SRC_CLOUD / cfg["src"])
        fixed = Image.open(SPR / f"{tag}_v0_o0.png")
        shots = [
            ("原画（透明 PNG，相对链接原文件）", None),
            ("校正透明精灵 v0_o0", None),
            ("实机单栋（日间）", FINAL / f"{SHOP_SHOTS[key]}.png"),
            ("实机 F6 网格叠加", FINAL / f"{SHOP_SHOTS[key]}_grid.png"),
            ("局部放大对照", FINAL / f"{SHOP_SHOTS[key]}_zoom.png"),
        ]
        cw, ch = 640, 400
        sheet = Image.new("RGB", (cw * 3, 60 + ch * 2 + 16), (22, 24, 28))
        dr = ImageDraw.Draw(sheet)
        f = font(24)
        fs = font(17)
        title = f"{key} {cfg['display']} · 占地 {cfg['cells'][0]}×{cfg['cells'][1]} · 入口：{'右侧' if cfg['entrance'] == 'right' else '左侧'}"
        dr.text((18, 14), title, font=f, fill=(240, 244, 250))
        for i, (label, path) in enumerate(shots):
            x = (i % 3) * cw
            y = 60 + (i // 3) * (ch + 8)
            if i == 0:
                cell = fit_cell(crop_alpha(orig), cw - 12, ch - 34)
            elif i == 1:
                cell = fit_cell(crop_alpha(fixed), cw - 12, ch - 34)
            else:
                cell = fit_cell(Image.open(path), cw - 12, ch - 34)
            sheet.paste(cell, (x + 6, y + 30))
            dr.text((x + 14, y + 4), label, font=fs, fill=(214, 222, 232))
        # 6th panel: variants
        x = 2 * cw
        y = 60 + ch + 8
        vimgs = [Image.open(SPR / f"{tag}_v{v}_o0.png") for v in range(VARIANTS)]
        pw = (cw - 24) // 3
        for v, vi in enumerate(vimgs):
            cell = fit_cell(crop_alpha(vi, 16), pw - 4, ch - 36)
            sheet.paste(cell, (x + 8 + v * pw, y + 30))
            dr.text((x + 14 + v * pw, y + 4), f"v{v} {VARIANT_NAMES[key][v]}", font=fs, fill=(214, 222, 232))
        out = REV / "buildings" / f"{key}_{tag}_compare.jpg"
        sheet.save(out, quality=88)


def build_shots():
    ensure_dir(REV / "shots")
    names = [
        "street_close_day", "street_normal_day", "street_island_day",
        "street_close_dusk", "street_normal_dusk", "street_island_dusk",
        "street_close_night", "street_normal_night", "street_island_night",
        "street_normal_day_ui", "street_normal_day_grid",
        "paving_A_normal", "paving_B_normal", "paving_A_close", "paving_B_close",
        "street_two_rows", "street_crossroads", "mixed_block", "repeat_row",
        "town30_mixed", "town60_mixed", "gallery_orientations", "gallery_variants",
        "occlusion_r56", "scale_reference", "scale_reference_close", "scale_reference_close_grid",
        "plaza_commercial_day", "plaza_commercial_dusk", "plaza_commercial_night", "plaza_commercial_day_ui",
    ]
    for s in range(5601, 5621):
        names.append(f"layout_random_{s}")
    for key in SHOPS:
        base = SHOP_SHOTS[key]
        names += [base, base + "_grid", base + "_zoom"]
    done = set()
    for n in names:
        if n in done:
            continue
        done.add(n)
        src = FINAL / f"{n}.png"
        if not src.exists():
            src = FINAL / f"layout_{n}.png"
        if not src.exists():
            print("missing shot", n)
            continue
        save_jpg(src, REV / "shots" / f"{n}.jpg", 87)


def build_assets():
    ensure_dir(REV / "transparent" / "sprites")
    ensure_dir(REV / "transparent" / "icons")
    for f in sorted(SPR.glob("*.png")):
        shutil.copy2(f, REV / "transparent" / "sprites" / f.name)
    for f in sorted(ICONS.glob("r56_*.png")):
        shutil.copy2(f, REV / "transparent" / "icons" / f.name)
    ensure_dir(REV / "video")
    shutil.copy2(REC / "R56_商业街建造录像.mp4", REV / "video" / "R56_商业街建造录像.mp4")


def build_evidence():
    ev = REV / "evidence"
    ensure_dir(ev / "diagnostics")
    occ = [("p22_base.png", "occlusion_intact.jpg"), ("p22_0_760_330.png", "occlusion_fade_1.jpg"),
           ("p22_2_720_360.png", "occlusion_fade_2.jpg"), ("p22_after.png", "occlusion_restore.jpg")]
    for a, b in occ:
        save_jpg(INTERACT / a, ev / b, 88)
    for a, b in [("p22_fade_sheet.jpg", "occlusion_fade_sheet.jpg"), ("p19_labeled.jpg", "r55_load_exit_build_mode.jpg"),
                 ("p20_fish_sel_street2x.jpg", "street_build_before_load.jpg"),
                 ("p20b_load_exit_street2x.jpg", "street_after_load_exit.jpg")]:
        if (INTERACT / a).exists():
            shutil.copy2(INTERACT / a, ev / b)
    shutil.copy2(REC / "real_save_hash.txt", ev / "real_save_hash.txt")
    for f in sorted((REC / "save").glob("*.json")):
        shutil.copy2(f, ev / f.name)
    for f in sorted(FINAL.glob("_diag*.txt")):
        shutil.copy2(f, ev / "diagnostics" / f.name)
    for a, b in [("paving_diag/_diag_paving_A.txt", "diagnostics/_diag_paving_A.txt"),
                 ("paving_diag/_diag_paving_B.txt", "diagnostics/_diag_paving_B.txt")]:
        p = ROOT / "_simshots/r56/inspect" / a
        if p.exists():
            shutil.copy2(p, ev / b)
    for f in ["recordA.log", "recordB.log"]:
        p = REC / f
        if p.exists():
            shutil.copy2(p, ev / f)
    # feature measurement overlays (packed sprite)
    ensure_dir(ev / "features")
    for key in SHOPS:
        p = WORK / "previews" / f"{key}_features.jpg"
        if p.exists():
            shutil.copy2(p, ev / "features" / p.name)


def build_sources():
    sd = REV / "sources"
    for sub in ["scripts", "runtime", "params", "layouts", "previews"]:
        ensure_dir(sd / sub)
    for f in sorted((ROOT / "Tools/r56").glob("*.py")):
        shutil.copy2(f, sd / "scripts" / f.name)
    for f in ["Assets/Scripts/R56Storefront.cs", "Assets/Scripts/R56Paving.cs", "Assets/Scripts/R56LabRuntime.cs",
              "Assets/Editor/R56LabInstaller.cs"]:
        shutil.copy2(ROOT / f, sd / "runtime" / Path(f).name)
    for f in ["shops_meta.json", "features_meta.json", "variants_meta.json"]:
        shutil.copy2(MET / f, sd / "params" / f)
    shutil.copy2(ROOT / "_simshots/r56/layouts_meta.json", sd / "params" / "layouts_meta.json")
    shutil.copy2(ROOT / "_simshots/r56/plan_final.json", sd / "params" / "plan_final.json")
    if (SRC_CLOUD / "R56_grid.json").exists():
        shutil.copy2(SRC_CLOUD / "R56_grid.json", sd / "params" / "R56_grid_reference.json")
    for f in sorted((ROOT / "_simshots/r56/layouts").glob("*.json")):
        shutil.copy2(f, sd / "layouts" / f.name)
    for pat in ["variants/*.jpg"]:
        for f in sorted((WORK / "previews").glob(pat)):
            shutil.copy2(f, sd / "previews" / f.name)
    for f in ["source_sheet.jpg", "commercial_paving_preview.jpg"]:
        p = WORK / "previews" / f
        if p.exists():
            shutil.copy2(p, sd / "previews" / f)
    (sd / "README.txt").write_text(
        "R56 复现脚本与参数\n"
        "1. python Tools/r56/build_shops.py    # 去边清理 + 底座测量 + 谐波垂直位移校正 + 打包 v0_o0\n"
        "2. python Tools/r56/build_variants.py # 局部 HSV 生成 3 外观 × 2 朝向精灵\n"
        "3. python Tools/r56/measure_features.py # 屋脊/屋檐/墙脚/门槛/窗框独立测量\n"
        "4. python Tools/r56/build_paving.py   # 商业街铺装纹理\n"
        "5. python Tools/r56/gen_layouts.py    # 39 套合法布局（含 20 随机种子 5601-5620）\n"
        "6. python Tools/r56/make_plan.py      # 生成 plan_final.json\n"
        "7. 真实构建：Builds/Windows_R56/第十一日.exe -freebuild -r56 -r56plan <绝对路径>/plan_final.json\n"
        "8. 交互录像：python Tools/r56/record_interact.py（隔离存档，当前桌面锁定时用窗口消息与 PrintWindow 捕获）\n"
        "9. 评审包：python Tools/r56/build_review.py\n"
        "参数：config.py（每栋 offset/base_band/house_dy、入口、变体规格）；params/*_meta.json（测量与清理统计）。\n",
        encoding="utf-8")


def img(src, cap="", cls=""):
    return (f'<figure class="{cls}"><a href="{html.escape(src)}" target="_blank">'
            f'<img loading="lazy" src="{html.escape(src)}" alt="{html.escape(cap)}"></a>'
            f'<figcaption>{html.escape(cap)}</figcaption></figure>')


def section(sid, title, body):
    return f'<section id="{sid}"><h2>{title}</h2>{body}</section>'


def table(headers, rows, cls="data"):
    th = "".join(f"<th>{html.escape(str(h))}</th>" for h in headers)
    trs = "".join("<tr>" + "".join(f"<td>{str(c).replace('<', '&lt;').replace('>', '&gt;') if '<code>' not in str(c) else c}</td>" for c in r) + "</tr>" for r in rows)
    return f'<table class="{cls}"><thead><tr>{th}</tr></thead><tbody>{trs}</tbody></table>'


def build_html(shops_meta, feat_meta, commits):
    cfg_tbl = []
    entrance_rows = []
    for key, cfg in SHOPS.items():
        m = shops_meta[key]
        tag = cfg["tag"]
        w, h = cfg["cells"]
        side = "右（S 面）" if cfg["entrance"] == "right" else "左（W 面）"
        u, v = threshold_uv(feat_meta[key])
        if cfg["entrance"] == "right":
            adj0 = f"({u:.2f}, −1) → (x0+{int(math.floor(u))}, y0−1)"
            adj1 = f"(−1, {u:.2f}) → (x0−1, y0+{int(math.floor(u))})"
            th0 = f"({u:.2f}, {v:.2f})"
            th1 = f"({v:.2f}, {u:.2f})"
            side1 = "左（W 面）"
        else:
            adj0 = f"(−1, {v:.2f}) → (x0−1, y0+{int(math.floor(v))})"
            adj1 = f"({v:.2f}, −1) → (x0+{int(math.floor(v))}, y0−1)"
            th0 = f"({u:.2f}, {v:.2f})"
            th1 = f"({v:.2f}, {u:.2f})"
            side1 = "右（S 面）"
        display = "入口对侧（o=0 左/W 面；o=1 右/S 面），不占入口格" if key == "04" else "—"
        entrance_rows.append([
            f"{key} {cfg['display']}（<code>{tag}</code>）", f"{w}×{h}", side, side1,
            f"o=0 门槛局部 ({th0})；o=1 ({th1})",
            f"o=0 {adj0}；o=1 {adj1}", display,
            " / ".join(VARIANT_NAMES[key]),
        ])
        cfg_tbl.append([
            f"{key} {cfg['display']}", f"{w}×{h}", f"{m['pack']['target_w']:.2f}", f"{m['pack']['scale']:.4f}",
            f"{m['pack']['bbox'][2]-m['pack']['bbox'][0]}×{m['pack']['bbox'][3]-m['pack']['bbox'][1]}",
            f"{(m['pack']['bbox'][2]-m['pack']['bbox'][0])*0.002:.2f}×{(m['pack']['bbox'][3]-m['pack']['bbox'][1])*0.002:.2f}",
        ])
    # perspective base table
    base_rows = []
    max_err = 0.0
    max_anchor = 0.0
    for key, cfg in SHOPS.items():
        m = shops_meta[key]
        max_err = max(max_err, abs(m["errL"]), abs(m["errR"]))
        max_anchor = max(max_anchor, m["anchor_err_norm"])
        base_rows.append([
            f"{key} {cfg['display']}", f"{m['source_geom']['angL']:.3f}° / {m['source_geom']['angR']:.3f}°",
            f"{m['angL']:.3f}° / {m['angR']:.3f}°",
            f"{m['errL']:+.4f}° / {m['errR']:+.4f}°",
            f"({m['anchor_err_cells'][0]:+.4f}, {m['anchor_err_cells'][1]:+.4f}) → {m['anchor_err_norm']:.4f} 格",
            f"({m['front'][0]:.2f}, {m['front'][1]:.2f})",
        ])
    # parallel feature table
    feat_rows = []
    for key, cfg in SHOPS.items():
        rows = feat_meta[key]
        by = {r["name"]: r for r in rows}
        cells = [f"{key} {cfg['display']}"]
        for nm in ["ridge", "eave_left", "eave_right", "wall_base_left", "wall_base_right", "threshold", "window_frame"]:
            r = by.get(nm)
            if r:
                cells.append(f"{r['angle']:.2f}° ({r['deviation']:+.2f}°, {r['source']})")
            else:
                cells.append("—")
        extra = [f"{LABELS.get(r['name'], r['name'])} {r['angle']:.2f}° ({r['deviation']:+.2f}°, {r['source']})"
                 for r in rows if r["name"] not in ("ridge", "eave_left", "eave_right", "wall_base_left", "wall_base_right", "threshold", "window_frame")]
        feat_rows.append(cells + ["；".join(extra) if extra else "—"])
    # cleaning table
    clean_rows = []
    for key, cfg in SHOPS.items():
        c = shops_meta[key]["clean"]
        clean_rows.append([f"{key} {cfg['display']}", f"{c['kept_mask_px']:,}", f"{c['dropped_ghost_px']:,}",
                           str(c["isolated_dropped"]), f"{c['fringe_fix_px']:,}", f"{c['whiteish_px']:,}"])
    # random layouts
    rand_items = []
    rand_rows = []
    for s in range(5601, 5621):
        d = json.loads((ROOT / f"_simshots/r56/layouts/random_{s}.json").read_text(encoding="utf-8"))
        names = [b["buildingName"] for b in d["buildings"]]
        shops = sum(1 for n in names if n.startswith("r56_"))
        roads = sum(1 for n in names if n == "Road_01")
        houses = sum(1 for n in names if n.startswith("r54_") or n.startswith("r53_"))
        trees = sum(1 for n in names if "tree" in n)
        props = len(names) - shops - roads - houses - trees
        rand_items.append(img(f"shots/layout_random_{s}.jpg", f"随机合法布局 seed {s}（未筛选）"))
        rand_rows.append([str(s), str(shops), str(roads), str(houses), str(trees), str(props), str(len(names))])
    # shop single blocks
    shop_blocks = []
    for key, cfg in SHOPS.items():
        tag = cfg["tag"]
        base = SHOP_SHOTS[key]
        orig_name = cfg["src"]
        rel_orig = "../R56_商业街原画/" + orig_name
        variants_html = "".join(
            f'<figure class="mini"><a href="transparent/sprites/{tag}_v{v}_o0.png" target="_blank">'
            f'<img loading="lazy" src="transparent/sprites/{tag}_v{v}_o0.png" alt="{VARIANT_NAMES[key][v]}"></a>'
            f'<figcaption>v{v} {VARIANT_NAMES[key][v]}</figcaption></figure>' for v in range(VARIANTS))
        shop_blocks.append(f"""
<div class="shopcard">
  <h3>{key} {cfg['display']} <small>占地 {cfg['cells'][0]}×{cfg['cells'][1]} · 入口原画{'右侧' if cfg['entrance'] == 'right' else '左侧'} · 缩放 {shops_meta[key]['pack']['scale']:.4f}</small></h3>
  <div class="grid5">
    {img(rel_orig, f"原图 · {orig_name}（相对链接原画，不复制）")}
    {img(f"transparent/sprites/{tag}_v0_o0.png", "校正图 · 透明成品 v0_o0")}
    {img(f"shots/{base}.jpg", "实机图 · 单栋日间")}
    {img(f"shots/{base}_grid.jpg", "F6 网格叠加图")}
    {img(f"shots/{base}_zoom.jpg", "局部放大对照")}
  </div>
  <p class="note">外观变体（透明成品 v0/v1/v2，o=0；均带独立 o=1 镜像，共 6 张精灵）：</p>
  <div class="grid6">{variants_html}</div>
  <p class="small"><a href="buildings/{key}_{tag}_compare.jpg" target="_blank">打开 {key} {cfg['display']} 五联对照图（原画/校正/实机/F6/放大+变体）</a></p>
</div>""")

    commit_txt = "、".join(f"<code>{c}</code>" for c in commits) if commits else "（见仓库分支）"
    css = """
:root{--bg:#f4f1e8;--paper:#fffdf7;--ink:#26303a;--muted:#66717c;--line:#d9d3c4;--accent:#2f6f73;--warm:#9b5b34}
*{box-sizing:border-box}html{scroll-behavior:smooth}
body{margin:0;background:var(--bg);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC",system-ui,sans-serif;line-height:1.65}
header{background:linear-gradient(135deg,#223e4a,#345f63 55%,#8a6041);color:#fff;padding:34px 28px 30px}
header .wrap{max-width:1500px;margin:0 auto}
h1{margin:0 0 8px;font-size:30px;letter-spacing:.5px}
header p{margin:4px 0;color:#e8efef;font-size:14px}
nav{position:sticky;top:0;z-index:20;background:#fffdf7ee;backdrop-filter:blur(6px);border-bottom:1px solid var(--line);padding:8px 18px;font-size:13px;overflow:auto;white-space:nowrap}
nav a{color:var(--accent);text-decoration:none;margin:0 10px 0 0;font-weight:600}
main{max-width:1500px;margin:0 auto;padding:0 22px 60px}
section{background:var(--paper);border:1px solid var(--line);border-radius:12px;padding:20px 22px 24px;margin:22px 0;box-shadow:0 1px 2px #0000000a}
h2{font-size:21px;margin:0 0 12px;color:#1e3b44;border-left:5px solid var(--accent);padding-left:10px}
h3{font-size:17px;margin:18px 0 8px;color:#2a4650}
p{margin:8px 0}code{background:#eef0ea;border:1px solid #dde0d6;border-radius:4px;padding:1px 5px;font-size:12.5px;word-break:break-all}
figure{margin:0;background:#f1eee4;border:1px solid var(--line);border-radius:8px;overflow:hidden}
figure a{display:block;line-height:0}
figure img{width:100%;height:auto;display:block;transition:filter .15s}
figure a:hover img{filter:brightness(.94)}
figcaption{font-size:12.5px;color:#44515b;padding:6px 8px;line-height:1.4;background:#faf8f0}
.grid2{display:grid;grid-template-columns:repeat(2,1fr);gap:12px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
.grid4{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
.grid5{display:grid;grid-template-columns:repeat(5,1fr);gap:10px}
.grid6{display:grid;grid-template-columns:repeat(6,1fr);gap:10px}
.grid2 figure img,.grid3 figure img,.grid4 figure img{aspect-ratio:16/9;object-fit:cover}
table{width:100%;border-collapse:collapse;font-size:12.8px;margin:10px 0;background:#fff}
th,td{border:1px solid #dcd6c8;padding:6px 7px;text-align:left;vertical-align:top}
th{background:#e9eee9;color:#213c43;font-weight:600;position:sticky;top:0}
tbody tr:nth-child(even){background:#faf8f1}
.tablewrap{overflow:auto;max-height:560px;border:1px solid var(--line);border-radius:8px}
.tablewrap table{margin:0;border:0}
.note{background:#f3f7f2;border-left:4px solid #7da58a;padding:8px 12px;border-radius:4px;font-size:13.5px}
.warn{background:#fbf3e8;border-left:4px solid #c98b45;padding:8px 12px;border-radius:4px;font-size:13.5px}
.small{font-size:12.5px;color:var(--muted)}
.cards{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:10px 0}
.card{background:#f6f4ec;border:1px solid var(--line);border-radius:8px;padding:10px 12px}
.card b{display:block;font-size:18px;color:#25525a}
.card span{font-size:12.5px;color:var(--muted)}
.shopcard{border-top:1px dashed #cfc8b8;padding-top:8px;margin-top:18px}
.shopcard h3 small{font-weight:400;color:var(--muted);font-size:12.5px;margin-left:8px}
figure.mini figcaption{font-size:11.5px;text-align:center}
video{width:100%;max-width:1100px;border-radius:8px;background:#000;display:block;margin:10px 0}
.two{display:grid;grid-template-columns:1fr 1fr;gap:16px}
ul,ol{padding-left:22px}li{margin:3px 0}
.kv{font-size:13px;color:#3f4b54}
.badge{display:inline-block;background:#e5efe9;color:#245a4d;border:1px solid #b9d4c6;border-radius:20px;padding:1px 9px;font-size:12px;margin-right:5px}
footer{max-width:1500px;margin:0 auto;padding:10px 22px 40px;color:var(--muted);font-size:12.5px}
@media(max-width:1100px){.grid5,.grid6{grid-template-columns:repeat(3,1fr)}.grid4{grid-template-columns:repeat(2,1fr)}.cards{grid-template-columns:repeat(2,1fr)}.two{grid-template-columns:1fr}}
@media(max-width:720px){.grid2,.grid3,.grid4,.grid5,.grid6{grid-template-columns:1fr 1fr}.grid2,.grid3{grid-template-columns:1fr}}
"""
    js = ""
    parts = []
    parts.append(section("overview", "总览与快速结论", f"""
<div class="cards">
  <div class="card"><b>6 栋</b><span>花店 5×5；咖啡馆/鱼店/水果店/杂货铺/书店 4×4</span></div>
  <div class="card"><b>36 张</b><span>3 外观 × 2 朝向 × 6 商铺透明精灵</span></div>
  <div class="card"><b>≤ {max_err:.3f}°</b><span>底座两轴与真实网格最大角度偏差（目标 ≤0.3°）</span></div>
  <div class="card"><b>≤ {max_anchor:.4f} 格</b><span>锚点最大误差（目标 ≤0.02 格）</span></div>
</div>
<p class="kv">日期：2026-12-16 · 分支：<code>experiment/town-commercial-r56</code> · 基线：<code>2769968</code>（R55） · 本地提交（未推送）：{commit_txt}</p>
<p>完整商业街、20 组未筛选随机合法布局与统一尺度对照见下文优先展示；单栋建筑、交互录像、透视/清理测量与 R55 回归放在后半部分。页面全部离线，图片可点击打开原图；原始原画位于 <code>../R56_商业街原画/</code>，本目录只做相对链接，不重复拷贝。</p>
<div class="warn">技术验证已通过：真实 Windows 构建 + 窗口消息输入连续建造录像、存读档与外观保持、R55 读档退建造模式修复回归、树木遮挡淡出恢复、真实存档哈希前后一致。美术效果（笔触、色调、比例、铺装衔接、变体观感）留待人工验收。输入方式限制与未解决项见“未解决问题”。</div>
"""))

    parts.append(section("street", "完整商业街（正常游玩视距优先）", f"""
<p>六种商铺沿 4 格宽商业街连续排布（layout <code>street_straight</code>）。下方先看正常游玩视距的白天/黄昏/夜晚，再看近景与全岛视距、有 UI 同机位与 F6 网格叠加。</p>
<div class="grid3">
  {img("shots/street_normal_day.jpg", "正常视距 · 白天（无 UI）")}
  {img("shots/street_normal_dusk.jpg", "正常视距 · 黄昏（无 UI）")}
  {img("shots/street_normal_night.jpg", "正常视距 · 夜晚（无 UI）")}
</div>
<h3>有 UI 与无 UI 同机位</h3>
<div class="grid2">
  {img("shots/street_normal_day.jpg", "同机位 · 无 UI")}
  {img("shots/street_normal_day_ui.jpg", "同机位 · 有 UI（1536×864 窗口 HUD）")}
</div>
{img("shots/street_normal_day_grid.jpg", "同机位 · F6 网格叠加")}
<h3>近景视距（白天 / 黄昏 / 夜晚）</h3>
<div class="grid3">
  {img("shots/street_close_day.jpg", "近景 · 白天")}
  {img("shots/street_close_dusk.jpg", "近景 · 黄昏")}
  {img("shots/street_close_night.jpg", "近景 · 夜晚")}
</div>
<h3>全岛视距（白天 / 黄昏 / 夜晚）</h3>
<div class="grid3">
  {img("shots/street_island_day.jpg", "全岛视距 · 白天")}
  {img("shots/street_island_dusk.jpg", "全岛视距 · 黄昏")}
  {img("shots/street_island_night.jpg", "全岛视距 · 夜晚")}
</div>
"""))

    parts.append(section("random", "20 组随机合法布局（未筛选，保留种子）", f"""
<p>种子固定为 <code>5601</code>–<code>5620</code> 连续 20 组，全部合法（网格占用/岛屿可建遮罩校验通过），<b>未按美观度筛选或过滤</b>。生成器 <code>Tools/r56/gen_layouts.py</code>：随机道路骨架后，商铺优先沿道路临街面布置并按入口面自动取朝向，另保留约 1/7 配额的无路自由放置；树木/灌木/街灯随机点缀。</p>
<p class="note">362 间商铺中：313 间（86.5%）入口面正对相邻道路，48 间（13.3%）为无路自由放置，1 间（0.3%）自由放置后恰好侧邻道路（合法自由建造允许）。随机布局保留稀疏、拥挤、重复与不理想构图，便于暴露真实问题。</p>
<div class="grid4">{''.join(rand_items)}</div>
<details><summary>随机布局统计表（商铺 / 路块 / 住宅 / 树 / 装饰 / 总数）</summary>
{table(["种子", "商铺", "路块", "住宅(含烘焙/庭院)", "树", "其他装饰", "对象总数"], rand_rows)}
</details>
"""))

    parts.append(section("layouts", "其他街道形态与场景验证", f"""
<h3>双排商业街 / 十字路口 / 住宅+商铺混合街区 / 同种商铺重复排布</h3>
<div class="grid2">
  {img("shots/street_two_rows.jpg", "双排商业街（10 间商铺，两排）")}
  {img("shots/street_crossroads.jpg", "十字路口与转角商铺（11 间）")}
  {img("shots/mixed_block.jpg", "住宅 + 商铺混合街区（R54/R53 + R56）")}
  {img("shots/repeat_row.jpg", "同种商铺重复排布（6 间连续）")}
</div>
<h3>30 栋 / 60 栋混合小镇</h3>
<div class="grid2">
  {img("shots/town30_mixed.jpg", "30 栋混合小镇（layout town30_mixed）")}
  {img("shots/town60_mixed.jpg", "60 栋混合小镇（layout town60_mixed）")}
</div>
<h3>R55 喷泉广场商业中心</h3>
<div class="grid3">
  {img("shots/plaza_commercial_day.jpg", "广场商业中心 · 白天")}
  {img("shots/plaza_commercial_dusk.jpg", "广场商业中心 · 黄昏")}
  {img("shots/plaza_commercial_night.jpg", "广场商业中心 · 夜晚")}
</div>
<div class="grid2">
  {img("shots/plaza_commercial_day.jpg", "广场商业中心 · 无 UI")}
  {img("shots/plaza_commercial_day_ui.jpg", "广场商业中心 · 有 UI 同机位")}
</div>
<p class="small">说明：广场日间静帧中部偏上可见一颗 R55 喷泉动态水效的蓝色水珠粒子（R55 既有动效），非 R56 商铺或铺装资源。</p>
"""))

    parts.append(section("scale", "统一世界尺度与 R54 住宅/面包店对照", f"""
<p>沿用 R54/R53 精灵契约（1200² 画布、PPU 100、rootScale 0.2、脚底锚点 600/1150），每栋按实测底座宽度缩放到自身占地的网格对角线宽度 <code>(w+h)×70.71px</code>，<b>绝不按相同画布高度拉平</b>。缩放系数 0.535–0.668 各不相同；成图高度 605–821px（1.21–1.64 世界单位），花店 5×5 为 714×722px，其余 4×4 为 572–583px 宽。门、层高、橱窗、桌椅以 R54 同街对照（下图）并参考门/窗/低带裁切测量确定。</p>
<div class="grid2">
  {img("shots/scale_reference.jpg", "R54 蓝/绿住宅、面包店与 R56 六商铺同街（完整）")}
  {img("shots/scale_reference_close.jpg", "近景对照（含 F6 网格）：R54/R53 住宅与 R56 商铺同尺度")}
</div>
<div class="tablewrap">{table(["商铺", "占地", "目标底座宽 px", "缩放系数", "成图 bbox px", "世界尺寸 (宽×高)"], cfg_tbl)}</div>
<p class="small">对照路径：商业铺装只出现在 R56 商铺 4 格半径内的路块上，R54 住宅前保持粉色石板路（见上街景左侧），可直接比较两类铺装的视觉区别。</p>
<h3>各建筑占地与入口坐标</h3>
<p class="small">局部格坐标以建筑占地左下角 pivot <code>(x0, y0)</code> 为原点，u 沿 +gx（右下/S 面），v 沿 +gy（左下/W 面）；门槛坐标为 <code>features_meta.json</code> 中门槛线段中点换算到局部格的连续坐标；入口相邻格取门槛所在立面外侧最近格（floor）。o=0 为原画朝向，o=1 为水平镜像（换预生成精灵，不旋转二维平面）。</p>
<div class="tablewrap">{table(["商铺", "实际占地", "入口（o=0 原画）", "入口（o=1 镜像）", "门槛局部坐标", "入口相邻格（相对 x0,y0）", "水果陈列面", "外观变体"], entrance_rows)}</div>
"""))

    parts.append(section("singles", "单栋建筑：原图 / 校正图 / 实机图 / F6 网格 / 局部放大", "".join(shop_blocks)))

    parts.append(section("variants", "朝向与外观变体", f"""
<div class="grid2">
  {img("shots/gallery_orientations.jpg", "朝向对照：上排 o=0 原画朝向，下排 o=1 水平镜像；镜像后悬挂招牌面单独修正")}
  {img("shots/gallery_variants.jpg", "外观对照：上排 v1、下排 v2（o=0）；不整图粗暴换色，仅局部区域 HSV 调整")}
</div>
<p class="note">放置时 <code>V</code> 循环 3 种外观，连续放置自动推进下一种变体以避免整排一致；<code>R</code> 手动翻转朝向，按 R 后锁定手动选择，鼠标轻微移动不会自动翻回；状态编码 <code>state = orientation + 2×variant</code> 写入存档 <code>rotation</code>，读档保持外观与朝向一致（实测见交互章节）。</p>
<p class="small">变体名称：花店 = 基础原画 / 蓝紫花系 / 暖红花系；咖啡馆 = 基础原画 / 青绿条纹 / 靛蓝条纹；鱼店 = 基础原画 / 翡翠暖帘 / 茜色暖帘；水果店 = 基础原画 / 青绿条纹 / 莓红条纹；杂货铺 = 基础原画 / 赤陶窗板 / 橄榄窗板；书店 = 基础原画 / 玫瑰紫藤 / 天蓝紫藤。水果店入口在右侧，橙色遮阳篷水果陈列面在入口对侧，两者分别处理。</p>
"""))

    parts.append(section("paving", "商业街铺装 A/B 对照", f"""
<p>方案 A：保留 R54 原始路面（暖色石板路，与住宅小路一致）；方案 B：保留商铺自带底座石板与门槛、道路原有 16 状态遮罩与连通规则，仅把 R56 商铺 4 格半径内的路块表面替换为更宽的灰蓝水彩商业街铺装（<code>R56Paving</code> + <code>R54Road</code> shader，独立连续纹理，无重复菱形底板/无新增路沿/无草地细缝）。不引入新的道路经营规则。</p>
<div class="grid2">
  {img("shots/paving_A_close.jpg", "A · 原始路面（近景）")}
  {img("shots/paving_B_close.jpg", "B · 商业街铺装（近景）")}
  {img("shots/paving_A_normal.jpg", "A · 原始路面（正常视距）")}
  {img("shots/paving_B_normal.jpg", "B · 商业街铺装（正常视距）")}
</div>
<p class="kv">诊断对照（同布局 street_straight，30 路块）：A = <code>commercialRoads=0 residentialRoads=30</code>；B = <code>commercialRoads=30 residentialRoads=0</code>（半径 4 格，铺装纹理 <code>R56/commercial_paving_surface</code>）。混合布局中仅商铺附近路块切换，其余保留 R54 路面（如 mixed_block：商业 24 / 原始 18）。</p>
<p class="warn">实现取舍：未走“从整栋原画中抠出建筑并重建完全独立铺装”的完整 B 路线；当前 B 为混合方案，商铺底座/门槛仍在精灵内，只统一道路表面。铺装与底座/草缘的衔接是否达到美术要求留待人工验收。</p>
"""))

    parts.append(section("video", "真实 Windows 构建交互录像与回归", f"""
<video controls preload="metadata" poster="shots/street_normal_day.jpg"><source src="video/R56_商业街建造录像.mp4" type="video/mp4"></video>
<p class="small">文件：<code>video/R56_商业街建造录像.mp4</code>（110.4 秒，10fps，13.8MB，分 Part A / Part B 连续拼接）。使用真实 Windows 独立构建 <code>Builds/Windows_R56/第十一日.exe -freebuild -r56</code> 与隔离存档目录。</p>
<div class="warn"><b>输入方式说明：</b>录制时宿主桌面处于锁屏（<code>OpenInputDesktop</code> 返回 Screen-saver，系统光标/截屏接口不可用），因此通过 PostMessage 向真实游戏窗口发送鼠标/键盘消息（移动、左右键、滚轮、按键）驱动游戏，画面用 PrintWindow 抓取窗口并叠加录制的合成光标与中文字幕。操作经过 Unity 独立构建的真实输入/建造/存档代码路径，但不是桌面硬件鼠标直录；建议人工在未锁屏桌面上用真鼠标快速复核手感。</div>
<h3>录像步骤</h3>
<ol>
<li>Part A：从隔离空存档开始，道路页签拖动铺 30 块路块拼成 4 格宽商业街；</li>
<li>花店（5×5）：预览自动朝向道路，<code>V</code> 切到蓝紫花系，<code>R</code> 手动翻转并轻微移动鼠标验证不自动翻回，再按 <code>R</code> 翻回并放置；</li>
<li>咖啡馆（4×4，自动镜像朝向 + V 青绿条纹）、鱼店（自动朝向）依次放置；</li>
<li>横向拖动图鉴滚动条选水果店，验证入口右侧与陈列面；放置杂货铺；滚动回来放书店时中间留 4 格空位；</li>
<li><code>M</code> 移动模式拖动书店进入空位，六间商铺连续成街；拆除模式两次点击确认拆除鱼店；保存布局；退出游戏；</li>
<li>Part B：用同一隔离存档目录重启，自动恢复上次布局；点击“读取布局”读取保存槽；继续建造鱼店并 <code>V</code> 切到翡翠暖帘放入拆除空位；再次保存；</li>
<li>R55 修复回归：在建造预览（花店）状态下直接点击“读取布局”，验证立即退出建造模式并恢复保存布局（右下按钮回到「建造」）。</li>
</ol>
<p class="kv">最终隔离存档：6 间商铺 + 30 路块（36 对象）。状态：花店 (14,62) state2=o0/v1 蓝紫花系；咖啡馆 (19,62) state3=o1/v1 青绿条纹；鱼店 (23,62) state3=o1/v1 翡翠暖帘；水果店 (27,62) state0=o0/v0；杂货铺 (31,62) state0；书店 (35,62) state0。真实存档哈希前后一致，见 <code>evidence/real_save_hash.txt</code>。</p>
<div class="two">
  {img("evidence/r55_load_exit_build_mode.jpg", "R55 回归：建造预览中读取布局后退出建造模式")}
  {img("evidence/street_after_load_exit.jpg", "读取后街道与 HUD 状态")}
</div>
<h3>树木遮挡回归（R55TreeOcclusionDirector）</h3>
<p class="small">使用 layout <code>occlusion_r56</code>（3 商铺 + 3 树）在 R56 交互模式实测：指针悬停树冠遮挡的建筑时局部淡出，移开后恢复。像素差局部均值约 0.6，基线约 0.01。</p>
<div class="grid4">
  {img("evidence/occlusion_intact.jpg", "常态：树冠完整遮挡")}
  {img("evidence/occlusion_fade_1.jpg", "悬停 (760,330)：局部淡出")}
  {img("evidence/occlusion_fade_2.jpg", "悬停 (720,360)：局部淡出")}
  {img("evidence/occlusion_restore.jpg", "移开后恢复完整")}
</div>
"""))

    parts.append(section("tech", "技术验证：透视、锚点、墙脚/屋檐平行结构与透明通道", f"""
<h3>底座两轴角度与锚点误差（真实 Unity 2:1 网格，目标 ≤0.3° / ≤0.02 格）</h3>
<div class="tablewrap">{table(["商铺", "原画底座角 L/R", "校正后 L/R", "角度偏差 L/R", "锚点误差 (格)", "底座前角实测 px"], base_rows)}</div>
<p class="note">实测最大底座角偏差 {max_err:.4f}°（目标 ≤0.3°），最大锚点误差 {max_anchor:.4f} 格（目标 ≤0.02 格）。校正方式：保留上部建筑刚性平移不改角度，只对底座带/过渡带施加谐波垂直位移场（逐列逆映射，x 不重采样），未压扁整栋、未加菱形地板遮挡。</p>
<h3>墙脚、屋檐、屋脊、门槛、窗框独立测量（校正成品精灵上的角度偏差，相对 26.565°）</h3>
<div class="tablewrap">{table(["商铺", "屋脊", "左屋檐", "右屋檐", "左墙脚", "右墙脚", "门槛", "窗框", "其他特征"], feat_rows)}</div>
<p class="small">标注 lsd 为图像线段检测，manual 为人工在 50px 网格上标注；正偏差表示比网格更陡。上部屋脊/屋檐按原画水彩手绘保留（未重新倾斜，以不扭曲建筑），因此仍存在手绘角度误差（多数 &lt;5°，个别检测线段如花店右屋檐 −11° 为原画/LSD 测量值）；墙脚/门槛/窗框位于位移过渡带，数值为校正后独立测量结果。逐栋叠加预览见 <code>evidence/features/</code>。</p>
<h3>透明通道清理统计</h3>
<div class="tablewrap">{table(["商铺", "保留主体 alpha px", "剔除残影/孤立块 px", "孤立像素剔除", "边缘色修正 px", "白边像素处理"], clean_rows)}</div>
<p class="small">清理规则：alpha≥40 主连通体保留（小于 64px 的碎块/残影剔除）、去除孤立像素、保留 1px 柔和边缘、对低 alpha/偏白/亮度异常边缘用最近核心色去污染；原始 PNG 保留在云盘原画目录，处理脚本 <code>sources/scripts/build_shops.py</code> 可复现。</p>
<h3>网格与坐标复核</h3>
<ul class="kv">
<li>真实网格：BuildManager 100×130 格，cell 0.2，GridProjection 45° 旋转 + 父级 Y=0.5 压缩；世界每格 +gx=(0.1414, 0.0707)、+gy=(−0.1414, 0.0707)。</li>
<li>R56_grid.json 仅作参考；底座角/锚点以打包精灵 1200² 画布中的真实网格菱形拟合（70.71px/格边，35.36px/格垂直）与实机 F6 叠加复核。</li>
<li>建筑 pivot 在占地左下角，优先用射线命中 BuildingInstance 反查；水果店入口右侧与陈列面分开（见入口表）。</li>
</ul>
"""))

    parts.append(section("r55", "与 R55 的对照与保留功能", f"""
{table(["项目", "R55 基线（2769968）", "R56 当前"], [
 ["资产", "R54 住宅/面包店、R53 庭院、R55 喷泉/铺装/花坛/灌木/长椅/街灯/三品种树", "全部保留并继续注入（R56LabRuntime 注入 R53/R54/R55/R56 共 34 项，含 Decoration_02 替换 r55_fountain_8x8）"],
 ["道路", "R54RoadStyle + 16 状态石板路", "R54RoadStyle 不变；R56Paving 仅在 R56 商铺 4 格内路块切换商业铺装，无新经营规则"],
 ["自由建造", "R 旋转 R55 可朝向资产；读档退出建造模式修复", "新增 R56 商铺 R 朝向（推荐 + 手动锁定）、V 外观、连续放置自动变体；R55 读档退建造模式回归通过；R55 长椅/花坛等旋转保持"],
 ["树木遮挡", "R55TreeOcclusionDirector 悬停局部淡出/恢复", "回归通过（交互实测，见证据图）"],
 ["存档", "隔离存档 + 真实存档不受影响", "新增 -savedir 复用隔离目录用于跨进程存读档验证，仍拒绝指向真实存档；真实 savegame.json / freebuild_layout.json 哈希前后一致"],
 ["调试/构建", "Builds/Windows_R55 启动R55广场.bat", "Builds/Windows_R56 启动R56商业街.bat（-freebuild -r56，含 TOWN_AUDIT_OVERLAY 的 F6 网格；交互模式 F7 可切铺装对照）"],
 ["未改范围", "—", "未修改经营数值、经济模拟器、剧情、主菜单、序章；未增加经营自动化；未推送远端"],
])}
"""))

    parts.append(section("repro", "本地启动、复现与文件说明", f"""
<h3>本地启动</h3>
<ul class="kv">
<li>评审/试玩构建：<code>Builds/Windows_R56/启动R56商业街.bat</code>（等价 <code>第十一日.exe -freebuild -r56</code>；存档自动隔离；F6 网格叠加；F7 切换铺装 A/B）。</li>
<li>指定布局：<code>Builds/Windows_R56/第十一日.exe -freebuild -r56 -r56layout D:/others/TapTapGameJam/11days_2/_simshots/r56/layouts/street_straight.json</code>；加 <code>-r56paving 0</code> 查看 A 方案，加 <code>-r56clock 0.68</code> 指定黄昏。</li>
<li>批量镜头：<code>-freebuild -r56 -r56plan D:/others/TapTapGameJam/11days_2/_simshots/r56/plan_final.json</code>（输出 1920×1080 PNG 与诊断 txt）。</li>
<li>不加载 <code>-r56</code> 时不注入 R56/R55/R54/R53 资产、不加调试键，不影响正式存档与正式流程。</li>
</ul>
<h3>复现脚本与参数（sources/）</h3>
<ul class="kv">
<li><code>sources/scripts/</code>：build_shops.py（清理/测量/位移校正/打包）、build_variants.py（局部 HSV 变体）、measure_features.py（平行结构测量）、build_paving.py、gen_layouts.py（39 布局含 20 随机种子）、make_plan.py、record_interact.py、post_lib.py、post_recorder.py、win_cap.py、build_review.py。</li>
<li><code>sources/runtime/</code>：R56Storefront.cs、R56Paving.cs、R56LabRuntime.cs、R56LabInstaller.cs。</li>
<li><code>sources/params/</code>：shops_meta.json（底座/锚点/清理/打包）、features_meta.json（屋脊/屋檐/墙脚等测量）、variants_meta.json、layouts_meta.json、plan_final.json、R56_grid_reference.json。</li>
<li><code>sources/layouts/</code>：39 套合法布局 JSON（含 20 随机种子与 scale_reference）。</li>
<li><code>sources/previews/</code>：源图拼图、变体透明预览、铺装预览。</li>
<li><code>transparent/sprites/</code>：36 张透明成品 PNG（每栋 3 外观 × 2 朝向）；<code>transparent/icons/</code>：6 张图鉴图标。</li>
<li><code>evidence/</code>：交互/遮挡/回归截图、最终存档 JSON、真实存档哈希、诊断日志（diagnostics/）、平行结构叠加图（features/）。</li>
<li>评审包不含 Windows 构建、缓存与模型权重；原画通过相对链接 <code>../R56_商业街原画/</code> 引用。</li>
</ul>
<h3>未解决问题与已知限制</h3>
<ol>
<li><b>录像输入方式</b>：桌面锁屏导致无法硬件鼠标直录，使用窗口消息 + PrintWindow + 合成光标；需人工在正常桌面用真实鼠标手感复核。</li>
<li><b>铺装方案 B 为混合实现</b>：未从整图抠出建筑重建独立铺装；商铺底座/门槛仍随精灵，只统一道路表面；是否接受该混合方案留待美术验收。</li>
<li><b>随机布局未筛选</b>：包含稀疏、重复、自由放置在草地上的商铺；1 间自由放置后侧邻道路，均为合法结果按要求保留。</li>
<li><b>上部结构手绘角度</b>：屋脊/屋檐保留原画手绘角度（部分特征偏离网格达数度，个别检测线 −11°），底座轴/锚点达标；如要求上部也贴合网格需重绘原画或更大位移场，会违背不压扁/保留笔触约束。</li>
<li><b>混合布局提示</b>：<code>mixed_block</code> 中 r54_garden_house_8x8 (62,46) 超出可建遮罩被生成器跳过；旧测试布局 <code>occlusion_lab</code> 树木与旧道路重叠被跳过，权威遮挡布局为 <code>occlusion_r56</code>。</li>
<li><b>R55 既有现象</b>：广场日间静帧上部可见一颗 R55 喷泉动态水效蓝色水珠粒子，非 R56 资产问题。</li>
<li><b>美术验收项</b>：六栋水彩融合、色彩与变体观感、铺装衔接、树木遮挡、统一尺度均未作人工美术通过判定，留待你决定。</li>
</ol>
"""))

    body = "\n".join(parts)
    nav = ('<nav><a href="#overview">总览</a><a href="#street">完整商业街</a><a href="#random">20 组随机布局</a>'
           '<a href="#layouts">其他场景</a><a href="#scale">统一尺度与入口</a><a href="#singles">单栋对照</a>'
           '<a href="#variants">朝向与变体</a><a href="#paving">铺装 A/B</a><a href="#video">交互录像</a>'
           '<a href="#tech">技术验证</a><a href="#r55">R55 对照</a><a href="#repro">复现与限制</a></nav>')
    doc = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>R56 水彩商业街评审</title><style>{css}</style></head><body>
<header><div class="wrap"><h1>R56 水彩商业街评审 · 第十一日</h1>
<p>六种商铺原画整合 · 36 张朝向/变体精灵 · 商业街铺装 · 20 组随机合法布局 · 真实构建交互验证</p>
<p>分支 experiment/town-commercial-r56 · 本地提交 {commit_txt} · 未推送 · 2026-12-16</p></div></header>
{nav}
<main>{body}</main>
<footer>R56 商业街评审包 · 所有图片与视频均为本地相对路径 · 原画见 ../R56_商业街原画/</footer>
<script>{js}</script></body></html>"""
    (REV / "index.html").write_text(doc, encoding="utf-8")


def main():
    commits = sys.argv[1:]
    if REV.exists():
        shutil.rmtree(REV)
    ensure_dir(REV)
    shops_meta = load_meta("shops_meta.json")
    feat_meta = load_meta("features_meta.json")
    build_shots()
    build_assets()
    build_compare_sheets()
    build_evidence()
    build_sources()
    build_html(shops_meta, feat_meta, commits)
    total = sum(f.stat().st_size for f in REV.rglob("*") if f.is_file())
    n = sum(1 for f in REV.rglob("*") if f.is_file())
    print("review files", n, "MB", round(total / 1048576, 1), "->", REV)


if __name__ == "__main__":
    main()
