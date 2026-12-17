# -*- coding: utf-8 -*-
"""Assemble the Flashback_R6_<stamp> review folder on the cloud drive (index + copies)."""
import html
import json
import os
import re
import shutil
import subprocess
import sys
from datetime import datetime
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
V = ROOT / "_fbverify"
DOCS = ROOT / "docs" / "fbverify"
ART = ROOT / "Assets" / "Resources" / "FlashbackR6" / "Art"
CLOUD_ROOT = Path(r"G:\我的云端硬盘\11days-review")
FONT = "C:/Windows/Fonts/msyh.ttc"
FONT_B = "C:/Windows/Fonts/msyhbd.ttc"

SHOTS = [
    ("D04_01", "第四日① 海湾", 4), ("D04_02", "第四日② 偷写木牌", 4), ("D04_03", "第四日③ 藏到身后", 4),
    ("D06_01", "第六日① 空巷", 6), ("D06_02", "第六日② 窗前", 6), ("D06_03", "第六日③ 墨迹", 6), ("D06_04", "第六日④ 回头", 6),
    ("D08_01", "第八日① 月下", 8), ("D08_02", "第八日② 灰痕", 8), ("D08_03", "第八日③ 微火", 8),
    ("D08_04", "第八日④ 决心", 8), ("D08_05", "第八日⑤ 空椅", 8),
]
ASPECTS = ["1920x1080", "2340x1080", "2400x1080", "2560x1080", "1440x1080"]
ASPECT_LABEL = {"1920x1080": "16:9", "2340x1080": "19.5:9", "2400x1080": "20:9", "2560x1080": "21:9", "1440x1080": "4:3"}


def esc(s):
    return html.escape(str(s if s is not None else ""))


def font(sz, bold=False):
    try:
        return ImageFont.truetype(FONT_B if bold else FONT, sz)
    except Exception:
        return ImageFont.load_default()


def load_json(p):
    p = Path(p)
    if not p.exists():
        return None
    try:
        return json.loads(p.read_text(encoding="utf-8-sig"))
    except Exception:
        return None


def git(args):
    try:
        r = subprocess.run(["git"] + args, cwd=str(ROOT), stdout=subprocess.PIPE, stderr=subprocess.DEVNULL)
        return r.stdout.decode("utf-8", "replace").strip()
    except Exception:
        return ""


def md_to_html(text):
    out = []
    lines = text.splitlines()
    i = 0
    while i < len(lines):
        ln = lines[i]
        if ln.startswith("|") and i + 1 < len(lines) and re.match(r"^\|[\s\-:|]+\|$", lines[i + 1]):
            header = [c.strip() for c in ln.strip().strip("|").split("|")]
            i += 2
            rows = []
            while i < len(lines) and lines[i].startswith("|"):
                rows.append([c.strip() for c in lines[i].strip().strip("|").split("|")])
                i += 1
            out.append("<table><thead><tr>" + "".join("<th>%s</th>" % inline(c) for c in header) + "</tr></thead><tbody>")
            for r in rows:
                out.append("<tr>" + "".join("<td>%s</td>" % inline(c) for c in r) + "</tr>")
            out.append("</tbody></table>")
            continue
        if ln.startswith("### "):
            out.append("<h3>%s</h3>" % inline(ln[4:]))
        elif ln.startswith("## "):
            out.append("<h2>%s</h2>" % inline(ln[3:]))
        elif ln.startswith("# "):
            out.append("<h2>%s</h2>" % inline(ln[2:]))
        elif ln.startswith("- "):
            items = []
            while i < len(lines) and lines[i].startswith("- "):
                items.append("<li>%s</li>" % inline(lines[i][2:]))
                i += 1
            out.append("<ul>" + "".join(items) + "</ul>")
            continue
        elif re.match(r"^\d+\.\s", ln):
            items = []
            while i < len(lines) and re.match(r"^\d+\.\s", lines[i]):
                items.append("<li>%s</li>" % inline(re.sub(r"^\d+\.\s+", "", lines[i])))
                i += 1
            out.append("<ol>" + "".join(items) + "</ol>")
            continue
        elif ln.strip() == "":
            pass
        else:
            out.append("<p>%s</p>" % inline(ln))
        i += 1
    return "\n".join(out)


def inline(s):
    s = esc(s)
    s = re.sub(r"`([^`]+)`", r"<code>\1</code>", s)
    s = re.sub(r"\*\*([^*]+)\*\*", r"<strong>\1</strong>", s)
    s = s.replace("&lt;br&gt;", "<br>")
    return s


def make_comparison(stem, title, out_dir):
    art_p = ART / (stem + ".png")
    ing = V / "stills" / "stills" / (stem + "_1920x1080.jpg")
    if not (art_p.exists() and ing.exists()):
        return None
    W, H, BAR = 1920, 580, 44
    canvas = Image.new("RGB", (W, H), (24, 24, 26))
    d = ImageDraw.Draw(canvas)
    d.text((18, 8), title + "  " + stem + "  ——  左：原始水彩图 1846×852   右：游戏内 1920×1080（含字幕/跳过按钮/特效）",
           fill=(240, 236, 226), font=font(20))
    # left: art fit into 960x540
    art = Image.open(art_p).convert("RGB")
    box_w, box_h = 960, H - BAR
    art.thumbnail((box_w, box_h), Image.LANCZOS)
    ax = (box_w - art.width) // 2
    ay = BAR + (box_h - art.height) // 2
    canvas.paste(art, (ax, ay))
    # right: in-game still fit into 960x540
    im2 = Image.open(ing).convert("RGB")
    im2.thumbnail((960, H - BAR), Image.LANCZOS)
    x2 = 960 + (960 - im2.width) // 2
    y2 = BAR + (H - BAR - im2.height) // 2
    canvas.paste(im2, (x2, y2))
    d.line([(960, BAR), (960, H)], fill=(70, 70, 74), width=2)
    out_dir.mkdir(parents=True, exist_ok=True)
    outp = out_dir / (stem + "_原画与游戏内对照.jpg")
    canvas.save(outp, quality=90)
    return outp


def build_thumb_sheet(files, labels, out_path, cols=5, cell=(384, 216)):
    if not files:
        return
    rows = (len(files) + cols - 1) // cols
    bar = 26
    W = cols * cell[0]
    H = rows * (cell[1] + bar)
    canvas = Image.new("RGB", (W, H), (22, 22, 24))
    d = ImageDraw.Draw(canvas)
    for idx, p in enumerate(files):
        if not Path(p).exists():
            continue
        r, c = divmod(idx, cols)
        im = Image.open(p).convert("RGB")
        im.thumbnail(cell, Image.LANCZOS)
        x = c * cell[0] + (cell[0] - im.width) // 2
        y = r * (cell[1] + bar) + bar + (cell[1] - im.height) // 2
        canvas.paste(im, (x, y))
        d.text((c * cell[0] + 6, r * (cell[1] + bar) + 4), labels[idx], fill=(230, 226, 216), font=font(15))
    canvas.save(out_path, quality=86)


def main():
    stamp = datetime.now().strftime("%Y%m%d_%H%M")
    if len(sys.argv) > 1:
        stamp = sys.argv[1]
    dest = CLOUD_ROOT / ("Flashback_R6_" + stamp)
    dest.mkdir(parents=True, exist_ok=True)
    sha = git(["rev-parse", "HEAD"])
    log = git(["log", "--oneline", "059c719..HEAD"])
    branch = git(["branch", "--show-current"])

    dirs = {k: dest / k for k in ["01_三段视频", "02_原画与游戏内对照", "03_多分辨率与安全区", "04_特效同帧对照",
                                   "05_真实触发与日推进", "06_性能与资源", "07_测试报告", "08_文档"]}
    for d in dirs.values():
        d.mkdir(parents=True, exist_ok=True)

    # 01 videos
    vids = []
    vdir = V / "videos"
    if (vdir / "video_report.json").exists():
        vrep = json.loads((vdir / "video_report.json").read_text(encoding="utf-8"))
        for info in vrep:
            mp4 = Path(info["out"])
            if mp4.exists():
                shutil.copy2(mp4, dirs["01_三段视频"] / mp4.name)
            poster = {"video_d4": "poster_d4.jpg", "video_d6": "poster_d6.jpg", "video_d8": "poster_d8.jpg"}.get(Path(info["src"]).name)
            if poster and (vdir / poster).exists():
                shutil.copy2(vdir / poster, dirs["01_三段视频"] / poster)
            vids.append(info)
        shutil.copy2(vdir / "video_report.json", dirs["01_三段视频"] / "video_report.json")

    # 02 comparisons
    cmp_files = []
    cmp_labels = []
    for stem, title, day in SHOTS:
        p = make_comparison(stem, title, dirs["02_原画与游戏内对照"])
        if p:
            cmp_files.append(p)
            cmp_labels.append(title + " " + stem)
    sheet = dirs["02_原画与游戏内对照"] / "_12镜头总览.jpg"
    build_thumb_sheet(cmp_files, cmp_labels, sheet, cols=3, cell=(640, 194))

    # 03 stills
    stills_src = V / "stills" / "stills"
    stills_by_shot = {}
    if stills_src.exists():
        for f in sorted(stills_src.glob("*.jpg")):
            shutil.copy2(f, dirs["03_多分辨率与安全区"] / f.name)
            name = f.stem
            if name.startswith("safe_"):
                continue
            for asp in ASPECTS:
                if name.endswith("_" + asp):
                    stem = name[:-(len(asp) + 1)]
                    stills_by_shot.setdefault(stem, {})[asp] = f.name

    # 04 fx
    fx_src = V / "stills" / "fx"
    fx_files = sorted(fx_src.glob("*.jpg")) if fx_src.exists() else []
    for f in fx_files:
        shutil.copy2(f, dirs["04_特效同帧对照"] / f.name)

    # 05 daycycle
    dc_files = []
    dc_src = V / "daycycle" / "daycycle"
    if dc_src.exists():
        for f in sorted(dc_src.iterdir()):
            if f.suffix.lower() not in (".jpg", ".png"):
                continue
            shutil.copy2(f, dirs["05_真实触发与日推进"] / f.name)
            dc_files.append(f.name)

    # reports
    reports = {}
    report_names = ["smoke", "segments", "daycycle", "stills", "perf",
                    "exitreload_d4_a", "exitreload_d4_b", "exitreload_a", "exitreload_b",
                    "exitreload_d8_a", "exitreload_d8_b",
                    "video_d4", "video_d6", "video_d8"]
    for rn in report_names:
        rdir = V / rn
        if rn.startswith("video_"):
            res_name = "result_video.json"
        elif rn.startswith("exitreload_") and rn[-2] == "_":
            res_name = "result_exitreload_" + rn[-1] + ".json"
        else:
            res_name = "result_%s.json" % rn
        rj = load_json(rdir / res_name)
        if rj is None and rn.startswith("video_"):
            rj = load_json(rdir / "result_video.json")
        rsc = load_json(rdir / "real_save_check.json")
        entry = {"result": rj, "real_save": rsc}
        if rn.startswith("video_"):
            entry["video_meta"] = load_json(rdir / "video_meta.json")
        reports[rn] = entry
        if rj is not None:
            (dirs["07_测试报告"] / ("result_%s.json" % rn)).write_text(json.dumps(rj, ensure_ascii=False, indent=2), encoding="utf-8")
        if rsc is not None:
            (dirs["07_测试报告"] / ("real_save_%s.json" % rn)).write_text(json.dumps(rsc, ensure_ascii=False, indent=2), encoding="utf-8")

    perf = load_json(V / "perf" / "perf.json")
    if perf is not None:
        (dirs["06_性能与资源"] / "perf.json").write_text(json.dumps(perf, ensure_ascii=False, indent=2), encoding="utf-8")
    perf_res = reports.get("perf", {}).get("result")
    if perf_res is not None:
        (dirs["06_性能与资源"] / "result_perf.json").write_text(json.dumps(perf_res, ensure_ascii=False, indent=2), encoding="utf-8")

    # tests summaries
    test_summaries = {}
    for f in sorted(DOCS.glob("tests_summary_*.json")):
        d = load_json(f)
        if d is not None:
            test_summaries[f.stem.replace("tests_summary_", "")] = d
            shutil.copy2(f, dirs["07_测试报告"] / ("unity_" + f.name))

    # docs
    doc_names = {
        "line_mapping.md": "01_旧版到新版逐条对照.md",
        "audio_list.md": "02_音频清单与混音.md",
        "merge_guide.md": "03_合并说明.md",
        "debug_params.md": "04_调试参数与启动.md",
    }
    doc_html = {}
    for src, dst in doc_names.items():
        p = DOCS / src
        if p.exists():
            txt = p.read_text(encoding="utf-8")
            shutil.copy2(p, dirs["08_文档"] / dst)
            doc_html[src] = md_to_html(txt)

    for src in ["旧新台词对照.md", "测试报告.md"]:
        p = DOCS / src
        if p.exists():
            shutil.copy2(p, dirs["08_文档"] / src)
            doc_html[src] = md_to_html(p.read_text(encoding="utf-8"))

    # r5 regression (r5_full9 normal-speed full flow, r5_touch)
    r5_data = {}
    r5_root = ROOT / "_r6verify"
    r5_real = load_json(r5_root / "real_save_check_r5.json")
    if r5_real is not None:
        (dirs["07_测试报告"] / "real_save_r5.json").write_text(json.dumps(r5_real, ensure_ascii=False, indent=2), encoding="utf-8")
    for rn in ["r5_full9_fb", "r5_touch_fb"]:
        rdir = r5_root / rn
        if not rdir.exists():
            continue
        rj = None
        for cand in sorted(rdir.glob("result_*.json")):
            rj = load_json(cand)
            if rj is not None:
                shutil.copy2(cand, dirs["07_测试报告"] / cand.name)
        full = load_json(rdir / "full9_report.json")
        if full is not None:
            (dirs["07_测试报告"] / (rn + "_full9_report.json")).write_text(json.dumps(full, ensure_ascii=False, indent=2), encoding="utf-8")
        shots = []
        if rn == "r5_full9_fb":
            sub = dirs["05_真实触发与日推进"] / "r5_full9"
            sub.mkdir(exist_ok=True)
            order = ["full9_00_menu.png", "full9_01_prologue_hand.png", "full9_03_tutorial.png", "full9_04_town_day1.png",
                     "full9_flashback_day4.png", "full9_flashback_day6.png", "full9_flashback_day8.png",
                     "full9_day10_battle.png", "full9_ending_good.png", "full9_menu_after_ending.png",
                     "full9_continue_day9.png", "full9_10_ng_menu.png", "full9_ngplus_catalog_true.png"]
            for name in order:
                p = rdir / name
                if p.exists():
                    shutil.copy2(p, sub / name)
                    shots.append((name, "05_真实触发与日推进/r5_full9/" + name))
            for p in sorted(rdir.glob("full9_flashback_day*.png")):
                if p.name not in [x[0] for x in shots]:
                    shutil.copy2(p, sub / p.name)
                    shots.append((p.name, "05_真实触发与日推进/r5_full9/" + p.name))
        r5_data[rn] = {"result": rj, "full9": full, "shots": shots}

    # real save overall
    real_all_ok = True
    real_hashes = set()
    for rn, e in reports.items():
        sc = e.get("real_save")
        if sc:
            real_all_ok = real_all_ok and bool(sc.get("real_save_ok"))
            real_hashes.add(str(sc.get("real_save_after")))

    # ---------- HTML ----------
    h = []
    h.append("""<!doctype html><html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>第十一日 R6 闪回重制评审</title>
<style>
:root{--bg:#f6f2ea;--card:#fffdf8;--ink:#2b2a28;--muted:#6c655b;--accent:#3f6f8f;--line:#e4dccd;--ok:#2f7d4f;--bad:#b23a2f}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.65 "Microsoft YaHei","PingFang SC",sans-serif}
header{background:#1f2b33;color:#f4efe3;padding:22px 28px}
header h1{margin:0 0 6px;font-size:24px}header .meta{font-size:13px;color:#cfd8dd;word-break:break-all}
nav{position:sticky;top:0;background:#fffdf8ee;backdrop-filter:blur(6px);border-bottom:1px solid var(--line);padding:8px 28px;z-index:5;font-size:13px}
nav a{margin-right:14px;color:var(--accent);text-decoration:none}
main{max-width:1280px;margin:0 auto;padding:18px 28px 60px}
section{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:18px 22px;margin:18px 0}
h2{margin:2px 0 12px;font-size:20px;border-left:4px solid var(--accent);padding-left:10px}
h3{font-size:16px;margin:16px 0 8px}
table{border-collapse:collapse;width:100%;margin:8px 0;font-size:13px}
th,td{border:1px solid var(--line);padding:5px 8px;text-align:left;vertical-align:top}
th{background:#f0eadc}
code{background:#efe8da;padding:1px 5px;border-radius:4px;font-size:12px}
.ok{color:var(--ok);font-weight:bold}.bad{color:var(--bad);font-weight:bold}
.grid{display:grid;gap:12px}.g2{grid-template-columns:repeat(auto-fit,minmax(420px,1fr))}
.g3{grid-template-columns:repeat(auto-fit,minmax(300px,1fr))}
figure{margin:0}figure img{width:100%;border-radius:8px;border:1px solid var(--line);display:block}
figcaption{font-size:12px;color:var(--muted);margin-top:4px}
video{width:100%;border-radius:8px;background:#000}
.thumbs{display:flex;flex-wrap:wrap;gap:8px}
.thumbs a{display:block;width:180px;font-size:11px;color:var(--muted);text-decoration:none}
.thumbs img{width:180px;height:101px;object-fit:cover;border:1px solid var(--line);border-radius:5px;display:block}
.tag{display:inline-block;font-size:11px;padding:1px 7px;border-radius:9px;background:#e8eef2;color:#2d566e;margin-right:4px}
.warn{background:#fff4e5;border:1px solid #f0cfa3;padding:10px 14px;border-radius:8px}
</style></head><body>""")
    h.append('<header><h1>第十一日 R6 闪回重制评审（第四日 / 第六日 / 第八日）</h1>')
    h.append('<div class="meta">分支 <code>%s</code> · 提交 <code>%s</code> · 基线 <code>059c7199561463e9c36efdfbfa5e23c104dc7e33</code> · worktree <code>D:\\others\\TapTapGameJam\\11days_flashback_r6</code> · 生成 %s</div>'
             % (esc(branch), esc(sha), esc(datetime.now().strftime("%Y-%m-%d %H:%M"))))
    h.append('<div class="meta">本地面板启动：<code>Builds\\Windows_R6\\启动闪回展示.bat</code>（正式版，构建不随云盘上传） · 正常游玩：<code>Builds\\Windows_R6\\第十一日.exe</code> · 评审路径：本目录（相对链接）</div></header>')
    h.append('<nav><a href="#videos">三段视频</a><a href="#compare">原画对照</a><a href="#stills">多比例/安全区</a><a href="#fx">特效开关</a><a href="#trigger">真实触发</a><a href="#tests">测试报告</a><a href="#perf">性能</a><a href="#audio">音频</a><a href="#mapping">台词对照</a><a href="#merge">合并说明</a><a href="#params">调试参数</a><a href="#open">未完成/风险</a></nav><main>')

    # 1 videos
    h.append('<section id="videos"><h2>1. 三段成片（1080p / 30fps / 真实游戏混音 AAC 48kHz）</h2>')
    h.append('<p>录制方式：正式 Windows Player 内 <code>FlashbackR6Harness</code> 场景，<code>AudioListener</code> 的 <code>OnAudioFilterRead</code> 采集最终混音（含被压低的原游戏音乐/环境声），'
             '相机渲染到 1920×1080 RT 逐帧采集（实机约 22fps，按时间戳补帧到 30fps CFR），再与音轨对齐封装。<span class="tag">调试参数直达</span>（<code>-fbR6scenario video</code>，走同一 <code>FlashbackR6Runtime.TryShow → FlashbackR6Player</code> 路径）。</p><div class="g3">')
    poster_map = {"video_d4": "poster_d4.jpg", "video_d6": "poster_d6.jpg", "video_d8": "poster_d8.jpg"}
    for info in vids:
        mp4 = Path(info["out"]).name
        key = Path(info["src"]).name
        poster = poster_map.get(key, "")
        h.append('<figure><video controls preload="metadata" poster="01_三段视频/%s" src="01_三段视频/%s"></video><figcaption>%s · 片长 %.2fs · 帧 %d · 音轨偏置 %.2fs</figcaption></figure>'
                 % (esc(poster), esc(mp4), esc(mp4), info.get("mp4_duration", 0), info.get("frames_out", 0), info.get("audio_offset", 0)))
    h.append('</div></section>')

    # 2 compare
    h.append('<section id="compare"><h2>2. 逐镜头：原始水彩图 vs 游戏内画面（12 镜）</h2>')
    h.append('<p>左侧为素材包原图（1846×852，未改动），右侧为游戏内 1920×1080 截帧（含字幕纸、跳过按钮、色调/暗角/颗粒/粒子/微光）。'
             '12 镜构图保持水彩原构图与人物，无整图拉伸/平移；缩放仅 0–5% 缓动，微光与余烬定点于原画。</p>')
    if sheet.exists():
        h.append('<figure><img src="02_原画与游戏内对照/%s" alt="12镜头总览"></figure>' % esc(sheet.name))
    h.append('<div class="g2">')
    for stem, title, day in SHOTS:
        p = dirs["02_原画与游戏内对照"] / (stem + "_原画与游戏内对照.jpg")
        if p.exists():
            h.append('<figure><a href="02_原画与游戏内对照/%s"><img src="02_原画与游戏内对照/%s" alt="%s"></a><figcaption>%s</figcaption></figure>'
                     % (esc(p.name), esc(p.name), esc(title), esc(title)))
    h.append('</div></section>')

    # 3 stills
    h.append('<section id="stills"><h2>3. 多比例逐镜头检查（16:9 / 19.5:9 / 20:9 / 21:9 / 4:3）与安全区</h2>')
    h.append('<p>由同一帧通过相机 RT 直接输出各比例，未裁切截图。字幕纸始终位于安全区内并避让人物脸部/手部/木牌（<code>FlashbackR6Data.ProtectedRects</code>，EditMode 测试 <code>Layout_DialogueSubtitle_AvoidsProtectedAreas</code> 覆盖 5 种比例）。</p>')
    h.append('<table><tr><th>镜头</th><th>说明</th>' + "".join("<th>%s %s</th>" % (a, ASPECT_LABEL[a]) for a in ASPECTS) + '<th>安全区(3% 侧边/2-4% 上下)</th></tr>')
    for stem, title, day in SHOTS:
        h.append('<tr><td><b>%s</b></td><td>%s</td>' % (esc(stem), esc(title)))
        for a in ASPECTS:
            fn = "%s_%s.jpg" % (stem, a)
            if (dirs["03_多分辨率与安全区"] / fn).exists():
                h.append('<td><a href="03_多分辨率与安全区/%s"><img src="03_多分辨率与安全区/%s" style="width:150px;border-radius:4px;border:1px solid #e4dccd"></a></td>' % (fn, fn))
            else:
                h.append('<td>—</td>')
        sf = "safe_%s_2340x1080.jpg" % stem
        if (dirs["03_多分辨率与安全区"] / sf).exists():
            h.append('<td><a href="03_多分辨率与安全区/%s"><img src="03_多分辨率与安全区/%s" style="width:150px;border-radius:4px;border:1px solid #e4dccd"></a></td>' % (sf, sf))
        else:
            h.append('<td>—</td>')
        h.append('</tr>')
    h.append('</table>')
    h.append('<p>安全区模拟：<code>R5SafeArea.TestOverride = (l 3%, b 2%, w 94%, h 94%)</code>，2340×1080；三张带字幕镜头单独输出。</p></section>')

    # 4 fx
    h.append('<section id="fx"><h2>4. 特效开关同帧对照</h2>')
    h.append('<p>同一演出时刻暂停后逐项关闭：<code>DebugSetFx</code> 仅改 <code>fxZoom / fxLight / fxParticles / fxDissolve</code>，画面其余状态完全一致（暂停瞬间同一 elapsed）。'
             '镜头缩放、色调+暗角+颗粒+微光、粒子、交叉溶解均可独立关闭；设置面板另有「闪回减少动态」。</p><div class="g3">')
    fx_desc = {
        "D04_03": "第四日③ 藏到身后（台词第二句）", "D06_04": "第六日④ 回头（台词第二句）",
        "D08_03": "第八日③ 微火（微光 + 余烬粒子）", "D08_04": "第八日④ 决心（台词第一句）",
    }
    for tag in ["D04_03", "D06_04", "D08_03", "D08_04"]:
        h.append('<h3>%s — %s</h3><div class="thumbs">' % (esc(tag), esc(fx_desc.get(tag, ""))))
        for suffix, label in [("on", "全开"), ("zoom_off", "关缩放"), ("light_off", "关光效/暗角/颗粒/微光"), ("particles_off", "关粒子"), ("all_off", "全部关闭")]:
            fn = "%s_%s.jpg" % (tag, suffix)
            if (dirs["04_特效同帧对照"] / fn).exists():
                h.append('<a href="04_特效同帧对照/%s"><img src="04_特效同帧对照/%s">%s</a>' % (fn, fn, esc(label)))
        h.append('</div>')
    h.append('<h3>第八日②→③ 交叉溶解（0.35s）</h3><div class="g2">')
    for fn, label in [("D08_dissolve_on.jpg", "溶解开启（局部 0.16s 暂停）"), ("D08_dissolve_off.jpg", "溶解关闭（直接切镜）")]:
        if (dirs["04_特效同帧对照"] / fn).exists():
            h.append('<figure><a href="04_特效同帧对照/%s"><img src="04_特效同帧对照/%s"></a><figcaption>%s</figcaption></figure>' % (fn, fn, esc(label)))
    h.append('</div></section>')

    # 5 trigger
    h.append('<section id="trigger"><h2>5. 真实换日触发（SampleScene，<code>GameManager.SkipCurrentDay → DayTransitionCoroutine</code>）</h2>')
    h.append('<p><span class="tag">桌面模拟</span>在 SampleScene 中由 <code>daycycle</code> 场景调用 <code>GameManager.SkipCurrentDay()</code> 触发真实换日协程：镜头移动 1.5s + 黑幕 1.0s → 新闪回 → '
             '结算日推进 + 存盘。逐日核对：进行中 <code>CurrentState=Transitioning</code>、<code>Time.timeScale=0</code>、<code>AudioManager.FlashbackDuckFactor</code> 压低、<code>day</code> 未提前 +1、世界隐藏、重复触发被忽略；'
             '结束后 <code>day+1</code>、资金/货物不变、时间倍率与音量复原、存档写入新日期；并核对叠加相机 <code>enabled</code> 及 <code>ScreenCapture</code> 实屏抓帧（非 RT）。</p><div class="g3">')
    for fn in dc_files:
        h.append('<figure><a href="05_真实触发与日推进/%s"><img src="05_真实触发与日推进/%s"></a><figcaption>%s</figcaption></figure>' % (esc(fn), esc(fn), esc(fn)))
    h.append('</div>')
    dc = reports.get("daycycle", {}).get("result")
    if dc:
        h.append('<p>daycycle：通过 %d / 失败 %d，用时 %.1fs</p>' % (dc.get("pass", 0), dc.get("fail", 0), dc.get("elapsed", 0)))
    h.append('</section>')

    # 6 tests
    h.append('<section id="tests"><h2>6. 测试报告（Player 场景 + Unity 测试）</h2>')
    h.append('<h3>6.1 Player 场景结果（<code>-fbR6scenario</code>，正式 Windows 构建，隔离存档）</h3>')
    h.append('<table><tr><th>场景</th><th>结果</th><th>通过/失败</th><th>用时</th><th>真实存档 SHA 前后一致</th><th>失败项</th></tr>')
    for rn in report_names:
        e = reports.get(rn, {})
        rj = e.get("result")
        sc = e.get("real_save")
        if rj is None:
            h.append('<tr><td>%s</td><td class="bad">缺失</td><td>—</td><td>—</td><td>—</td><td>未运行</td></tr>' % esc(rn))
            continue
        fails = [c for c in rj.get("checks", []) if not c.get("ok")]
        cls = "ok" if rj.get("fail", 0) == 0 else "bad"
        save_ok = sc.get("real_save_ok") if sc else None
        h.append('<tr><td>%s</td><td class="%s">%s</td><td>%d / %d</td><td>%.1fs</td><td>%s</td><td>%s</td></tr>'
                 % (esc(rn), cls, "全部通过" if rj.get("fail", 0) == 0 else "有失败", rj.get("pass", 0), rj.get("fail", 0),
                    rj.get("elapsed", 0), "是" if save_ok else ("否" if save_ok is False else "—"),
                    esc("; ".join((f.get("name", "") + " " + f.get("detail", "")) for f in fails))))
    h.append('</table><p>真实存档路径 <code>%s</code>，全部运行前后 SHA-256 一致：%s（%s）。所有 Player 运行均带 <code>-savedir _fbverify/save_*</code> 隔离。</p>'
             % ("C:\\Users\\26494\\AppData\\LocalLow\\玉振翼工作室\\第十一日\\savegame.json", "是" if real_all_ok else "否", esc(",".join(sorted(real_hashes)))))

    h.append('<h3>6.1b R5 既有回归（最终 release 构建，正常倍率）</h3>')
    if r5_data:
        h.append('<table><tr><th>场景</th><th>结果</th><th>通过/失败</th><th>用时</th><th>失败项</th></tr>')
        for rn, label in [("r5_full9_fb", "r5_full9（菜单→序章→教程→九天经营含三段闪回→第十日战斗→结局→二周目）"), ("r5_touch_fb", "r5_touch（移动 UI / 触控 / 浮窗）")]:
            e = r5_data.get(rn)
            if not e:
                h.append('<tr><td>%s</td><td class="bad">缺失</td><td>—</td><td>—</td><td>未运行</td></tr>' % esc(label))
                continue
            rj = e.get("result") or {}
            fails = [c for c in rj.get("checks", []) if isinstance(c, str) and c.startswith("FAIL")]
            cls = "ok" if rj.get("fail", 0) == 0 else "bad"
            h.append('<tr><td>%s</td><td class="%s">%s</td><td>%s / %s</td><td>%.1fs</td><td>%s</td></tr>'
                     % (esc(label), cls, "全部通过" if rj.get("fail", 0) == 0 else "有失败", esc(str(rj.get("pass", ""))), esc(str(rj.get("fail", ""))),
                        float(rj.get("elapsed_seconds", 0) or 0), esc("; ".join(fails[:10]))))
        h.append('</table>')
        full = (r5_data.get("r5_full9_fb") or {}).get("full9")
        if full:
            h.append('<p>r5_full9 窗口 %s，用时 %.1fs；闪回日 seen=%s / configured=%s；操作步骤完成 %s / 失败 %s；结局：%s（%s）。</p>'
                     % (esc(str(full.get("window", ""))), float(full.get("elapsed_s", 0) or 0),
                        esc(str(full.get("flashback_days_seen"))), esc(str(full.get("flashback_days_configured"))),
                        esc(str(full.get("steps_done"))), esc(str(full.get("steps_failed"))),
                        esc(str((full.get("ending") or {}).get("title", ""))), esc(str((full.get("ending") or {}).get("kind", "")))))
            trans = full.get("transitions") or []
            fb_lines = [t for t in trans if isinstance(t, str) and "flashback=" in t]
            if fb_lines:
                h.append('<p>闪回触发时间线（r5_full9，真实换日协程）：</p><pre><code>%s</code></pre>' % esc(chr(10).join(fb_lines)))
            shots = (r5_data.get("r5_full9_fb") or {}).get("shots") or []
            if shots:
                h.append('<div class="thumbs">')
                for name, rel in shots:
                    h.append('<a href="%s"><img src="%s" alt="%s">%s</a>' % (esc(rel), esc(rel), esc(name), esc(name)))
                h.append('</div>')
        h.append('<p>两个回归均在最终 release 构建上运行，存档经 <code>-savedir _r6verify/save_*</code> 隔离；真实存档 SHA-256 前后一致见 07_测试报告。<code>r5_full9</code> 的输入为游戏内 UI 点击与既有触控注入，不是 OS 级鼠标。</p>')
    else:
        h.append('<p class="bad">未找到 R5 回归结果。</p>')

    h.append('<h3>6.2 Unity EditMode / PlayMode 测试</h3>')
    if test_summaries:
        h.append('<table><tr><th>批次</th><th>平台</th><th>总数</th><th>通过</th><th>失败</th><th>跳过</th><th>结果</th><th>失败用例</th></tr>')
        for name, d in test_summaries.items():
            for t in d:
                fails = t.get("failed_names", [])
                h.append('<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>'
                         % (esc(t.get("case", name)), esc(t.get("platform", "")), esc(t.get("total", "")), esc(t.get("passed", "")),
                            esc(t.get("failed", "")), esc(t.get("skipped", "")), esc(t.get("result", "")),
                            esc("; ".join(fails))))
        h.append('</table>')
    else:
        h.append('<p class="bad">未找到 Unity 测试汇总。</p>')
    h.append('<p>R6 既有基线：EditMode 460 总 / 459 过 / 1 失败（<code>BuildSpecTests.EveryBuildingWithPrefab_FollowsTheBuildSpec</code>）；PlayMode 367 总 / 356 过 / 11 失败（列表见 <code>docs/r6/tests_baseline_compare.md</code>）。本次只新增 <code>FlashbackR6EditTests</code> / <code>FlashbackR6PlayTests</code>，其余失败应与基线一致（见 08_文档/测试报告.md）。</p>')

    h.append('<h3>6.3 证据类型</h3><table><tr><th>类型</th><th>本次覆盖</th></tr>'
             '<tr><td>OS 真实键鼠/触摸输入</td><td>未执行：遵循“测试不抢焦点/不切前台”，本轮未向窗口发送真实 OS 鼠标输入；正常游玩路径由真实换日协程 + 指针事件注入验证。</td></tr>'
             '<tr><td>事件注入</td><td><code>DebugPointerDown/Move/Up</code>（轻触暂停、连点、长按跳过/松手/滑出取消）、<code>DebugBackground</code>（后台暂停→回前台需轻触）、缺图/缺音频注入；R5 <code>r5_full9</code> / <code>r5_touch</code> 使用既有 UI 点击与触控注入驱动真实 UI。</td></tr>'
             '<tr><td>调试参数直达</td><td><code>-fbR6Day/-fbR6Shot/-fbR6Loop/-fbR6FxOff/-fbR6SimMissing*</code>；<code>stills/video/perf/segments</code> 场景（同一 TryShow 运行时路径，不经过 GameManager 换日协程）。</td></tr>'
             '<tr><td>桌面模拟</td><td><code>daycycle</code>：SampleScene 内 <code>SkipCurrentDay()</code> 走真实 <code>DayTransitionCoroutine</code>（3 次闪回 + 日推进 + 存盘）。<code>exitreload</code>：真实进程退出后以同一存档目录重启。</td></tr>'
             '<tr><td>真机（Android/触屏）</td><td>未执行：本轮不构建 APK，无真机。</td></tr></table></section>')

    # 7 perf
    h.append('<section id="perf"><h2>7. 性能与资源（冷/热加载、帧时间、长帧、内存、GC、退出/循环释放）</h2>')
    if perf and perf.get("runs"):
        h.append('<table><tr><th>段/模式</th><th>启动同步 ms</th><th>首镜加载 ms</th><th>sync/prefetch</th><th>帧数</th><th>均 ms</th><th>P95 ms</th><th>P99 ms</th><th>最大 ms</th><th>>33ms</th><th>>50ms</th><th>GC0/1/2</th><th>托管分配 B/帧(均/P95)</th><th>托管内存 MB 前/峰/后/卸载后</th><th>保留内存 MB 前/峰/后</th><th>最大常驻贴图</th><th>退出后贴图/卸载后残留</th></tr>')
        for r in perf["runs"]:
            h.append('<tr><td>D%d %s</td><td>%.1f</td><td>%.1f</td><td>%d/%d</td><td>%d</td><td>%.2f</td><td>%.2f</td><td>%.2f</td><td>%.2f</td><td>%d</td><td>%d</td><td>%d/%d/%d</td><td>%.0f / %.0f</td><td>%.1f / %.1f / %.1f / %.1f</td><td>%.1f / %.1f / %.1f</td><td>%d</td><td>%d / %d</td></tr>'
                     % (r["day"], r["kind"], r["startMs"], r["lastLoadMs"], r["syncLoads"], r["prefetchHits"], r["frames"],
                        r["avgMs"], r["p95Ms"], r["p99Ms"], r["maxMs"], r["long33"], r["long50"],
                        r["gc0Delta"], r["gc1Delta"], r["gc2Delta"], r["allocAvg"], r["allocP95"],
                        r["memBefore"] / 1048576.0, r["memPeak"] / 1048576.0, r["memAfterShow"] / 1048576.0, r["memAfterUnload"] / 1048576.0,
                        r["wsBefore"] / 1048576.0, r["wsPeak"] / 1048576.0, r["wsAfterShow"] / 1048576.0,
                        r["maxLiveTex"], r["liveTexAfter"], r["artAfterUnload"]))
        h.append('</table>')
        h.append('<p>说明：启动同步 ms 为 <code>DebugStartShowcase</code> 调用返回耗时（含首镜 <code>Resources.Load</code> 与视图构建）；cold 先执行 <code>Resources.UnloadUnusedAssets</code>，warm 紧接 cold 结束后再次播放；'
                 '<code>loop</code> 为第四日开启循环跑完整一圈再 1.2s 后跳过；托管内存为 <code>Profiler.GetTotalAllocatedMemoryLong</code>，保留内存为 <code>Profiler.GetTotalReservedMemoryLong</code>（Mono 下进程工作集 API 返回 0）；'
                 '“最大常驻贴图”为演出期间 <code>LiveTextureCount</code> 峰值（当前镜+预取下一镜，溶解时含上一镜），退出后为 0 且 <code>Resources.FindObjectsOfTypeAll</code> 不含 D0x_ 贴图。</p>')
    else:
        h.append('<p class="bad">未找到 perf.json。</p>')
    h.append('</section>')

    # 8 audio
    h.append('<section id="audio"><h2>8. 音频清单</h2>')
    h.append('<p>复用工程 <code>amb_sea</code> / <code>amb_wind</code>；新增 11 条程序化合成音效（<code>Tools/FlashbackR6/gen_audio.py</code>，项目自有，无第三方采样）。清单与混音见下表及 <a href="08_文档/02_音频清单与混音.md">音频清单.md</a>。</p>')
    audit = []
    for day, day_title in [(4, "第四日 童年的约定（15s）"), (6, "第六日 隐瞒与不安（22s）"), (8, "第八日 月光下的决定（28s）")]:
        audit.append("<h3>%s</h3>" % day_title)
        audit.append("<table><tr><th>镜头</th><th>起始</th><th>时长</th><th>标题</th><th>提示点</th><th>时间线音效</th><th>实际音源</th></tr>")
        tl = load_json(ROOT / "Assets" / "Resources" / "FlashbackR6" / "timeline.json")
        cues = {"D04_01": "amb_grass_wind", "D04_02": "foley_pen_wood", "D04_03": "foley_cloth",
                "D06_01": "foley_window_knock", "D06_02": "foley_pen_scratch(独占,③停)", "D06_03": "foley_pen_stop",
                "D06_04": "foley_door_hinge", "D08_01": "foley_curtain", "D08_02": "foley_dry_leaves",
                "D08_03": "foley_fire_soft", "D08_04": "风 3.4s 渐弱→0.05", "D08_05": "海浪 1.4s→0.72→0.55"}
        if tl:
            for s in tl["shots"]:
                if s["day"] != day:
                    continue
                stem = Path(s["file"]).stem
                audit.append("<tr><td>%s</td><td>%.1fs</td><td>%.1fs</td><td>%s</td><td>%.2fs</td><td>%s</td><td><code>%s</code></td></tr>"
                             % (stem, s["start"], s["seconds"], esc(s["title"]), s["soundAt"], esc(s["sound"]), esc(cues.get(stem, ""))))
        audit.append("</table>")
    h.append("".join(audit))
    if "audio_list.md" in doc_html:
        h.append('<details><summary>展开完整音频清单与混音说明</summary>%s</details>' % doc_html["audio_list.md"])
    h.append('</section>')

    # 9 line mapping
    h.append('<section id="mapping"><h2>9. 旧版 → 新版逐条对照（台词 / 画面 / 声音）</h2>')
    if "line_mapping.md" in doc_html:
        h.append(doc_html["line_mapping.md"])
    h.append('</section>')

    # 10 merge
    h.append('<section id="merge"><h2>10. 合并说明</h2>')
    h.append('<p>提交记录：</p><pre><code>%s</code></pre>' % esc(log))
    if "merge_guide.md" in doc_html:
        h.append(doc_html["merge_guide.md"])
    h.append('</section>')

    # 11 params
    h.append('<section id="params"><h2>11. 调试参数与启动</h2>')
    if "debug_params.md" in doc_html:
        h.append(doc_html["debug_params.md"])
    h.append('</section>')

    # 12 open items
    h.append('<section id="open"><h2>12. 未完成项与风险</h2>')
    open_doc = DOCS / "open_items.md"
    if open_doc.exists():
        h.append(md_to_html(open_doc.read_text(encoding="utf-8")))
        shutil.copy2(open_doc, dirs["08_文档"] / "未完成项与风险.md")
    else:
        h.append('<p>见交付报告。</p>')
    h.append('</section></main></body></html>')
    (dest / "中文索引.html").write_text("\n".join(h), encoding="utf-8")
    print("review ->", dest)
    return dest


if __name__ == "__main__":
    main()
