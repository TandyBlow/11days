# -*- coding: utf-8 -*-
"""组装 R60 离线评审包：中文 index.html + 实机图 + 逐项原画/校正/网格/占地对照 + 证据与脚本。"""
import html
import json
import shutil
import sys
from collections import Counter
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C

ROOT = C.ROOT
SIM = C.SIM
REV = C.REVIEW_DIR
ART_REL = "../R60_商铺与摊位原画/"
SH = SIM / "shots"
PREV = SIM / "preview"
EVAL = SIM / "eval"
REC = SIM / "record_final"
REC_SH = REC / "shots"


def ensure(p):
    p.mkdir(parents=True, exist_ok=True)


def save_jpg(src, dst, quality=84, max_w=1600):
    im = Image.open(src).convert("RGB")
    if max_w and im.width > max_w:
        im = im.resize((max_w, round(im.height * max_w / im.width)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality)


def copy(src, dst):
    if Path(src).exists():
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)


def kv_file(path):
    kv = {}
    if not Path(path).exists():
        return kv
    for line in Path(path).read_text(encoding="utf-8", errors="ignore").splitlines():
        if "=" in line:
            k, v = line.split("=", 1)
            kv.setdefault(k.strip(), v.strip())
    return kv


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
h4{font-size:15px;margin:14px 0 6px;color:#2a4650}
p{margin:8px 0}code{background:#eef0ea;border:1px solid #dde0d6;border-radius:4px;padding:1px 5px;font-size:12.5px;word-break:break-all}
figure{margin:0;background:#f1eee4;border:1px solid var(--line);border-radius:8px;overflow:hidden}
figure a{display:block;line-height:0}
figure img{width:100%;height:auto;display:block;transition:filter .15s}
figure a:hover img{filter:brightness(.94)}
figcaption{font-size:12.5px;color:#44515b;padding:6px 8px;line-height:1.4;background:#faf8f0}
.grid2{display:grid;grid-template-columns:repeat(2,1fr);gap:12px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
.grid4{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
.grid5{display:grid;grid-template-columns:repeat(5,1fr);gap:8px}
.grid6{display:grid;grid-template-columns:repeat(6,1fr);gap:8px}
.grid2 figure img,.grid3 figure img,.grid4 figure img{aspect-ratio:16/9;object-fit:cover}
.grid6 figure img{aspect-ratio:4/3;object-fit:contain;background:#eef0e6}
table{width:100%;border-collapse:collapse;font-size:12.6px;margin:8px 0;background:#fff}
th,td{border:1px solid #dcd6c8;padding:5px 7px;text-align:left;vertical-align:top}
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
video{width:100%;max-width:1100px;border-radius:8px;background:#000;display:block;margin:10px 0}
ul,ol{padding-left:22px}li{margin:3px 0}
.kv{font-size:13px;color:#3f4b54}
.asset{scroll-margin-top:60px}
.asset .meta{font-size:12.8px;color:#3f4b54;background:#f7f6ef;border:1px dashed var(--line);border-radius:6px;padding:6px 10px;margin:6px 0}
footer{max-width:1500px;margin:0 auto;padding:10px 22px 40px;color:var(--muted);font-size:12.5px}
@media(max-width:1100px){.grid4,.grid5,.grid6{grid-template-columns:repeat(2,1fr)}.cards{grid-template-columns:repeat(2,1fr)}.grid3{grid-template-columns:1fr 1fr}}
@media(max-width:720px){.grid2,.grid3,.grid4,.grid5,.grid6{grid-template-columns:1fr}}
"""


def collect_shots():
    ensure(REV / "shots")
    names_visual = [
        "home_street", "home_market", "home_town", "home_street_grid", "home_town_grid",
        "gallery_16", "gallery_16_grid", "corner_shop_r60", "workshops_r60", "gap_before", "gap_after",
        "mixed_block", "mixed_block_grid", "stalls_corner", "stalls_plaza", "town_dusk",
        "ab_grass_keep", "ab_grass_np", "ab_corner_keep", "ab_corner_np", "ab_plaza_keep", "ab_plaza_np",
        "ref_r58_town60_rev", "ref_r56_plaza_commercial",
    ] + [f"single_{k}_{v['tag']}" for k, v in C.ASSETS.items()]
    for n in names_visual:
        p = SH / "visual" / (n + ".png")
        if p.exists():
            save_jpg(p, REV / "shots" / (n + ".jpg"))
    names_verify = [
        "market_4stalls", "market_4stalls_np", "stalls_corner_np", "stalls_plaza_np",
        "street_straight_r60", "town_60_buildings", "ref_r58_town60_rev", "ref_r58_edge_snug",
        "ref_r56_town60_illegal", "ref_r56_random5602_illegal", "ref_r56_random5605", "ref_r56_plaza_commercial",
        "gap_before", "gap_after", "corner_shop_r60", "workshops_r60",
    ]
    for n in names_verify:
        p = SH / "verify" / (n + ".png")
        if p.exists():
            save_jpg(p, REV / "shots" / f"v_{n}.jpg")
    for s in range(5601, 5621):
        p = SH / "seeds" / f"r60_random_{s}.png"
        if p.exists():
            save_jpg(p, REV / "shots" / f"random_{s}.jpg")
    for n in ["perf_market", "perf_street", "perf_mixed", "perf_town"]:
        p = SH / "perf" / (n + ".png")
        if p.exists():
            save_jpg(p, REV / "shots" / (n + ".jpg"))
    # preview / evidence images
    pv = REV / "shots/preview"
    ensure(pv)
    for f in sorted(PREV.glob("*.jpg")):
        if f.name.startswith(("chk_", "tile_", "lines_sheet", "stall_ab_preview", "clock_", "contact_src", "zoom_")):
            copy(f, pv / f.name)
    for sub in ("edges", "lines"):
        for f in sorted((EVAL / sub).glob("*.jpg")):
            copy(f, pv / f"{sub}_{f.name}")
    # record snapshots
    if REC_SH.exists():
        rs = REV / "shots/record"
        ensure(rs)
        for f in sorted(REC_SH.glob("*.jpg")):
            save_jpg(f, rs / f.name, quality=86, max_w=1280)
    # test_all16 contact sheet snapshots
    t16 = EVAL / "test_all16/shots"
    if t16.exists():
        rt = REV / "shots/test16"
        ensure(rt)
        for nm in ["01_o0_preview", "01_o0_placed", "01_o1_preview", "01_o1_placed",
                   "13_o0_preview", "13_o0_placed", "13_o1_preview", "13_o1_placed",
                   "16_o0_placed", "16_o1_placed", "final_before_save", "final_saved",
                   "restart_start", "restart_loaded"]:
            p = t16 / (nm + ".jpg")
            if p.exists():
                save_jpg(p, rt / (nm + ".jpg"), max_w=1280)


def collect_transparent():
    td = REV / "transparent"
    ensure(td / "R60/Sprites")
    for f in sorted(C.SPR.glob("*.png")):
        shutil.copy2(f, td / "R60/Sprites" / f.name)
    ensure(td / "icons")
    for f in sorted(C.ICONS.glob("r60_*.png")):
        shutil.copy2(f, td / "icons" / f.name)


def collect_evidence():
    ev = REV / "evidence"
    for sub in ["eval", "plans", "diag", "picks", "perf", "roundtrip", "record", "test16", "logs"]:
        ensure(ev / sub)
    for f in sorted(EVAL.glob("*.json")):
        copy(f, ev / "eval" / f.name)
    for f in sorted((SIM / "shots").glob("plan_*.json")):
        copy(f, ev / "plans" / f.name)
    for folder in ("visual", "verify", "seeds"):
        for f in sorted((SH / folder).glob("_diag*.txt")):
            copy(f, ev / "diag" / f"{folder}_{f.name}")
        for f in sorted((SH / folder).glob("_pick_*.txt")):
            copy(f, ev / "picks" / f"{folder}_{f.name}")
        for f in sorted((SH / folder).glob("_roundtrip_*.txt")):
            copy(f, ev / "roundtrip" / f"{folder}_{f.name}")
    for f in sorted((SH / "perf").glob("_perf_*.txt")):
        copy(f, ev / "perf" / f.name)
    for f in sorted((SH / "verify").glob("_mask_*.txt")):
        copy(f, ev / "verify_mask.txt")
    if REC.exists():
        for n in ["record_meta.json", "recordA.log", "recordB.log", "recordC1.log", "recordC2.log"]:
            copy(REC / n, ev / "record" / n)
    t16 = EVAL / "test_all16"
    for n in ["summary.json", "result.json", "player.log", "player_restart.log"]:
        copy(t16 / n, ev / "test16" / n)
    copy(ROOT / "Library/BuildTool-last.txt", ev / "logs/BuildTool-last.txt")
    copy(SIM / "_work/out/r60_meta.json", ev / "eval/r60_meta.json")


def collect_sources():
    sd = REV / "sources"
    for sub in ["scripts", "runtime", "runtime_modified", "params", "layouts", "previews"]:
        ensure(sd / sub)
    for f in sorted((ROOT / "Tools/r60").glob("*.py")):
        copy(f, sd / "scripts" / f.name)
    for f in ["Assets/Scripts/R60LabRuntime.cs", "Assets/Editor/R60LabInstaller.cs"]:
        copy(ROOT / f, sd / "runtime" / Path(f).name)
    for f in ["Assets/Scripts/R56Storefront.cs", "Assets/Scripts/BuildManager.cs", "Assets/Scripts/R57LabRuntime.cs",
              "Assets/Scripts/R58LabRuntime.cs", "Assets/Scripts/SaveIsolationBootstrap.cs", "Assets/Editor/BuildTool.cs"]:
        copy(ROOT / f, sd / "runtime_modified" / Path(f).name)
    copy(SIM / "_work/out/r60_meta.json", sd / "params/r60_meta.json")
    for f in sorted(EVAL.glob("*.json")):
        copy(f, sd / "params" / f.name)
    for f in sorted((SIM / "shots").glob("plan_*.json")):
        copy(f, sd / "params" / f.name)
    for f in sorted(C.LAYOUTS.glob("*.json")):
        copy(f, sd / "layouts" / f.name)
    for f in sorted(PREV.glob("chk_*.jpg")):
        copy(f, sd / "previews" / f.name)
    (sd / "README.txt").write_text(
        "R60 商铺与摊位复现脚本与参数\n"
        "1. Tools/r60/measure_src.py / build_sprites.py / finalize_sprites.py  # 透视校正、占地、镜像、摊位去外沿铺地\n"
        "2. Tools/r60/measure_final.py      # 校正后地面/锚点/线条/透明边缘指标\n"
        "3. Tools/r60/gen_layouts.py         # 图鉴/商业街/露天集市/混合街区/全岛小镇/20 随机布局\n"
        "4. Unity: R60LabInstaller.InstallAll()  # 导入精灵/图标/预制体/BuildingData\n"
        "5. Tools/r60/make_plans.py && Tools/r60/run_plan.py <plan>   # 真实构建镜头与诊断/点选/回环/性能\n"
        "6. 构建: BuildTool.BuildWindowsR60() -> Builds/Windows_R60（-freebuild -r60）\n"
        "7. Tools/r60/test_all16.py        # 16 款×2 朝向真实输入逐项复测\n"
        "8. Tools/r60/record_r60.py        # 真实输入操作录像（A/B/C1/C2）\n"
        "9. Tools/r60/check_runtime.py     # 汇总运行时验证 JSON\n"
        "10. Tools/r60/build_review.py     # 生成本评审包\n"
        "参数：config.py、r60_meta.json、art_final_metrics.json、plan_*.json、layouts/*.json。\n",
        encoding="utf-8")


def collect_videos():
    vd = REV / "video"
    ensure(vd)
    for f in sorted(REC.glob("*.mp4")) if REC.exists() else []:
        shutil.copy2(f, vd / f.name)


def fmtn(v, spec=".2f"):
    return format(v, spec) if isinstance(v, (int, float)) else "—"


def asset_section(k, fm, meta):
    a = C.ASSETS[k]
    tag = a["tag"]
    src_rel = ART_REL + a["src"]
    g = fm.get("ground") or {}
    l = fm.get("lines") or {}
    e = fm.get("edge") or {}
    ac = g.get("anchor_err_cells") or [None, None]
    evh = l.get("eaves_horizontal") or {}
    colv = l.get("columns_vertical") or {}
    can = l.get("canopy_top") or {}
    rows = [
        ["地面双轴偏差", f"L {fmtn(g.get('errL_deg'), '+.4f')}° / R {fmtn(g.get('errR_deg'), '+.4f')}°"],
        ["锚点误差", f"{fmtn(g.get('anchor_err_norm'), '.4f')} 格（dx {fmtn(ac[0], '.4f')}, dy {fmtn(ac[1], '.4f')}）"],
        ["接地外伸", f"左 {fmtn(g.get('ext_left_cells'), '.3f')} 格 / 右 {fmtn(g.get('ext_right_cells'), '.3f')} 格"],
        ["檐口近水平", f"n={evh.get('n', 0)} 中位偏角 {fmtn(evh.get('median_abs_deg'))}°"],
        ["立柱近垂直", f"n={colv.get('n', 0)} 中位偏离 90° {fmtn(colv.get('median_dev_from_90'))}°"],
        ["棚顶主方向", f"n={can.get('n', 0)} 主角度 {fmtn(can.get('dominant_angle'), '.1f')}° / 最长 {fmtn(can.get('longest_angle'), '.1f')}°"],
        ["透明边缘", f"环带亮度 {fmtn(e.get('ring_lum'), '.1f')}，暗边占比 {fmtn(e.get('ring_darkFrac'), '.3f')}，半透明暗边 {fmtn(e.get('semiDarkFrac'), '.3f')}，alpha 覆盖 {fmtn(e.get('alpha_ratio'), '.3f')}"],
    ]
    info = table(["指标", "实测"], [[html.escape(x), html.escape(str(y))] for x, y in rows])
    figs = [
        img(src_rel, f"{k} 原画（相对链接 {ART_REL}）"),
        img(f"transparent/R60/Sprites/{tag}_o0.png", f"{k} 校正后朝向 0（{'入口/服务面朝右' if a['entrance'] == 'right' else '入口/服务面朝左'}）"),
        img(f"transparent/R60/Sprites/{tag}_o1.png", f"{k} 校正后朝向 1（镜像；钟面等不可逆细节已还原）"),
    ]
    if a["kind"] == "stall":
        figs.append(img(f"transparent/R60/Sprites/{tag}_o0_np.png", f"{k} 默认去外沿铺地 _np 朝向 0"))
        figs.append(img(f"transparent/R60/Sprites/{tag}_o1_np.png", f"{k} 默认去外沿铺地 _np 朝向 1"))
    more = []
    for nm, cap in [(f"preview/chk_{k}.jpg", f"{k} 原画 / 校正对照 chk_{k}"),
                    (f"preview/tile_{k}.jpg", f"{k} 校正贴格叠加 tile_{k}"),
                    (f"preview/lines_{k}.jpg", f"{k} 结构线条约束 lines_{k}"),
                    (f"preview/edges_{k}_bright.jpg", f"{k} 亮底透明边缘检查"),
                    (f"preview/edges_{k}_dark.jpg", f"{k} 暗底透明边缘检查")]:
        if (REV / "shots" / nm).exists():
            more.append(img(f"shots/{nm}", cap))
    kind = "商铺" if a["kind"] == "shop" else "摊位"
    meta_line = (f"占地采用 <b>{a['cells'][0]}×{a['cells'][1]}</b>（候选 {a['candidate'][0]}×{a['candidate'][1]}；{html.escape(a['reason'])}）；"
                 f"类型：{kind}；入口/服务面：{'右' if a['entrance'] == 'right' else '左'}。")
    return (f'<div class="asset" id="a{k}"><h3>{k} {html.escape(a["short"])} · {a["cells"][0]}×{a["cells"][1]}</h3>'
            f'<p class="meta">{meta_line}</p>'
            f'<div class="grid3">{"".join(figs[:3])}</div>'
            + (f'<div class="grid2" style="margin-top:8px">{"".join(figs[3:])}</div>' if len(figs) > 3 else "")
            + f'<div class="grid5" style="margin-top:8px">{"".join(more[:5])}</div>'
            + info + "</div>")


def build_html(commits):
    fm = json.loads((EVAL / "art_final_metrics.json").read_text(encoding="utf-8"))
    ls = json.loads((EVAL / "layout_summary.json").read_text(encoding="utf-8"))
    rc = json.loads((EVAL / "runtime_check.json").read_text(encoding="utf-8")) if (EVAL / "runtime_check.json").exists() else {}
    t16 = json.loads((EVAL / "test_all16/summary.json").read_text(encoding="utf-8")) if (EVAL / "test_all16/summary.json").exists() else {}
    rec_meta = json.loads((REC / "record_meta.json").read_text(encoding="utf-8")) if (REC / "record_meta.json").exists() else {}
    commit_txt = "、".join(f"<code>{c}</code>" for c in commits)
    parts = []

    cards = f"""
<div class="cards">
  <div class="card"><b>12 商铺 + 4 摊位</b><span>16 款原画逐项透视校正、占地与尺度统一；40 张透明精灵（含摊位去外沿铺地 _np）</span></div>
  <div class="card"><b>≤0.05° / ≤0.02 格</b><span>校正后地面双轴角度偏差与锚点误差上限（实测见各资产表）</span></div>
  <div class="card"><b>16×2 朝向</b><span>真实输入逐项复测：预览 / 放置 / 连续建造 / 移动 / 拆除 / 保存 / 重启 / 读取</span></div>
  <div class="card"><b>20 组随机 + 60 栋小镇</b><span>种子 5601–5620 未筛选复测；town_60_buildings = 18 商铺 + 4 摊位 + 38 住宅（60 建筑）</span></div>
</div>"""
    parts.append(section("overview", "总览与快速结论", cards + f"""
<p class="kv">日期：2026-12-16 · 分支：<code>experiment/town-market-r60</code>（基线 R58 本地提交 <code>1aaf096</code>；R59 住宅原画未在任何分支/提交/文档中落地，待其合入后再做兼容验证）· 本地提交（未推送、未合并）：{commit_txt}</p>
<p>交付：16 款实机图鉴、完整直线商业街、转角商铺、陶器/木匠工坊、2×2 转角补位前后、四摊位露天集市、住宅商业混合街区、全岛小镇、20 组随机布局，以及真实操作录像。</p>
<div class="note"><b>自由建造：</b>允许离路摆放、连续密集放置、同款重复选择；不加自动经营/自动绿化/强制临街；不绕过碰撞与 R58 全格分区。摊位为 2×2 装饰类，不作为可进入房屋。</div>
<div class="warn"><b>原画目录关系：</b>原画位于 <code>{ART_REL}</code>，页面用相对链接引用，不在评审包内重复拷贝构建或缓存。</div>
<p class="kv">独立入口：<code>Builds/Windows_R60/启动R60商铺与集市.bat</code>（<code>-freebuild -r60</code>，存档自动隔离）· 调试键：F3 切换摊位铺地（keep/off）· F7/F5/F4 沿用道路方案/路端/装饰开关。</p>
"""))

    parts.append(section("home", "首页实机：完整商业街 · 露天集市 · 全岛小镇", f"""
<div class="grid3">
  {img("shots/home_street.jpg", "完整直线商业街（12 款 R60 商铺沿街连续排列，54 路块，无额外装饰）")}
  {img("shots/home_market.jpg", "四摊位露天集市（2×2 小摊位紧密组合，使用零碎草地）")}
  {img("shots/home_town.jpg", "全岛小镇 town_60_buildings（60 建筑：18 商铺 + 4 摊位 + 38 住宅，239 路块）")}
</div>
<div class="grid3">
  {img("shots/home_street_grid.jpg", "商业街 · 网格叠加")}
  {img("shots/home_town_grid.jpg", "全岛小镇 · 网格叠加")}
  {img("shots/town_dusk.jpg", "全岛小镇 · 黄昏")}
</div>
"""))

    gallery_singles = "".join(
        img(f"shots/single_{k}_{v['tag']}.jpg", f"{k} {v['short']} {v['cells'][0]}×{v['cells'][1]} · 实机单款")
        for k, v in C.ASSETS.items())
    parts.append(section("gallery", "16 款实机图鉴（同机位同尺度）", f"""
{img("shots/gallery_16.jpg", "16 款实机图鉴 gallery_16：12 商铺 + 4 摊位，同机位同尺度；点击放大 1920×1080")}
<div class="grid6">{gallery_singles}</div>
{img("shots/gallery_16_grid.jpg", "16 款图鉴 · 网格叠加")}
"""))

    assets_html = "".join(asset_section(k, fm.get(k, {}), fm.get(k, {})) for k in sorted(C.ASSETS))
    parts.append(section("assets", "逐项原画 / 透视校正 / 网格 / 占地 / 线条与边缘检查", f"""
<p class="small">每款依次给出：原画（相对链接）、校正后两朝向透明精灵（摊位另示默认 _np）、原画/贴格对照预览，以及实测地面双轴偏差、锚点误差、接地外伸、檐口/立柱/棚顶线条与亮暗底透明边缘指标。校正采用分带纵向弯曲，不整图压扁；钟面、车轮、圆窑、弧窗、桌椅与招牌均在刚性保护区内。摊位（13–16）与个别屋顶线条极少的小商铺（04）自动线条检测样本数低（檐口 n=0/1），其柱/棚角度仅作参考，不替代人工目视；地面偏差与锚点误差为直接测量约束。</p>
{assets_html}
"""))

    lay_order = ["street_straight_r60", "corner_shop_r60", "workshops_r60", "workshops_r60", "gap_before", "gap_after",
                 "market_4stalls", "stalls_corner", "stalls_plaza", "mixed_block", "town_60_buildings",
                 "gallery_16", "single_01", "single_02", "single_03", "single_04", "single_05", "single_06",
                 "single_07", "single_08", "single_09", "single_10", "single_11", "single_12", "single_13",
                 "single_14", "single_15", "single_16"]
    lay_rows = []
    for key in ["street_straight_r60", "corner_shop_r60", "workshops_r60", "gap_before", "gap_after", "market_4stalls",
                "stalls_corner", "stalls_plaza", "mixed_block", "town_60_buildings", "gallery_16"]:
        v = ls.get(key)
        if not v:
            continue
        c = v["counts"]
        lay_rows.append([f"<code>{key}</code>", c.get("buildings", 0), c.get("shops", 0), c.get("stalls", 0),
                         c.get("houses", 0), c.get("trees", 0), c.get("props", 0), c.get("roads", 0),
                         v.get("violations", 0), c.get("entries", 0)])
    parts.append(section("layouts", "布局实机：商业街 / 转角 / 工坊 / 补位 / 集市 / 混合 / 全岛", f"""
<div class="grid3">
  {img("shots/home_street.jpg", "完整商业街 street_straight_r60（12 商铺 + 54 路块）")}
  {img("shots/corner_shop_r60.jpg", "转角商铺 corner_shop_r60（甜品屋 4×4 临转角）")}
  {img("shots/workshops_r60.jpg", "工坊组合 workshops_r60（陶器工坊 5×5 + 木匠工坊 6×6）")}
</div>
<div class="grid2">
  {img("shots/gap_before.jpg", "2×2 转角空隙补位前（gap_before）")}
  {img("shots/gap_after.jpg", "补位后：填入 15 烤鱼摊 2×2（gap_after）")}
</div>
<div class="grid3">
  {img("shots/home_market.jpg", "四摊位露天集市 market_4stalls")}
  {img("shots/stalls_corner.jpg", "路边转角集市 stalls_corner（4 摊位）")}
  {img("shots/stalls_plaza.jpg", "铺装广场集市 stalls_plaza（R56 旧商铺环绕）")}
</div>
<div class="grid2">
  {img("shots/mixed_block.jpg", "住宅商业混合街区 mixed_block（R60 11 商铺 + R56 4 商铺 + 7 住宅 + 4 摊位）")}
  {img("shots/home_town.jpg", "全岛小镇 town_60_buildings（按实际建筑数 60 栋命名）")}
</div>
{table(["布局", "建筑总数", "商铺", "摊位", "住宅", "R58 树", "道具", "路块", "非法格", "全部条目"], lay_rows)}
<p class="small">按 R60_goal 约定，小镇名 <code>town_60_buildings</code> 按实际建筑数量命名：60 栋 = 18 商铺（12 R60 + 6 R56）+ 4 摊位 + 38 住宅；道路 239 块、R58 树木 28 棵为环境项，不计入建筑数。<code>gallery_16</code> 为 16 款图鉴陈列，<code>single_01..16</code> 为逐款单测布局。</p>
"""))

    parts.append(section("stalls", "四种 2×2 摊位：尺寸、点选与铺地 A/B", f"""
<p>摊位占地均为 2×2（候选 2×2）；默认使用去掉外沿铺地的 <code>_np</code> 精灵（<code>R60LabRuntime.DefaultStallNoPad = true</code>），避免草地/街角出现深色硬边或悬浮腿；在铺装广场上可按 <code>F3</code> 或 <code>-r60stallpad keep</code> 切回保留原铺地对照。</p>
{img("shots/preview/stall_ab_preview.jpg", "摊位去外沿铺地对照预览（原画铺地 vs 去外沿 _np）")}
<div class="grid3">
  {img("shots/v_market_4stalls.jpg", "market_4stalls（默认 _np）：四摊位 2×2 紧密相邻")}
  {img("shots/v_market_4stalls_np.jpg", "market_4stalls_np（同一布局 _np）")}
  {img("shots/v_stalls_corner_np.jpg", "stalls_corner_np：街角零碎空地组合")}
</div>
<div class="grid2">
  {img("shots/ab_grass_keep.jpg", "草地 · 保留原铺地 keep")}
  {img("shots/ab_grass_np.jpg", "草地 · 去外沿铺地 np（默认）")}
  {img("shots/ab_corner_keep.jpg", "街角 · 保留原铺地 keep")}
  {img("shots/ab_corner_np.jpg", "街角 · 去外沿铺地 np")}
  {img("shots/ab_plaza_keep.jpg", "铺装广场 · 保留原铺地 keep")}
  {img("shots/ab_plaza_np.jpg", "铺装广场 · 去外沿铺地 np")}
</div>
<p class="small">点选：摊位按 alpha 命中（透明度阈值 24），透明空隙不抢点击；车轮与棚子可点选/移动/拆除。摊位为装饰类（Decoration），不显示入口经营提示，不伪装成可进入房屋；支持 R 切换服务面朝向（左/右镜像，镜像同步占地、排序、拾取与预览）。</p>
"""))

    seeds_html = "".join(img(f"shots/random_{s}.jpg", f"seed {s}（未筛选，原始随机布局）") for s in range(5601, 5621))
    seed_rows = []
    for s in range(5601, 5621):
        v = rc.get("seeds", {}).get(str(s), {})
        if not v:
            continue
        c = v.get("counts", {})
        rt = v.get("roundtrip") or {}
        seed_rows.append([str(s), c.get("shops", 0), c.get("stalls", 0), c.get("houses", 0), c.get("roads", 0),
                          v.get("r60Distinct", 0), v.get("r60Placed", 0), str(v.get("topRepeated", "")),
                          v.get("outOfBounds", 0), v.get("auditViolations", 0),
                          "是" if v.get("loadMatch") else "否", "是" if rt.get("equalIgnoringTimer") else "否",
                          v.get("pick", {}).get("topSelfRatio", ""), v.get("r58LastRejected", "")])
    parts.append(section("seeds", "20 组随机布局同机位复测（seeds 5601–5620，未筛选）", f"""
<div class="grid4">{seeds_html}</div>
{table(["种子", "商铺", "摊位", "住宅", "路块", "出现 R60 款数", "R60 放置数", "重复最多", "越界", "审计违规", "装载一致", "存读档一致(忽略计时)", "点选可见率", "R58 拒绝数"], seed_rows)}
<p class="small">随机布局由 <code>gen_layouts.py</code> 固定种子生成，未人工筛选、未改坐标；自由放置配额保留少量无路商铺/摊位。装载一致按 R58 分区装载后的实际放置比对，既有 R55 树/灌木变体 rotation 归一为 0 的差异单列于 <code>runtime_check.json</code>（R60/R56 资产 rotation 全部一致）。</p>
"""))

    picks = rc.get("picks", {})
    pick_rows = []
    for k in sorted(picks):
        t = picks[k]["total"]
        pick_rows.append([f"<code>{k}</code>", t.get("opaque", 0), t.get("topSelf", 0), t.get("solidSelf", 0),
                          t.get("occludedByOther", 0), t.get("opaqueOutsideCollider", 0),
                          t.get("transparentInsideCollider", 0), t.get("transparentFalseHit", 0),
                          t.get("bottomOpaque", 0), t.get("bottomTopSelf", 0)])
    reg = rc.get("regression", {})
    reg_rows = []
    for k, v in reg.items():
        cmp = v.get("compare") or {}
        reg_rows.append([f"<code>{k}</code>", v.get("placed"), v.get("r58LastRejected"), v.get("freeBuild"),
                         cmp.get("match", "-"), cmp.get("r55VariantDrift", 0),
                         v.get("r60Shops"), v.get("r60Stalls"), v.get("r56Shops"), v.get("houses"), v.get("r58Trees"), v.get("r58TreesPropsCheck")])
    mask = rc.get("mask", {})
    real = rc.get("realSave", {})
    t16_rows = [
        ["状态数（16 款 × 2 朝向）", t16.get("states", "—")],
        ["预览→放置成功", t16.get("placed", "—")],
        ["连续建造（不重选卡）", t16.get("continuous", "—")],
        ["移动成功", t16.get("moved", "—")],
        ["拆除成功", t16.get("demolished", "—")],
        ["保存布局条目", t16.get("savedCount", "—")],
        ["重启后读取条目", t16.get("loadedCount", "—")],
        ["读取一致", t16.get("loadedMatch", "—")],
        ["真实存档未变", t16.get("realUnchanged", "—")],
    ]
    parts.append(section("verify", "验证：真实输入 16×2、点选、分区掩码、严格拒绝与旧布局兼容", f"""
<h3>真实输入逐项复测（Tools/r60/test_all16.py）</h3>
{table(["项目", "结果"], [[html.escape(str(a)), html.escape(str(b))] for a, b in t16_rows])}
<div class="grid4">
  {img("shots/test16/01_o0_preview.jpg", "01 海鲜餐厅 o0 预览")}
  {img("shots/test16/01_o1_preview.jpg", "01 海鲜餐厅 o1 预览（R 切换）")}
  {img("shots/test16/13_o0_preview.jpg", "13 柠檬汽水车 o0 预览")}
  {img("shots/test16/13_o1_placed.jpg", "13 柠檬汽水车 o1 放置")}
  {img("shots/test16/16_o0_placed.jpg", "16 蔬菜摊 o0 放置")}
  {img("shots/test16/16_o1_placed.jpg", "16 蔬菜摊 o1 放置")}
  {img("shots/test16/final_before_save.jpg", "32 状态布局保存前（主陈列 + 暂存副本已拆除）")}
  {img("shots/test16/restart_loaded.jpg", "退出重启后点击读取布局恢复")}
</div>
<p class="small">流程：真实 OS 鼠标选卡（页签 + 滚轮 + 点击）→ 地图预览 → 按 R 切到目标朝向 → 放置到主陈列 → 不重选卡在暂存区连续建造第二座 → 移动模式拖动副本 → 拆除两次点击移除副本 → 保存布局 → 退出进程 → 以同一隔离存档重启 → 点击「读取布局」→ 比对主陈列 32 项名称/坐标/rotation 全部一致。</p>
<h3>点选与透明空隙（13×13 采样）</h3>
{table(["布局", "不透明采样", "命中自身", "实体命中", "被遮挡", "不透明在碰撞盒外", "透明在碰撞盒内", "透明误命中", "底部不透明", "底部命中自身"], pick_rows)}
<p class="small">透明空隙不抢点击：<code>transparentFalseHit</code> 全为 0；不透明点均在碰撞盒内（<code>opaqueOutsideCollider</code> 全为 0）；车轮/棚子所在的底部区域可点选（<code>bottomTopSelf</code>）。被遮挡比例来自同屏建筑前后遮挡，已如实列出。</p>
<h3>R58 分区掩码与严格拒绝</h3>
<p class="kv">运行时 Buildable 掩码与 Python R58 分区逐格一致：{html.escape(str(mask))}</p>
{table(["布局", "放置", "R58 拒绝", "freeBuild", "装载一致", "R55 变体差异", "R60 商铺", "R60 摊位", "R56 商铺", "住宅", "R58 树", "道具"], reg_rows)}
<p class="small">严格拒绝：<code>ref_r56_town60_illegal</code> 与 <code>ref_r56_random5602_illegal</code> 的非法格条目被 R58 分区装载拒绝（数量见上表 <code>r58LastRejected</code>），其余合法条目正常恢复；<code>ref_r58_town60_rev</code>（436 条含 57 建筑）与 <code>ref_r58_edge_snug</code> 全部放置、0 拒绝。</p>
<p class="kv">真实存档哈希（本轮运行前后一致）：{html.escape(json.dumps(real, ensure_ascii=False))}</p>
"""))

    perf_rows = []
    for n in ["perf_market", "perf_street", "perf_mixed", "perf_town"]:
        kv = kv_file(SH / "perf" / f"_perf_{n}.txt")
        if not kv:
            continue
        tex = kv.get("textureCurrentTextureMemory", "")
        tex_mb = f"{int(tex) / 1048576:.1f} MB" if tex.isdigit() and int(tex) > 0 else "—"
        perf_rows.append([f"<code>{n}</code>", kv.get("ortho", ""), f"{kv.get('viewWorldW', '')}×{kv.get('viewWorldH', '')}",
                          f"{kv.get('viewCellsW', '')}×{kv.get('viewCellsH', '')}", kv.get("avgMs", ""), kv.get("fps", ""),
                          kv.get("drawCalls", ""), kv.get("setPassCalls", ""), kv.get("triangles", ""), tex_mb,
                          f"{kv.get('totalAllocated', '')}", kv.get("visibleBuildings", ""), kv.get("totalR60", "")])
    parts.append(section("perf", "性能采样（可见距离 / 帧时间 / Draw Calls / 贴图内存）", f"""
{table(["场景", "正交尺寸", "可见世界范围", "可见格数", "平均 ms", "FPS", "Draw Calls", "SetPass", "三角形", "贴图内存", "总分配字节", "可见建筑(含子精灵)", "R60 总数"], perf_rows)}
<p class="small">设备：Windows PC 构建（NVIDIA RTX 4060 Laptop，Direct3D 11，1536×864 16:9 窗口，144Hz 垂直同步封顶）；<b>未在真实手机上测试</b>，上述为 PC 玩家构建实测。可见场景：<code>perf_market</code> 近景集市（约 11.6×13.1 格）、<code>perf_street</code> 商业街（约 41×46 格）、<code>perf_mixed</code> 混合街区、<code>perf_town</code> 全岛小镇（约 65×73 格）。<code>visibleBuildings</code> 会重复计入子 SpriteRenderer，建筑数以上表 R60 总数与布局统计为准；<code>recorderTextureMemory</code> 在构建内为 −1，采用 <code>currentTextureMemory</code>。</p>
"""))

    vids = []
    for fn, title in [("R60_商铺与集市操作录像.mp4", "R60 商铺与集市真实操作录像（Part A 选卡/朝向/连续建造/移动/拆除/保存 + Part B 重启读取/移动/拆除/保存）"),
                       ("R60_R58兼容与边界录像.mp4", "R60 R58 兼容与东岸边界录像（R58 修订小镇读取 + 东岸拒绝/合法贴边）")]:
        p = REV / "video" / fn
        if p.exists():
            vids.append(f'<h4>{html.escape(title)}</h4><video controls preload="metadata"><source src="video/{html.escape(fn)}" type="video/mp4"></video>')
    rec_shots = ["a1_catalog_shops", "a2_01_r_left", "a3_01_r_right", "a4_08_preview", "a5_dense_row",
                 "a6_catalog_stalls", "a7_market", "a8_moved", "a9_demolished", "a10_saved",
                 "b1_loaded", "b2_moved", "b3_demolished", "b4_saved",
                 "c1_r58_town_loaded", "c2_deny_preview", "c2_legal_preview", "c2_legal_placed"]
    rsh = "".join(img(f"shots/record/{n}.jpg", n) for n in rec_shots if (REV / "shots/record" / f"{n}.jpg").exists())
    parts.append(section("video", "真实操作录像与快照", "".join(vids) + f"""
<p class="small">录制方式：真实 OS 鼠标/键盘（<code>SetCursorPos</code> + <code>mouse_event</code> + <code>keybd_event</code>，每次操作前校验游戏窗口为系统前台），PrintWindow 抓帧并叠加光标与中文字幕；输出 8fps / 6fps，1536×864，H.264 视频。全部使用隔离存档目录；真实存档哈希前后一致：{html.escape(str(rec_meta.get("real_unchanged", "—")))}。</p>
<div class="grid4">{rsh}</div>
"""))

    tech = (f"""
<ul class="kv">
<li><b>基线与分支</b>：<code>experiment/town-market-r60</code> 自 R58 本地提交 <code>1aaf096</code> 分出；本地提交（未推送、未合并）：{commit_txt}。</li>
<li><b>R59 住宅兼容状态</b>：核实云端仅有 <code>R59_住宅原画</code> 文件夹，Git 分支/提交/工作树/docs 中均未找到 R59 实现，故基线停在 R58；本分支未改动住宅类资产与逻辑，R59 落地后需重新做一次兼容装载与全岛布局复测。</li>
<li><b>新增文件</b>：<code>Assets/Scripts/R60LabRuntime.cs</code>、<code>Assets/Editor/R60LabInstaller.cs</code>、<code>Assets/Resources/R60/**</code>、<code>Assets/Resources/TownIcons/r60_*.png</code>、<code>Tools/r60/*.py</code>。</li>
<li><b>改动既有文件</b>：<code>R56Storefront.cs</code>（R60 模式两朝向精灵/逐朝向碰撞盒/bubble 高度/_np 刷新）、<code>BuildManager.cs</code>（R60 预览提示入口/服务面、跳过 V）、<code>R57LabRuntime.cs</code>/<code>R58LabRuntime.cs</code>（<code>-r60</code> 门控与跳过重复注入）、<code>SaveIsolationBootstrap.cs</code>（<code>-r60</code> 纳入隔离存档）、<code>BuildTool.cs</code>（BuildWindowsR60/启动脚本）。</li>
<li><b>未改动</b>：经营数值、经济、解锁、剧情、正式 UI、主菜单、R58 分区与树木、其他 Agent 工作；未新增自动经营/自动绿化/强制临街；未推送、未合并。</li>
<li><b>隔离存档</b>：所有自动化与录像使用 <code>-savedir</code> 隔离目录，<code>SaveIsolationBootstrap</code> 将 <code>-r60*</code>/<code>-savedir</code> 视为测试并拒绝写入真实存档目录；真实存档 <code>savegame.json</code> / <code>freebuild_layout.json</code> 哈希前后一致。</li>
<li><b>回退</b>：不带 <code>-r60*</code> 启动时不触发任何 R60 逻辑；旧入口与旧构建不受影响。</li>
</ul>""")
    parts.append(section("tech", "工程安全、入口与回退", tech))

    parts.append(section("outputs", "透明产出物、脚本参数与复现", f"""
<h3>透明产出物（transparent/）</h3>
<ul class="kv">
<li><code>transparent/R60/Sprites/</code>：16 款 × 两朝向 = 32 张 + 4 摊位默认 _np × 两朝向 = 8 张，共 40 张透明 PNG；<code>transparent/icons/</code>：16 张图鉴图标。</li>
</ul>
<h3>可编辑源与证据（sources/ · evidence/）</h3>
<ul class="kv">
<li><code>sources/scripts/</code>：生成/测量/布局/镜头/测试/录像/评审全部 Python 脚本；<code>sources/runtime/</code> 与 <code>runtime_modified/</code>：新增与改动的 C# 文件；<code>sources/params/</code>：r60_meta / art_final_metrics / layout_summary / runtime_check / plan_*.json；<code>sources/layouts/</code>：全部布局 JSON；<code>sources/previews/</code>：chk 对照图。</li>
<li><code>evidence/</code>：诊断 txt、点选报告、存读档回环、性能采样、掩码、真实输入测试与录像元数据/日志。</li>
</ul>
<h3>复现命令</h3>
<ul class="kv">
<li>资源与布局：<code>python Tools/r60/measure_src.py</code> → <code>build_sprites.py</code> → <code>finalize_sprites.py</code> → <code>measure_final.py</code> → <code>gen_layouts.py</code>。</li>
<li>Unity：<code>R60LabInstaller.InstallAll()</code>；构建：<code>BuildTool.BuildWindowsR60()</code>。</li>
<li>镜头/验证：<code>python Tools/r60/make_plans.py</code> → <code>run_plan.py</code>（verify/visual/seeds/perf）→ <code>test_all16.py</code> → <code>record_r60.py</code> → <code>check_runtime.py</code> → <code>build_review.py</code>。</li>
<li>试玩：双击 <code>Builds/Windows_R60/启动R60商铺与集市.bat</code>（构建在本地 <code>11days_r60/Builds/Windows_R60</code>，未上传云盘）。</li>
</ul>
"""))

    parts.append(section("limits", "未解决问题与已知限制", """
<ol>
<li><b>R59 未合入</b>：R59 住宅实现不存在，本分支基于 R58；R59 完成后需补兼容与装载复测。</li>
<li><b>既有 R55 变体差异</b>：R55 树/灌木的部分变体 rotation（1/2）经布局装载后归一为 0；R60/R56 商铺与摊位的 rotation 保存/读取/重启均一致。该差异属既有 R55 资产行为，未在本轮修改。</li>
<li><b>占地正方形化</b>：01/07/10 因原画露台/地面为正方形，采用 6×6 / 5×5 / 6×6（保留长边），与候选 6×5 / 5×4 / 5×6 不同；理由写在 config.py 与各资产小节。</li>
<li><b>两朝向限制</b>：沿用 R56 契约只支持左右镜像两朝向，不支持四向旋转；镜像会同步占地、入口/服务面、排序、拾取与预览，钟面等不可逆细节已在镜像后还原。</li>
<li><b>美术验收待人工决定</b>：水彩笔触保留程度、摊位去掉外沿铺地后的草地/街角/广场观感、棚顶方向与接地阴影是否满意，均留待人工评审；页面只提供对照证据。</li>
<li><b>性能数据边界</b>：仅 Windows PC 构建实测（144Hz 垂直同步封顶），未在真实手机/移动设备上测帧时间与内存；移动端视距为近似（按正交可见范围换算格数），贴图内存为当前构建实测。</li>
<li><b>真实输入覆盖</b>：16×2 状态与录像均由真实 OS 输入驱动，但未做长时间人工手感/压力测试；自动测试对“透明空隙不抢点击”为采样与录像双重验证，未穷举每个像素。</li>
<li><b>未做项</b>：未改动经营/解锁/剧情/正式 UI；未加入自动经营/自动绿化/强制临街；未上传构建或缓存到云盘；未推送、未合并。</li>
</ol>
"""))

    nav = ('<nav><a href="#overview">总览</a><a href="#home">首页实机</a><a href="#gallery">16 款图鉴</a>'
           '<a href="#assets">逐项对照</a><a href="#layouts">布局实机</a><a href="#stalls">摊位与铺地</a>'
           '<a href="#seeds">20 组随机</a><a href="#verify">验证</a><a href="#perf">性能</a>'
           '<a href="#video">录像</a><a href="#tech">工程安全</a><a href="#outputs">产出复现</a><a href="#limits">未解决</a></nav>')
    doc = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>R60 商铺与摊位评审</title><style>{CSS}</style></head><body>
<header><div class="wrap"><h1>R60 商铺与摊位评审 · 第十一日</h1>
<p>12 间商铺 + 4 个 2×2 摊位 · 透视校正/尺度统一/道路衔接 · 自由建造接入 · 存读档与真实输入验证</p>
<p>分支 experiment/town-market-r60（基线 R58 1aaf096）· 本地提交 {commit_txt} · 未推送/未合并 · 2026-12-16</p></div></header>
{nav}
<main>{''.join(parts)}</main>
<footer>R60 商铺与摊位评审包 · 离线页面，全部相对路径 · 原画见 {ART_REL}</footer>
</body></html>"""
    (REV / "index.html").write_text(doc, encoding="utf-8")


def main():
    commits = sys.argv[1:] or ["local"]
    if REV.exists():
        shutil.rmtree(REV)
    ensure(REV)
    collect_shots()
    collect_transparent()
    collect_evidence()
    collect_sources()
    collect_videos()
    build_html(commits)
    total = sum(f.stat().st_size for f in REV.rglob("*") if f.is_file())
    n = sum(1 for f in REV.rglob("*") if f.is_file())
    print("review files", n, "MB", round(total / 1048576, 1), "->", REV)


if __name__ == "__main__":
    main()
