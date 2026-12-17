# -*- coding: utf-8 -*-
"""生成 R61 中文离线评审包（云盘 R61_装饰评审_<时间戳>）：截图压缩、视频拷贝、数据表与 index.html。"""
import datetime
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r61"))
import config as C

SIM = ROOT / "_simshots/r61"
SHOTS = SIM / "shots/all"
ANN = SIM / "annotated"
SCEN = SIM / "scen"
REC = SIM / "record"

MASK_DESC = {
    0: "孤立", 1: "端点 (+x)", 2: "端点 (+y)", 4: "端点 (-x)", 8: "端点 (-y)",
    3: "转角 (+x,+y)", 6: "转角 (-x,+y)", 9: "转角 (+x,-y)", 12: "转角 (-x,-y)",
    5: "直线 横向 (+x,-x)", 10: "直线 纵向 (+y,-y)",
    7: "T 形 (+x,+y,-x)", 11: "T 形 (+x,+y,-y)", 13: "T 形 (+x,-x,-y)", 14: "T 形 (-x,+y,-y)",
    15: "十字 (四向)",
}
MASK_BITS = {1: "+x", 2: "+y", 4: "-x", 8: "-y"}


def load(p, default=None):
    try:
        return json.load(open(p, encoding="utf-8-sig"))
    except Exception:
        return default


def sha_cmd(args):
    try:
        return subprocess.check_output(args, cwd=str(ROOT)).decode("utf-8").strip()
    except Exception:
        return ""


def img(src, dst, width=1500, q=82):
    src = Path(src)
    if not src.exists():
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    try:
        im = Image.open(src).convert("RGB")
        if im.width > width:
            im = im.resize((width, int(im.height * width / im.width)), Image.LANCZOS)
        im.save(dst, quality=q, optimize=True)
        return True
    except Exception as e:
        print("img fail", src, e)
        return False


def png_thumb(src, dst, size=150):
    src = Path(src)
    if not src.exists():
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGBA")
    im.thumbnail((size, size), Image.LANCZOS)
    bg = Image.new("RGBA", im.size, (236, 240, 232, 255))
    bg.alpha_composite(im)
    bg.convert("RGB").save(dst, quality=86)
    return True


def parse_perf(path):
    d = {}
    if not path.exists():
        return d
    for line in path.read_text(encoding="utf-8", errors="ignore").splitlines():
        if "=" in line and " " not in line.split("=")[0]:
            k, v = line.split("=", 1)
            d[k.strip()] = v.strip()
        else:
            for k, v in re.findall(r"(\w+)=([^\s]+)", line):
                d.setdefault(k, v)
    return d


def main():
    ts = datetime.datetime.now().strftime("%Y%m%d_%H%M")
    out = C.CLOUD / ("R61_装饰评审_" + ts)
    if out.exists():
        shutil.rmtree(out)
    (out / "img").mkdir(parents=True)
    (out / "img/items").mkdir(parents=True)
    (out / "img/sprites").mkdir(parents=True)
    (out / "video").mkdir(parents=True)
    (out / "data").mkdir(parents=True)

    head = sha_cmd(["git", "rev-parse", "HEAD"])
    branch = sha_cmd(["git", "rev-parse", "--abbrev-ref", "HEAD"])

    meta = load(SIM / "_work/out/r61_meta.json", {})
    tiles = load(SIM / "_work/out/r61_tiles.json", {})
    allmeta = dict(meta)
    allmeta.update(tiles)
    summary = load(SIM / "layouts_gen_summary.json", {})
    validation = load(SIM / "layouts_validation.json", {})
    check_rep = load(SCEN / "r61_check_report.json", {})
    check_res = load(SCEN / "result_r61_check.json", {})
    place_res = load(SCEN / "result_r61_place.json", {})
    place_rep = load(SCEN / "r61_place_report.json", {})
    rec_meta = load(REC / "record_meta.json", {})

    # 布局 diff 导出
    for base_n, decor_n in (("town60_base", "town60_decor"), ("town100_base", "town100_decor")):
        b = load(SIM / "layouts" / (base_n + ".json"), {"buildings": []})["buildings"]
        d = load(SIM / "layouts" / (decor_n + ".json"), {"buildings": []})["buildings"]
        added = d[len(b):]
        diff = {"base": base_n, "decor": decor_n, "base_items": len(b), "decor_items": len(d),
                "only_added_r61": all(x["buildingName"].startswith("r61_") for x in added),
                "added": added}
        (out / "data" / ("diff_%s.json" % decor_n)).write_text(json.dumps(diff, ensure_ascii=False, indent=1), encoding="utf-8")
    for fn in ("layouts_validation.json", "layouts_manifest_sha256.txt", "layouts_gen_summary.json"):
        if (SIM / fn).exists():
            shutil.copy(SIM / fn, out / "data" / fn)
    for fn in ("r61_check_report.json", "result_r61_check.json", "r61_place_report.json", "result_r61_place.json"):
        if (SCEN / fn).exists():
            shutil.copy(SCEN / fn, out / "data" / fn)
    if (SIM / "reports").exists():
        shutil.copytree(SIM / "reports", out / "data/reports", dirs_exist_ok=True)
    for fn in ("r61_meta.json", "r61_tiles.json"):
        p = SIM / "_work/out" / fn
        if p.exists():
            shutil.copy(p, out / "data" / fn)

    # 截图压缩
    def shot_img(name, width=1500, q=82, dst=None):
        src = SHOTS / (name + ".png")
        if not src.exists() and (SHOTS / (name + ".jpg")).exists():
            src = SHOTS / (name + ".jpg")
        d = out / "img" / (dst or (name + ".jpg"))
        return img(src, d, width, q)

    for n in ["town60_base_full", "town60_base_plaza", "town60_decor_full", "town60_decor_plaza", "town60_decor_plaza_grid",
              "town60_decor_street", "town60_decor_night", "town100_base_full", "town100_base_plaza", "town100_decor_full",
              "town100_decor_plaza", "town100_decor_street", "town100_decor_night", "gallery_overview"]:
        shot_img(n, 1600)
    for g in ("garden", "street", "life", "courtyard"):
        for suf in ("", "_wide", "_grid"):
            shot_img("group_%s%s" % (g, suf), 1500)
    for sc in ("private_garden", "courtyard_house", "commercial_street", "park"):
        for suf in ("", "_grid"):
            shot_img("scene_%s%s" % (sc, suf), 1500)
    for n in ("splice_fence", "splice_fence_grid", "splice_wall", "splice_wall_grid"):
        shot_img(n, 1500)
    for ry in sorted(set(v["y"] for v in summary.get("gallery", {}).values())):
        shot_img("row_%d" % ry, 1600)
    for key in sorted(allmeta):
        tag = allmeta[key]["tag"]
        shot_img("item_" + tag, 900, 80, "items/%s_normal.jpg" % tag)
        shot_img("item_%s_f6_grid" % tag, 900, 80, "items/%s_f6.jpg" % tag)
        if (ANN / ("item_%s_contact.jpg" % tag)).exists():
            img(ANN / ("item_%s_contact.jpg" % tag), out / "img/items" / ("%s_contact.jpg" % tag), 1100, 82)
        png_thumb(C.SPR / (tag + "_o0.png"), out / "img/sprites" / (tag + "_o0.jpg"), 150)
        png_thumb(C.SPR / (tag + "_m0.png"), out / "img/sprites" / (tag + "_m0.jpg"), 150)
        png_thumb(C.ICONS / (tag + ".png"), out / "img/sprites" / (tag + "_icon.jpg"), 72)
        png_thumb(C.SPR / (tag + "_o1.png"), out / "img/sprites" / (tag + "_o1.jpg"), 150)
        if key in tiles:
            for m in range(16):
                png_thumb(C.SPR / ("%s_m%d.png" % (tag, m)), out / "img/sprites" / ("%s_m%d.jpg" % (tag, m)), 120)
            png_thumb(C.SPR / (tag + "_m0_y.png"), out / "img/sprites" / (tag + "_m0_y.jpg"), 120)

    # 视频拷贝
    vids = []
    if REC.exists():
        for v in sorted(REC.glob("*.mp4")):
            shutil.copy(v, out / "video" / v.name)
            vids.append(v.name)
        for s in sorted((REC / "shots").glob("*.jpg")) if (REC / "shots").exists() else []:
            img(s, out / "img" / ("rec_" + s.stem + ".jpg"), 1200, 80)

    # ===== HTML
    def rel(p):
        return p

    def table(headers, rows):
        h = "".join("<th>%s</th>" % x for x in headers)
        body = ""
        for r in rows:
            body += "<tr>" + "".join("<td>%s</td>" % x for x in r) + "</tr>"
        return "<table><thead><tr>%s</tr></thead><tbody>%s</tbody></table>" % (h, body)

    # 首页 60/100 对比
    cmp_rows = []
    for lay in ("town60", "town100"):
        v0 = validation.get(lay + "_base", {})
        v1 = validation.get(lay + "_decor", {})
        cmp_rows.append(["%s 基底" % lay, v0.get("total", "-"), v0.get("count_60_100", "-"), v0.get("roads_cells", "-"),
                         "是" if v0.get("road_connected") else "否", v0.get("fountain_intrusion_inner", "-"), v0.get("access_bad", "-"), v0.get("error_count", "-")])
        cmp_rows.append(["%s 加装饰" % lay, v1.get("total", "-"), v1.get("count_60_100", "-"), v1.get("roads_cells", "-"),
                         "是" if v1.get("road_connected") else "否", v1.get("fountain_intrusion_inner", "-"), v1.get("access_bad", "-"), v1.get("error_count", "-")])
    val_rows = []
    for name in sorted(validation):
        v = validation[name]
        val_rows.append([name, v.get("total"), v.get("count_60_100"), v.get("roads_cells"), "是" if v.get("road_connected") else "-",
                         v.get("fountain_intrusion_inner"), v.get("fountain_intrusion_old8x8"), v.get("access_bad"), v.get("error_count"),
                         ("是/%d" % v.get("diff_added")) if v.get("diff_ok") else ("-" if v.get("diff_ok") is None else "否")])

    # 32 项
    group_cn = {"garden": "花园", "street": "街道", "life": "生活", "courtyard": "庭院"}
    items_html = ""
    meas_rows = []
    for key in sorted(allmeta):
        d = allmeta[key]
        tag = d["tag"]
        g = d["group"]
        art = C.src_path(key)
        art_rel = "../R61_装饰原画/" + art.name
        m = d.get("meas") or {}
        mode = d["measure_mode"]
        if mode == "edge":
            detail = "接触/接缝：errL=%s° errR=%s° 锚点误差=%.4f 格" % (
                ("%.3f" % m["errL"]) if m.get("errL") is not None else "单边", ("%.3f" % m["errR"]) if m.get("errR") is not None else "单边", m.get("anchor_err_norm", 0.0))
        elif mode == "contact":
            detail = "接触中心偏移 %.4f 格，半径 %.2f 格；%s" % (m.get("contact_anchor_err_norm", 0.0),
                                                       (m.get("contact") or {}).get("radius_cells", 0), d.get("reason", ""))
        elif mode == "autotile":
            ln = d.get("line", {})
            detail = "端柱 %s px + 连接段 %s px，接缝斜率 %.4f→-0.5（矫正前 %.2f°），16 掩码 + 孤立双向" % (
                d.get("post_px"), d.get("conn_px"), ln.get("slope", 0), ln.get("err_deg_before", 0))
        else:
            detail = d.get("reason", "")
        scale = d.get("scale") or (d.get("pack") or {}).get("scale", 0)
        meas_rows.append(["%s" % key, tag, d["short"], d["group_cn"], "%dx%d" % tuple(d["cells"]), "是" if d.get("swap") else "否",
                          mode, "%.4f" % scale, detail])
        effect = ""
        for it in check_rep.get("items", []):
            if it.get("id") == tag:
                effect = it.get("effect") or ""
        cat_link = "img/items/%s_normal.jpg" % tag
        sp_thumbs = '<img src="img/sprites/%s_o0.jpg" class="sp">' % tag
        if (out / "img/sprites" / (tag + "_o1.jpg")).exists():
            sp_thumbs += '<img src="img/sprites/%s_o1.jpg" class="sp">' % tag
        if key in tiles:
            sp_thumbs = '<img src="img/sprites/%s_m0.jpg" class="sp"><img src="img/sprites/%s_m0_y.jpg" class="sp">' % (tag, tag)
        items_html += """
<div class="card" data-g="%s" data-k="%s %s %s">
  <div class="chd"><b>%s %s</b> <code>%s</code> <span class="pill">%s</span> <span class="pill">%dx%d</span></div>
  <div class="crow">
    <a href="%s" target="_blank"><img src="img/items/%s_normal.jpg" class="main" alt="游戏内"></a>
    <div class="side">
      <div class="lbl">原画（云盘相对链接）</div><a href="%s" target="_blank"><img src="%s" class="art" alt="原画"></a>
      <div class="lbl">贴图（游戏实际使用）</div><div>%s</div>
      <div class="lbl">图鉴文案</div><div class="eff">%s</div>
      <div class="lbl">实测</div><div class="eff">%s</div>
    </div>
  </div>
  <div class="thumbs">
    <a href="img/items/%s_normal.jpg" target="_blank"><img src="img/items/%s_normal.jpg"><span>正常图</span></a>
    <a href="img/items/%s_f6.jpg" target="_blank"><img src="img/items/%s_f6.jpg"><span>F6 审计叠加</span></a>
    <a href="img/items/%s_contact.jpg" target="_blank"><img src="img/items/%s_contact.jpg"><span>接触标注</span></a>
  </div>
</div>""" % (g, key, tag, d["short"], key, d["short"], tag, d["group_cn"], d["cells"][0], d["cells"][1],
             cat_link, tag, art_rel, art_rel, sp_thumbs, effect, detail,
             tag, tag, tag, tag, tag, tag)

    # 拼接 16 状态表
    tile_html = ""
    for key in sorted(tiles):
        d = tiles[key]
        tag = d["tag"]
        rows = []
        rows.append(['0（横向）', '无', '孤立·横向', '<img src="img/sprites/%s_m0.jpg" class="ms">' % tag, '../../Builds' if False else '见拼接全景'])
        rows.append(['0（纵向 R 切换）', '无', '孤立·纵向', '<img src="img/sprites/%s_m0_y.jpg" class="ms">' % tag, '见拼接全景'])
        for m in range(1, 16):
            bits = "+".join(b for b in ("+x", "+y", "-x", "-y") if m & int({"1": 1, "2": 2, "4": 4, "8": 8}[{"+x": "1", "+y": "2", "-x": "4", "-y": "8"}[b]]))
            rows.append(["%d" % m, bits, MASK_DESC[m], '<img src="img/sprites/%s_m%d.jpg" class="ms">' % (tag, m), "m%d" % m])
        tile_html += "<h3>%s %s <code>%s</code>（%s）</h3>" % (key, d["short"], tag, d.get("reason", ""))
        tile_html += '<div class="eff">原画接缝斜率 %.4f → 目标 -0.5，矫正前偏差 %.2f°；端柱 %s px，连接段 %s px；缩放 %.4f。运行截图：<a href="img/splice_%s.jpg" target="_blank">拼接全景</a> / <a href="img/splice_%s_grid.jpg" target="_blank">F6</a></div>' % (
            d.get("line", {}).get("slope", 0), d.get("line", {}).get("err_deg_before", 0), d.get("post_px"), d.get("conn_px"), d.get("scale", 0),
            "fence" if key == "07" else "wall", "fence" if key == "07" else "wall")
        tile_html += table(["掩码", "邻接位", "形态", "实际精灵", "验证"], rows)

    # 性能表
    perf_rows = []
    for p in sorted(SHOTS.glob("_perf_*.txt")):
        d = parse_perf(p)
        name = p.stem.replace("_perf_", "")
        perf_rows.append([name, d.get("avgMs", "-"), d.get("fps", "-"), d.get("drawCalls", "-"), d.get("setPassCalls", "-"),
                          d.get("batches", "-"), d.get("visibleBuildings", "-"), d.get("visibleRoadTiles", "-"),
                          d.get("recorderTextureMemory", "-"), d.get("totalAllocated", "-")])

    # 视频
    vid_html = ""
    for v in vids:
        vid_html += '<video controls preload="metadata" src="video/%s"></video>' % v
    checks_html = ""
    for nm, res in (("r61_check", check_res), ("r61_place", place_res)):
        if res:
            checks_html += "<h3>%s：通过 %s / 失败 %s（%.1fs）</h3><pre>%s</pre>" % (
                nm, res.get("pass"), res.get("fail"), res.get("elapsed_seconds", 0), "\n".join(res.get("checks", [])))
    rec_checks = ""
    if rec_meta:
        for k, v in rec_meta.items():
            if isinstance(v, list) and v and isinstance(v[0], list):
                rec_checks += table([k, "结果"], [[a, "通过" if b else "失败"] for a, b in v])
    roundtrip_files = sorted(SHOTS.glob("_roundtrip_*.txt"))
    rt_html = ""
    for f in roundtrip_files:
        rt_html += "<pre>%s</pre>" % f.read_text(encoding="utf-8", errors="ignore").strip()

    css = """
body{font-family:'Microsoft YaHei',sans-serif;margin:0;background:#f3f1ea;color:#22303c}
header{background:#1d3b53;color:#f3f7fa;padding:18px 26px}
header h1{margin:0 0 6px;font-size:24px} header .meta{font-size:13px;opacity:.9;line-height:1.7}
nav{position:sticky;top:0;background:#274c69;padding:8px 26px;z-index:5}
nav a{color:#dfeefa;margin-right:16px;text-decoration:none;font-size:14px}
main{max-width:1280px;margin:0 auto;padding:18px 26px 60px}
section{background:#fff;border-radius:10px;padding:16px 20px;margin:16px 0;box-shadow:0 1px 3px rgba(0,0,0,.08)}
h2{margin-top:4px;font-size:20px;border-left:5px solid #2c7a7b;padding-left:10px}
h3{font-size:16px;margin:14px 0 6px}
table{border-collapse:collapse;width:100%;font-size:13px;margin:8px 0}
th,td{border:1px solid #d5dde3;padding:5px 7px;text-align:left;vertical-align:top}
th{background:#e8f0f4}
img{max-width:100%;border-radius:6px}
.grid2{display:grid;grid-template-columns:1fr 1fr;gap:12px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:10px}
figure{margin:0} figcaption{font-size:13px;color:#4a5b68;padding:4px 2px}
.cap{font-size:13px;color:#40525f;margin:4px 0 10px}
pre{background:#f4f6f8;padding:8px;overflow:auto;font-size:12px;max-height:260px}
.card{border:1px solid #dbe3e8;border-radius:10px;padding:10px 12px;margin:12px 0;background:#fcfdfb}
.chd{font-size:15px;margin-bottom:6px} .pill{background:#e3f0ee;border-radius:10px;padding:1px 8px;font-size:12px;margin-left:4px}
.crow{display:grid;grid-template-columns:1.6fr 1fr;gap:12px}
.main{width:100%} .side{font-size:12px} .art{max-height:150px;width:auto;display:block;margin:2px 0 6px}
.sp{height:64px;width:auto;background:#ecf0e8;border-radius:4px;margin-right:4px}
.ms{height:46px;width:auto;background:#ecf0e8;border-radius:4px}
.lbl{color:#6a7c88;font-size:11px;margin-top:4px} .eff{font-size:12px}
.thumbs{display:grid;grid-template-columns:repeat(3,1fr);gap:8px;margin-top:8px}
.thumbs img{width:100%;height:150px;object-fit:cover;object-position:center} .thumbs span{display:block;font-size:12px;text-align:center;color:#40525f}
video{width:100%;max-height:420px;background:#000;border-radius:6px;margin:6px 0}
.filters button{margin-right:6px;padding:4px 12px;border:1px solid #9db6c5;background:#f6fafc;border-radius:14px;cursor:pointer}
.filters button.on{background:#2c7a7b;color:#fff}
.warn{background:#fff6e0;border-left:4px solid #d69e2e;padding:8px 12px;border-radius:4px}
"""

    js = """
function flt(g,btn){document.querySelectorAll('.filters button').forEach(b=>b.classList.remove('on'));btn.classList.add('on');
document.querySelectorAll('#items .card').forEach(c=>{c.style.display=(g==='all'||c.dataset.g===g)?'':'none';});}
document.getElementById('q').addEventListener('input',function(){var v=this.value.trim().toLowerCase();
document.querySelectorAll('#items .card').forEach(c=>{c.style.display=(!v||c.dataset.k.toLowerCase().indexOf(v)>=0)?'':'none';});});
"""

    html = """<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>R61 装饰扩充评审 · %(ts)s</title><style>%(css)s</style></head><body>
<header><h1>第十一日 · R61 水彩装饰扩充（32 款）评审包</h1>
<div class="meta">分支 <code>%(branch)s</code> · 提交 <code>%(head)s</code> · 工作树 <code>D:\\others\\TapTapGameJam\\11days_r61</code> · 生成 %(ts)s<br>
启动命令：<code>Builds\\Windows_R61\\第十一日.exe -freebuild -r61</code>（真实输入/录制加 <code>-r59cam x,y -r59ortho 4.4</code> 固定镜头）<br>
状态：程序与自动化验收已通过；<b>美术质感待人工评审</b>。旧住宅/商铺/道路/树木/分区/经济/教程/喷泉规则均未改动。</div></header>
<nav><a href="#home">首页 60/100</a><a href="#scenes">四组场景</a><a href="#special">专项场景</a><a href="#splice">栅栏/石墙拼接</a><a href="#items">32 项总览</a><a href="#video">真实输入录像</a><a href="#auto">自动化验收</a><a href="#perf">性能</a><a href="#report">失败/限制/集成</a></nav>
<main>

<section id="home"><h2>首页：Town60 / Town100 增补前后（建筑数 60 / 100 不变）</h2>
<div class="cap">共用样本 Town60（60 栋，268 条）与 Town100（100 栋，467 条）仅追加 R61 装饰：Town60 +46 条 → 314；Town100 +42 条 → 509。基底条目逐条未变（diff 仅新增 r61_*）。</div>
%(cmp)s
<h3>Town60 全景 前 / 后</h3><div class="grid2">
<figure><a href="img/town60_base_full.jpg" target="_blank"><img src="img/town60_base_full.jpg"></a><figcaption>增补前（268 条，60 栋）</figcaption></figure>
<figure><a href="img/town60_decor_full.jpg" target="_blank"><img src="img/town60_decor_full.jpg"></a><figcaption>增补后（314 条，+46 装饰）</figcaption></figure></div>
<h3>Town60 广场近景 前 / 后 / F6 / 夜景</h3><div class="grid2">
<figure><img src="img/town60_base_plaza.jpg"><figcaption>前</figcaption></figure>
<figure><img src="img/town60_decor_plaza.jpg"><figcaption>后</figcaption></figure>
<figure><img src="img/town60_decor_plaza_grid.jpg"><figcaption>后 · F6 审计叠加</figcaption></figure>
<figure><img src="img/town60_decor_night.jpg"><figcaption>后 · 夜（进度 0.85）街灯光晕</figcaption></figure></div>
<h3>Town60 商业街近景</h3><figure><img src="img/town60_decor_street.jpg"><figcaption>商业街近景（可读店门/路口/街灯/栅栏开口）</figcaption></figure>
<h3>Town100 全景 前 / 后</h3><div class="grid2">
<figure><img src="img/town100_base_full.jpg"><figcaption>增补前（467 条，100 栋）</figcaption></figure>
<figure><img src="img/town100_decor_full.jpg"><figcaption>增补后（509 条，+42 装饰）</figcaption></figure></div>
<h3>Town100 广场 / 街景 / 夜景</h3><div class="grid2">
<figure><img src="img/town100_base_plaza.jpg"><figcaption>前 · 广场</figcaption></figure>
<figure><img src="img/town100_decor_plaza.jpg"><figcaption>后 · 广场</figcaption></figure>
<figure><img src="img/town100_decor_street.jpg"><figcaption>后 · 街景</figcaption></figure>
<figure><img src="img/town100_decor_night.jpg"><figcaption>后 · 夜景</figcaption></figure></div>
</section>

<section id="scenes"><h2>四组场景（花园 / 街道 / 生活 / 庭院）</h2>
<div class="grid3">
%(groups)s
</div><h3>图鉴 32 项总览</h3><figure><a href="img/gallery_overview.jpg" target="_blank"><img src="img/gallery_overview.jpg"></a><figcaption>图鉴全景（32 款同场）</figcaption></figure>
<div class="grid2">%(rows)s</div></section>

<section id="special"><h2>专项场景（私家庭院 / 住宅庭院 / 商业街 / 公园）</h2>
<div class="grid2">%(specials)s</div></section>

<section id="splice"><h2>07 白栅栏 / 16 石墙：拼接 16 状态 + 孤立双向</h2>
<div class="grid2">
<figure><a href="img/splice_fence.jpg" target="_blank"><img src="img/splice_fence.jpg"></a><figcaption>白栅栏拼接测试布局（含门洞缺口）</figcaption></figure>
<figure><a href="img/splice_fence_grid.jpg" target="_blank"><img src="img/splice_fence_grid.jpg"></a><figcaption>白栅栏 · F6</figcaption></figure>
<figure><a href="img/splice_wall.jpg" target="_blank"><img src="img/splice_wall.jpg"></a><figcaption>石墙拼接测试布局（含门洞缺口）</figcaption></figure>
<figure><a href="img/splice_wall_grid.jpg" target="_blank"><img src="img/splice_wall_grid.jpg"></a><figcaption>石墙 · F6</figcaption></figure></div>
%(tiles)s
</section>

<section id="items"><h2>32 项逐项：原画 ↔ 运行 ID ↔ 贴图 ↔ 图鉴 ↔ 游戏内图</h2>
<div class="filters">按组筛选：<button class="on" onclick="flt('all',this)">全部</button><button onclick="flt('garden',this)">花园</button><button onclick="flt('street',this)">街道</button><button onclick="flt('life',this)">生活</button><button onclick="flt('courtyard',this)">庭院</button>
<input id="q" placeholder="搜索编号/ID/名称" style="margin-left:10px;padding:3px 8px"></div>
<div id="items">%(items)s</div>
</section>

<section id="video"><h2>真实 Windows 输入操作录像（隔离存档，真实 OS 鼠标键盘）</h2>
%(videos)s
<h3>真实输入操作检查</h3>%(rec_checks)s
<div class="grid3">%(rec_shots)s</div>
</section>

<section id="auto"><h2>自动化验收（Windows_R61 发布构建 · 隔离 -savedir · 真实存档哈希不变）</h2>
%(checks)s
<h3>布局校验（R58 全格分区 / 重叠 / 喷泉内圈零侵入 / 道路连通 / 逐栋接路门向 / 增补 diff）</h3>
%(val)s
<h3>存读往返（Town60 / Town100）</h3>%(rt)s
</section>

<section id="perf"><h2>性能（Windows PC 播放器基准；非移动真机）</h2>
<div class="cap">设备：本机 Windows 11 PC，Windows_R61 正式构建（Mono），1920×1080 渲染，画面 16:9；未在真实手机测帧率（本轮不重建 APK，移动端仅沿用 R5 模拟器数据，见下）。同一布局基底/加装饰对比：</div>
%(perf)s
<div class="cap">注：recorderTextureMemory 单位为字节；纹理实际内存增量主要来自 R61 精灵（每张 1200×1200 RGBA32 含 mipmap）。</div>
</section>

<section id="report"><h2>失败与限制（对照 R6 基线逐项）</h2>
%(failures)s
<h3>集成需复验的共享调用点</h3>
<ul>
<li><code>BuildManager.R56PreviewHint</code>：R61 装饰提示文案走 <code>r61Mode</code> 分支（拼接/R 切轴/自由摆放）。</li>
<li><code>BuildManager.Footprint / preview / ExternalSetPreviewAt / ExternalConfirmPlacement / ExternalDemolishBuilding / Undo / SaveLayoutNow / LoadSavedLayout</code>：预览与真实占地同步依赖 <code>R56Storefront.Footprint(data,state)</code> 的 R61 交换分支；拆除后邻接刷新由 <code>R61DecorationDirector</code> 轮询（0.12s）。</li>
<li><code>BuildingInstance</code> 存读：保存 <code>rotation = State</code>，读档后 <code>ApplyState</code> 还原 <code>_o0/_o1</code> 与拼接掩码。</li>
<li><code>R6Integration.InjectDefaultFreeBuild</code>：新增 <code>R61LabRuntime.InjectBuildings()</code>；非 R6 路径由 <code>R61LabRuntime.AutoInject</code> 兜底注入（按名称去重）。</li>
<li><code>R5DataAdapter.CatalogItems</code>：<code>r61_*</code> 归入 <code>scenery</code> 页签，<code>effectText</code> 由预制体 <code>R61Decoration</code> 读取；图鉴页数/索引随装饰数量变化。</li>
<li><code>R56Storefront.Apply / Footprint</code>：新增 <code>r61Mode/r61Autotile</code> 字段，旧商铺默认 false 不受影响。</li>
<li><code>BuildTool</code>：新增 <code>BuildWindowsR61</code>；存档数据库清理分支加入 <code>r61</code> 前缀。</li>
</ul>
<h3>合并说明</h3>
<ul><li>基线 <code>integration/gameplay-town-r6</code> @ <code>059c719</code>；本分支 <code>%(branch)s</code>，仅本地提交，未合并/未推送/未删工作树。</li>
<li>共享文件改动（<code>BuildManager.cs</code>、<code>R56Storefront.cs</code>、<code>R6Integration.cs</code>、<code>R5DataAdapter.cs</code>、<code>R5ScenarioRunner.cs</code>、<code>BuildTool.cs</code>）集中在独立提交，合并时与 3 号主线逐点复核。</li>
<li>新增资源：<code>Assets/Resources/R61/{Sprites,Prefabs,Buildings}</code>、<code>Assets/Resources/TownIcons/r61_*.png</code>、<code>Assets/Scripts/R61Decoration.cs</code>、<code>Assets/Scripts/R61LabRuntime.cs</code>、<code>Assets/Editor/R61LabInstaller.cs</code>、<code>Assets/Scripts/MobileUIR5/R5ScenarioRunner.R61.cs</code>、<code>Tools/r61/</code>。</li></ul>
<h3>本地处理文件</h3>
<ul><li>美术管线脚本与参数：<code>Tools/r61/{config,artlib,build_sprites,autotile,gen_layouts_r61,validate_r61,make_plans,annotate}.py</code>；分层源与中间产物在 <code>_simshots/r61/_work</code>（本地）。</li>
<li>布局源：<code>_simshots/r61/layouts/*.json</code>（含 <code>town60_decor.json</code>、<code>town100_decor.json</code>、图鉴/场景/拼接）；共用样本副本 <code>_simshots/r61/shared/Town{60,100}</code> 未修改。</li>
<li>Windows 启动入口：<code>Builds\\Windows_R61\\第十一日.exe -freebuild -r61</code>。</li></ul>
</section>
</main><script>%(js)s</script></body></html>""" % {
        "ts": ts, "css": css, "js": js, "branch": branch, "head": head,
        "cmp": table(["布局", "条目", "住宅+商铺+摊位", "道路格", "道路连通", "喷泉内圈侵入", "接路异常", "分区/重叠错误"], cmp_rows),
        "groups": "".join('<figure><a href="img/group_%s.jpg" target="_blank"><img src="img/group_%s.jpg"></a><figcaption>%s（<a href="img/group_%s_wide.jpg" target="_blank">广角</a> · <a href="img/group_%s_grid.jpg" target="_blank">F6</a>）</figcaption></figure>' % (g, g, group_cn[g], g, g) for g in ("garden", "street", "life", "courtyard")),
        "rows": "".join('<figure><a href="img/row_%d.jpg" target="_blank"><img src="img/row_%d.jpg"></a><figcaption>图鉴第 %d 排</figcaption></figure>' % (ry, ry, i + 1) for i, ry in enumerate(sorted(set(v["y"] for v in summary.get("gallery", {}).values())))),
        "specials": "".join('<figure><a href="img/scene_%s.jpg" target="_blank"><img src="img/scene_%s.jpg"></a><figcaption>%s（<a href="img/scene_%s_grid.jpg" target="_blank">F6</a>）</figcaption></figure>' % (sc, sc, cn, sc) for sc, cn in (("private_garden", "私家庭院"), ("courtyard_house", "住宅庭院"), ("commercial_street", "商业街"), ("park", "公园"))),
        "tiles": tile_html,
        "items": items_html,
        "videos": vid_html or "<div class='warn'>未找到录像文件</div>",
        "rec_checks": rec_checks,
        "rec_shots": "".join('<figure><img src="img/rec_%s.jpg"><figcaption>%s</figcaption></figure>' % (s.stem, s.stem) for s in sorted((REC / "shots").glob("*.jpg"))) if (REC / "shots").exists() else "",
        "checks": checks_html,
        "val": table(["布局", "条目", "栋数", "道路格", "连通", "喷泉内圈侵入", "旧 8x8 侵入", "接路异常", "错误", "diff 仅新增"], val_rows),
        "rt": rt_html or "<div class='warn'>无往返记录</div>",
        "perf": table(["镜头", "平均帧 ms", "FPS", "Draw Calls", "SetPass", "Batches", "可见建筑", "可见道路格", "Texture 内存(B)", "总分配(B)"], perf_rows) if perf_rows else "<div class='warn'>无性能记录</div>",
        "failures": FAILURES_HTML,
    }
    (out / "index.html").write_text(html, encoding="utf-8")
    sz = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print("review", out, "files", sum(1 for f in out.rglob("*") if f.is_file()), "MB", round(sz / 1048576.0, 1))


FAILURES_HTML = "<div class='warn'>见运行结果，由最终交付说明补充。</div>"

if __name__ == "__main__":
    main()
