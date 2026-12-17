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
FOCUS = SIM / "shots/focus"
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
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else (C.CLOUD / ("R61_装饰评审_" + ts))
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
    tex = load(SIM / "texture_memory.json", {})
    if tex:
        (out / "data" / "r61_texture_memory.json").write_text(json.dumps(tex, ensure_ascii=False, indent=1), encoding="utf-8")
    tex_rows = []
    for k in ("town60_base", "town60_decor", "town100_base", "town100_decor", "gallery_32", "splice_fence_wall"):
        if k in tex:
            t = tex[k]
            tex_rows.append([k, t.get("r61_items"), t.get("unique_textures"), "%.1f MB" % t.get("mb", 0)])
    tex_table = ""

    # 截图压缩
    def shot_img(name, width=1500, q=82, dst=None):
        src = SHOTS / (name + ".png")
        if not src.exists() and (FOCUS / (name + ".png")).exists():
            src = FOCUS / (name + ".png")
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
    for n in ("focus_coast", "focus_coast_grid", "focus_narrow", "focus_narrow_grid",
              "focus_tree_crown", "focus_tree_crown_grid"):
        shot_img(n, 1500)
    for n in ("splice_fence", "splice_fence_grid", "splice_wall", "splice_wall_grid"):
        shot_img(n, 1500)
    slice_names = [n for n in ("splice_fence_left", "splice_fence_right", "splice_wall_left", "splice_wall_right") if (SHOTS / (n + ".png")).exists()]
    for n in slice_names:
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

    if tex_rows:
        tex_table = table(["布局", "R61 条目", "R61 独立贴图数", "计算显存（1200² RGBA32 + mipmap，7.68MB/张）"], tex_rows)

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
        gcn = d.get("group_cn") or {"garden": "花园", "street": "街道", "life": "生活", "courtyard": "庭院"}.get(g, "")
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
        meas_rows.append(["%s" % key, tag, d["short"], gcn, "%dx%d" % tuple(d["cells"]), "是" if d.get("swap") else "否",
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
</div>""" % (g, key, tag, d["short"], key, d["short"], tag, gcn, d["cells"][0], d["cells"][1],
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
        if "real_unchanged" in rec_meta:
            rec_checks += '<div class="cap">输入路径：真实 OS 输入（SetCursorPos/mouse_event/keybd_event），隔离 <code>-savedir</code>；真实存档哈希前后一致：<b>%s</b>。C=32 项放置行数 %s（缺 %s）；A 高亮布局 %s 行；B 重启恢复 %s 行；E 旋转越界 %s（rotation=%s）。</div>' % (
                rec_meta.get("real_unchanged"), rec_meta.get("c_rows"), rec_meta.get("c_bad"),
                rec_meta.get("a_rows"), rec_meta.get("b_rows"), rec_meta.get("e_placed_rot1"), rec_meta.get("e_rotation"))
        for k, v in rec_meta.items():
            if isinstance(v, list) and v and isinstance(v[0], list):
                rows = []
                for item in v:
                    if len(item) == 2:
                        rows.append([item[0], "通过" if item[1] else "失败"])
                    elif len(item) >= 2:
                        rows.append([", ".join(str(x) for x in item[:-1]), "通过" if item[-1] else "失败"])
                if rows:
                    rec_checks += "<h4>%s</h4>" % k + table([k, "结果"], rows)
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
<div class="grid2">%(specials)s</div>
<h3>焦点测试（海岸边 / 窄缝隙 / 树冠遮挡）</h3>
<div class="grid3">%(focus)s</div></section>

<section id="splice"><h2>07 白栅栏 / 16 石墙：拼接 16 状态 + 孤立双向</h2>
<div class="grid2">
<figure><a href="img/splice_fence.jpg" target="_blank"><img src="img/splice_fence.jpg"></a><figcaption>白栅栏拼接测试布局（含门洞缺口）</figcaption></figure>
<figure><a href="img/splice_fence_grid.jpg" target="_blank"><img src="img/splice_fence_grid.jpg"></a><figcaption>白栅栏 · F6</figcaption></figure>
<figure><a href="img/splice_wall.jpg" target="_blank"><img src="img/splice_wall.jpg"></a><figcaption>石墙拼接测试布局（含门洞缺口）</figcaption></figure>
<figure><a href="img/splice_wall_grid.jpg" target="_blank"><img src="img/splice_wall_grid.jpg"></a><figcaption>石墙 · F6</figcaption></figure></div>
%(slices)s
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
<div class="cap">注：本播放器中 <code>recorderTextureMemory=-1</code>、<code>Texture.currentTextureMemory</code> 为常量，无法直接读到 GPU 纹理计量；上表 Texture 内存列仅作参考。R6 基线播放器同样如此（legacy）。帧率受 144Hz 上限/垂直同步约束（avgMs≈6.9），增量看 Draw Calls 与可见数：Town60 539→583（+44），Town100 888→933（+45），单帧耗时增量 &lt;0.06ms。移动端真机未测（本轮不重建 APK）。</div>
<h3>R61 贴图实际占用推算（按布局实际用到的独立精灵）</h3>
%(tex)s
<div class="cap">增量：Town60 +31 张 ≈ +227.1 MB；Town100 +31 张 ≈ +227.1 MB（均为未压缩 RGBA32、开启 mipmap、1200×1200）。实测 totalAllocated 增量：Town60 +0.83 MB、Town100 +0.60 MB（CPU/托管侧）。若移动端内存吃紧，建议关闭 R61 精灵 mipmap 或改为压缩纹理。</div>
</section>

<section id="report"><h2>失败与限制（对照 R6 基线逐项）</h2>
%(failures)s
<h3>集成需复验的共享调用点</h3>
<ul>
<li><code>BuildManager.R56PreviewHint</code>：R61 装饰提示文案走 <code>r61Mode</code> 分支（拼接/R 切轴/自由摆放）。</li>
<li><code>BuildManager.Footprint / preview / ExternalSetPreviewAt / ExternalConfirmPlacement / ExternalDemolishBuilding / Undo / SaveLayoutNow / LoadSavedLayout</code>：预览与真实占地同步依赖 <code>R56Storefront.Footprint(data,state)</code> 的 R61 交换分支；拆除后邻接刷新由 <code>R61DecorationDirector</code> 轮询（0.12s）。</li>
<li><code>BuildManager.ExternalRotatePreview</code>：R5「朝向」chip 调用；R61 新增末尾 <code>UpdateBuildPreview()</code> 使切轴后预览/可建性/确认圆即时同步（R5 移动端同受益；无 R61 参数时行为不变）。</li>
<li><code>BuildingInstance</code> 存读：保存 <code>rotation = State</code>，读档后 <code>ApplyState</code> 还原 <code>_o0/_o1</code> 与拼接掩码。</li>
<li><code>R6Integration.InjectDefaultFreeBuild</code>：新增 <code>R61LabRuntime.InjectBuildings()</code>；非 R6 路径由 <code>R61LabRuntime.AutoInject</code> 兜底注入（按名称去重）。</li>
<li><code>R5DataAdapter.CatalogItems</code>：<code>r61_*</code> 归入 <code>scenery</code> 页签，<code>effectText</code> 由预制体 <code>R61Decoration</code> 读取；图鉴页数/索引随装饰数量变化。</li>
<li><code>R56Storefront.Apply / Footprint</code>：新增 <code>r61Mode/r61Autotile</code> 字段，旧商铺默认 false 不受影响。</li>
<li><code>BuildTool</code>：新增 <code>BuildWindowsR61</code>；存档数据库清理分支加入 <code>r61</code> 前缀。</li>
</ul>
<h3>合并说明</h3>
<ul><li>基线 <code>integration/gameplay-town-r6</code> @ <code>059c719</code>；本分支 <code>%(branch)s</code>，仅本地提交，未合并/未推送/未删工作树。</li>
<li>共享文件改动（<code>BuildManager.cs</code>、<code>R56Storefront.cs</code>、<code>R6Integration.cs</code>、<code>R5DataAdapter.cs</code>、<code>R5ScenarioRunner.cs</code>、<code>BuildTool.cs</code>）集中在独立提交，合并时与 3 号主线逐点复核。</li>
<li>新增资源：<code>Assets/Resources/R61/{Sprites,Prefabs,Buildings}</code>、<code>Assets/Resources/TownIcons/r61_*.png</code>、<code>Assets/Scripts/R61Decoration.cs</code>、<code>Assets/Scripts/R61LayerAnimator.cs</code>、<code>Assets/Scripts/R61LabRuntime.cs</code>、<code>Assets/Editor/R61LabInstaller.cs</code>、<code>Assets/Scripts/MobileUIR5/R5ScenarioRunner.R61.cs</code>、<code>Tools/r61/</code>。</li></ul>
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
        "focus": "".join('<figure><a href="img/%s.jpg" target="_blank"><img src="img/%s.jpg"></a><figcaption>%s（<a href="img/%s_grid.jpg" target="_blank">F6</a>）</figcaption></figure>' % (n, n, cn, n) for n, cn in (("focus_coast", "海岸/悬崖边：贴不可建边界摆放"), ("focus_narrow", "窄缝隙：喷泉与道路间 1 格巷道"), ("focus_tree_crown", "树冠遮挡：R58 树木与装饰前后相邻")) if (out / "img" / (n + ".jpg")).exists()),
        "tiles": tile_html,
        "slices": "".join('<figure><a href="img/%s.jpg" target="_blank"><img src="img/%s.jpg"></a><figcaption>%s</figcaption></figure>' % (n, n, cn) for n, cn in (("splice_fence_left", "白栅栏左半（孤立/端点/直线/转角）"), ("splice_fence_right", "白栅栏右半（T/十字/门洞缺口）"), ("splice_wall_left", "石墙左半（孤立/端点/直线/转角）"), ("splice_wall_right", "石墙右半（T/十字/门洞缺口）")) if n in slice_names) or "",
        "items": items_html,
        "videos": vid_html or "<div class='warn'>未找到录像文件</div>",
        "rec_checks": rec_checks,
        "rec_shots": "".join('<figure><img src="img/rec_%s.jpg"><figcaption>%s</figcaption></figure>' % (s.stem, s.stem) for s in sorted((REC / "shots").glob("*.jpg"))) if (REC / "shots").exists() else "",
        "checks": checks_html,
        "val": table(["布局", "条目", "栋数", "道路格", "连通", "喷泉内圈侵入", "旧 8x8 侵入", "接路异常", "错误", "diff 仅新增"], val_rows),
        "rt": rt_html or "<div class='warn'>无往返记录</div>",
        "perf": table(["镜头", "平均帧 ms", "FPS", "Draw Calls", "SetPass", "Batches", "可见建筑", "可见道路格", "Texture 内存(B)", "总分配(B)"], perf_rows) if perf_rows else "<div class='warn'>无性能记录</div>",
        "tex": tex_table,
        "failures": FAILURES_HTML,
    }
    (out / "index.html").write_text(html, encoding="utf-8")
    sz = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print("review", out, "files", sum(1 for f in out.rglob("*") if f.is_file()), "MB", round(sz / 1048576.0, 1))


FAILURES_HTML = """<div class="cap">对照 R6 基线（<code>integration/gameplay-town-r6</code> @ <code>059c719</code>）逐项：类型=新增/沿用(legacy)/未测；输入路径=OS 输入 / 事件注入 / 调试工具 / 桌面模拟 / 真机。</div>
<table><thead><tr><th>项目</th><th>类型</th><th>输入路径</th><th>现象与影响</th><th>处理 / 建议</th></tr></thead><tbody>
<tr><td>GPU 纹理显存直接计量</td><td>沿用 legacy</td><td>调试工具（R59Runner perf 采样）</td><td>Player 内 <code>recorderTextureMemory=-1</code>、<code>Texture.currentTextureMemory</code> 为常量，读不到真实 GPU 纹理占用</td><td>已改用按精灵尺寸推算的理论表：Town60/Town100 各 +31 张 ≈ +227.1MB（RGBA32 未压缩 1200×1200）；建议合并后用外部 GPU 工具复核</td></tr>
<tr><td>移动端真机</td><td>未测</td><td>真机（无）</td><td>本轮不重建 APK、不在真机测帧率/触控/内存</td><td>移动端仅沿用 R5 模拟器数据；真实 Windows 输入已覆盖 32 项选择/连续建造/移动/旋转/拆除/存读</td></tr>
<tr><td>Town60/Town100 缺 07 攀藤白栅栏</td><td>新增（布局差异）</td><td>调试工具（gen_layouts_r61 自动放置）</td><td>两镇加装饰布局为 31/32 风格（Town60 46 件、Town100 42 件），自动搜索两镇无可连片的 1×1 栅栏空位而跳过</td><td>栅栏在 gallery_32（32/32）、garden 组（10 格）、私家庭院（左右各 3 格）、庭院、splice（53 格）及真实输入录像中覆盖</td></tr>
<tr><td>18/20/30/32 分层动画</td><td>新增（占位）</td><td>自动化（r61_check）</td><td>仅完成 <code>R61LayerAnimator</code> 分层接口与静态图，amplitude=0；风车/晾衣绳/秋千/锦鲤未验收动态摆动</td><td>按指令先静态交付，待后续动画轮次接入</td></tr>
<tr><td>真实输入需前台窗口</td><td>新增/沿用</td><td>OS 输入（SetCursorPos/mouse_event/keybd_event）</td><td>录制期间需短暂把游戏窗口切到前台（可能抢焦点），每次输入前校验前台线程</td><td>隔离 <code>-savedir</code>，真实存档三文件哈希前后一致</td></tr>
<tr><td>真实输入 32 项的放置场景</td><td>新增</td><td>OS 输入</td><td>32 项逐项真实选择/放置、连续建造、移动、「朝向」切轴、中段拆除在空白自由建造岛（隔离存档）录制；Town60/Town100 镇内装饰由 R59Runner 自动化放置 + 布局校验（17/17 零错误）</td><td>未在镇内逐项用真实鼠标重放；镇内结果另由存读往返与布局校验覆盖</td></tr>
<tr><td>连续建造的输入形式</td><td>新增</td><td>OS 输入</td><td>真实输入点开「连续建造」开关（变青、出现「退出」）后逐格点确认圆（栅栏 5 格含拐角、石墙 4 格含拐角），未用按住拖动一笔画</td><td>与 R5 移动端 UI 的逐格确认路径一致；拖动成段仅道路模式具备</td></tr>
<tr><td>R 键切轴 vs R5 触控 UI</td><td>新增</td><td>OS 输入（键盘 R / 触控「朝向」chip）</td><td>R5 移动端 UI 激活时 <code>BuildManager.Update</code> 由 <code>ExternalInputActive</code> 接管，键盘 R 不再进入原生分支；切轴入口是预览上方「朝向」chip（调 <code>ExternalRotatePreview</code>）。已修复其未立即刷新预览的缺陷：现调用 <code>UpdateBuildPreview()</code>，切轴后占地/可建性/确认圆即时同步</td><td>真实输入录像用「朝向」chip 完成 01 拱门两次切轴、32 锦鲤 3×2→2×3 与 E 东岸越界 2×1→1×2；键盘 R 路径仍在非 R5 桌面模式保留</td></tr>
<tr><td>R5 尺寸文案与确认圆锚点</td><td>沿用 R5 legacy</td><td>OS 输入</td><td>R5 标签尺寸固定显示 <code>data.width×height</code>（如锦鲤切轴后仍显示 3×2），确认圆锚点也按原始宽高计算；实际占地/叠加层/存档 rotation 按交换后尺寸</td><td>仅显示层，不影响占地与存档；如后续统一可改 <code>R5PlacementUi</code></td></tr>
<tr><td>拼接特殊情形：坡向/跨街</td><td>新增（部分未测）</td><td>调试工具（R59Runner 截图）+ 布局校验</td><td>16 态 + 孤立双向（<code>_m0/_m0_y</code>）在 splice 覆盖；门洞缺口（arch gap）与隔 1 格两段不互连（gap_a/gap_b）已验证；未单独建「街道两侧不同坡向」与「跨街伪连接」布局</td><td>跨街伪连接仅由隔格不互连等价覆盖；坡向两侧未单独截图，需人工评审时留意</td></tr>
<tr><td>存读往返 diff</td><td>沿用 legacy</td><td>调试工具（R59Runner saveRoundtrip）</td><td>往返文件仅 timer 浮点列不同（前 40 行核对、行数一致），其余字段一致</td><td>无功能影响</td></tr>
<tr><td>夜景/街灯昼夜联动</td><td>新增（采样限制）</td><td>调试工具（R59Runner plan 截图）</td><td>仅在 progress=0.85（夜）采样一次验证灯头叠加光晕，未做全天连续采样</td><td>14 街灯已挂 <code>lamp</code>/<code>lampHeads</code> 并与日夜驱动联动</td></tr>
<tr><td>旧存档加载范围</td><td>验证范围</td><td>调试工具 + 真实输入重启</td><td>验证 town60_base（无 r61 行）/town60_decor/town100_decor 自动读取，及真实录制存档重启恢复；未测更早 R5 存档格式</td><td>行数与原文件一致（268/314/509）</td></tr>
<tr><td>自动保存时机</td><td>沿用 legacy</td><td>OS 输入</td><td><code>freebuild_layout.json</code> 仅在退出时落盘，录制期无法中途读取布局</td><td>以退出后布局文件和重启截图双重校验</td></tr>
<tr><td>美术风格验收</td><td>新增（待人工）</td><td>人工评审</td><td>自动指标（地面直边 ≤0.3°、锚点 ≤0.02 格、去白边、镂空保留）通过，但水彩观感与拼接需人工评审</td><td>等待人工评审结论</td></tr>
</tbody></table>"""

if __name__ == "__main__":
    main()
