# -*- coding: utf-8 -*-
"""Assemble the offline R57 review package (Chinese index.html, shots, video, transparent outputs, sources)."""
import html
import json
import shutil
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
FINAL = ROOT / "_simshots/r57/final"
R56FINAL = ROOT / "_simshots/r56/final"
UI = ROOT / "_simshots/r57/ui"
VAL = ROOT / "_simshots/r57/val"
PERF = ROOT / "_simshots/r57/perf"
PERFB = ROOT / "_simshots/r57/perf_build"
REC = ROOT / "_simshots/r57/record_final"
WORK = ROOT / "_simshots/r57_work"
CLOUD_ROOT = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")
REV = CLOUD_ROOT / "R57_道路与街景评审"
ART_REL = "../R57_道路与街景原画/"
ART_NAMES = ["00_商业街改造效果图.png", "01_象牙白路面.png", "02_人行道大板.png", "03_路沿石.png",
             "04_路端踏石.png", "05_矮篱绣球.png", "06_石雕花箱.png", "07_草边野花.png"]
ART_LABELS = ["00 商业街改造效果图（概念）", "01 象牙白路面", "02 人行道大板", "03 路沿石",
              "04 路端踏石", "05 矮篱绣球", "06 石雕花箱", "07 草边野花"]
RANDOM_R56_SHOTS = {}


def ensure(p):
    p.mkdir(parents=True, exist_ok=True)


def save_jpg(src, dst, quality=84, max_w=1280):
    im = Image.open(src).convert("RGB")
    if max_w and im.width > max_w:
        im = im.resize((max_w, round(im.height * max_w / im.width)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality)


def copy_jpg(src, dst):
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def kv_file(path):
    kv = {}
    if not path.exists():
        return kv
    for line in path.read_text(encoding="utf-8", errors="ignore").splitlines():
        if "=" in line and not line.startswith("shot="):
            k, v = line.split("=", 1)
            kv[k.strip()] = v.strip()
        elif line.startswith("shot="):
            kv["shot"] = line.split("=", 1)[1].strip()
    return kv


def parse_keyvals(text):
    out = {}
    for line in text.splitlines():
        if "=" in line:
            k, v = line.split("=", 1)
            out[k.strip()] = v.strip()
    return out


def make_seam_sheet(tex_path, out_path, thumb=300):
    im = Image.open(tex_path).convert("RGB").resize((thumb, thumb), Image.LANCZOS)
    sheet = Image.new("RGB", (thumb * 2, thumb * 2))
    for i in range(2):
        for j in range(2):
            sheet.paste(im, (i * thumb, j * thumb))
    sheet.save(out_path, quality=90)


def make_cmp(a, b, out, label_h=0):
    ia = Image.open(a).convert("RGB")
    ib = Image.open(b).convert("RGB")
    h = 540
    wa = round(ia.width * h / ia.height)
    wb = round(ib.width * h / ib.height)
    ia = ia.resize((wa, h), Image.LANCZOS)
    ib = ib.resize((wb, h), Image.LANCZOS)
    sheet = Image.new("RGB", (wa + wb + 10, h), (24, 24, 24))
    sheet.paste(ia, (0, 0))
    sheet.paste(ib, (wa + 10, 0))
    out.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out, quality=84)


def collect_shots():
    shots = REV / "shots"
    ensure(shots)
    final_names = [
        "street_normal_day", "street_scheme_A", "street_scheme_B", "street_end_chamfer",
        "street_close_day", "street_island_day", "street_normal_day_grid", "street_normal_dusk", "street_normal_night",
        "decorated_normal", "decorated_close", "decorated_island", "decorated_night",
        "single_row_normal", "wide3_normal", "double_row_normal", "double_row_close",
        "residential_normal", "L_normal", "T_normal", "U_normal", "U_close", "mixed_decor_normal",
        "route1_normal", "route1_close", "route2_normal", "route2_close",
        "r56_street_two_rows", "r56_street_crossroads", "r56_mixed_block", "r56_repeat_row",
        "r56_town30_mixed", "r56_town60_mixed", "plaza_day", "plaza_dusk", "plaza_night",
    ]
    for n in final_names:
        p = FINAL / (n + ".png")
        if p.exists():
            save_jpg(p, shots / (n + ".jpg"))
        else:
            print("missing final", n)
    for s in range(5601, 5621):
        p = FINAL / f"random_{s}.png"
        if p.exists():
            save_jpg(p, shots / f"random_{s}.jpg")
    for n in ["ui_street_normal", "ui_street_close", "ui_street_decorated", "ui_route2", "ui_random_5601", "ui_plaza"]:
        p = UI / (n + ".png")
        if p.exists():
            save_jpg(p, shots / (n + ".jpg"))
    for n in ["val_mask_gallery", "val_road_field", "val_road_field_close"]:
        p = VAL / (n + ".png")
        if p.exists():
            save_jpg(p, shots / (n + ".jpg"))
    # dev previews / route2 previews
    for n in ["base_masks_sheet.jpg", "overlays_sheet.jpg", "props_sheet.jpg", "route2_preview.jpg",
              "hedge_corner.jpg", "hedge_grid.jpg", "tile_road_2x2.jpg", "tile_sidewalk_2x2.jpg", "curb_strip_preview.jpg"]:
        p = WORK / "previews" / n
        if p.exists():
            copy_jpg(p, shots / (f"dev_{n}" if not n.startswith("dev_") else n))
    # interaction snapshots
    for n in ["a1_fish_no_road", "a4_flower", "a5_garden", "a5_hedge_R_switch", "a5_decor_catalog",
              "a6_book_moved", "a7_road_hole", "a7_road_patched", "a8_planter_on_road", "a10_saved",
              "b3_loaded_zoom", "b4_loaded_zoom"]:
        p = REC / "shots" / (n + ".jpg")
        if p.exists():
            save_jpg(p, shots / f"int_{n}.jpg", quality=86, max_w=1280)
    # seam sheets
    make_seam_sheet(ROOT / "Assets/Resources/R57/Textures/road_ivory.png", shots / "seam_road_ivory.jpg")
    make_seam_sheet(ROOT / "Assets/Resources/R57/Textures/sidewalk_slab.png", shots / "seam_sidewalk_slab.jpg")
    # R56 original same camera + pairs
    pairs = [("street_normal_day", R56FINAL / "street_normal_day.png", FINAL / "street_normal_day.png")]
    for lay, r56name, r57name in [
        ("street_two_rows", "layout_street_two_rows", "r56_street_two_rows"),
        ("street_crossroads", "layout_street_crossroads", "r56_street_crossroads"),
        ("mixed_block", "layout_mixed_block", "r56_mixed_block"),
        ("repeat_row", "layout_repeat_row", "r56_repeat_row"),
        ("town30_mixed", "layout_town30_mixed", "r56_town30_mixed"),
        ("town60_mixed", "layout_town60_mixed", "r56_town60_mixed"),
        ("plaza_commercial", "plaza_commercial_day", "plaza_day"),
    ]:
        a = R56FINAL / (r56name + ".png")
        b = FINAL / (r57name + ".png")
        if a.exists() and b.exists():
            pairs.append((r57name, a, b))
    for s in range(5601, 5621):
        a = R56FINAL / f"layout_random_{s}.png"
        b = FINAL / f"random_{s}.png"
        if a.exists() and b.exists():
            pairs.append((f"random_{s}", a, b))
    for name, a, b in pairs:
        make_cmp(a, b, shots / f"cmp_{name}.jpg")
    save_jpg(R56FINAL / "street_normal_day.png", shots / "r56_street_normal_day.jpg", quality=88, max_w=1600)
    save_jpg(FINAL / "street_normal_day.png", shots / "r57_street_normal_day_big.jpg", quality=88, max_w=1600)
    # route1 vs route2 close pair
    if (FINAL / "route1_close.png").exists() and (FINAL / "route2_close.png").exists():
        make_cmp(FINAL / "route1_close.png", FINAL / "route2_close.png", shots / "cmp_route_close.jpg")
    if (FINAL / "route1_normal.png").exists() and (FINAL / "route2_normal.png").exists():
        make_cmp(FINAL / "route1_normal.png", FINAL / "route2_normal.png", shots / "cmp_route_normal.jpg")


def collect_video():
    ensure(REV / "video")
    shutil.copy2(REC / "R57_道路街景操作录像.mp4", REV / "video/R57_道路街景操作录像.mp4")


def collect_transparent():
    td = REV / "transparent"
    ensure(td)
    src = ROOT / "Assets/Resources/R57"
    for f in src.rglob("*.png"):
        rel = f.relative_to(src)
        dst = td / "R57" / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(f, dst)
    ensure(td / "icons")
    for f in (ROOT / "Assets/Resources/TownIcons").glob("r57_*.png"):
        shutil.copy2(f, td / "icons" / f.name)


def collect_evidence():
    ev = REV / "evidence"
    for sub in ["perf/editor", "perf/build", "diag", "interact", "params", "logs"]:
        ensure(ev / sub)
    for f in sorted(PERF.glob("_perf_*.txt")):
        shutil.copy2(f, ev / "perf/editor" / f.name)
    for f in sorted(PERFB.glob("_perf_*.txt")):
        shutil.copy2(f, ev / "perf/build" / f.name)
    for d in [FINAL, VAL]:
        for f in sorted(d.glob("_diag*.txt")):
            shutil.copy2(f, ev / "diag" / (d.name + "_" + f.name))
    for n in ["interact_meta.json", "real_save_hash.txt"]:
        shutil.copy2(REC / n, ev / "interact" / n)
    for f in sorted((REC / "save").glob("*.json")):
        shutil.copy2(f, ev / "interact" / f.name)
    for f in ["recordA.log", "recordB.log"]:
        if (REC / f).exists():
            shutil.copy2(REC / f, ev / "logs" / f)
    for n, dst in [("sources_meta.json", "sources_meta.json"), ("roads_meta.json", "roads_meta.json"),
                   ("props_meta.json", "props_meta.json"), ("route2_meta.json", "route2_meta.json")]:
        shutil.copy2(WORK / "out" / n, ev / "params" / dst)
    shutil.copy2(ROOT / "_simshots/r57/layout_metrics.json", ev / "params/layout_metrics.json")
    shutil.copy2(ROOT / "_simshots/r57/layouts_meta.json", ev / "params/layouts_meta.json")
    if (ROOT / "Library/BuildTool-last.txt").exists():
        shutil.copy2(ROOT / "Library/BuildTool-last.txt", ev / "logs/BuildTool-last.txt")
    for f in (ROOT / "_simshots/r57/val").glob("player.log"):
        shutil.copy2(f, ev / "logs/val_player.log")


def collect_sources():
    sd = REV / "sources"
    for sub in ["scripts", "runtime", "runtime_modified", "params", "layouts", "previews"]:
        ensure(sd / sub)
    for f in sorted((ROOT / "Tools/r57").glob("*.py")):
        shutil.copy2(f, sd / "scripts" / f.name)
    for f in ["Assets/Scripts/R57RoadStyle.cs", "Assets/Scripts/R57GroundFollower.cs",
              "Assets/Scripts/R57LabRuntime.cs", "Assets/Editor/R57LabInstaller.cs"]:
        shutil.copy2(ROOT / f, sd / "runtime" / Path(f).name)
    for f in ["Assets/Editor/BuildTool.cs", "Assets/Scripts/BuildManager.cs", "Assets/Scripts/BuildingInstance.cs",
              "Assets/Scripts/R54RoadStyle.cs", "Assets/Scripts/R56Paving.cs", "Assets/Scripts/SaveIsolationBootstrap.cs"]:
        shutil.copy2(ROOT / f, sd / "runtime_modified" / Path(f).name)
    for f in sorted(WORK.glob("out/*.json")):
        shutil.copy2(f, sd / "params" / f.name)
    for f in (ROOT / "_simshots/r57").glob("plan_*.json"):
        shutil.copy2(f, sd / "params" / f.name)
    shutil.copy2(ROOT / "_simshots/r57/layout_metrics.json", sd / "params/layout_metrics.json")
    for f in sorted((ROOT / "_simshots/r57/layouts").glob("*.json")):
        shutil.copy2(f, sd / "layouts" / f.name)
    for n in ["street_straight", "street_two_rows", "street_crossroads", "mixed_block", "repeat_row",
              "town30_mixed", "town60_mixed", "plaza_commercial"] + [f"random_{s}" for s in range(5601, 5621)]:
        p = ROOT / "_simshots/r56/layouts" / f"{n}.json"
        if p.exists():
            shutil.copy2(p, sd / "layouts" / f"r56_{n}.json")
    for f in sorted((WORK / "previews").glob("*.jpg")):
        shutil.copy2(f, sd / "previews" / f.name)
    (sd / "README.txt").write_text(
        "R57 复现脚本与参数\n"
        "1. python Tools/r57/build_sources.py   # 原画去底/缝检/路沿角校正/踏石野花独立拆分/矮篱网格校正\n"
        "2. python Tools/r57/build_roads.py     # 16 邻接 × 3 变体 × 圆角/切角基础精灵 + 遮罩 + 16 人行道叠加\n"
        "3. python Tools/r57/build_props.py     # 矮篱横/纵/转角、花箱精灵与图鉴图标\n"
        "4. python Tools/r57/build_route2.py    # 路线二 4 样本（主体去底座 + 贴格地面层）\n"
        "5. python Tools/r57/gen_layouts.py     # R57 自定义布局（复用 R56 20 随机/城镇布局）\n"
        "6. python Tools/r57/gen_validation.py  # 16 邻接全组合 + 大面积连续路面验证布局\n"
        "7. python Tools/r57/make_plan.py       # 生成 visual/random/routes/perf/ui/validation 镜头计划\n"
        "8. Unity: R57LabInstaller.InstallAll() # 安装资源/预制体/BuildingData\n"
        "9. 构建: BuildTool.BuildWindowsR57()   # 输出 Builds/Windows_R57（-freebuild -r57）\n"
        "10. 真实构建镜头: Builds/Windows_R57/第十一日.exe -freebuild -r57 -r57plan <plan.json> -savedir <dir>\n"
        "11. 交互录像: python Tools/r57/record_interact.py（真实 OS 鼠标输入，游戏窗口前台）\n"
        "12. 指标: python Tools/r57/analyze_layouts.py；评审包: python Tools/r57/build_review.py\n"
        "参数：config.py；params/*.json（缝/路沿/道具/路线二/布局指标/计划）。\n",
        encoding="utf-8")


def img(src, cap="", cls=""):
    return (f'<figure class="{cls}"><a href="{html.escape(src)}" target="_blank">'
            f'<img loading="lazy" src="{html.escape(src)}" alt="{html.escape(cap)}"></a>'
            f'<figcaption>{html.escape(cap)}</figcaption></figure>')


def section(sid, title, body):
    return f'<section id="{sid}"><h2>{title}</h2>{body}</section>'


def table(headers, rows):
    th = "".join(f"<th>{html.escape(str(h))}</th>" for h in headers)
    trs = "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in rows)
    return f'<div class="tablewrap"><table><thead><tr>{th}</tr></thead><tbody>{trs}</tbody></table></div>'


CSS = """
:root{--bg:#f4f1e8;--paper:#fffdf7;--ink:#26303a;--muted:#66717c;--line:#d9d3c4;--accent:#2f6f73}
*{box-sizing:border-box}html{scroll-behavior:smooth}
body{margin:0;background:var(--bg);color:var(--ink);font-family:"Microsoft YaHei","PingFang SC",system-ui,sans-serif;line-height:1.65}
header{background:linear-gradient(135deg,#223e4a,#345f63 55%,#8a6041);color:#fff;padding:32px 28px 28px}
header .wrap{max-width:1500px;margin:0 auto}
h1{margin:0 0 8px;font-size:29px;letter-spacing:.5px}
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
.grid2 figure img,.grid3 figure img,.grid4 figure img{aspect-ratio:16/9;object-fit:cover}
table{width:100%;border-collapse:collapse;font-size:12.6px;margin:8px 0;background:#fff}
th,td{border:1px solid #dcd6c8;padding:5px 7px;text-align:left;vertical-align:top}
th{background:#e9eee9;color:#213c43;font-weight:600;position:sticky;top:0}
tbody tr:nth-child(even){background:#faf8f1}
.tablewrap{overflow:auto;max-height:520px;border:1px solid var(--line);border-radius:8px}
.tablewrap table{margin:0;border:0}
.note{background:#f3f7f2;border-left:4px solid #7da58a;padding:8px 12px;border-radius:4px;font-size:13.5px}
.warn{background:#fbf3e8;border-left:4px solid #c98b45;padding:8px 12px;border-radius:4px;font-size:13.5px}
.small{font-size:12.5px;color:var(--muted)}
.cards{display:grid;grid-template-columns:repeat(4,1fr);gap:10px;margin:10px 0}
.card{background:#f6f4ec;border:1px solid var(--line);border-radius:8px;padding:10px 12px}
.card b{display:block;font-size:18px;color:#25525a}
.card span{font-size:12.5px;color:var(--muted)}
video{width:100%;max-width:1100px;border-radius:8px;background:#000;display:block;margin:10px 0}
ul,ol{padding-left:22px}li{margin:3px 0}
.kv{font-size:13px;color:#3f4b54}
footer{max-width:1500px;margin:0 auto;padding:10px 22px 40px;color:var(--muted);font-size:12.5px}
@media(max-width:1100px){.grid5{grid-template-columns:repeat(3,1fr)}.grid4{grid-template-columns:repeat(2,1fr)}.cards{grid-template-columns:repeat(2,1fr)}.grid3{grid-template-columns:1fr 1fr}}
@media(max-width:720px){.grid2,.grid3,.grid4,.grid5{grid-template-columns:1fr}}
"""


def perf_rows(folder):
    rows = []
    order = ["perf_street_A", "perf_street_B", "perf_street_C", "perf_street_C_nodecor", "perf_decorated_C",
             "perf_town60_A", "perf_town60_C", "perf_street_two_rows_A", "perf_street_two_rows_C"]
    for n in order:
        kv = kv_file(folder / f"_perf_{n}.txt")
        if not kv:
            continue
        tex = kv.get("textureCurrentTextureMemory", "")
        tex_mb = f"{int(tex) / 1048576:.1f} MB" if tex.isdigit() and int(tex) > 0 else "—"
        rows.append([
            f"<code>{n.replace('perf_', '')}</code>", kv.get("scheme", ""), kv.get("avgMs", ""), kv.get("fps", ""),
            kv.get("drawCalls", ""), kv.get("triangles", ""), tex_mb,
            kv.get("visibleRoadTiles", ""), kv.get("visibleOverlayChildren", ""), kv.get("visibleDecorChildren", ""),
            f"{kv.get('editRefresh1x1Ms', '—')} ms / {kv.get('editRefresh1x1Tiles', '—')} 块",
            f"{kv.get('fullRefreshMs', '—')} ms / {kv.get('fullRefreshTiles', '—')} 块",
        ])
    return rows


def build_html(commits):
    sources = json.loads((WORK / "out/sources_meta.json").read_text(encoding="utf-8"))
    roads = json.loads((WORK / "out/roads_meta.json").read_text(encoding="utf-8"))
    props = json.loads((WORK / "out/props_meta.json").read_text(encoding="utf-8"))
    route2 = json.loads((WORK / "out/route2_meta.json").read_text(encoding="utf-8"))
    metrics = json.loads((ROOT / "_simshots/r57/layout_metrics.json").read_text(encoding="utf-8"))
    meta = json.loads((REC / "interact_meta.json").read_text(encoding="utf-8"))
    commit_txt = "、".join(f"<code>{c}</code>" for c in commits)

    parts = []
    parts.append(section("overview", "总览与快速结论", f"""
<div class="cards">
  <div class="card"><b>16 × 3 × 2</b><span>四向邻接态 × 3 变体 × 圆角/切角基础路块（96 精灵 + 独立遮罩）</span></div>
  <div class="card"><b>4 侧 × 2 × 2</b><span>16 种人行道/路沿叠加态（贴合/渐隐 × 前后端）</span></div>
  <div class="card"><b>6 + 6</b><span>路端踏石 / 草边野花独立透明精灵，确定性坐标种子</span></div>
  <div class="card"><b>4 + 4</b><span>可建造装饰（矮篱横/纵/转角 + 花箱）与路线二建筑样本</span></div>
</div>
<p class="kv">日期：2026-12-16 · 分支：<code>experiment/town-streetscape-r57</code>（自 <code>experiment/town-commercial-r56</code> / <code>048565c</code> 分出）· 本地提交（未推送、未合并）：{commit_txt}</p>
<p>默认采用<b>方案 C</b>：01 象牙白路面作世界坐标连续底纹 + 02 人行道大板连续铺装 + 03 路沿石 + 草边过渡；是否作为最终美术方向由人工验收决定。</p>
<div class="note"><b>技术验证与美术验收分开：</b>真实 Windows 构建、真实 OS 鼠标输入交互录像、存读档、真实存档哈希前后一致、20 组随机布局同机位复测、性能与编辑刷新开销均已实测；水彩观感、铺装比例、矮篱/花箱尺度与路线二样本是否达标，留待人工评审。</div>
<div class="warn"><b>与原画目录关系：</b>原始原画位于 <code>{ART_REL}</code>，本页全部用相对链接引用，不在评审包内重复拷贝。</div>
"""))

    art_links = "".join(f'<a href="{html.escape(ART_REL + n)}" target="_blank">{html.escape(lbl)}</a>' for n, lbl in zip(ART_NAMES, ART_LABELS))
    parts.append(section("triple", "首页三方对比：概念图 / R56 原版 / R57 游戏内", f"""
<div class="grid3">
  <figure><a href="{html.escape(ART_REL + ART_NAMES[0])}" target="_blank"><img loading="lazy" src="{html.escape(ART_REL + ART_NAMES[0])}" alt="概念图"></a><figcaption>概念图 · 00 商业街改造效果图（相对链接原画）</figcaption></figure>
  {img("shots/r56_street_normal_day.jpg", "R56 原版游戏内 · street_straight 同机位（无 R57 新路面）")}
  {img("shots/r57_street_normal_day_big.jpg", "R57 游戏内 · 方案 C 同机位（象牙白路面 + 人行道 + 路沿）")}
</div>
<p class="small">R56 与 R57 使用完全相同的相机（camX=4.7524, camY=1.2345, ortho=2.458, 日间 0.25）与同一布局 <code>street_straight</code>；概念图为手绘透视插画，并非等距网格同机位，仅供风格/元素参照。</p>
<p class="kv">原画相对链接：{art_links}</p>
<div class="grid4">
  {img("shots/street_normal_day.jpg", "方案 C · 正常视距白天")}
  {img("shots/street_close_day.jpg", "方案 C · 近景白天")}
  {img("shots/street_island_day.jpg", "方案 C · 全岛视距")}
  {img("shots/street_normal_day_grid.jpg", "方案 C · F6 网格叠加")}
</div>
"""))

    st = sources
    seam_rows = [
        ["01 象牙白路面", "1254×1254", f"{st['road']['lr_wrap']:.2f} / {st['road']['lr_adj']:.2f}", f"{st['road']['tb_wrap']:.2f} / {st['road']['tb_adj']:.2f}",
         f"[{st['road']['mean'][0]:.1f}, {st['road']['mean'][1]:.1f}, {st['road']['mean'][2]:.1f}]", f"{st['road']['std']:.1f}"],
        ["02 人行道大板", "1254×1254", f"{st['sidewalk']['lr_wrap']:.2f} / {st['sidewalk']['lr_adj']:.2f}", f"{st['sidewalk']['tb_wrap']:.2f} / {st['sidewalk']['tb_adj']:.2f}",
         f"[{st['sidewalk']['mean'][0]:.1f}, {st['sidewalk']['mean'][1]:.1f}, {st['sidewalk']['mean'][2]:.1f}]", f"{st['sidewalk']['std']:.1f}"],
    ]
    parts.append(section("roads", "道路系统：16 邻接态、世界连续贴图与路沿/人行道", f"""
<h3>实现概要</h3>
<ul class="kv">
<li><b>基础路块</b>：710×427 画布、PPU 200、pivot (0.5, 72/427)，2×2 格/块。16 种四向邻接遮罩（bit0 +x / bit1 +y / bit2 -x / bit3 -y）× 3 变体 × 2 路端（圆角 <code>round</code> / 切角 <code>chamfer</code>），烘焙边缘、草边过渡带（0.10 格内缩 + 0.014 抖动）、草缘阴影与前立面。</li>
<li><b>连续路面</b>：<code>R54/Road</code> shader 直接由世界坐标反算网格坐标，采样 <code>road_ivory</code> 贴图，每 8×8 格重复一次，<b>无逐块重置</b>；三个变体仅由 (x,y) 哈希选择边缘与纹理变化；不沿用 R56 商铺 4 格半径替换路面的做法。</li>
<li><b>人行道 + 路沿叠加层</b>：独立子精灵叠加在路块上，16 态（4 侧 × 低端贴合/渐隐 × 高端贴合/渐隐）。贴图 <code>sidewalk_slab</code> 按 6×6 格世界连续采样；路沿石取自 03 路沿石，原画角度 {st['curb']['source_angle_deg']:.2f}° 校正到网格 {st['curb']['grid_angle_deg']:.3f}°，每 2 格 {st['curb']['stones_per_2cells']} 块，带顶面 + 前立面 + 接触阴影；叠加宽度 {roads['side_w']}（配置），路沿宽 {roads['curb_w']}。</li>
<li><b>生成规则</b>：仅当路块某侧相邻 2 格内有 Residential/Commercial 建筑（FrontCells）时生成对应侧人行道；不计算 Decoration_02（喷泉）等装饰。同一侧相邻的另一路块若同样临街则贴合（flush），否则渐隐收尾（taper）。全部由真实网格邻接关系实时计算。</li>
<li><b>路端与草地</b>：圆角半径 0.34、切角 0.46；草边过渡宽 0.30；草面保留原有岛屿草地，不改全局草地/管线/不重绘岛屿。</li>
<li><b>对角相邻</b>：未新增对角连通规则，沿用游戏四向邻接；对角相接的路块不连通，各自圆角分离。</li>
</ul>
<h3>四边平铺 / 接缝与色调检查</h3>
""") + table(
        ["贴图", "尺寸", "左右 wrap / 相邻差（越小越接近平铺）", "上下 wrap / 相邻差", "平均 RGB（处理后）", "标准差"],
        seam_rows) + f"""
<div class="grid4">
  {img("shots/seam_road_ivory.jpg", "road_ivory 2×2 平铺中心接缝检查")}
  {img("shots/seam_sidewalk_slab.jpg", "sidewalk_slab 2×2 平铺中心接缝检查")}
  {img("shots/val_road_field.jpg", "实机验证：10×6 路块大面积连续路面（无逐块重置/接缝）")}
  {img("shots/val_road_field_close.jpg", "实机验证：连续路面近景（砖纹、草缘野花、圆角外缘）")}
</div>
<p class="small">说明：wrap 差值为图像上下/左右边缘行/列循环后的像素差，与相邻行/列平均差同量级即说明没有明显硬接缝；路面色调在预处理时略暖（R×1.015 / G×0.985 / B×0.925），与 R56 场景日照协调。实际观感与色温是否合意留待人工判断。</p>
<h3>四向邻接 16 态与叠加层验证</h3>
{img("shots/val_mask_gallery.jpg", "实机验证布局 r57_mask_gallery：16 组四向邻接全组合（含孤立/直路/转角/T/十字/四向；点击放大 1920×1080）")}
<div class="grid2">
  {img("shots/dev_base_masks_sheet.jpg", "烘焙基础精灵遮罩拼图（16 邻接 × 变体/路端示例）")}
  {img("shots/dev_overlays_sheet.jpg", "人行道 + 路沿叠加层 16 态拼图（4 侧 × 贴合/渐隐）")}
</div>
<h3>路端踏石与草边野花</h3>
<div class="grid3">
  {img("shots/street_normal_day.jpg", "默认圆角路端（round）")}
  {img("shots/street_end_chamfer.jpg", "切角路端（chamfer，F5 切换对照）")}
  {img("shots/decorated_close.jpg", "近景：路端踏石 / 草边野花 / 矮篱花箱")}
</div>
<p class="small">04 路端踏石与 07 草边野花各拆为 6 个独立透明精灵；死端踏石只在真正断开且非临街的路端出现（含并排双排路的端头判定）；草边野花按 (x, y, side, salt) 哈希确定性生成（约 30% 概率），不占格、无碰撞、不拦截鼠标、不影响建筑选择或经济；重铺/读档/移动镜头后位置一致。F4 可开关装饰（<code>-r57decor 0</code>）。</p>
""")

    parts.append(section("paving", "三种铺装方案同机位对比（A / B / C）", f"""
<div class="grid3">
  {img("shots/street_scheme_A.jpg", "A · R56 旧路（R54 路面 + 商铺 4 格半径 R56Paving）")}
  {img("shots/street_scheme_B.jpg", "B · 象牙白路面 + 自然草边（无人行道叠加）")}
  {img("shots/street_normal_day.jpg", "C · 象牙白路面 + 连续人行道大板 + 路沿（默认）")}
</div>
<p class="note"><b>采用方案 C。</b>A 仅保留为回退对照（<code>F7</code> 循环 A→B→C；<code>-r57scheme A</code>）；B 用于比较“仅换路面”与“加连续人行道/路沿”的差别。三者共用同一相机与 <code>street_straight</code> 布局。C 的人行道完全由建筑临街邻接实时生成，不再依赖 R56 商铺固定半径替换。</p>
<p class="small">路宽沿用 2×2 路块：单排 2 格宽、双排 4 格宽、三排 6 格宽（分别见 single_row / street_straight / wide3 布局）。商业街与住宅巷道使用同一套 C 规则（住宅同样触发人行道/路沿）；未新增任何经营规则，自由建造习惯保持不变。</p>
"""))

    r2_rows = []
    for k, v in route2.items():
        r2_rows.append([f"<code>{k}</code>", f"{v['w']}×{v['h']}", v["kind"], f"{v['canvas'][0]}×{v['canvas'][1]}",
                        f"{v['removed_px']:,}", html.escape(Path(v["source"]).name)])
    parts.append(section("buildings", "建筑与地面衔接：路线一（保留原底座）vs 路线二（重建贴格地面层）", f"""
<h3>路线一：保留原画底座，用连续人行道整合门槛</h3>
<div class="grid3">
  {img("shots/route1_close.jpg", "路线一实机样本（花店 / 咖啡馆 / 鱼店 / 书店 + 连续人行道/路沿）")}
  {img("shots/street_close_day.jpg", "路线一近景：门前大板人行道从门槛下方连续通过")}
  {img("shots/decorated_close.jpg", "路线一 + 矮篱花箱 + 长椅街灯（R55 复用）")}
</div>
<p class="small">路线一不改动 R56 商铺精灵：保持建筑原画完整性（不压扁、不重绘、不用程序化色块替代）；连续人行道与路沿覆盖门前地面，消除草地细缝与双路沿；但部分商铺自带底座（尤其花店、咖啡馆的粉色菱形底座边）在近景仍能辨认，未彻底消除“独立底板感”。</p>
<h3>路线二：抠除主体前景底座条 + 贴格地面子层（4 个样本）</h3>
<div class="grid2">
  {img("shots/route2_normal.jpg", "路线二实机样本（花店 / 鱼店 / 咖啡馆 / 蓝瓦庭院住宅）")}
  {img("shots/route2_close.jpg", "路线二近景：主体 + 贴格人行道纹理地面层，门槛与道路衔接")}
</div>
<div class="grid2">
  {img("shots/dev_route2_preview.jpg", "路线二源预览（主体去除前裙 + 贴格地面）")}
  {img("shots/ui_route2.jpg", "真实构建带 UI：路线二样本在游戏内")}
</div>
<div class="grid2">
  {img("shots/cmp_route_normal.jpg", "同机位对照：左 路线一 / 右 路线二（正常视距）")}
  {img("shots/cmp_route_close.jpg", "同机位对照：左 路线一 / 右 路线二（近景）")}
</div>
{table(["路线二样本", "占地", "抠除类型", "画布", "抠除像素", "来源精灵"], r2_rows)}
<p class="note">路线二样本以独立图鉴条目 <code>r57r2_*</code>（“路线二·花店/鱼店/咖啡馆/蓝瓦庭院住宅”）加入，不替换默认六商铺；主体保留建筑与前景小物，仅去除前裙底座条并生成 1200² 贴格地面子层（<code>R57Ground</code>，排序 root−1，随主体移动/旋转/显隐）。自动颜色+连通域抠除可能误伤底座外的少量前景花瓣/小物，需要人工细修。</p>
<p class="small">水果店入口在右侧、陈列面在入口对侧：沿用 R56 朝向契约未改动；R57 人行道叠加在道路侧，不覆盖门槛与入口格；装饰类道具不挡路、不占路格。所有道路叠加由邻接产生，与商铺类型半径无关。</p>
"""))

    parts.append(section("decor", "可建造街景装饰：矮篱绣球、石雕花箱与 R55 复用", f"""
<div class="grid3">
  {img("shots/dev_props_sheet.jpg", "透明精灵预览：矮篱横 4×1 / 纵 1×4 / 转角 2×2 / 石雕花箱 1×1")}
  {img("shots/decorated_normal.jpg", "完整装饰商业街（矮篱/花箱 + R55 长椅/街灯/树）")}
  {img("shots/decorated_night.jpg", "同一街道夜景（继承昼夜系统，无额外重打光）")}
</div>
<div class="grid3">
  {img("shots/int_a5_decor_catalog.jpg", "图鉴「装饰」页签：可建造道具预览与占地")}
  {img("shots/int_a5_hedge_R_switch.jpg", "按 R 切换矮篱横/纵方向（占格同步 4×1 ↔ 1×4）")}
  {img("shots/int_a5_garden.jpg", "实机摆放：转角 + 连续横向两段 + 纵向两段 + 花箱")}
</div>
<p class="kv">规格：05 矮篱基线拟合斜率 −0.4511 校正到网格 −0.5（保留原画花叶笔触）；横/纵/转角均为 1200² 画布、PPU 100、rootScale 0.2、pivot (0.5, 50/1200)，与建筑精灵同契约；花箱 1×1 独立。支持：图鉴选中 → 网格预览/可建着色/占用提示；R：矮篱横↔纵切换方向、转角/花箱镜像翻转（R55Orientable，旋转状态写入存档 <code>rotation</code>）；M 移动；拆除两次点击确认；保存/读取布局；不自动为玩家装饰街道。R55 长椅/街灯/三品种树/灌木/花坛继续可用并出现在 decorated/mixed 布局中。</p>
<p class="warn">已知限制：转角 2×2 目前只有一种 V 形朝向（两臂沿 +x/+y），镜像翻转对 V 形轮廓基本不可见；四个象限的转角变体需后续补充 3 张精灵与状态切换。横/纵矮篱使用独立图鉴件并可在预览中按 R 互换，而非原地旋转单张图。</p>
"""))

    layout_rows = []
    for k, v in metrics.items():
        if not (k.startswith("r57:") or k in ["r56:street_straight", "r56:street_two_rows", "r56:street_crossroads", "r56:mixed_block",
                                              "r56:repeat_row", "r56:town30_mixed", "r56:town60_mixed", "r56:plaza_commercial"]):
            continue
        layout_rows.append([f"<code>{k}</code>", v["roadTiles"], v["components"], v["deadEnds"], v["crossings"], v["isolated"],
                            v["nonRoad"], v["shops"], v["houses"], v["props"], v["noRoadNeedRoad"], v["invalid"]])
    rand_rows = []
    for s in range(5601, 5621):
        v = metrics.get(f"r56:random_{s}")
        if v:
            rand_rows.append([str(s), v["shops"], v["houses"], v["roadTiles"], v["components"], v["deadEnds"], v["crossings"],
                              v["noRoadNeedRoad"], v["isolated"], v["invalid"]])
    parts.append(section("layouts", "布局验证：街道形态、道路宽度、路口与全城", f"""
<h3>R57 自定义布局</h3>
<div class="grid4">
  {img("shots/decorated_normal.jpg", "完整装饰商业街 street_straight_decorated（6 铺 + 矮篱花箱长椅街灯）")}
  {img("shots/single_row_normal.jpg", "单排 2 格宽道路 single_row_shop")}
  {img("shots/wide3_normal.jpg", "三排 6 格宽道路 wide3_street")}
  {img("shots/double_row_normal.jpg", "真双排共享一条 4 格宽道路 double_row_shared（12 铺）")}
  {img("shots/residential_normal.jpg", "住宅巷道 residential_lane（R54/R53 住宅 6 栋）")}
  {img("shots/L_normal.jpg", "L 形街道 street_L（连续转弯）")}
  {img("shots/T_normal.jpg", "T 形路口 street_T")}
  {img("shots/U_normal.jpg", "U 形街道 street_U（两处转弯 + 临街住宅/商铺）")}
  {img("shots/mixed_decor_normal.jpg", "住宅 + 商铺混合街区 + 装饰 mixed_block_decor")}
  {img("shots/route1_normal.jpg", "路线一建筑样本 route1_street")}
  {img("shots/route2_normal.jpg", "路线二建筑样本 route2_street")}
  {img("shots/double_row_close.jpg", "双排共享道路近景（两排建筑朝向/镜像）")}
</div>
<p class="small">真双排共享一条路：北排商铺正对道路，南排使用 R56 两朝向契约的镜像朝向（入口/招牌面翻转），说明当前引擎只支持两朝向、不支持四向自由旋转；南排镜像后的外观与底座观感请人工确认。</p>
<h3>复用 R56 布局同机位回归</h3>
<div class="grid4">
  {img("shots/r56_street_two_rows.jpg", "street_two_rows（R56 原布局，两条独立平行道路）")}
  {img("shots/r56_street_crossroads.jpg", "street_crossroads（十字路口与转角商铺）")}
  {img("shots/r56_mixed_block.jpg", "mixed_block（住宅 + 商铺混合）")}
  {img("shots/r56_repeat_row.jpg", "repeat_row（同种商铺重复排布）")}
  {img("shots/r56_town30_mixed.jpg", "town30_mixed 30 栋小镇")}
  {img("shots/r56_town60_mixed.jpg", "town60_mixed 60 栋小镇（345 路块）")}
  {img("shots/plaza_day.jpg", "喷泉广场商业中心 · 白天")}
  {img("shots/plaza_dusk.jpg", "喷泉广场商业中心 · 黄昏")}
</div>
<div class="grid4">
  {img("shots/street_normal_dusk.jpg", "street_straight · 黄昏")}
  {img("shots/street_normal_night.jpg", "street_straight · 夜晚")}
  {img("shots/plaza_night.jpg", "广场 · 夜晚")}
  {img("shots/decorated_island.jpg", "装饰商业街 · 全岛视距")}
</div>
<h3>真实 Windows 构建带 UI 截图（1280×720）</h3>
<div class="grid3">
  {img("shots/ui_street_normal.jpg", "UI · 方案 C 正常视距")}
  {img("shots/ui_street_close.jpg", "UI · 方案 C 近景")}
  {img("shots/ui_street_decorated.jpg", "UI · 完整装饰商业街")}
  {img("shots/ui_route2.jpg", "UI · 路线二样本街道")}
  {img("shots/ui_random_5601.jpg", "UI · 随机布局 seed 5601")}
  {img("shots/ui_plaza.jpg", "UI · 喷泉广场")}
</div>
<h3>布局指标（真实网格邻接统计）</h3>
{table(["布局", "路块", "连通分量", "死端路块", "路口(≥3 向)", "孤立路块", "非路对象", "商铺", "住宅", "装饰/道具", "无路商铺/住宅", "非法格"], layout_rows)}
<p class="small">死端/路口按路块 4 邻接度计算；无路商铺/住宅统计商业/住宅类建筑四边 1 格内均不临路者。R57 自定义布局中 street_L / mixed_block_decor 各有 1 栋无路建筑（继承 R56 自由放置配额或住宅），其余 0；无孤立路块（mask_gallery 的 1 个孤立路块是 16 态测试用的 mask 0 单块）。所有布局 0 非法格。</p>
"""))

    rand_imgs = "".join(img(f"shots/random_{s}.jpg", f"seed {s}（与 R56 plan_final.json 同机位）") for s in range(5601, 5621))
    rand_cmps = "".join(img(f"shots/cmp_random_{s}.jpg", f"seed {s}：左 R56 原版 / 右 R57 方案 C") for s in range(5601, 5621))
    parts.append(section("random", "20 组随机合法布局同机位复测（seeds 5601–5620，未筛选）", f"""
<p>直接复用 R56 生成的 20 组随机布局 JSON 与 <code>_simshots/r56/plan_final.json</code> 中的相机参数，<b>未人工美化、未筛选、未改建筑坐标</b>。下方为 R57 画面；随机生成器本身的自由放置配额（约 1/7）会保留少量无路商铺/住宅，部分种子含多条独立路网（继承自 R56），均如实保留。</p>
<div class="grid4">{rand_imgs}</div>
<details><summary>展开全部 20 组 R56 / R57 同机位并排对照</summary><div class="grid2">{rand_cmps}</div></details>
{table(["种子", "商铺", "住宅", "路块", "连通分量", "死端路块", "路口(≥3 向)", "无路商铺/住宅", "孤立路块", "非法格"], rand_rows)}
<p class="small">观察：随机布局均包含十字/丁字路口；种子 5603、5608、5609 路口少且路块稀疏，5604（2 分量）与 5616（3 分量）存在不连通路网，均为 R56 生成器原始结果，未过滤。全部 20 组 0 非法格。</p>
"""))

    ep_rows = perf_rows(PERF)
    b_rows = perf_rows(PERFB)
    parta = meta.get("partA_saved") or []
    from collections import Counter
    cnt = Counter(b[0] for b in parta)
    cnt_txt = "、".join(f"{k}×{v}" for k, v in sorted(cnt.items()))
    parts.append(section("perf", "性能对比（R56 旧路 A vs R57 方案 C）与交互录像", f"""
<h3>同机位性能采样（120 帧均值；编辑器 Play Mode 与真实 Windows 构建）</h3>
<p class="small">编辑器 Play Mode（无垂直同步封顶）：街景 <code>street_straight</code> 30 路块 A 3.63ms / B 3.96ms / C 3.93ms，城镇 town60（345 路块）A 7.99ms / C 11.64ms；独立 Windows 构建内 9 个采样均被 144Hz 垂直同步封顶在约 6.94ms（A/C 帧时间无可见差异），但 Draw Call 与贴图内存有明确差值。注意 <code>recorderTextureMemory</code> 在构建内为 −1（Recorder 不可用），采用 <code>Texture.currentTextureMemory</code>。编辑器中 C 相对 A 的贴图内存差值主要来自未压缩导入的路块遮罩/精灵与叠加态。</p>
{table(["场景/方案", "方案", "平均 ms", "FPS", "Draw Calls", "三角形", "贴图内存", "可见路块", "叠加层子对象", "装饰子对象", "编辑刷新 1×1 耗时/路块", "全量刷新耗时/路块"], ep_rows)}
<h4>真实 Windows 构建（Builds/Windows_R57）</h4>
{table(["场景/方案", "方案", "平均 ms", "FPS", "Draw Calls", "三角形", "贴图内存", "可见路块", "叠加层子对象", "装饰子对象", "编辑刷新 1×1 耗时/路块", "全量刷新耗时/路块"], b_rows)}
<p class="note"><b>道路编辑开销：</b>铺路/拆路/补丁/移动只调用 <code>R57RoadStyle.RefreshAroundRect</code>（9×9 格缓冲），构建内实测 0.2–1.5ms 刷新 6–14 块路；对比全量 <code>RefreshAllRoads</code> 0.7–18.8ms（town60 345 块）。方案 C 下商铺放置/移动不再触发全岛道路重建（仅方案 A 需要）；读档、F7 切换方案与喷泉变更仍走一次全量刷新。</p>
<h3>真实 Windows 构建交互录像</h3>
<video controls preload="metadata" poster="shots/int_a5_garden.jpg"><source src="video/R57_道路街景操作录像.mp4" type="video/mp4"></video>
<p class="small">文件 <code>video/R57_道路街景操作录像.mp4</code>：Part A 约 213 秒 + Part B 约 11 秒，8fps，1536×864，由真实 OS 输入驱动 <code>Builds/Windows_R57/第十一日.exe -freebuild -r57 -savedir &lt;隔离目录&gt;</code> 录制，画面 PrintWindow 抓取并叠加光标与中文字幕。</p>
<div class="note"><b>输入方式：本次为真实鼠标/键盘输入</b>（<code>SetCursorPos</code> + <code>mouse_event</code> + <code>keybd_event</code>，每次操作前校验游戏窗口为系统前台窗口），不是窗口消息模拟输入。</div>
<ol>
<li>Part A：空岛起步；先在空地放鱼店（提示「没挨着路，没法营业」）→ 道路页签按住拖动连铺两排 4 格宽主街，鱼店门前自动出现连续人行道/路沿与草边野花；</li>
<li>从主街向北、向南再拖动两条支路形成十字路口；支路尽头圆角收尾并生成踏石；</li>
<li>道路页签/商业页签：先路后建放置花店（V 换外观）、咖啡馆、书店（右侧留空位）；</li>
<li>装饰页签：放转角 2×2 → 横矮篱连续两段 → 新位置按 R 切到纵向矮篱并放置 → 纵向矮篱连续两段 → 花箱（按 R 翻转）两个；</li>
<li>M 移动模式：拖动书店移入空位，人行道/路沿随建筑位置自动重算；拖动花箱平移 2 格；</li>
<li>拆除模式：点掉主街中间一块路（缺口两侧变路端 + 踏石），再用道路点回缺口完成补丁；拆掉支路尽头一块路并在旧路位置摆放花箱；拆掉一个花箱，路面与相邻矮篱不受影响；</li>
<li>保存布局；关闭后以同一隔离存档重启并点击「读取布局」，全部对象（含矮篱方向、花箱翻转、移动后的书店与旧路位置花箱）恢复；滚轮拉近查看成品；</li>
<li>验证结果：保存前布局与重启读档后布局完全一致（56 对象：{cnt_txt}）；真实存档 <code>savegame.json</code> / <code>freebuild_layout.json</code> 前后哈希一致（见 <code>evidence/interact/real_save_hash.txt</code>）。</li>
</ol>
<div class="grid4">
  {img("shots/int_a1_fish_no_road.jpg", "先建后铺路：鱼店先落地（未接路提示）")}
  {img("shots/int_a4_flower.jpg", "铺路后：人行道/路沿自动接到花店门前")}
  {img("shots/int_a5_garden.jpg", "矮篱转角 + 连续排布 + 花箱")}
  {img("shots/int_a5_hedge_R_switch.jpg", "R 切换横/纵方向")}
  {img("shots/int_a6_book_moved.jpg", "M 移动书店：人行道随位置重算")}
  {img("shots/int_a7_road_hole.jpg", "拆除中间路块：缺口与路端踏石")}
  {img("shots/int_a7_road_patched.jpg", "重新点回缺口：邻接无缝拼回")}
  {img("shots/int_b3_loaded_zoom.jpg", "Part B：读档后滚轮拉近的成品街道")}
</div>
<p class="small">预览一致性：方案 C 下的道路建造虚影改用 R57 基础路块精灵与材质（<code>R57RoadStyle.ConfigurePreview</code>），拖动预览与实际落地一致；拖路过程已检查无残影/闪块；快速划过已占格时仍会出现既有「这里已经有建筑」提示，这是原 R56 行为。</p>
"""))

    parts.append(section("tech", "工程安全、入口与回退", f"""
<ul class="kv">
<li><b>分支与提交</b>：<code>experiment/town-streetscape-r57</code> 自 <code>experiment/town-commercial-r56</code>（048565c）分出；本地提交（未推送、未合并）{commit_txt}。</li>
<li><b>新增文件</b>：<code>Assets/Scripts/R57RoadStyle.cs</code>、<code>R57GroundFollower.cs</code>、<code>R57LabRuntime.cs</code>、<code>Assets/Editor/R57LabInstaller.cs</code>、<code>Assets/Resources/R57/**</code>、<code>Assets/Resources/TownIcons/r57_*.png</code>、<code>Tools/r57/*.py</code>。</li>
<li><b>改动既有文件</b>：<code>BuildTool.cs</code>（BuildWindowsR57/启动R57道路街景.bat）、<code>BuildManager.cs</code>（道路局部刷新/取消移动恢复/店铺移动/建拆/升级后局部刷新；R 切换矮篱方向；R57 方案 C 跳过 r56 商铺全量刷新）、<code>BuildingInstance.cs</code>（R57 启用时保留 R54 柔影/喷泉/街灯；R57 道具朝向组件；R57Ground 跟随组件）、<code>R54RoadStyle.cs</code>（R57 注入时委托 R57 样式与预览）、<code>R56Paving.cs</code>（仅方案 A 启用）、<code>SaveIsolationBootstrap.cs</code>（<code>-r57</code> 前缀纳入隔离存档）。</li>
<li><b>未改动</b>：经营数值、经济模拟器、主菜单、序章、正式剧情均未修改；未新增经营自动化；未推送/合并。</li>
<li><b>独立入口</b>：<code>Builds/Windows_R57/启动R57道路街景.bat</code> → <code>第十一日.exe -freebuild -r57</code>（存档自动隔离；带 TOWN_AUDIT_OVERLAY 继承 F6 网格）。调试键：F7 方案 A/B/C、F5 圆角/切角、F4 装饰开关。</li>
<li><b>回退</b>：R56 入口与构建保留（<code>Builds/Windows_R56/启动R56商业街.bat</code>），未加载 <code>-r57*</code> 时 R57 逻辑全部不触发（<code>R57LabRuntime.IsEnabled</code> 门控）；<code>git</code> 本地提交可整体回退。</li>
<li><b>隔离存档与真实存档</b>：交互录像使用 <code>-savedir _simshots/r57/record_final/save</code>；真实存档哈希前后一致（{", ".join(f"{k}={v[:12]}…" for k, v in meta.get("real_after", {}).items())}）。</li>
<li><b>构建</b>：BuildTool 记录 <code>Builds/Windows_R57</code> 构建成功（见 <code>evidence/logs/BuildTool-last.txt</code>），未上传构建与缓存至云盘评审目录。</li>
</ul>
"""))

    parts.append(section("outputs", "透明产出物、可编辑源与复现", f"""
<h3>透明产出物（transparent/）</h3>
<ul class="kv">
<li><code>transparent/R57/Road/</code>：16 邻接 × 3 变体 = 48 张圆角基础路块透明 PNG；<code>RoadChamfer/</code>：48 张切角版；<code>RoadMasks/</code> + <code>RoadMasksChamfer/</code>：对应遮罩（非透明，供 shader 采样）。</li>
<li><code>transparent/R57/Overlays/</code>：16 张人行道/路沿叠加透明 PNG；<code>OverlayMasks/</code>：16 张遮罩。</li>
<li><code>transparent/R57/RoadDecor/</code>：<code>stone_0..5.png</code> 踏石 6 张 + <code>flower_0..5.png</code> 草边野花 6 张。</li>
<li><code>transparent/R57/Sprites/</code>：矮篱横/纵/转角、花箱 4 张 + 路线二主体与地面 8 张；<code>icons/</code>：4 张图鉴图标；<code>Textures/</code>：处理后的 road_ivory / sidewalk_slab 连续贴图。</li>
</ul>
<div class="grid4">
  {img("transparent/R57/Sprites/r57_hedge_x_4x1.png", "矮篱横 4×1 透明精灵")}
  {img("transparent/R57/Sprites/r57_hedge_corner_2x2.png", "矮篱转角 2×2 透明精灵")}
  {img("transparent/R57/Sprites/r57_planter_1x1.png", "石雕花箱 1×1 透明精灵")}
  {img("transparent/R57/Overlays/ov_1_11.png", "人行道+路沿叠加（+y 侧，贴合/贴合）")}
</div>
<h3>可编辑源（sources/）</h3>
<ul class="kv">
<li><code>sources/scripts/</code>：R57 全部 Python 生成/镜头/验证/录像/评审脚本；<code>sources/runtime/</code>：新增 4 个 C# 脚本；<code>sources/runtime_modified/</code>：6 个改动的既有文件副本。</li>
<li><code>sources/params/</code>：sources_meta / roads_meta / props_meta / route2_meta / layout_metrics / 全部 plan_*.json；<code>sources/layouts/</code>：R57 自定义 + 复用的 R56 布局 JSON；<code>sources/previews/</code>：中间预览拼图。</li>
<li><code>evidence/</code>：编辑器与构建性能采样、诊断 txt、交互元数据与隔离存档、真实存档哈希、日志。</li>
</ul>
<h3>复现命令</h3>
<ul class="kv">
<li>资源生成：<code>python Tools/r57/build_sources.py</code> → <code>build_roads.py</code> → <code>build_props.py</code> → <code>build_route2.py</code>；布局 <code>gen_layouts.py</code> / <code>gen_validation.py</code>；镜头 <code>make_plan.py --which visual,random,routes,perf,ui,validation</code>。</li>
<li>Unity 安装：<code>R57LabInstaller.InstallAll()</code>；构建：<code>BuildTool.BuildWindowsR57()</code>。</li>
<li>真实构建镜头：<code>Builds/Windows_R57/第十一日.exe -freebuild -r57 -r57plan &lt;plan.json&gt; -savedir &lt;隔离目录&gt; -screen-width 1280 -screen-height 720 -screen-fullscreen 0</code>。</li>
<li>试玩：双击 <code>Builds/Windows_R57/启动R57道路街景.bat</code>（真实构建在本机 <code>11days_2/Builds/Windows_R57</code>，未上传云盘）。</li>
</ul>
"""))

    parts.append(section("limits", "未解决问题、已知限制与概念图差距", """
<ol>
<li><b>美术方向未决</b>：方案 C 为技术默认；概念图为透视插画，游戏为 2:1 等距固定网格，无法逐像素复刻曲线道路/自由宽度；当前路宽由 2×2 路块整倍数组成（2/4/6 格），路沿、人行道、矮篱尺度在默认岛屿视距下偏细偏小，是否放大需美术确认。</li>
<li><b>路线一底座残留</b>：R56 商铺自带菱形底座（花店/咖啡馆尤明显）在近景仍可见；路线二仅做了 4 个样本并作为额外图鉴条目，未替换正式六商铺，且自动抠除可能误伤前景小花瓣/小物。</li>
<li><b>矮篱转角朝向</b>：转角 2×2 仅一种 V 形朝向，R 镜像对 V 形轮廓基本无效；四象限转角变体未生成。花箱/转角旋转为镜像翻转，不是任意 90° 旋转。</li>
<li><b>路端装饰密度</b>：踏石/野花按坐标哈希稀疏散布，和概念图连续繁密花境相比偏稀；野花仅在无临街建筑的路边出现，商业街人行道一侧不再叠加野花。</li>
<li><b>随机布局继承问题</b>：20 组随机布局未筛选，包含无路商铺/住宅（每种子 1–3 栋）及不连通路网（5604 两分量、5616 三分量）；town60_mixed 含 6 个路网分量。均为 R56 生成器原始结果。</li>
<li><b>两排共享道路的朝向限制</b>：引擎仅支持镜像两朝向；双排共享一条路时南排为镜像朝向，无法四向旋转。</li>
<li><b>性能数据边界</b>：编辑器 Play Mode 帧时间未封顶，独立构建被 144Hz 垂直同步封顶，二者均未做 GPU 级细分剖析；方案 C 增加 Draw Call（街景 +43，town60 +355）与贴图内存（约 +75/+102MB，未压缩导入），如需降低可后续压缩纹理/合并叠加层。编辑刷新仅在 1×1 路块上测得，未逐帧采样拖动长距离全过程的帧时间抖动。</li>
<li><b>昼夜与光照</b>：黄昏/夜晚只验证继承既有日照系统；夜间道路/人行道对比度、路沿阴影是否合适留待人工。</li>
<li><b>交互验证范围</b>：真实 OS 鼠标/键盘输入已完成完整自由建造流程（见录像）；但未进行长时间人工手感测试，也未在锁屏/远程桌面下复测。Part B 因系统前台短暂被占，重启一次后重新录制，Part A 与 Part B 为连续拼接的两个片段。</li>
<li><b>未做项</b>：未新增对角道路连通规则；未改动正式目录/经济数值/剧情/主菜单/序章；未在云盘上传 Windows 构建或缓存。</li>
</ol>
"""))

    nav = ('<nav><a href="#overview">总览</a><a href="#triple">三方对比</a><a href="#roads">道路系统</a>'
           '<a href="#paving">方案 A/B/C</a><a href="#buildings">建筑衔接</a><a href="#decor">可建造装饰</a>'
           '<a href="#layouts">布局验证</a><a href="#random">20 组随机</a><a href="#perf">性能与交互</a>'
           '<a href="#tech">工程安全</a><a href="#outputs">产出与复现</a><a href="#limits">未解决问题</a></nav>')
    doc = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>R57 水彩道路与街景评审</title><style>{CSS}</style></head><body>
<header><div class="wrap"><h1>R57 水彩道路与街景评审 · 第十一日</h1>
<p>象牙白路面 · 连续人行道与路沿校正 · 16 邻接态 · 路端踏石与草边野花 · 可建造矮篱/花箱 · 路线二样本</p>
<p>分支 experiment/town-streetscape-r57（自 048565c 分出）· 本地提交 {commit_txt} · 未推送/未合并 · 2026-12-16</p></div></header>
{nav}
<main>{''.join(parts)}</main>
<footer>R57 道路与街景评审包 · 离线页面，全部相对路径 · 原画见 {ART_REL}</footer>
</body></html>"""
    (REV / "index.html").write_text(doc, encoding="utf-8")


def main():
    commits = sys.argv[1:] or ["afc0b22"]
    if REV.exists():
        shutil.rmtree(REV)
    ensure(REV)
    collect_shots()
    collect_video()
    collect_transparent()
    collect_evidence()
    collect_sources()
    build_html(commits)
    total = sum(f.stat().st_size for f in REV.rglob("*") if f.is_file())
    n = sum(1 for f in REV.rglob("*") if f.is_file())
    print("review files", n, "MB", round(total / 1048576, 1), "->", REV)


if __name__ == "__main__":
    main()
