# -*- coding: utf-8 -*-
"""Assemble the R6 cloud review folder (R6_正式整合_<stamp>) from local verification outputs."""
import argparse
import html
import json
import os
import re
import shutil
from pathlib import Path
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
V = ROOT / "_r6verify"
DOCS = ROOT / "docs" / "r6"

FOLDERS = [
    "00_整合概览", "01_同场景对比_R5_R59_R6", "02_正式界面_主菜单_序章_教程", "03_岛屿与道路教程",
    "04_移动端HUD_图鉴_分辨率", "05_住宅与商业展示", "06_放置_移动_拆除_连续建造", "07_经济与日期推进",
    "08_存档_重启_读档", "09_三个结局", "10_性能对比", "11_Android构建与验证", "12_自动回归与测试",
    "13_已知问题与风险", "14_操作录像",
]


def esc(s):
    return html.escape(str(s if s is not None else ""))


def cp(src, dst_dir, name=None):
    src = Path(src)
    if not src.exists():
        print("skip missing", src)
        return None
    dst_dir = Path(dst_dir)
    dst_dir.mkdir(parents=True, exist_ok=True)
    dst = dst_dir / (name or src.name)
    if src.resolve() != dst.resolve():
        shutil.copy2(src, dst)
    return dst


def cp_glob(src_dir, dst_dir, pattern):
    src_dir = Path(src_dir)
    if not src_dir.is_dir():
        return
    for f in sorted(src_dir.iterdir()):
        if f.is_file() and re.search(pattern, f.name):
            cp(f, dst_dir)


def jpg(src, dst_dir, name=None, maxw=1280, quality=84):
    src = Path(src)
    if not src.exists():
        print("skip missing", src)
        return None
    dst_dir = Path(dst_dir)
    dst_dir.mkdir(parents=True, exist_ok=True)
    dst = dst_dir / ((name or src.stem) + ".jpg")
    im = Image.open(src).convert("RGB")
    if im.width > maxw:
        im = im.resize((maxw, int(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(dst, quality=quality)
    return dst


def load_json(p):
    try:
        return json.load(open(p, encoding="utf-8-sig"))
    except Exception:
        return None


def result_table():
    rows = []
    seen = set()
    for p in sorted(V.glob("*/result_*.json")):
        d = load_json(p)
        if not d:
            continue
        key = (p.parent.name, d.get("scenario"))
        if key in seen:
            continue
        seen.add(key)
        rows.append((p.parent.name, d.get("scenario", ""), d.get("pass", ""), d.get("fail", ""), round(float(d.get("elapsed_seconds", 0) or 0), 1)))
    tr = "".join(f"<tr><td>{esc(a)}</td><td><code>{esc(b)}</code></td><td>{esc(c)}</td><td>{esc(e)}</td><td>{esc(f)}</td></tr>" for a, b, c, e, f in rows)
    return f"<table><thead><tr><th>目录</th><th>场景</th><th>通过</th><th>失败</th><th>耗时 s</th></tr></thead><tbody>{tr}</tbody></table>"


def img_card(path, caption, link=None):
    return f'<figure><a href="{esc(link or path)}"><img src="{esc(path)}" alt="{esc(caption)}" loading="lazy"></a><figcaption>{esc(caption)}</figcaption></figure>'


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stamp", required=True)
    ap.add_argument("--head", default="")
    ap.add_argument("--drive", default=r"G:\我的云端硬盘\11days-review")
    a = ap.parse_args()
    out = Path(a.drive) / ("R6_正式整合_" + a.stamp)
    if out.exists():
        raise SystemExit("target exists, refusing to overwrite: " + str(out))
    out.mkdir(parents=True)
    for f in FOLDERS:
        (out / f).mkdir(exist_ok=True)
    F = {f.split("_")[0]: f for f in FOLDERS}

    # 01 comparisons
    for f in (V / "compare_r6").glob("*.jpg"):
        cp(f, out / F["01"])

    # 02 entry/prologue/tutorial
    for n in ("full9_00_menu.png", "full9_01_prologue_hand.png", "full9_02_prologue_cloud.png", "full9_03_tutorial.png", "entry_town_day1.png"):
        jpg(V / "r5_entry_r6" / n, out / F["02"], n.replace(".png", ""))
    for n in ("touch_kira_panel.png", "touch_kira_warning.png"):
        cp(V / "r5_touch_r6" / n, out / F["02"])

    # 03 island/road tutorial
    for n in ("full9_03_tutorial.png", "entry_town_day1.png"):
        jpg(V / "r5_entry_r6" / n, out / F["03"])
    for n in ("touch_placement.png", "touch_road_drag.png", "touch_invalid.png", "touch_kira_warning.png"):
        cp(V / "r5_touch_r6" / n, out / F["03"])

    # 04 HUD/catalog/resolutions
    for f in sorted((V / "r5_res_r6").glob("res_*.png")) + sorted((V / "r5_res_r6").glob("safe_*.png")):
        jpg(f, out / F["04"], maxw=1600)
    lay = out / F["04"] / "布局JSON"
    for f in (V / "r5_res_r6").glob("layout_*.json"):
        cp(f, lay)
    for n in ("r6_catalog_day9_res.png", "r6_catalog_day9_com.png"):
        jpg(V / "r6_sweep_r60" / n, out / F["04"])
    for n in ("touch_catalog.png", "touch_detail.png", "touch_popover.png", "touch_card_info.png", "touch_farm_detail.png"):
        cp(V / "r5_touch_r6" / n, out / F["04"])
    for cat_dir in ("r6_catalog", "r6_catalog_r6"):
        if (V / cat_dir).is_dir():
            for f in sorted((V / cat_dir).glob("*.png")):
                jpg(f, out / F["04"] / "日1图鉴截图", cat_dir + "_" + f.stem)

    # 05 building showcase
    for sweep, sub in (("r6_sweep_r59", "R59住宅"), ("r6_sweep_r60", "R60商铺与摊位")):
        d = out / F["05"] / sub
        for f in sorted((V / sweep).glob("sweep_*_placed.png")):
            jpg(f, d, f.stem, maxw=960, quality=82)
        for f in sorted((V / sweep).glob("sweep_*_o0_preview.png")):
            jpg(f, d / "放置预览", f.stem, maxw=960, quality=82)
    jpg(V / "r6_fb_64" / "r6_freebuild_loaded.png", out / F["05"], "自由建造_64外观同屏", maxw=1600)
    if (V / "r6_fb_64").is_dir():
        cp(V / "r6_fb_64" / "r6_freebuild_check_report.json", out / F["05"])
        cp(V / "r6_fb_64" / "result_r6_freebuild_check.json", out / F["05"])

    # 06 placement/move/demolish/continuous
    for n in ("touch_placement.png", "touch_invalid.png", "touch_move.png", "touch_demolish_modal.png", "touch_road_drag.png", "touch_catalog.png"):
        cp(V / "r5_touch_r6" / n, out / F["06"])
    for sweep in ("r6_sweep_r59", "r6_sweep_r60"):
        cp(V / sweep / "r6_sweep_report.json", out / F["06"], sweep + "_report.json")
        cp(V / sweep / "result_r6_skin_sweep.json", out / F["06"])

    # 07 economy/day
    for n in ("daycycle_before.png", "daycycle_after.png", "daycycle_intro.png"):
        jpg(V / "vid_daycycle" / n, out / F["07"])
    cp(V / "vid_daycycle" / "r6_daycycle_report.json", out / F["07"])
    cp(V / "vid_daycycle" / "result_r6_daycycle.json", out / F["07"])
    if (V / "r5_full9_r6").is_dir():
        for f in sorted((V / "r5_full9_r6").glob("full9_*.png")):
            jpg(f, out / F["07"], f.stem, maxw=1280)
        for n in ("full9_report.json", "result_r5_full9.json"):
            cp(V / "r5_full9_r6" / n, out / F["07"])

    # 08 save/restart/load
    for d in ("r6_skin_save", "r6_skin_load", "r6_skin_restart", "r6_compat_r5", "r6_compat_r5ng", "r6_badsave", "r6_fb_r59"):
        src = V / d
        if not src.is_dir():
            continue
        dst = out / F["08"] / d
        for f in sorted(src.iterdir()):
            if f.suffix.lower() in (".json", ".png", ".txt"):
                if f.suffix.lower() == ".png":
                    jpg(f, dst, f.stem, maxw=1280)
                else:
                    cp(f, dst)

    # 09 endings
    for kind in ("good", "bad", "true"):
        src = V / ("r6_end_" + kind)
        dst = out / F["09"] / ("好结局" if kind == "good" else "坏结局" if kind == "bad" else "真结局")
        for n in ("ending_%s_staged.png" % kind, "ending_%s.png" % kind):
            jpg(src / n, dst, maxw=1280)
        for n in ("r6_ending_%s_report.json" % kind, "result_r6_ending.json"):
            cp(src / n, dst)
    for d, tag in (("video_end_good", "好结局"), ("video_end_bad", "坏结局"), ("video_end_true", "真结局")):
        cp(V / d / "result_r6_ending.json", out / F["09"], d + "_result.json")

    # 10 perf
    for n in ("perf_r6.md", "r6_mapping.md"):
        cp(DOCS / n, out / F["10"])
    for n in ("r6_perf_summary.json", "r59_baseline_perf.json"):
        cp(V / "perf" / n, out / F["10"])
    for n in ("plan_r59.json", "plan_r6.json", "r59_out", "r6_out"):
        src = V / "perf" / n
        if src.is_dir():
            for f in sorted(src.iterdir()):
                if f.name.startswith("_perf_") or f.name.endswith(".png"):
                    cp(f, out / F["10"] / ("R59同plan" if n == "r59_out" else "R6同plan"))
        else:
            cp(src, out / F["10"])
    for n in (10, 26, 51, 75, 120):
        d = V / ("perf_r6_%03d" % n)
        if d.is_dir():
            cp(d / "r6_perf_report.json", out / F["10"], "r6_default_freebuild_%03d.json" % n)
            jpg(d / ("perf_layout_perf_%03d.png" % n), out / F["10"], "r6_perf_layout_%03d" % n)
    r5doc = Path(r"D:/others/TapTapGameJam/11days_mobile_ui_r5/docs/MobileUIR5/perf_r5.md")
    cp(r5doc, out / F["10"], "R5基线_perf_r5.md")

    # 11 android
    for n in ("android_r6.md", "build_android.log"):
        cp(DOCS / n, out / F["11"])
    if Path("Builds/Android_R6").is_dir():
        for f in Path("Builds/Android_R6").iterdir():
            if f.suffix.lower() in (".txt", ".json"):
                cp(f, out / F["11"])

    # 12 regression/tests
    for n in ("tests_summary.json", "tests_editmode_all.xml", "tests_editmode_r3.xml", "tests_playmode_all.xml", "tests_playmode_r3.xml",
              "r6_mapping.md", "tests_baseline_compare.md"):
        cp(DOCS / n, out / F["12"])
    for d in ("r6_catalog", "r6_catalog_r6", "r6_fb_probe", "r6_fb_probe_default", "r6_fb_64"):
        src = V / d
        if src.is_dir():
            for n in ("r6_catalog_report.json", "result_r6_catalog.json", "freebuild_probe.json", "r6_freebuild_check_report.json", "result_r6_freebuild_check.json"):
                cp(src / n, out / F["12"], (d + "_" + n) if n.endswith(".json") else n)
    cp(V / "r5_smoke_r6/result_r5_smoke.json", out / F["12"], "r5_smoke_r6.json")
    for d, nm in (("r5_ref_r6", "r5_ref"), ("r5_res_r6", "r5_res"), ("r5_touch_r6", "r5_touch"), ("r5_entry_r6", "r5_entry")):
        cp(V / d / ("result_%s.json" % nm), out / F["12"], d + ".json")

    # 13 issues
    for n in ("known_issues_r6.md",):
        cp(DOCS / n, out / F["13"])

    # 14 videos
    vd = V / "videos_r6"
    if vd.is_dir():
        for f in sorted(vd.iterdir()):
            if f.suffix.lower() in (".mp4", ".md", ".jpg", ".png"):
                cp(f, out / F["14"])

    # index
    cmp_cards = "".join(
        img_card(F["01"] + "/" + f.name, f.stem.replace("cmp_", "").replace("_", " "))
        for f in sorted((out / F["01"]).glob("*.jpg")))
    def imgs_in(d):
        return sorted([f for f in d.glob("*") if f.suffix.lower() in (".jpg", ".png", ".jpeg")])
    entry_cards = "".join(img_card(F["02"] + "/" + f.name, f.stem) for f in imgs_in(out / F["02"]))
    res_cards = "".join(img_card(F["04"] + "/" + f.name, f.stem) for f in imgs_in(out / F["04"]))
    showcase_cards = ""
    for sub in ("R59住宅", "R60商铺与摊位"):
        d = out / F["05"] / sub
        if d.is_dir():
            imgs = "".join(img_card(F["05"] + "/" + sub + "/" + f.name, f.stem) for f in sorted(d.glob("*.jpg")))
            showcase_cards += f"<h3>{esc(sub)}（成品图 o0/o1 各一张）</h3><div class='grid'>{imgs}</div>"
    perf_table = ""
    perf = load_json(V / "perf" / "r6_perf_summary.json")
    if perf:
        rows = []
        for r in perf:
            v, u = r.get("vsyncPass", {}), r.get("uncappedPass", {})
            rows.append(f"<tr><td>{esc(r.get('name'))}</td><td>{esc(r.get('placed'))}</td><td>{esc(r.get('drawCalls'))}</td>"
                        f"<td>{esc(v.get('avg'))} / {esc(v.get('p95'))} / {esc(v.get('p99'))} / {esc(v.get('max'))}</td>"
                        f"<td>{esc(u.get('avg'))} / {esc(u.get('p95'))} / {esc(u.get('p99'))} / {esc(u.get('max'))}</td>"
                        f"<td>{esc(u.get('over33ms'))}/{esc(u.get('over50ms'))}</td><td>{esc(r.get('monoUsedMB'))}</td>"
                        f"<td>{esc((r.get('catalogOpenMs') or [0])[0])}</td></tr>")
        perf_table = ("<table><thead><tr><th>布局</th><th>建筑</th><th>DrawCalls</th><th>垂直同步开 avg/P95/P99/max ms</th>"
                      "<th>关闭垂直同步 avg/P95/P99/max ms</th><th>&gt;33/&gt;50ms 帧</th><th>Mono MB</th><th>图鉴打开 ms</th></tr></thead><tbody>"
                      + "".join(rows) + "</tbody></table>")
    video_desc = {
        "01_主菜单_序章_教程.mp4": "r5_entry 发行版真实运行：水线主菜单→序章牵手 CG/云层→教程→第一天 R5 HUD",
        "02_正式住宅_商铺建造.mp4": "r6_skin_save 发行版：正式经济模式选 R59 住宅与 R60 商铺→非法预览→合法预览→确认建造→保存",
        "03_移动_拆除_连续建造.mp4": "r5_touch 发行版：触控平移/缩放→选中卡片→连续建造→道路拖拽→移动→拆除二次确认",
        "04_日期推进_保存_退出重进.mp4": "r6_daycycle（3× 现有倍速推进第 1→2 天并保存）+ r6_load_check（新进程主菜单继续读回第 2 天）",
        "05_代表性完整流程.mp4": "剪辑合辑：主菜单/序章/教程 → 正式住宅商铺建造 → 移动/拆除/连续 → 日期推进/保存/重进 → 好结局演出",
        "06_结局_好结局.mp4": "r6_ending good：第 9 天有住宅商业、无净化的好结局演出",
        "07_结局_坏结局.mp4": "r6_ending bad：空镇第 10 天战斗的坏结局演出",
        "08_结局_真结局.mp4": "r6_ending true：二周目海洋之心+居民净化的真结局演出（清档+清完成标记）",
    }
    vcards = ""
    for f in sorted((out / F["14"]).glob("*.mp4")):
        poster = out / F["14"] / (f.stem + ".jpg")
        poster_html = f'<a href="{esc(F["14"] + "/" + f.name)}"><img src="{esc(F["14"] + "/" + poster.name)}" alt="{esc(f.name)}" loading="lazy" style="width:100%"></a>' if poster.exists() else ""
        vcards += (f'<figure>{poster_html}<figcaption><b>{esc(f.name)}</b><br>{esc(video_desc.get(f.name, ""))}'
                  f'<br><a href="{esc(F["14"] + "/" + f.name)}">打开原始视频</a></figcaption></figure>')
    map_rows = load_json(V / "r6_mapping.json") or []
    mtr = "".join(
        f"<tr><td><code>{esc(r['id'])}</code></td><td>{esc(r['name'])}</td><td>{esc(r['source'])}</td><td>{esc(r['cat'])}</td>"
        f"<td><code>{esc(r['base'])}</code> {esc(r['baseName'])}</td><td>{esc(r['w'])}×{esc(r['h'])}</td>"
        f"<td>{esc(r['cost'])} / {esc(r['trueCost'])}</td><td>{esc(r['day'])}</td><td>p{esc(r['page'])}·s{esc(r['slot'])}</td></tr>"
        for r in map_rows)
    css = """
:root{--bg:#f6f3eb;--card:#fffdf7;--ink:#2a2722;--muted:#6f6658;--line:#e2d9c8;--accent:#2f6f6a}
*{box-sizing:border-box} body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.65 "Microsoft YaHei",system-ui,sans-serif}
header{padding:26px 32px 18px;background:linear-gradient(120deg,#e8f1ea,#f6f0e3);border-bottom:1px solid var(--line)}
h1{margin:0 0 6px;font-size:26px} h2{margin:28px 0 10px;font-size:20px;color:#234d49;border-left:5px solid #2f6f6a;padding-left:10px}
h3{margin:18px 0 8px;font-size:16px;color:#234d49}
main{max-width:1400px;margin:0 auto;padding:20px 28px 56px} .card{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:14px 18px;margin:12px 0}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(330px,1fr));gap:14px}
figure{margin:0;background:var(--card);border:1px solid var(--line);border-radius:10px;overflow:hidden}
figure img{display:block;width:100%;height:auto;background:#ddd} figcaption{padding:8px 10px;font-size:12.5px}
table{border-collapse:collapse;width:100%;font-size:12.5px;background:var(--card);margin:8px 0}
th,td{border:1px solid var(--line);padding:4px 7px;text-align:left;vertical-align:top} th{background:#efe9db}
a{color:var(--accent)} code{background:#eee8dc;padding:1px 4px;border-radius:4px}
.warn{border-left:4px solid #c98b3c;padding-left:12px} .small{font-size:12.5px;color:#6f6658}
"""
    tpl = f"""<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 R6 正式整合 · 评审索引</title><style>{css}</style></head><body>
<header><h1>第十一日 · R6 正式整合评审索引</h1>
<div>分支 <code>integration/gameplay-town-r6</code> · 合并提交 <code>7b93862</code>（R5 <code>e30afc0</code> + R59 <code>a2310a3</code>） · R6 交付提交 <code>{esc(a.head)}</code></div>
<div class="small">Windows 发行版：<code>Builds/Windows_R6/第十一日.exe</code>，启动脚本 <code>启动R6正式游戏.bat</code>（无参数）/ <code>启动R6自由建造.bat</code>（-freebuild）。Android APK 状态见 11 目录。评审素材均来自真实发行版运行；触控注入为 Windows 上的 UI 事件注入，不等同 Android 真机。</div></header><main>
<h2>0 · 整合概览与自动回归结果</h2>
<div class="card"><b>产品线：</b>水线主菜单（R3）→ 序章 R2（立绘/CG/对话/音频/教程）→ 岛屿与道路水彩 R57 → 经济 R3/R4 全流程 → R5 手游经营 UI/触控/HUD/图鉴 → R59 住宅 16 款 + R60 商铺 12 款 + 摊位 4 款（32 款外观皮肤，正式经济映射在 12 目录 <code>r6_mapping.md</code>）→ 三结局与二周目。
<div class="small">本轮新增验证：32 款外观 × 2 朝向 = 64 状态正式模式建造/预览/连续/移动/拆除；自由建造 64 外观朝向读回；R5 正式存档与 R59 自由建造布局兼容；三结局；日推进/保存/重进；R5/R59/R6 同硬件性能对比；Unity 自动化测试。</div></div>
{result_table()}
<h2>1 · R5 / R59 / R6 同场景对比</h2>
<p class="small">R5↔R6：同一场景脚本、同一机位/分辨率/操作步骤；R59↔R6：同一布局、同一相机、同一 plan 配置（R6 以 -r59 实验室模式运行同一份 R59LabRuntime plan）。</p>
<div class="grid">{cmp_cards}</div>
<h2>2 · 正式界面：主菜单 / 序章 / 教程</h2>
<div class="grid">{entry_cards}</div>
<h2>3 · 岛屿与道路教程</h2>
<div class="grid">{''.join(img_card(F['03']+'/'+f.name, f.stem) for f in imgs_in(out/F['03']))}</div>
<h2>4 · 移动端 HUD / 图鉴 / 分辨率与安全区</h2>
<p class="small">1280×720、1920×1080、2400×1080、2048×1536 平板、2160×1080、2340×1080、2520×1080 与 3 种安全区均由 R6 发行版 r5_res 实机输出；图鉴第 3 页为第 9 天解锁后的 R59 住宅与 R60 商铺卡。</p>
<div class="grid">{res_cards}</div>
<h2>5 · 住宅与商业展示（R59 16 款 + R60 16 款）</h2>
<p class="small">每款外观 2 个朝向（o0/o1）均在正式模式通过选卡、非法预览拒绝、合法预览、确认建造、连续建造、移动、拆除、保存验证；成品截图在建造后将施工态推进到开业态以展示完整水彩精灵。</p>
<div class="grid">{img_card(F['05']+'/自由建造_64外观同屏.jpg', '默认 -freebuild 读入 64 行（32 外观×2 朝向）布局')}</div>
{showcase_cards}
<h2>6 · 放置 / 移动 / 拆除 / 连续建造</h2>
<div class="grid">{''.join(img_card(F['06']+'/'+f.name, f.stem) for f in imgs_in(out/F['06']))}</div>
<p class="small">完整 64 状态逐步结果见 06 目录 <code>r6_sweep_r59_report.json</code> / <code>r6_sweep_r60_report.json</code>（每状态 select/invalid/preview/place/charge/orient/continuous/exit/demolishB/move/demolishA 全部为 true）。</p>
<h2>7 · 经济与日期推进</h2>
<div class="grid">{''.join(img_card(F['07']+'/'+f.name, f.stem) for f in imgs_in(out/F['07']))}</div>
<h2>8 · 存档 / 重启 / 读档</h2>
<div class="card">隔离保存目录；R5 正式存档（day7 普通 + day1 二周目）兼容读入；R6 新存档含 <code>r6_skins</code> 映射；R59 自由建造 32 行布局及 R6 全 64 行布局读回（朝向/精灵/实例均校验）；损坏存档备份并回退新游戏；真实玩家存档哈希未变（见 10 目录 plan 日志）。各报告在 08 目录各子目录。</div>
<div class="grid">{''.join(img_card(F['08']+'/'+d+'/'+f.name, d+' / '+f.stem) for d in ('r6_skin_save','r6_skin_load','r6_skin_restart') if (out/F['08']/d).is_dir() for f in sorted((out/F['08']/d).glob('*.jpg')))}</div>
<h2>9 · 三个结局</h2>
<div class="grid">{''.join(img_card(F['09']+'/'+sub+'/'+f.name, sub+' / '+f.stem) for sub in ('好结局','坏结局','真结局') for f in imgs_in(out/F['09']/sub))}</div>
<h2>10 · 性能对比</h2>
<div class="card">{perf_table}
<p class="small">同硬件/分辨率/设置：R59 发行版与 R6 发行版在相同合法布局（10/26/51/75/118 栋，R58 分区合法位置）上运行同一 R59LabRuntime plan（1536×864、120 帧、开启垂直同步，R59LabRuntime 原生指标）；R6 默认自由建造产品另测 10/26/51/75/120 栋（含关闭垂直同步的 avg/P95/P99/卡顿帧/GC/内存/图鉴打开/读档耗时）。R5 基线帧时来自发行版 <code>r5_full9</code>（1280×720，9 天经营 148,948 帧，avg 6.96ms / P95 6.95ms / P99 7.08ms / max 215.82ms / GC Gen0 1301），R6 对应 <code>r5_full9</code> 见 07 目录报告。详见 10 目录 <code>perf_r6.md</code>。</p>
</div>
<h2>11 · Android 构建与验证状态</h2>
<div class="card">见 11 目录 <code>android_r6.md</code>。区分：APK 构建成功 / 桌面模拟触控已验证 / <b>Android 真机与模拟器未验证</b>。</div>
<h2>12 · 建筑映射与自动化测试</h2>
<table><thead><tr><th>皮肤 ID</th><th>中文名</th><th>来源</th><th>类别</th><th>经济基础</th><th>占地</th><th>成本/真版</th><th>解锁日</th><th>图鉴位置</th></tr></thead><tbody>{mtr}</tbody></table>
<div class="card">测试套件与场景结果在 12 目录；EditMode/PlayMode 失败项与 R5 基线同名（详见 <code>tests_baseline_compare.md</code>）。</div>
<h2>13 · 已知问题与风险</h2>
<div class="card">见 13 目录 <code>known_issues_r6.md</code>。</div>
<h2>14 · 操作录像</h2>
<p class="small">全部为 R6 Windows 发行版真实运行采集帧封装（fps 按采集节奏）；无 Android 真机录像。</p>
<div class="grid">{vcards}</div>
</main></body></html>"""
    (out / "index.html").write_text(tpl, encoding="utf-8")
    print("built", out)


if __name__ == "__main__":
    main()
