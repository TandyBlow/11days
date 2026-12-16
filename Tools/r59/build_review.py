# -*- coding: utf-8 -*-
"""组装 R59 中文离线评审包：首页 60 栋前后/100 栋/16 栋全览，逐栋档案、校验数据、录像与复现脚本。"""
import html
import json
import shutil
import sys
from collections import Counter
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C

ROOT = C.ROOT
SIM = C.SIM
REV = C.REVIEW_DIR
ART_REL = "../R59_住宅原画/"
SH = SIM / "shots"
PREV = SIM / "preview"
EVAL = SIM / "eval"
REC = SIM / "record_final"
FONT = "C:/Windows/Fonts/msyhbd.ttc"


def ensure(p):
    p.mkdir(parents=True, exist_ok=True)


def save_jpg(src, dst, quality=84, max_w=1600):
    im = Image.open(src).convert("RGB")
    if max_w and im.width > max_w:
        im = im.resize((max_w, round(im.height * max_w / im.width)), Image.Resampling.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, quality=quality, optimize=True)


def copy(src, dst):
    src = Path(src)
    if src.exists():
        dst = Path(dst)
        dst.parent.mkdir(parents=True, exist_ok=True)
        if src.resolve() != dst.resolve():
            shutil.copy2(src, dst)


def load(p, default=None):
    p = Path(p)
    if not p.exists():
        return default
    return json.loads(p.read_text(encoding="utf-8"))


def img(src, cap="", cls=""):
    return (f'<figure class="{cls}"><a href="{html.escape(src)}" target="_blank">'
            f'<img loading="lazy" src="{html.escape(src)}" alt="{html.escape(cap)}"></a>'
            f'<figcaption>{html.escape(cap)}</figcaption></figure>')


def section(sid, title, body):
    return f'<section id="{sid}"><h2>{title}</h2>{body}</section>'


def table(headers, rows, raw_cols=()):
    th = "".join(f"<th>{html.escape(str(h))}</th>" for h in headers)
    trs = []
    for r in rows:
        tds = []
        for i, c in enumerate(r):
            tds.append(f"<td>{c}</td>" if i in raw_cols else f"<td>{html.escape(str(c))}</td>")
        trs.append("<tr>" + "".join(tds) + "</tr>")
    return f'<div class="tablewrap"><table><thead><tr>{th}</tr></thead><tbody>{"".join(trs)}</tbody></table></div>'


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
figure img{width:100%;height:auto;display:block}
figcaption{font-size:12.5px;color:#44515b;padding:6px 8px;line-height:1.4;background:#faf8f0}
.grid2{display:grid;grid-template-columns:repeat(2,1fr);gap:12px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
.grid4{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}
.grid5{display:grid;grid-template-columns:repeat(5,1fr);gap:8px}
.grid2 figure img,.grid3 figure img,.grid4 figure img{aspect-ratio:16/9;object-fit:cover}
table{width:100%;border-collapse:collapse;font-size:12.6px;margin:8px 0;background:#fff}
th,td{border:1px solid #dcd6c8;padding:5px 7px;text-align:left;vertical-align:top}
th{background:#e9eee9;color:#213c43;font-weight:600;position:sticky;top:0}
tbody tr:nth-child(even){background:#faf8f1}
.tablewrap{overflow:auto;max-height:620px;border:1px solid var(--line);border-radius:8px}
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
.asset{scroll-margin-top:60px;border-top:1px dashed var(--line);padding-top:14px;margin-top:18px}
.asset .meta{font-size:12.8px;color:#3f4b54;background:#f7f6ef;border:1px dashed var(--line);border-radius:6px;padding:6px 10px;margin:6px 0}
.asset .orig{display:flex;gap:12px;align-items:flex-start;flex-wrap:wrap}
.asset .orig img{max-width:280px;max-height:280px;background:#d8dfcf;border:1px solid var(--line);border-radius:6px}
footer{max-width:1500px;margin:0 auto;padding:10px 22px 40px;color:var(--muted);font-size:12.5px}
@media(max-width:1100px){.grid4,.grid5{grid-template-columns:repeat(2,1fr)}.cards{grid-template-columns:repeat(2,1fr)}.grid3{grid-template-columns:1fr 1fr}}
@media(max-width:720px){.grid2,.grid3,.grid4,.grid5{grid-template-columns:1fr}}
"""


def main():
    ensure(REV)
    ensure(REV / "shots")
    ensure(REV / "data")
    ensure(REV / "art")
    meta = load(EVAL / "art_final_metrics.json", {})
    raw_meta = load(C.OUT / "r59_meta.json", {})
    summary = load(EVAL / "layout_summary.json", {})
    vr = load(EVAL / "verify_runtime.json", {})
    sub = load(EVAL / "town60_substitution.json", {})
    t16 = load(EVAL / "test_all16/summary.json", {})
    perf = vr.get("perf", {})
    # ---------- 图片收集 ----------
    copydict = {}

    def shot_to(folder, name, out, max_w=1600):
        src = SH / folder / (name + ".png")
        if src.exists():
            save_jpg(src, REV / "shots" / (out + ".jpg"), max_w=max_w)
            copydict[name] = f"shots/{out}.jpg"

    for n in ["town_60_before", "town_60_after", "town_60_after_dusk", "town_60_after_night", "town_100",
              "gallery_16_o0", "gallery_16_o1", "residential_district", "street_side",
              "dense_residential", "garden_district", "mixed_commercial", "edge_east_valid"]:
        shot_to("core", n, n)
        shot_to("core", n + "_grid", n + "_grid")
    for n in ["gallery_16_o0", "gallery_16_o1", "town_60_before", "town_60_after", "town_100"]:
        shot_to("verify", n + "_grid", "v_" + n + "_grid")
    for n in ["edge_east_valid", "edge_east_illegal", "swap_10_corner_valid", "swap_10_overlap_illegal",
              "tree_occlusion", "ref_r58_edge_snug", "ref_r58_town60_rev", "ref_r56_town60_illegal"]:
        shot_to("verify", n, "v_" + n)
        shot_to("verify", n + "_grid", "v_" + n + "_grid")
    for s in range(5601, 5621):
        shot_to("seeds", f"r59_random_{s}", f"random_{s}")
    for p in sorted((SH / "single").glob("single_*.png")):
        shot_to("single", p.stem, "single_" + p.stem.replace("single_", ""), max_w=1100)
    for n in ["mobile_sim_gallery16", "mobile_sim_town60_after", "mobile_sim_town100", "mobile_sim_residential"]:
        shot_to("mobile", n, n, max_w=1800)
    for p in sorted((SH / "mobile").glob("mobile_sim_*.png")):
        im = Image.open(p).convert("RGB")
        # 模拟正常观看距离的缩小预览（1170×540）
        im2 = im.resize((1170, 540), Image.Resampling.LANCZOS)
        dst = REV / "shots" / (p.stem + "_half.jpg")
        im2.save(dst, quality=86, optimize=True)
        copydict[p.stem + "_half"] = f"shots/{p.stem}_half.jpg"
    for p in sorted((SH / "perf").glob("perf_*.png")):
        shot_to("perf", p.stem, p.stem)
    # 预览/证据图
    for f in ["chk_sheet_1.jpg", "chk_sheet_2.jpg", "chk_sheet_3.jpg", "chk_sheet_4.jpg",
              "orientations_sheet.jpg", "scale_reference_sheet.jpg", "corrected_contact.jpg",
              "src_contact.jpg", "base_sheet.jpg"]:
        copy(PREV / f, REV / "art" / f)
    for k in sorted(meta):
        copy(PREV / f"chk_{k}.jpg", REV / "art" / f"chk_{k}.jpg")
        copy(EVAL / "lines" / f"{k}.jpg", REV / "art" / f"lines_{k}.jpg")
        copy(EVAL / "edges" / f"{k}_bright.jpg", REV / "art" / f"edge_{k}_bright.jpg")
        copy(EVAL / "edges" / f"{k}_dark.jpg", REV / "art" / f"edge_{k}_dark.jpg")
    # 透明前后图
    for k in sorted(C.ASSETS):
        a = C.ASSETS[k]
        copy(C.WORK / "clean" / f"{k}_clean.png", REV / "art/before" / f"{k}_{a['tag']}_before.png")
        copy(C.SPR / f"{a['tag']}_o0.png", REV / "art/after" / f"{a['tag']}_o0.png")
        copy(C.SPR / f"{a['tag']}_o1.png", REV / "art/after" / f"{a['tag']}_o1.png")
        copy(C.ICONS / f"{a['tag']}.png", REV / "art/after" / f"icon_{a['tag']}.png")
    # 录像
    vid = None
    for p in sorted(REC.glob("*.mp4")) if REC.exists() else []:
        copy(p, REV / "video" / p.name)
        vid = vid or f"video/{p.name}"
    # 数据与脚本
    for name, p in [("r59_meta.json", C.OUT / "r59_meta.json"), ("art_final_metrics.json", EVAL / "art_final_metrics.json"),
                    ("verify_runtime.json", EVAL / "verify_runtime.json"), ("layout_summary.json", EVAL / "layout_summary.json"),
                    ("town60_substitution.json", EVAL / "town60_substitution.json"),
                    ("test_all16_summary.json", EVAL / "test_all16/summary.json"),
                    ("test_all16_result.json", EVAL / "test_all16/result.json"),
                    ("record_meta.json", REC / "record_meta.json")]:
        if p.exists():
            copy(p, REV / "data" / name)
    ensure(REV / "data/layouts")
    for p in sorted(C.LAYOUTS.glob("*.json")):
        copy(p, REV / "data/layouts" / p.name)
    ensure(REV / "scripts")
    for p in sorted(Path(__file__).resolve().parent.glob("*.py")):
        copy(p, REV / "scripts" / p.name)
    for subd in ("r57",):
        pass
    # test16 截图
    for p in sorted((EVAL / "test_all16/shots").glob("*.jpg")) if (EVAL / "test_all16/shots").exists() else []:
        if any(k in p.name for k in ("preview", "placed", "final_", "restart_")):
            copy(p, REV / "shots/test16" / p.name)

    # ---------- 数据整理 ----------
    def sh(name):
        return copydict.get(name, "")

    # 首页
    home = (
        f'<div class="grid2">{img(sh("town_60_before"), "60 栋小镇 · 前：R60 原布局（38 栋旧 6×6 住宅，道路/商铺/摊位/树木与相机基准不变）")}'
        f'{img(sh("town_60_after"), "60 栋小镇 · 后：同机位替换为 16 款 R59 住宅中的 38 栋（全 16 款均出现）")}</div>'
        f'<div class="grid2" style="margin-top:12px">{img(sh("town_100"), "100 栋成熟小镇（78 栋 R59 住宅 + 18 商铺 + 4 摊位；另有 22 棵树、20 盏路灯）")}'
        f'{img(sh("gallery_16_o0"), "16 款住宅同尺度全览（朝向 0）")}</div>'
        f'<div class="grid2" style="margin-top:12px">{img(sh("gallery_16_o1"), "16 款住宅同尺度全览（朝向 1，镜像；16 号骑士旗帜纹章保持正向）")}'
        f'{img(sh("town_60_after_dusk"), "60 栋替换后 · 黄昏")}</div>'
    )
    # 60 栋替换说明
    sub_notes = ""
    if sub:
        big = sub.get("large", [])
        big_rows = [[m["key"], m["tag"], f'{m["x"]},{m["y"]}', "×".join(map(str, m["size"])), m.get("reason", "")] for m in big]
        cnt = Counter()
        for sl in sub.get("slots", []):
            for o in sl.get("new", []):
                cnt[o["status"]] += 1
        sub_notes = (f'<p>沿用 R60 <code>town_60_buildings.json</code> 全部固定元素：{sub.get("fixedKept")} 条道路/商铺/摊位/树木原样保留；'
                     f'{sub.get("oldHouseCount")} 栋旧住宅全部替换为 {sub.get("newHouseCount")} 栋 R59 住宅；相机与前后镜头完全同机位。</p>'
                     + table(["状态", "数量"], [[k, v] for k, v in cnt.items()])
                     + "<p>超出原 6×6 地块的 4 栋大住宅在原址附近扩占相邻空地（不移动固定道路/商铺/树木）：</p>"
                     + table(["编号", "资产", "新位置", "占地", "原因"], big_rows))
    # 场景
    scenes = ""
    for n, cap in [("residential_district", "住宅区：40 栋（16 款全覆盖）、道路网、14 棵树、10 路灯"),
                   ("street_side", "沿街住宅：22 栋沿主街与支路贴街布置，入口按道路自动选向"),
                   ("dense_residential", "密集住宅：49 栋零间距成排摆放，28 盏连续路灯；无强制间距或自动美化"),
                   ("garden_district", "花园住宅区：20 栋大宅/花园宅 + 18 棵树 + 喷泉 + 路灯"),
                   ("mixed_commercial", "商住混排：18 商铺 + 4 摊位 + 20 栋 R59 住宅 + 12 棵树")]:
        scenes += img(sh(n), cap)
    # 随机种子
    seeds = vr.get("seeds", {})
    seed_rows = []
    seed_imgs = ""
    for i in range(5601, 5621):
        rec = seeds.get(str(i), {})
        c = rec.get("counts", {})
        pick = rec.get("pick", {})
        rt = rec.get("roundtrip", {})
        seed_rows.append([i, c.get("buildings"), c.get("houses"), rec.get("r59Count"), rec.get("distinctStyles"),
                          "; ".join(f"{a}×{b}" for a, b in rec.get("topRepeated", [])),
                          f'{rec.get("sameStyleAdjacentPairs")}/{rec.get("adjacentPairs")}',
                          rec.get("auditViolations"), rec.get("loadMatch"), rec.get("loadDetailOk"),
                          f'{rt.get("equalIgnoringTimer")} (raw diff {rt.get("rawDiffs")})',
                          pick.get("topSelfRatio"), pick.get("pickSelfRatio"), pick.get("transparentFalseHit")])
        seed_imgs += img(sh(f"random_{i}"), f"种子 {i} · {c.get('buildings')} 栋（住宅 {rec.get('r59Count')}，款式 {rec.get('distinctStyles')}）")
    agg = vr.get("seedsSummary", {})
    # 逐栋
    assets_html = ""
    for k in sorted(C.ASSETS):
        a = C.ASSETS[k]
        m = meta.get(k, {})
        g = m.get("ground", {})
        e = m.get("edge", {})
        wl = m.get("wall_foot", {})
        th = m.get("thresholds", [])
        fence = m.get("fence", {})
        doors = "；".join(f'{d["name"]} ({d["x"]:.2f},{d["y"]:.2f})' for d in a.get("doors", []))
        wl_txt = " / ".join(f'{side[-4:]}: ' + (f'{v["dev_deg"]:+.2f}°' if v.get("found") else "无明显线段") for side, v in wl.items())
        th_txt = ", ".join((f'{t["dev_deg"]:+.2f}°' if t.get("found") else "未检出") for t in th) or "—"
        fence_txt = "; ".join(f'栏杆 {v["rails_or_fence"]["median_abs_dev_deg"]}° / 立柱 {v["posts_vertical"]["median_abs_dev_from_90"]}°'
                               for v in fence.values()) or "—"
        lns = m.get("lines", {})
        metrics_tbl = table(["指标", "数值"], [
            ["占地候选 → 采用", f'{a["candidate"][0]}×{a["candidate"][1]} → {a["cells"][0]}×{a["cells"][1]}'],
            ["采用理由", a.get("reason", "")],
            ["入口面 / 可见门", f'{a["entrance"]} / {doors}'],
            ["地面双轴偏差 (≤0.3°)", f'L {g.get("errL_deg")}° · R {g.get("errR_deg")}° · 通过={g.get("target_ok")}'],
            ["前角锚点偏差 (≤0.02 格)", f'{g.get("anchor_err_norm")} 格 ({g.get("anchor_err_cells")})'],
            ["地面左右外延 (格)", f'{g.get("ext_left_cells")} / {g.get("ext_right_cells")}'],
            ["打包缩放 / 平移", f'{m.get("pack", {}).get("scale")} / {m.get("pack", {}).get("paste")}'],
            ["墙脚线偏差（单独测）", wl_txt],
            ["门槛线偏差（单独测）", th_txt],
            ["檐口近水平线", f'{lns.get("eaves_horizontal", {}).get("n")} 条，中位 |角度| {lns.get("eaves_horizontal", {}).get("median_abs_deg")}°'],
            ["窗框竖边 / 下立面斜线", f'竖边中位偏差 {lns.get("window_vertical", {}).get("median_abs_dev_from_90")}°；左斜 {lns.get("facade_iso_left", {}).get("median_dev_from_26_565")}° / 右斜 {lns.get("facade_iso_right", {}).get("median_dev_from_minus26_565")}°'],
            ["庭院栅栏（06/07）", fence_txt],
            ["透明边缘（亮底检查）", f'亮度均值 {e.get("ring_lum")}，暗边比例 {e.get("ring_darkFrac")}，半透明暗像素 {e.get("semiDarkFrac")}'],
            ["说明", m.get("notes", "")],
        ])
        assets_html += (
            f'<div class="asset" id="asset{k}"><h3>{k} {html.escape(a["short"])} <span class="small">{html.escape(a["display"])}</span></h3>'
            f'<div class="orig"><div><a href="{ART_REL}{html.escape(a["src"])}" target="_blank">'
            f'<img loading="lazy" src="{ART_REL}{html.escape(a["src"])}" alt="{html.escape(a["short"])} 原画"></a>'
            f'<div class="small">原画相对链接：<a href="{ART_REL}{html.escape(a["src"])}" target="_blank">{html.escape(a["src"])}</a></div></div>'
            f'<div class="grid2" style="flex:1;min-width:420px">'
            f'{img(f"art/after/{a["tag"]}_o0.png", "校正后朝向 0（透明 PNG）")}'
            f'{img(f"art/after/{a["tag"]}_o1.png", "校正后朝向 1（镜像；透明 PNG）")}'
            f'</div></div>'
            + metrics_tbl
            + f'<div class="grid3" style="margin-top:8px">{img(f"art/chk_{k}.jpg", "原图约束：墙脚/门槛/保护盒与校正后双轴")}'
              f'{img(f"art/lines_{k}.jpg", "校正后线检：墙脚/门槛/檐口/竖边/栅栏盒")}'
              f'{img(f"art/edge_{k}_dark.jpg", "暗底边缘检查（白边/残留）")}</div>'
            + f'<p class="small">透明图：<a href="art/before/{k}_{a["tag"]}_before.png">校正前清理透明图</a> · '
              f'<a href="art/after/{a["tag"]}_o0.png">校正后 o0</a> · <a href="art/after/{a["tag"]}_o1.png">校正后 o1</a>；'
              f'参数与控制点：<a href="data/r59_meta.json">data/r59_meta.json</a>（编号 {k}）</p></div>'
        )
    # 验证表
    vrows = []
    for name, rec in vr.get("verify", {}).items():
        cmp = rec.get("compare", {})
        det = rec.get("r59Detail", {})
        vrows.append([name, rec.get("placed"), cmp.get("entries"), cmp.get("missing", "—"), rec.get("r58LastRejected"),
                      rec.get("r59Houses"), det.get("r59Rows", "—"), det.get("ok", "—")])
    rt_rows = []
    for name, r in vr.get("roundtrip", {}).items():
        rt_rows.append([name, r.get("before"), r.get("after"), r.get("rawDiffs"), r.get("diffsIgnoringTimer"),
                        r.get("rotationDiffs"), r.get("equalIgnoringTimer")])
    pick_rows = []
    for name, p in vr.get("picks", {}).items():
        if name.startswith("r59_random"):
            continue
        pick_rows.append([name, p.get("total", {}).get("opaque"), p.get("topSelfRatio"), p.get("pickSelfRatio"),
                          p.get("bottomTopSelfRatio"), p.get("transparentFalseHit"), p.get("opaqueOutsideCollider")])
    p_rows = []
    for name, kv in perf.items():
        p_rows.append([name, kv.get("avgMs"), kv.get("fps"), kv.get("drawCalls"), kv.get("visibleBuildings"),
                       kv.get("visibleR59"), kv.get("totalR59"), kv.get("visibleR60"), kv.get("totalR60"),
                       kv.get("textureCurrentTextureMemory"), kv.get("r59SpriteTextureBytes")])
    # 录像列表
    videos_html = ""
    for p in sorted((REV / "video").glob("*.mp4")) if (REV / "video").exists() else []:
        videos_html += f'<video controls preload="metadata" src="video/{html.escape(p.name)}"></video><p class="small">{html.escape(p.name)}</p>'
    t16_html = ""
    if t16:
        t16_html = table(["项目", "值"], [
            ["总状态数", t16.get("states")], ["放置成功", t16.get("placed")], ["连续建造", t16.get("continuous")],
            ["移动", t16.get("moved")], ["拆除", t16.get("demolished")],
            ["保存条数 / 读取条数", f'{t16.get("savedCount")} / {t16.get("loadedCount")}'],
            ["读取缺失", t16.get("loadedMissing")], ["读取完全一致", t16.get("loadedMatch")],
            ["真实存档未变", t16.get("realUnchanged")],
        ])
    # 模拟手机
    mob = ""
    for n, cap in [("mobile_sim_gallery16", "模拟手机横屏 2340×1080 RT：16 栋图鉴"),
                   ("mobile_sim_town60_after", "模拟手机横屏 2340×1080 RT：60 栋替换后"),
                   ("mobile_sim_town100", "模拟手机横屏 2340×1080 RT：100 栋小镇"),
                   ("mobile_sim_residential", "模拟手机横屏 2340×1080 RT：住宅区")]:
        mob += img(sh(n), cap)
        mob += img(sh(n + "_half"), cap + " · 半尺寸预览（模拟正常观看距离的缩小效果，非真机）")
    html_doc = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 · R59 住宅扩充评审</title><style>{CSS}</style></head><body>
<header><div class="wrap"><h1>第十一日 · R59 住宅扩充评审</h1>
<p>基线：R60 本地提交 <code>2daf351</code> · 分支 <code>experiment/town-residential-r59-after-r60</code> · 16 款住宅独立接入 · 自由建造 <code>-freebuild -r59</code> · 隔离存档</p>
<p>本地构建入口：<code>Builds/Windows_R59/启动R59住宅扩充.bat</code>（Windows 构建留在本地，不占云盘）</p></div></header>
<nav><a href="#home">首页</a><a href="#town60">60 栋前后</a><a href="#town100">100 栋</a><a href="#gallery">16 栋全览</a>
<a href="#scenes">住宅场景</a><a href="#seeds">20 组随机</a><a href="#assets">逐栋档案</a><a href="#scale">占地与尺度</a>
<a href="#metrics">校正指标</a><a href="#verify">运行时验证</a><a href="#video">操作录像</a><a href="#perf">性能/显存</a>
<a href="#mobile">模拟手机横屏</a><a href="#repro">复现</a><a href="#open">未决事项</a></nav>
<main>
{section("home", "首页：60 栋同机位前后 · 100 栋成熟小镇 · 16 栋住宅全览", home + '<p class="note">美术验收留给评审人：本页只提供同机位、同尺度、真实构建证据，不做自动美化或自动替换。</p>')}
{section("town60", "60 栋小镇：复用 R60 布局，同机位替换 38 栋住宅", sub_notes + f'<div class="grid2" style="margin-top:10px">{img(sh("town_60_before"), "前（同机位）")}{img(sh("town_60_after"), "后（同机位）")}</div>'
         + f'<div class="grid2" style="margin-top:10px">{img(sh("town_60_after_grid"), "后 · F6 网格审计")}{img(sh("town_60_after_night"), "后 · 夜景")}</div>')}
{section("town100", "100 栋成熟小镇", img(sh("town_100"), "town_100：78 栋 R59 住宅（全 16 款）+ 18 商铺 + 4 摊位 + 22 树 + 20 路灯，0 违规") + img(sh("town_100_grid"), "town_100 · F6 网格审计"))}
{section("gallery", "16 栋住宅同尺度全览", f'<div class="grid2">{img(sh("gallery_16_o0"), "朝向 0")}{img(sh("gallery_16_o1"), "朝向 1")}</div>'
         + img("art/corrected_contact.jpg", "校正后 16 款透明精灵总览") + img("art/orientations_sheet.jpg", "两朝向对照（o0 / o1）"))}
{section("scenes", "住宅区 · 沿街住宅 · 密集住宅 · 花园住宅区 · 商住混排", f'<div class="grid2">{scenes}</div>')}
{section("seeds", "20 组未筛选随机布局（种子 5601–5620）", '<p class="warn">随机布局不筛选、不自动替换；仅正常空间检查（重叠/分区/越界均为 0）。风格数量、相邻同款、遮挡与读档差异如实记录，仅供评审。</p>'
         + f'<div class="grid4">{seed_imgs}</div>'
         + table(["种子", "建筑", "住宅", "R59 数", "款式数", "重复最多", "同款相邻/相邻对", "违规", "装载一致", "朝向一致", "存读档(忽略计时)", "顶层命中率", "点选命中率", "透明误命中"], seed_rows)
         + '<p class="small">汇总：' + html.escape(json.dumps(agg, ensure_ascii=False)) + '</p>')}
{section("assets", "16 栋住宅逐栋档案：原画 → 校正透明图 → 参数/控制点/误差", assets_html)}
{section("scale", "占地与门窗尺度参照", '<p>所有 16 款统一打包进 1200×1200 画布、PPU=100、目标地面宽度=(w+h)×70.71px（与 R54/R60 同一精灵契约），不通过整图压扁填满占地；同画布同像素比例对照如下。</p>'
         + img("art/scale_reference_sheet.jpg", "同像素比例：R54/R60 现有建筑 + R59 16 款（按 1200 画布整体缩放）")
         + table(["编号", "资产", "候选占地", "采用占地", "入口", "门数", "理由"],
                 [[k, a["short"], f'{a["candidate"][0]}×{a["candidate"][1]}', f'{a["cells"][0]}×{a["cells"][1]}', a["entrance"], len(a.get("doors", [])), a.get("reason", "")] for k, a in sorted(C.ASSETS.items())])
         + '<p class="note">09 双拼住宅保留两扇门；10 彩色联排屋保留三户门，朝向 1 时占地由 6×4 切换为 4×6（运行时碰撞/占格/遮挡/读档一致）；12 保留弧形转角；15 保留双立面与小喷泉。</p>')}
{section("metrics", "校正指标与线检说明", '<p>目标：底面双轴偏差 ≤0.3°、前角锚点 ≤0.02 格；16 款全部通过（最大 |err| 0.0252°，最大锚点 0.0183 格）。</p>'
         + table(["编号", "L 偏差°", "R 偏差°", "锚点格", "左/右外延格", "墙脚 L / R", "门槛", "檐口中位°", "竖边中位°", "栅栏 06/07"],
                 [[k, meta[k]["ground"]["errL_deg"], meta[k]["ground"]["errR_deg"], meta[k]["ground"]["anchor_err_norm"],
                   f'{meta[k]["ground"]["ext_left_cells"]}/{meta[k]["ground"]["ext_right_cells"]}',
                   " / ".join((f'{v["dev_deg"]:+.2f}°' if v.get("found") else "—") for v in meta[k]["wall_foot"].values()),
                   ", ".join((f'{t["dev_deg"]:+.2f}°' if t.get("found") else "—") for t in meta[k]["thresholds"]) or "—",
                   meta[k]["lines"]["eaves_horizontal"]["median_abs_deg"],
                   meta[k]["lines"]["window_vertical"]["median_abs_dev_from_90"],
                   "; ".join(str(v["rails_or_fence"]["median_abs_dev_deg"]) for v in meta[k]["fence"].values()) or "—"] for k in sorted(meta)])
         + '<p class="warn">墙脚/门槛为手绘水彩，部分被花丛、桌椅、渔获等遮挡，LSD 只在可见线段上量测并在 <code>art_final_metrics.json</code> 记录是否检出；未检出或偏大的条目是原画手绘斜线/前景遮挡所致，已在 control points 与 notes 中保留说明，不把地面轴结果冒充墙脚结果。</p>'
         + img("art/chk_sheet_1.jpg", "原图约束检查 01–04") + img("art/chk_sheet_2.jpg", "05–08") + img("art/chk_sheet_3.jpg", "09–12") + img("art/chk_sheet_4.jpg", "13–16"))}
{section("verify", "运行时验证：旧布局兼容、两朝向、严格边界、存读档、点选", table(["场景", "实际放置", "源条目", "缺失", "R58 拒绝", "R59 数", "R59 明细行", "朝向/占格一致"], vrows)
         + '<h3>存读档回环（只忽略计时器 drift）</h3>' + table(["场景", "前", "后", "原始差异", "忽略计时器差异", "朝向差异", "一致"], rt_rows)
         + '<h3>点选 / 透明判定</h3>' + table(["场景", "不透明采样", "顶层命中率", "点选命中率", "底部命中率", "透明误命中", "碰撞外不透明"], pick_rows)
         + '<h3>真实鼠标键盘 16×2 朝向全流程（隔离存档）</h3>' + t16_html
         + '<p class="small">点选/透明验证覆盖 gallery 16×2 朝向、60 栋替换后、100 栋；严格拒绝覆盖 R60 旧非法引用与 R59 新增非法边界/10 号换向重叠用例。</p>')}
{section("video", "操作录像（真实 OS 输入 + 输入说明）", '<p>录像使用真实 Windows 构建、隔离存档与真实鼠标键盘输入（无脚本注入游戏逻辑）：选卡、预览、R 换向、放置、连续建造、移动、拆除、保存、重启读取；字幕标注每一步输入。</p>' + (videos_html or '<p class="warn">录像尚未生成。</p>'))}
{section("perf", "性能与纹理内存", '<p>测试设备：Windows PC 播放器（非真实手机）。纹理内存字段为 Unity 进程级统计；R59 32 张 1200×1200 RGBA 未压缩精灵理论上限 184.32 MB，16 个 256×256 图标约 4.19 MB。</p>'
         + table(["场景", "平均 ms", "FPS", "Draw Calls", "可见建筑", "可见 R59", "总 R59", "可见 R60", "总 R60", "TextureMemory", "R59 精灵字节"], p_rows))}
{section("mobile", "模拟手机横屏（2340×1080 相机 RT，非真实设备）", '<p class="warn">以下为 PC 构建用相机 RenderTexture 输出的 2340×1080 画面模拟手机横屏分辨率，并附 1170×540 缩小预览模拟正常观看距离；不是真机测试，轮廓可辨识度留待人工判断。</p>'
         + f'<div class="grid2">{mob}</div>')}
{section("repro", "复现脚本与数据", '<ul>'
         '<li><code>Tools/r59/measure_src.py</code> → 原画清理与底面拟合</li>'
         '<li><code>Tools/r59/build_sprites.py</code> → 分区垂直位移场、打包精灵与约束图</li>'
         '<li><code>Tools/r59/finalize_sprites.py</code> → o1 镜像与 16 号旗帜还原</li>'
         '<li><code>Tools/r59/measure_final.py</code> → 地面/墙脚/门槛/檐口/窗框/栅栏指标与叠线图</li>'
         '<li><code>Tools/r59/gen_layouts.py</code> / <code>make_plans.py</code> / <code>run_plan.py</code> → 布局、镜头计划与隔离存档运行</li>'
         '<li><code>Tools/r59/check_runtime.py</code> → 汇总验证数据</li>'
         '<li>Unity 批处理安装：<code>R59LabInstaller.InstallAll</code>；构建：<code>BuildTool.BuildWindowsR59</code></li></ul>'
         + '<p class="small">评审包数据：<a href="data/verify_runtime.json">verify_runtime.json</a> · <a href="data/art_final_metrics.json">art_final_metrics.json</a> · '
         '<a href="data/r59_meta.json">r59_meta.json</a> · <a href="data/layout_summary.json">layout_summary.json</a> · '
         '<a href="data/town60_substitution.json">town60_substitution.json</a> · <a href="data/layouts/">全部布局 JSON</a> · <a href="scripts/">脚本目录</a></p>')}
{section("open", "未决事项与说明", '<ul>'
         '<li>美术验收留待用户：风格统一、剪影辨识、疏密观感均未做自动判定。</li>'
         '<li>墙脚/门槛/窗框线检受手绘与水彩遮挡影响，部分条目未检出可靠直线，原始量测值如实保留，未用地面轴替代。</li>'
         '<li>随机布局为未筛选随机放置，建筑数量与重复度自然波动，未做自动替换或美化。</li>'
         '<li>模拟手机横屏为 PC RT 分辨率模拟，不等同真机性能/观感测试。</li>'
         '<li>未推送、未合并；Windows 构建与原始大图保留在本地工作区。</li></ul>')}
</main>
<footer>R59 评审页 · 数据与图像来自本地隔离存档真实运行 · 生成脚本 <code>Tools/r59/build_review.py</code></footer>
</body></html>"""
    (REV / "index.html").write_text(html_doc, encoding="utf-8")
    print("review written", REV / "index.html", "bytes", len(html_doc))


if __name__ == "__main__":
    main()
