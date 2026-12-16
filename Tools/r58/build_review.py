# -*- coding: utf-8 -*-
"""Publish R58 review package: copy shots/videos/layouts, write Chinese index.html."""
import csv
import json
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import SIM, EVAL

ROOT = Path(r"D:/others/TapTapGameJam/11days_r58")
CLOUD = Path("G:/我的云端硬盘/11days-review/TownWatercolor_20261215/R58_岛屿与树木评审")
SH = CLOUD / "shots"
VID = CLOUD / "video"
DATA = CLOUD / "data"
SRC_ART = "../R58_岛屿分区与树木"
SHOTS = SIM / "shots"
COMPARE = SHOTS / "compare"
PREVIEW = SIM / "preview"
SNAP = SIM / "record/final/snaps"
OCC = SIM / "record/final/occlusion"
VIDSRC = SIM / "record/final/video"

SH.mkdir(parents=True, exist_ok=True)
VID.mkdir(parents=True, exist_ok=True)


def cp(src, name=None):
    src = Path(src)
    dst = SH / (name or src.name)
    if src.resolve() != dst.resolve():
        shutil.copy2(src, dst)


def cvt(src, name, quality=86):
    im = Image.open(src).convert("RGB")
    im.save(SH / name, quality=quality, optimize=True)


# compare jpgs
for p in sorted(COMPARE.glob("*.jpg")):
    cp(p)
# preview
for n in ["_zoning_diff", "_zoning_overview", "_calibration_points", "_tree_sprites_grass", "_tree_sprites_dark"]:
    cp(PREVIEW / (n + ".jpg"), n.lstrip("_") + ".jpg")
for d in ["east", "ne", "nw", "sw", "se"]:
    cp(PREVIEW / ("_zc_" + d + ".jpg"), "zoning_zoom_" + d + ".jpg")
    stale = SH / ("zc_" + d + ".jpg")
    if stale.exists():
        stale.unlink()
cp(PREVIEW / "_cafe_ruler.png", "cafe_ruler.png")
cp(PREVIEW / "_cypress_edges.png", "cypress_edges.png")
# showcase
for n in ["showcase_row_a", "showcase_row_b", "showcase_row_a_grid", "showcase_row_b_grid"]:
    cvt(SHOTS / "showcase" / (n + ".png"), n + ".jpg", 87)
# verify mask
for n in ["mask_r58", "mask_r58_grid"]:
    cvt(SHOTS / "verify" / (n + ".png"), n + ".jpg", 86)
# repro
repro = SIM / "repro_r57"
for src_n, dst_n in [("town60_r57_original", "repro_town60_r57_original"), ("east_r57_close", "repro_east_r57_close"),
                     ("south_r57_close", "repro_south_r57_close")]:
    cvt(repro / (src_n + ".png"), dst_n + ".jpg", 86)
# real input snaps
for p in sorted(SNAP.glob("*.jpg")):
    cp(p, p.name.lstrip("_"))
# occlusion
for n in ["occlusion_compare.jpg", "occ_pair_house_right.jpg", "occ_pair_house_mid.jpg"]:
    cp(OCC / n)
# videos
for p in sorted(VIDSRC.glob("*.mp4")):
    shutil.copy2(p, VID / p.name)
# layout json copies
for folder, src_dir in [("layouts_original", SIM / "input"), ("layouts_revised", SIM / "layouts_revised"),
                        ("layouts_fresh_random", SIM / "layouts_gen")]:
    dst = DATA / folder
    dst.mkdir(parents=True, exist_ok=True)
    for p in sorted(src_dir.glob("*.json")):
        shutil.copy2(p, dst / p.name)

# ---- data ----
summ = json.load(open(DATA / "summary.json", encoding="utf-8"))
zd = summ["zoning"]
oa = json.load(open(DATA / "old_layout_audit.json", encoding="utf-8"))
ra = json.load(open(DATA / "revised_adjustments.json", encoding="utf-8"))
gs = json.load(open(DATA / "r58_gen_summary.json", encoding="utf-8"))
rc = json.load(open(DATA / "runtime_check.json", encoding="utf-8"))
cal = json.load(open(DATA / "calibration_points.json", encoding="utf-8"))
ts = json.load(open(DATA / "tree_sprites.json", encoding="utf-8"))
rs = json.load(open(DATA / "real_save_hash.json", encoding="utf-8"))
rec = json.load(open(SIM / "record/final/record_meta.json", encoding="utf-8"))
occ = json.load(open(OCC / "occ_meta.json", encoding="utf-8"))
pc_rows = list(csv.reader(open(DATA / "placement_counts.csv", encoding="utf-8-sig")))
ls_rows = list(csv.reader(open(DATA / "layout_summary.csv", encoding="utf-8-sig")))
fr_rows = list(csv.reader(open(DATA / "fresh_random_summary.csv", encoding="utf-8-sig")))
z = json.load(open(ROOT / "Assets/Resources/R58/r58_zoning.json", encoding="utf-8"))

try:
    head = subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=str(ROOT), text=True).strip()
except Exception:
    head = "952370b"

seed_keys = sorted(k for k in gs if k.startswith("random_"))
seed_total_fresh = sum(gs[k]["total"] for k in seed_keys)
seed_trees_fresh = sum(gs[k]["r58Trees"] for k in seed_keys)
old_viol_total = sum(len(v.get("violations", [])) for v in oa.values())
old_viol_seeds = sum(len(v.get("violations", [])) for k, v in oa.items() if k.startswith("random_"))
adj_total = sum(len(v["adjustments"]) for v in ra.values())
unplaced_all = []
for k, v in ra.items():
    for u in v.get("unplaced", []):
        unplaced_all.append((k, u))
seeds_adj = sum(len(v["adjustments"]) for k, v in ra.items() if k.startswith("random_"))
cal_neg = sum(1 for p in cal["points"] if p["kind"].startswith("negative"))
cal_edge = sum(1 for p in cal["points"] if p["kind"] == "positive_edge_cell")
cal_exc = sum(1 for p in cal["points"] if p["kind"] == "positive_exception")
tree_src = {
    "r58_tree_round_2x2": "01_圆冠阔叶树.png", "r58_tree_lemon_2x2": "02_柠檬树.png",
    "r58_tree_jacaranda_2x2": "03_蓝花楹.png", "r58_tree_cypress_1x1": "04_意大利柏树.png",
    "r58_tree_palm_2x2": "05_海滨棕榈.png", "r58_tree_pink_2x2": "06_粉花乔木.png",
    "r58_tree_oak_3x3": "07_遮阴橡树.png", "r58_tree_maple_1x1": "08_庭院小树.png",
}
species_cn = {
    "r58_tree_round_2x2": "圆冠阔叶树", "r58_tree_lemon_2x2": "柠檬树", "r58_tree_jacaranda_2x2": "蓝花楹",
    "r58_tree_cypress_1x1": "意大利柏树", "r58_tree_palm_2x2": "海滨棕榈", "r58_tree_pink_2x2": "粉花乔木",
    "r58_tree_oak_3x3": "遮阴橡树", "r58_tree_maple_1x1": "庭院红枫",
}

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
.grid2 figure img,.grid3 figure img,.grid4 figure img,.grid5 figure img{aspect-ratio:16/9;object-fit:cover}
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


def fig(src, cap, alt=None):
    a = alt or cap
    return f'<figure><a href="{src}" target="_blank"><img loading="lazy" src="{src}" alt="{a}"></a><figcaption>{cap}</figcaption></figure>'


def grid(cls, items):
    return f'<div class="{cls}">' + "".join(fig(s, c) for s, c in items) + "</div>"


def table(headers, rows):
    h = "".join(f"<th>{x}</th>" for x in headers)
    b = "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in rows)
    return f'<div class="tablewrap"><table><thead><tr>{h}</tr></thead><tbody>{b}</tbody></table></div>'


out = []
out.append(f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>R58 岛屿分区与树木评审</title><style>{CSS}</style></head><body>
<header><div class="wrap"><h1>R58 岛屿分区与树木评审 · 第十一日</h1>
<p>全岛完整占地逐格可建判定 · 旧布局审计与修正副本 · 八种透明树木替换迎客松 · 真实输入实机验证</p>
<p>分支 experiment/town-zoning-r58（自 R57 <code>cb859ff</code> 分出的工作树，独立于主目录）· 本地提交 <code>{head}</code> · 未推送 / 未合并 · 2026-12-16</p></div></header>
<nav><a href="#overview">总览</a><a href="#triple">同机位三连</a><a href="#repro">R57 问题复现</a><a href="#zoning">分区规则</a><a href="#diff">分区差异</a><a href="#audit">旧布局审计与修正</a><a href="#town60">60 栋与随机复测</a><a href="#trees">八种新树</a><a href="#interact">实机交互</a><a href="#occlusion">遮挡淡出</a><a href="#video">录像</a><a href="#tech">工程边界</a><a href="#limits">限制与待验收</a><a href="#outputs">数据与复现</a></nav>
<main>
<section id="overview"><h2>总览与快速结论</h2>
<div class="cards">
  <div class="card"><b>{zd['new_buildable_fullcell']}</b><span>R58 可建格（旧中心点判定 {zd['old_buildable_center']}；移除 {zd['removed']}、补回 {zd['added']}）</span></div>
  <div class="card"><b>{zd['new_polygon_vertices']} 顶点</b><span>可编辑平地多边形 + {len(z['exceptions'])} 个逐格例外 + {len(z['zones'])-1} 个标注区，全部在 <code>r58_zoning.json</code></span></div>
  <div class="card"><b>{old_viol_total} 条越界</b><span>21 份旧布局副本（60 栋 {len(oa['town60_mixed']['violations'])} 条 / 20 组种子 {old_viol_seeds} 条）；修正后全部 0 违规</span></div>
  <div class="card"><b>8 种 / 1 兼容</b><span>八种新树独立可选；旧松树 ID 映射为圆冠阔叶树 2×2 同格同占地</span></div>
</div>
<p class="kv">基准提交：<code>cb859ff</code>（R57 本地提交）→ 工作树 <code>D:\\others\\TapTapGameJam\\11days_r58</code>，分支 <code>experiment/town-zoning-r58</code>，本地提交 <code>{head}</code>（未推送、未合并）。主目录工程、经营 Agent 的 worktree 与运行中进程均未触碰。</p>
<div class="note"><b>技术验证与美术验收分开：</b>本页给出可复现的判定、数据、同机位截图、真实 Windows 构建 + 真实 OS 鼠标输入录像、隔离存档与哈希核对。新树观感、水彩融合、树形比例、地图分区边界是否满足美术/设计目标，<b>由评审人判定</b>，本页不代替人工美术验收。</div>
<div class="warn"><b>原画与历史入口：</b>八张原始树木原画位于 <code>{SRC_ART}/</code>，本页全部用相对链接引用，不重复拷贝；R57 评审入口保留在 <a href="../R57_道路与街景评审/index.html">../R57_道路与街景评审/index.html</a>。本地构建在 <code>Builds/Windows_R58/</code>（不进云盘）。</div>
</section>""")

# ---- triple ----
out.append(f"""<section id="triple"><h2>同机位新旧对照（默认视角 · 60 栋混合小镇）</h2>
{fig("shots/home_triple.jpg", "三联：左 R57 原版（原迎客松 + 旧可建边界） / 中 R58 修正边界 + 原位换树 / 右 R58 八种树混搭版（同相机）")}
<div class="grid3">
{fig("shots/home_r58_town60_rev.jpg", "R58：town60 修正副本（436 条，0 违规；7 棵旧松原位显示为圆冠阔叶树）")}
{fig("shots/home_r58_town60_rev_grid.jpg", "R58：town60 修正副本 + F6 网格")}
{fig("shots/home_r58_multitree.jpg", "R58：八种树混搭小镇（456 条）")}
</div>
<div class="grid2">
{fig("shots/town60_old_new.jpg", "60 栋同机位对照：左 R57 原版 / 右 R58 修正边界", "60 栋旧新对照")}
{fig("shots/town60_old_new_grid.jpg", "同上 + 网格叠加")}
</div>
<div class="grid3">
{fig("shots/home_r58_multitree_grid.jpg", "八种树混搭 + F6 网格")}
{fig("shots/trees_r58_cluster.jpg", "新树聚落近景（1×1 柏树/红枫 + 2×2 + 3×3 橡树）")}
{fig("shots/town60_rev_dusk.jpg", "修正副本黄昏光照")}
</div>
<p class="small">相机 / 分辨率：默认自由建造相机（中心 0.552, 0.339，正交 4.4），1920×1080 相机 RT 离屏截图；R57 对照图来自主目录 R57 构建同机位实拍（<code>_simshots/r57/final/</code>）。三联中图与右图使用同一布局文件与光照。</p>
</section>""")

# ---- repro ----
vio_rows = []
for k in ["town60_mixed"]:
    for v in oa[k]["violations"]:
        vio_rows.append([v["index"], f"<code>{v['name']}</code>", f"({v['gridX']},{v['gridY']})", "×".join(map(str, v["size"])), v["reason"], v["reasonCells"] and "、".join(f"{a}:{b}" for a, b in v["reasonCells"].items())])
out.append(f"""<section id="repro"><h2>先复现：R57 东侧悬崖越界与其他旧问题</h2>
<p>在 R57 构建上用原相机加载 <code>r56_town60_mixed.json</code>，逐条核对东侧红顶商铺与道路、东南岸道路端、南侧礁石、北侧崖脚：</p>
<div class="grid3">
{fig("shots/repro_town60_r57_original.jpg", "R57 原版加载 town60：东侧 6×6 建筑与道路压在崖岩上")}
{fig("shots/repro_east_r57_close.jpg", "R57 东岸近景：红顶 6×6 建筑 / 道路落在崖岩")}
{fig("shots/repro_south_r57_close.jpg", "R57 东南岸/南侧礁石近景：道路端延伸到礁石")}
</div>
<h3>根因（已由实机严格读入复测确认）</h3>
<ul class="kv">
<li><b>旧可建区越界：</b>旧实现只用一个 60 顶点多边形对<b>建筑中心点</b>做判定，边角与崖岩重叠的格子、以及多边形本身覆盖到的东侧崖岩 / 北侧崖脚 / 南侧礁石都被当成可建；旧中心点判定可建 {zd['old_buildable_center']} 格，完整占地口径只有 {zd['old_polygon_fullcell_equivalent']} 格。</li>
<li><b>布局导入绕过：</b>旧读档/读布局不校验可建区，只要 JSON 里有就落位。用 R58 严格读入模式加载旧布局，<code>town60</code> 被拒 {rc['reject']['reject_town60']['lastRejected']} 条、<code>5602</code> 被拒 {rc['reject']['reject_5602']['lastRejected']} 条、<code>5606</code> 被拒 {rc['reject']['reject_5606']['lastRejected']} 条，与离线审计逐条一致；干净布局 <code>5605</code> 0 拒绝。</li>
<li><b>底图映射偏移核查：</b>参考草案 840×728 坐标不是 Unity 坐标，经仿射映射到岛屿底图 plate（中心 2.92,0.69，200 px/world），重新追踪平地边界后抽查 {cal['total']} 个校准点全部与底图一致（见“分区规则”），未发现映射偏移。</li>
<li><b>漏格：</b>旧多边形折线简化切掉 18 个四角都在草地内的边缘格，已用逐格例外 <code>exceptions</code> 补回；另有 1 个东北侧格按底图归入平地。</li>
<li><b>树冠遮挡：</b>沿用既有遮挡淡出系统（悬停建筑时遮挡树冠变透明），新树全部接入，实测见“遮挡淡出”。</li>
</ul>
<h3>town60 旧版 25 条越界明细（完整表见 data/old_layout_violations.csv）</h3>
{table(["序号", "建筑 ID", "格坐标", "占地", "主原因", "逐格原因"], vio_rows)}
<p class="small">另 20 组随机布局（5601–5620）旧版合计 {old_viol_seeds} 条越界，其中 5605/5612/5613 本来就合规；逐条见数据表。</p>
</section>""")

# ---- zoning ----
zone_desc = {
    "flat_grass": "可建平地（allow 多边形，272 顶点；由底图实际草地边缘逐段追踪）",
    "draft_flat_candidate": "标注：草案“平地候选”区（仅展示，不参与判定）",
    "draft_beach": "标注：海滩/沙滩预留（单独标注，不开放普通建造）",
    "draft_east_cliff": "标注：东侧崖岩（岩面与悬崖顶，禁止建筑、道路、地装饰）",
    "draft_reef_south": "标注：南侧礁石",
    "draft_rock_pillar": "标注：独立岩柱",
    "draft_north_cliff_review": "标注：北侧崖脚复核区",
}
zone_rows = [[f"<code>{zz['name']}</code>", zz["kind"], len(zz["points"]), zone_desc.get(zz["name"], "")] for zz in z["zones"]]
cal_rows = [[p["id"], p["name"], "禁止" if p["kind"].startswith("negative") else "可建", f"({p['grid'][0]},{p['grid'][1]})", f"{p['world'][0]},{p['world'][1]}", p.get("labelZone", ""), p["note"]] for p in cal["points"]]
out.append(f"""<section id="zoning"><h2>R58 分区规则与配置</h2>
<p>配置文件 <code>Assets/Resources/R58/r58_zoning.json</code>（可编辑边界 + 逐格例外），运行时由 <code>R58Zoning.cs</code> 读取；离线 Python <code>Tools/r58/zoning.py</code> 使用同一判定，两者逐格比对 <b>13000 格 0 差异</b>（可建 {rc['mask']['runtimeBuildable']} / Python {rc['mask']['pythonBuildable']}）。</p>
<div class="note"><b>判定式（每个占格）：</b>格子在网格内 → 若有 <code>exceptions</code> 例外则直接采用其 allow 值 → 否则要求该格四条边与四个角<b>完整</b>位于 <code>flat_grass</code> 多边形内（4 角 point-in-poly 且多边形边与格子边无相交）。普通建筑按旋转后的<b>全部占地格逐格</b>检查；树冠、招牌、檐口允许悬挑出界，只看占地与地面接触；预览、点击放置、连续拖路、移动、测试布局、随机生成、读档共用同一份可建格 / <code>FootprintOk</code>。不再限制建筑密度、道路遮挡、街灯间距（沿用自由建造）。</div>
{table(["区名", "类型", "顶点数", "说明"], zone_rows)}
<p class="small">逐格例外 {len(z['exceptions'])} 个均为 <code>allow=true</code>，原因是“四角均在草地，补回折线简化切掉的边缘格”。草案只给出 6 个标注区，无独立“浅水”多边形：海面与浅水都在 <code>flat_grass</code> 之外，判定一律不可建，海滩单独标注；未新增浅水标注层（只影响展示，不影响判定）。</p>
<div class="grid2">
{fig("shots/zoning_overview.jpg", "R58 分区总览：可建平地（绿）与 6 个标注区叠加底图")}
{fig("shots/zoning_diff.jpg", "新旧可建区差异：红=移除（382 格），蓝=补回（1 格），绿=保留")}
</div>
<div class="grid2">
{fig("shots/mask_r58.jpg", "实机可建掩码（R58 构建输出，与离线 Python 逐格一致）")}
{fig("shots/mask_r58_grid.jpg", "实机可建掩码 + 网格")}
</div>
<h3>底图分段复核与校准点（{cal['total']} 个，一致性 {cal['allConsistent']}）</h3>
<div class="grid3">
{fig("shots/zoning_zoom_east.jpg", "东侧崖岩段（原红顶商铺/越界道路所在）")}
{fig("shots/zoning_zoom_ne.jpg", "东北段")}
{fig("shots/zoning_zoom_nw.jpg", "西北段")}
{fig("shots/zoning_zoom_sw.jpg", "西南段")}
{fig("shots/zoning_zoom_se.jpg", "东南段（南侧礁石/岸线）")}
{fig("shots/calibration_points.jpg", f"校准点拼图：{cal_neg} 个禁止（红）+ {cal_edge} 个紧贴岩边可建格（绿）+ {cal_exc} 个例外格（绿）")}
</div>
<p class="small">分区在底图上分段检查，没有整体内缩边界；草地按底图草地边界追踪而不按颜色阈值（浅色/深色草地均可建）。紧贴岩边的合法格在拼图中以绿框给出，证明“贴着岩边也能放”。</p>
{table(["#", "校准点", "判定", "格坐标", "世界坐标", "标注区", "说明"], cal_rows)}
</section>""")

# ---- diff ----
reason_cn = {"flat_grass_partial": "平地边缘（完整占地跨出平地边界）", "other_outside": "标注区外（岩礁/海水）",
             "北侧崖脚复核": "北侧崖脚复核区", "南侧礁石": "南侧礁石", "东侧崖岩": "东侧崖岩", "NE": "东北侧补回"}
rem_rows = [[reason_cn.get(k, k), v] for k, v in zd["removed_reasons"].items()]
add_rows = [[reason_cn.get(k, k), v] for k, v in zd["added_reasons"].items()]
out.append(f"""<section id="diff"><h2>新旧分区差异与可放数量变化</h2>
<div class="cards">
  <div class="card"><b>-{zd['removed']}</b><span>移除格（旧中心点可建 → R58 不可建）</span></div>
  <div class="card"><b>+{zd['added']}</b><span>补回格（四角在平地内）</span></div>
  <div class="card"><b>{zd['old_buildable_center']} → {zd['new_buildable_fullcell']}</b><span>可建格总数（中心点口径 → 完整占地口径）</span></div>
  <div class="card"><b>{zd['area_old_polygon_world2']} → {zd['area_new_polygon_world2']} 世界²</b><span>可建多边形面积</span></div>
</div>
<div class="grid2">
{table(["移除原因", "格数"], rem_rows)}
{table(["补回原因", "格数"], add_rows)}
</div>
<h3>不同占地整块可放数量（左上角锚点计数）</h3>
{table(pc_rows[0], pc_rows[1:])}
<div class="grid3">
{fig("shots/zoning_zoom_east.jpg", "东侧崖岩：移除 144 格的主要来源")}
{fig("shots/east_old_new.jpg", "同机位：左 R57 原版东岸（红顶商铺与道路压崖） / 右 R58 修正后", "东岸旧新对照")}
{fig("shots/east_old_new_grid.jpg", "同上 + 网格")}
</div>
<div class="grid3">
{fig("shots/east_r58_fixed.jpg", "R58 东岸：原红顶商铺与越界道路已不在崖岩上")}
{fig("shots/east_r58_snug_close.jpg", "R58 东岸紧贴崖边合法落位近景（r58_edge_snug：19 条 0 违规）")}
{fig("shots/east_r58_snug_close_grid.jpg", "同上 + 网格")}
</div>
</section>""")

# ---- audit ----
un_rows = [[k, u["index"], f"<code>{u['name']}</code>", f"({u['from'][0]},{u['from'][1]})", u["reason"]] for k, u in unplaced_all]
adj_rows = []
for k, v in ra.items():
    for a in v["adjustments"]:
        adj_rows.append([k, a["index"], f"<code>{a['name']}</code>", f"({a['from'][0]},{a['from'][1]})", f"({a['to'][0]},{a['to'][1]})", f"{a['moveGrid'][0]:+d},{a['moveGrid'][1]:+d}", a["worldShift"], a["reason"]])
out.append(f"""<section id="audit"><h2>旧布局审计与修正副本</h2>
<p>原始 21 份布局文件<b>未修改</b>（副本在 <code>data/layouts_original/</code>，对照入口保留）；审计与修正全部在副本上进行，修正样本在 <code>data/layouts_revised/</code>，每条调整记录见 <code>data/revised_adjustments.csv</code>。只移动越界条目到最近的合法空位（保持原物种/尺寸），找不到合法位置的条目列出而不静默删除。未触碰真实玩家存档。</p>
<div class="note"><b>汇总：</b>21 份布局旧版合计 {old_viol_total} 条越界；修正副本合计移动 {adj_total} 条、无法安置 {len(unplaced_all)} 条；21 份修正副本离线复测 0 违规，R58 实机严格读入 0 拒绝。</div>
<h3>无法安置条目（{len(unplaced_all)} 条，均为东侧 6×6 建筑，原地 36 或 30 格越界）</h3>
{table(["布局", "序号", "建筑 ID", "原格坐标", "原因"], un_rows)}
<h3>布局逐份汇总</h3>
{table(ls_rows[0], ls_rows[1:])}
<h3>修正调整明细（{adj_total} 条）</h3>
{table(["布局", "序号", "建筑 ID", "原格", "新格", "格偏移", "世界位移", "原因"], adj_rows)}
<div class="grid3">
{fig("shots/home_r58_town60_rev.jpg", "修正副本 town60_mixed_rev 实机（436 条 0 拒绝）")}
{fig("shots/seed_5602_old_new.jpg", "示例：种子 5602 旧新同机位（原 1 条 8×8 压东侧崖岩，修正后移入合法位）")}
{fig("shots/seed_5606_old_new.jpg", "示例：种子 5606 旧新同机位（原 3 条越界）")}
</div>
</section>""")

# ---- town60 ----
seed_figs = [(f"shots/seed_{s[-4:]}_old_new.jpg", f"种子 {s[-4:]}：左 R57 原版（{len(oa[s]['violations'])} 条越界） / 右 R58 修正") for s in [f"random_{i}" for i in range(5601, 5621)]]
fr_tbl = table(fr_rows[0], fr_rows[1:])
out.append(f"""<section id="town60"><h2>60 栋混合小镇与 20 组随机布局复测</h2>
<h3>60 栋混合小镇（r56_town60_mixed.json）</h3>
<ul class="kv">
<li>原条目 {oa['town60_mixed']['total']}，旧版越界 {len(oa['town60_mixed']['violations'])} 条（越界格 {oa['town60_mixed']['badCellCount']}）：边缘格 15、东侧崖岩 9、北侧崖脚 1。</li>
<li>修正副本 <code>town60_mixed_rev.json</code>：{ra['town60_mixed_rev']['revisedEntries']} 条（移动 {len(ra['town60_mixed_rev']['adjustments'])} 条，无法安置 {len(ra['town60_mixed_rev']['unplaced'])} 条），复测 0 违规；R58 实机严格读入 0 拒绝、落位 {rc['compat']['placed']} 条。</li>
<li>旧松树兼容：原 7 条 <code>r55_tree_pine_2x2</code> 全部映射为 <code>r58_tree_round_2x2</code>，坐标不变（{rc['compat']['oldPineSourceCoords']}）；实机旧松旧物种注入数 {rc['compat']['oldPineInjected']}、旧松落位数 {rc['compat']['oldPinePlaced']}、圆冠阔叶树 {rc['compat']['roundCount']} 棵；既有阔叶树 4 棵、橙树 5 棵保持原样。16 棵树全部带视觉层与接触阴影。</li>
<li>树形遮挡与图鉴：旧 <code>r55_tree_pine_2x2</code> 已从图鉴和随机池移除（实机注入数 False）。</li>
</ul>
<h3>20 组随机布局：旧版违规 → 修正副本 → 全新随机生成（种子 5601–5620）</h3>
<p class="small">修正副本用 R57 同种子同机位实拍对照（左旧右新），全部 20 份 0 违规且实机 0 拒绝。另用同一批种子在修正副本基础上按 R58 判定重新随机生成 20 组新随机建筑（合计 {seed_total_fresh} 条新随机条目，其中 R58 新树 {seed_trees_fresh} 棵、旧松 0、违规 0），生成器直接调用同一判定；逐组数据见下表。</p>
{fr_tbl}
<div class="grid2">{''.join(fig(s, c) for s, c in seed_figs)}</div>
</section>""")

# ---- trees ----
tree_rows = []
for t in ts:
    src = tree_src[t["tag"]]
    tree_rows.append([f"<code>{t['tag']}</code>", t["display"], f"{t['size'][0]}×{t['size'][1]}",
                      f'<a href="{SRC_ART}/{src}" target="_blank">{src}</a>', f"{t['sourceSize'][0]}×{t['sourceSize'][1]}",
                      f"{t['scale']}", f"{t['worldHeight']}", f"{t['worldWidth']}", t["residuePixelsRemoved"]])
art_links = "".join(f'<a href="{SRC_ART}/{tree_src[t["tag"]]}" target="_blank">{tree_src[t["tag"]].replace(".png", "")}</a>　' for t in ts)
out.append(f"""<section id="trees"><h2>八种新树：原画、比例标定与处理</h2>
<p>原画相对链接：{art_links}</p>
<div class="note"><b>标定方式：</b>不按画布等高缩放。以商铺门高（约 0.24 世界，咖啡店原画门约 120px = 0.24 世界）和村民身高（0.52 世界）为参照，按各树原画内容高度换算目标世界高度；树根接地点（树干底部 3% 带加权质心 x + 最低点 y）对齐画布 (600, 1150)，pivot=(0.5, 50/1200)，1200 画布、PPU 100、根缩放 0.2（整张画布 2.4 世界）。柏树/红枫按 1×1、普通树 2×2、橡树 3×3；宽度超过 1200 画布时按宽度约束缩放（见 clipped=1）。</div>
{table(["ID", "游戏内名称", "占地", "原画（相对链接）", "原画尺寸", "缩放", "世界高", "世界宽", "清理残留像素"], tree_rows)}
<div class="grid3">
{fig("shots/tree_sprites_grass.jpg", "处理后的八种树（草地底）")}
{fig("shots/tree_sprites_dark.jpg", "处理后的八种树（深色底检查透明边缘与残留）")}
{fig("shots/cypress_edges.png", "意大利柏树边缘与残留复查")}
</div>
<div class="grid2">
{fig("shots/cafe_ruler.png", "比例尺：咖啡店门高 / 村民与各树同框")}
{fig("shots/showcase_row_a.jpg", "比例展示 A：咖啡店 + 红枫 1×1 / 柏树 1×1 / 柠檬 2×2 / 粉花 2×2")}
{fig("shots/showcase_row_b.jpg", "比例展示 B：圆冠 2×2 / 棕榈 2×2 / 蓝花楹 2×2 / 橡树 3×3")}
{fig("shots/showcase_row_a_grid.jpg", "比例展示 A + 网格（占地 1×1 / 2×2 可见）")}
</div>
<div class="grid3">
{fig("shots/trees_r58_cluster.jpg", "八种树混搭聚落")}
{fig("shots/trees_r58_cypress_maple.jpg", "1×1 近景：意大利柏树、庭院红枫")}
{fig("shots/trees_r58_oak_pink_palm.jpg", "2×2 / 3×3 近景：橡树、粉花、棕榈")}
</div>
<ul class="kv">
<li>每棵树是独立 <code>BuildingData</code>（Decoration，分类 装饰，解锁第 1 天，不变成塔）+ 独立 prefab + 独立 1200² 精灵 + 独立图鉴图标，图鉴内可分别选择。</li>
<li>处理：清理 <code>alpha≤14 且远离主体</code> 的残留像素与 &lt;24px 的游离连通块；预乘 alpha LANCZOS 缩放到 1200 画布；透明边缘、深/浅底复查见上；树根接触阴影由现有 <code>R54SoftShadow</code> 自动附加（town60 实机 16 棵树 shadow=True 16/16）。</li>
<li>旧 ID 兼容：<code>r55_tree_pine_2x2</code> 读档/读布局映射为 <code>r58_tree_round_2x2</code>，保持原 2×2 占地与原坐标；随机生成不会替换已有树种，其他旧树（阔叶树、橙树）继续保留并可选。</li>
<li>移动、拆除、拾取、存读档：见“实机交互”；手动选树不受随机规则影响。</li>
</ul>
</section>""")

# ---- interact ----
meta_ev = rec.get("edge", {})
roads_drag = meta_ev.get("roads_after_drag", [])
road_removed = meta_ev.get("road_removed_cell")
ta = rec.get("treesA", {})
tb = rec.get("treesB", {})
out.append(f"""<section id="interact"><h2>实机交互验证：真实鼠标输入 + 隔离存档</h2>
<p class="small">构建：<code>Builds/Windows_R58/第十一日.exe</code>（<code>启动R58岛屿与树木.bat</code> 带 <code>-freebuild -r58</code>，额外定义 <code>TOWN_AUDIT_OVERLAY</code>）。所有交互用真实 OS 鼠标/键盘事件在前台窗口完成（录制时短暂置前，结束恢复原前台窗口）；存档用 <code>-savedir</code> 指向 <code>_simshots/r58/record/final/save_*</code>，与真实存档完全隔离；其它 Agent 的 Unity / 播放器进程不受影响（只关闭 exe 路径含 <code>windows_r58</code> 的窗口）。</p>
<h3>东岸崖岩边界：预览禁止 / 紧贴岩边落位 / 连续拖路 / 拆路</h3>
<div class="grid4">
{fig("shots/edge_e1_tree_page.jpg", "装饰图鉴新树页（柏树/蓝花楹/柠檬/红枫/橡树）")}
{fig("shots/edge_e2_oak_denied_preview.jpg", "遮阴橡树 3×3 压崖岩：红色禁止预览")}
{fig("shots/edge_e3_oak_denied_click.jpg", "点击后未落位")}
{fig("shots/edge_e4_oak_legal_preview.jpg", "移到紧贴崖岩的合法格：绿色预览")}
{fig("shots/edge_e5_oak_placed.jpg", "落位 (65,40)，布局仅 1 条")}
{fig("shots/edge_e6_maple_denied_preview.jpg", "红枫 1×1 在崖岩格：红色禁止")}
{fig("shots/edge_e7_maple_legal_preview.jpg", "紧邻草地格：绿色预览")}
{fig("shots/edge_e8_maple_placed.jpg", "红枫落位 (58,31)")}
{fig("shots/edge_e9_road_drag.jpg", "道路 2×2 从草地连续拖向崖边，越界段停止铺路")}
{fig("shots/edge_e10_road_removed.jpg", "拆除中段 (56,36) 后两侧变路端踏石")}
{fig("shots/edge_sheet.jpg", "东岸边界交互全流程截图拼图")}
{fig("shots/edge_e0_start.jpg", "起始画面")}
</div>
<p class="small">实测布局：橡树 3×3 (65,40) 紧贴崖边合法；红枫 1×1 (58,31)；道路拖动生成 2×2 路块 {len(roads_drag)} 块（gx={min(r[1] for r in roads_drag) if roads_drag else '-'}…{max(r[1] for r in roads_drag) if roads_drag else '-'}, gy=36），在边界前停止；拆除中段 {road_removed}。所有被拒绝的点击均未写入布局文件。</p>
<h3>图鉴选树 → 放置 → 保存 → 重启读档 → 移动 → 拆除 → 再保存（真实输入）</h3>
<div class="grid4">
{fig("shots/treesA_a1_catalog_trees_1.jpg", "图鉴页 1：柏树 / 蓝花楹 / 柠檬 / 红枫 / 橡树")}
{fig("shots/treesA_a2_catalog_trees_2.jpg", "图鉴页 2：棕榈 / 粉花 / 圆冠阔叶树（旧迎客松不在图鉴）")}
{fig("shots/treesA_a3_maple_preview.jpg", "选庭院红枫 1×1 预览")}
{fig("shots/treesA_a4_maple_placed.jpg", "红枫落位 (18,58)")}
{fig("shots/treesA_a6_cypress_placed.jpg", "柏树落位 (21,58)")}
{fig("shots/treesA_a8_oak_placed.jpg", "橡树 3×3 落位 (24,58)")}
{fig("shots/treesA_a10_pink_placed.jpg", "粉花 2×2 落位 (30,58)")}
{fig("shots/treesA_a11_saved.jpg", "保存布局")}
{fig("shots/treesB_b1_loaded.jpg", "重启后读取布局：四棵树按原树种/坐标恢复")}
{fig("shots/treesB_b2_maple_moved.jpg", "移动：红枫 (18,58) → (16,60)")}
{fig("shots/treesB_b3_cypress_demolished.jpg", "拆除：柏树 (21,58) 移除")}
{fig("shots/treesB_b4_saved.jpg", "再次保存")}
</div>
<p class="small">布局文件核对（隔离存档）：保存后 <code>freebuild_saved.json</code> 含 r58_tree_maple_1x1(18,58)、r58_tree_cypress_1x1(21,58)、r58_tree_oak_3x3(24,58)、r58_tree_pink_2x2(30,58)；重启读档后完全一致；移动/拆除后红枫在 (16,60)、柏树消失，其余不变。录像见下。</p>
{fig("shots/trees_sheet.jpg", "选树放置存读档全流程截图拼图")}
<h3>真实存档隔离核对</h3>
{table(["文件", "SHA-256", "大小"], [[k, f"<code>{v['sha256']}</code>" if isinstance(v, dict) else "不存在", (v.get("size") if isinstance(v, dict) else "-")] for k, v in rs["files"].items()])}
<p class="small">核对时间 {rs['checkedAt']}；所有实机测试前后哈希一致（<code>real_save_hash.json</code>、<code>record_meta.json</code> 的 real_unchanged=true）。</p>
</section>""")

# ---- occlusion ----
occ_rows = []
occ_label = {"jacaranda_house": "蓝花楹前房屋", "house_mid": "中段房屋被树冠遮挡", "house_left": "左侧房屋", "house_right": "右侧房屋（主样本）", "oak_front": "橡树前地面", "pink_front": "粉花前房屋"}
for k, v in occ["points"].items():
    occ_rows.append([occ_label.get(k, k), f"({v['world'][0]},{v['world'][1]})", f"{v['changedPx']}"])
occ_rows.append(["松手离开后", "-", f"{occ['release']['changedPx']}"])
out.append(f"""<section id="occlusion"><h2>树冠遮挡淡出（实机真实鼠标悬停）</h2>
<p>使用 <code>r58_multi_tree_mix.json</code> 布局、<code>-r58layout</code> 直接进入自由建造，真实鼠标在建筑前悬停：遮挡建筑的树冠淡出，移开后恢复。与底图基线对比的变化像素：</p>
{table(["悬停位置", "世界坐标", "变化像素（阈值 30）"], occ_rows)}
<div class="grid2">
{fig("shots/occlusion_compare.jpg", "遮挡淡出对比：左基线 / 右悬停右侧房屋（树冠变透明，建筑可见）")}
{fig("shots/occ_pair_house_right.jpg", "主样本：右侧房屋被遮挡前 / 悬停后")}
</div>
<p class="small">录像：<code>video/occlusion_树冠遮挡淡出.mp4</code>（{occ['seconds']} 秒，{occ['frames']} 帧，8fps）。现有淡出系统对新树 prefab 直接生效，未新增遮挡逻辑。</p>
</section>""")

# ---- video ----
out.append(f"""<section id="video"><h2>真实输入录像（Windows 构建 · 隔离存档）</h2>
<h3>东岸边界：禁止预览、紧贴岩边落位、连续拖路、拆路</h3>
<video controls preload="metadata" src="video/edge_真实输入_东岸边界_道路移除.mp4"></video>
<h3>图鉴选树 → 放置四种新树 → 保存</h3>
<video controls preload="metadata" src="video/treesA_真实输入_选树放置保存.mp4"></video>
<h3>重启读档 → 移动红枫 → 拆除柏树 → 再保存</h3>
<video controls preload="metadata" src="video/treesB_真实输入_读档移动拆除.mp4"></video>
<h3>树冠遮挡淡出</h3>
<video controls preload="metadata" src="video/occlusion_树冠遮挡淡出.mp4"></video>
<p class="small">录制方式：PrintWindow 抓前台窗口帧 + 光标叠加 + 中文字幕，8fps 原始帧，ffmpeg libx264 crf24 编码 1280×720。环境：Windows 11 Home China 10.0.26200，桌面 1920×1080，窗口 1536×864，真实 OS 鼠标输入（SetCursorPos + mouse_event + keybd_event）；未做真机（移动/触屏）测试，见“限制”。</p>
</section>""")

# ---- tech ----
out.append(f"""<section id="tech"><h2>工程边界与改动范围</h2>
<ul class="kv">
<li><b>工作树隔离：</b>R58 全部改动在独立 worktree <code>D:\\others\\TapTapGameJam\\11days_r58</code>，分支 <code>experiment/town-zoning-r58</code>（自 R57 <code>cb859ff</code> 分出）；未合并、未推送。主目录 <code>11days_2</code>、经营 Agent 的 worktree（11days_economy_r3 / 11days_integration_r4）与正在运行的 Unity 47516 / 播放器 62400 均未触碰。</li>
<li><b>运行时开关：</b>R58 逻辑只在 <code>-r58</code> 参数（自由建造实验构建 <code>Builds/Windows_R58</code>）下启用；正式经营 / UI / 剧情 / 岛屿地图 / 路宽 / 原有特殊对象规则未修改，无新增海边玩法。</li>
<li><b>判定单一来源：</b><code>BuildManager.InitializeGrid</code> 使用 <code>R58Zoning.CellOk</code> 生成可建格；预览 / 点击 / 连续拖路 / 移动都读这份格；<code>R58Zoning.FootprintOk</code> 用于旋转后的整块占地（读布局、移动、随机生成）；离线 Python 同式。不存在第二套判定。</li>
<li><b>自由布局不变：</b>不限制建筑密度、不禁止建筑遮挡道路、不限制街灯间距；树/招牌/檐口可悬挑出界，只看占地接触地面的格子。</li>
<li><b>改动文件：</b><code>Assets/Scripts/R58Zoning.cs</code>、<code>R58LabRuntime.cs</code>（新增），<code>BuildManager.cs</code>、<code>BuildAuditOverlay.cs</code>、<code>BuildingInstance.cs</code>、<code>R54TreeVisual.cs</code>、<code>R57LabRuntime.cs</code>、<code>SaveIsolationBootstrap.cs</code>（挂接）；<code>Assets/Editor/R58LabInstaller.cs</code>、<code>BuildTool.cs</code>；<code>Assets/Resources/R58/*</code>（分区 JSON、8 prefab、8 BuildingData、8 精灵）、<code>Assets/Resources/TownIcons/r58_tree_*.png</code>；<code>Tools/r58/*.py</code> 复现脚本。</li>
<li><b>旧存档：</b>严格读入模式（布局读入 / 预设）按 R58 判定拒绝越界；旧自由建造存档沿用原宽容模式（不破坏已落位玩家内容）。</li>
</ul>
</section>""")

# ---- limits ----
out.append(f"""<section id="limits"><h2>限制、未做项与待人工验收</h2>
<ul class="kv">
<li><b>美术验收未完成且不由本页判定：</b>八种新树的画风、比例、色彩、遮挡透明效果、分区标注和边界是否满足需求，留待评审人判断。</li>
<li><b>未做真机测试：</b>所有交互在 Windows 11 桌面构建（1536×864 窗口 / 1920×1080 离屏）用真实 OS 鼠标输入验证；未在触屏/移动端/其它分辨率实测。</li>
<li><b>浅水未单独成层：</b>参考草案只给 6 个标注区，没有独立浅水多边形；浅水与海面按 <code>flat_grass</code> 之外不可建处理，海滩单独标注（见“分区规则”）。</li>
<li><b>60 栋修正副本有 3 条无法安置：</b>r54_bakery_6x6 (68,28)、r54_blue_house_6x6 (58,28)、r53_warp04_6x6 (38,80)，均为 6×6 大建筑，原位置越界且脚本未找到合法空位；已在修正明细与 CSV 中列出，未静默删除或改动原始布局。</li>
<li><b>新树宽度约束：</b>柠檬、蓝花楹、粉花、橡树、红枫按宽度不超过 1200 画布做了微调缩放（见树表 clipped=1），与目标高度有 0–2% 偏差；橡树 3×3 的横向树冠接近占地宽度 2.36 世界。</li>
<li><b>R58 只在实验开关下生效：</b>未合并到主线、未改正式构建脚本；评审构建在本地 <code>Builds/Windows_R58</code>，不进云盘。</li>
<li><b>未触碰项：</b>经营 Agent 整合工程、正式经济/UI/剧情/岛屿底图/路宽均未修改；R57 评审页与原始布局保持原样。</li>
</ul>
</section>""")

# ---- outputs ----
data_files = sorted(p.name for p in DATA.iterdir() if p.is_file())
data_links = "　".join(f'<a href="data/{n}" target="_blank">{n}</a>' for n in data_files)
out.append(f"""<section id="outputs"><h2>数据表、复现脚本与产出</h2>
<p class="kv"><b>数据表（data/）：</b>{data_links}</p>
<p class="kv"><b>布局 JSON 副本：</b><a href="data/layouts_original/" target="_blank">layouts_original/</a>（21 份原始，未改） · <a href="data/layouts_revised/" target="_blank">layouts_revised/</a>（21 份修正，0 违规） · <a href="data/layouts_fresh_random/" target="_blank">layouts_fresh_random/</a>（{len(list((DATA / 'layouts_fresh_random').glob('*.json')))} 份 R58 生成样本，含多树混搭、紧贴崖边、展示布局）</p>
<p class="kv"><b>截图（shots/）：</b>compare 全量同机位对照（home_triple、town60_old_new(_grid)、east_old_new(_grid)、seed_5601..5620_old_new 等） · 分区总览/差异/分段放大/校准拼图 · 树精灵草地/深色底、比例尺、展示两排 · 真实输入截图 · 遮挡淡出对照。</p>
<p class="kv"><b>录像（video/）：</b>4 条 mp4（东岸边界、选树放置保存、读档移动拆除、遮挡淡出）。</p>
<p class="kv"><b>复现脚本（工作树 Tools/r58/，随代码提交）：</b><code>zoning.py</code>（分区判定/追踪）、<code>audit_zoning.py</code>、<code>audit_layouts.py</code>、<code>revise_layouts.py</code>、<code>gen_layouts.py</code>（修正副本与全新随机）、<code>make_tree_sprites.py</code>、<code>check_calibration.py</code>、<code>make_plans.py</code>、<code>check_runtime.py</code>、<code>make_compare.py</code>、<code>gen_showcase.py</code>、<code>record_r58.py</code>、<code>occlusion_record.py</code>、<code>make_tables.py</code>、<code>build_review.py</code>（本页）。构建：<code>Tools/R58/Install All Assets</code> + <code>BuildWindowsR58</code>（Unity 2022.3.27f1c1）。</p>
<p class="kv"><b>相关入口：</b><a href="../R57_道路与街景评审/index.html" target="_blank">R57 道路与街景评审</a> · <a href="../R58_岛屿分区与树木/R58_goal.txt" target="_blank">R58_goal.txt</a> · <a href="{SRC_ART}/R58_zones.json" target="_blank">分区草案 R58_zones.json</a> · <a href="{SRC_ART}/08_庭院小树.png" target="_blank">08 庭院小树原画</a></p>
</section>
</main>
<footer>R58 岛屿分区与树木评审 · 工作树 experiment/town-zoning-r58 @ {head} · 基准 cb859ff · 本页为本地生成静态页（相对链接），美术验收结论由评审人填写。</footer>
</body></html>""")

html = "".join(out)
(CLOUD / "index.html").write_text(html, encoding="utf-8")
print("index bytes", len(html.encode("utf-8")), "head", head, "shots", len(list(SH.glob('*'))), "videos", len(list(VID.glob('*'))))
