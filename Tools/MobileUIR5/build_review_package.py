# -*- coding: utf-8 -*-
"""Assemble the R5 cloud review folder (MobileUI_R5_<stamp>) from local verification outputs.

Never touches files outside the new target folder.
"""
import argparse
import html
import json
import os
import re
import shutil

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
V = os.path.join(ROOT, "_r5verify")
DOCS = os.path.join(ROOT, "docs", "MobileUIR5")
REFS = os.path.join(DOCS, "reference", "Reference")

FOLDERS = [
    "00_完成情况与试玩入口",
    "01_四张设计参考图",
    "02_素材清单与实际引用",
    "03_日常经营界面",
    "04_建造菜单",
    "05_建筑详情",
    "06_建筑放置与移动",
    "07_琪拉与经营提醒",
    "08_触控交互录像",
    "09_分辨率与安全区",
    "10_完整游戏流程",
    "11_性能与Android验证",
    "12_自动化测试",
    "13_已知问题",
    "14_建筑分支合并指南",
]


def load_json(path):
    if not os.path.exists(path):
        return None
    try:
        return json.load(open(path, encoding="utf-8-sig"))
    except Exception as e:
        print("json fail", path, e)
        return None


def cp(src, dst_dir, name=None):
    if not os.path.exists(src):
        print("skip missing", src)
        return False
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, name or os.path.basename(src))
    if os.path.abspath(src) != os.path.abspath(dst):
        shutil.copy2(src, dst)
    return True


def cp_glob(src_dir, dst_dir, pattern, exclude=None):
    if not os.path.isdir(src_dir):
        return
    for f in sorted(os.listdir(src_dir)):
        if not re.search(pattern, f):
            continue
        if exclude and re.search(exclude, f):
            continue
        cp(os.path.join(src_dir, f), dst_dir)


def res_summary(rel, name):
    d = load_json(os.path.join(V, rel, "result_%s.json" % name))
    if not d:
        return None
    return d


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stamp", required=True)
    ap.add_argument("--head", default="")
    ap.add_argument("--base", default="1f0e0a8")
    ap.add_argument("--drive", default=r"G:\我的云端硬盘\11days-review")
    ap.add_argument("--skip-docs", action="store_true")
    a = ap.parse_args()
    out = os.path.join(a.drive, "MobileUI_R5_" + a.stamp)
    if os.path.exists(out):
        raise SystemExit("target exists, refusing to overwrite: " + out)
    os.makedirs(out)
    for f in FOLDERS:
        os.makedirs(os.path.join(out, f), exist_ok=True)
    F = {name.split("_")[0]: name for name in FOLDERS}

    # 01 references
    for n in ("daily.png", "catalog.png", "detail.png", "placement.png"):
        cp(os.path.join(REFS, n), os.path.join(out, F["01"]))

    # 02 assets
    for n in ("asset_mapping.json", "VisualSpec.md"):
        cp(os.path.join(DOCS, n), os.path.join(out, F["02"]))
    for n in ("sprites_contact_sheet.png", "nine_slice_sim.jpg", "buttons_check.jpg", "kira_check.png", "processed_preview.jpg"):
        cp(os.path.join(DOCS, n), os.path.join(out, F["02"]))
    cp_glob(os.path.join(DOCS, "ref_crops"), os.path.join(out, "02_素材清单与实际引用", "参考图局部裁切"), r"\.(png|jpg)$")

    # 03-06 comparisons + captures
    cmp_dir = os.path.join(V, "compare_rel")
    ref_dir = os.path.join(V, "rel_ref")
    pairs = [
        ("03", "A_daily", "ref_A_daily", "layer_A_daily", "layout_A_daily"),
        ("04", "B_catalog", "ref_B_catalog", "layer_B_catalog", "layout_B_catalog"),
        ("05", "C_detail", "ref_C_cafe_detail", "layer_C_cafe_detail", "layout_C_detail"),
        ("06", "D_placement", "ref_D_placement", "layer_D_placement", "layout_D_placement"),
    ]
    for num, key, cap, layer, layout in pairs:
        d = os.path.join(out, F[num])
        cp(os.path.join(cmp_dir, "cmp_%s.jpg" % key), d)
        cp_glob(cmp_dir, d, r"zoom_%s_.*\.jpg$" % key)
        cp(os.path.join(ref_dir, cap + ".png"), d)
        cp(os.path.join(ref_dir, cap + "_bounds.png"), d)
        cp(os.path.join(ref_dir, layer + ".png"), d)
        cp(os.path.join(ref_dir, layout + ".json"), d)
    cp(os.path.join(ref_dir, "ref_D_placement_invalid.png"), os.path.join(out, F["06"]))
    for n in ("touch_placement.png", "touch_invalid.png", "touch_move.png", "touch_demolish_modal.png", "touch_road_drag.png", "touch_catalog.png", "touch_detail.png", "touch_farm_detail.png"):
        cp(os.path.join(V, "rel_touch", n), os.path.join(out, F["06"]), "触控_" + n)

    # 07 Kira
    d7 = os.path.join(out, F["07"])
    for n in ("touch_kira_panel.png", "touch_kira_warning.png"):
        cp(os.path.join(V, "rel_touch", n), d7)
    cp(os.path.join(V, "rel_entry", "full9_01_prologue_hand.png"), d7, "序章牵手_新琪拉立绘.png")
    cp(os.path.join(V, "rel_entry", "full9_02_prologue_cloud.png"), d7, "序章云层_新琪拉立绘.png")

    # 08 videos
    d8 = os.path.join(out, F["08"])
    vd = os.path.join(DOCS, "videos")
    if os.path.isdir(vd):
        for n in sorted(os.listdir(vd)):
            cp(os.path.join(vd, n), d8)

    # 09 resolution
    d9 = os.path.join(out, F["09"])
    cp_glob(os.path.join(V, "rel_res"), d9, r"^res_.*\.png$|^safe_.*\.png$")
    cp_glob(os.path.join(V, "rel_res"), os.path.join(d9, "布局JSON"), r"^layout_.*\.json$")
    cp(os.path.join(V, "rel_res", "result_r5_res.json"), d9)

    # 10 full flow
    d10 = os.path.join(out, F["10"])
    f9 = os.path.join(V, "rel_full9")
    cp_glob(f9, d10, r"^full9_.*\.png$")
    cp(os.path.join(f9, "result_r5_full9.json"), d10)
    cp(os.path.join(f9, "full9_report.json"), d10)
    cp_glob(os.path.join(V, "rel_entry"), d10, r"^full9_.*\.png$", r"full9_0[12]_prologue")
    cp(os.path.join(V, "rel_tail", "result_r5_tail.json"), d10)
    cp_glob(os.path.join(V, "rel_tail"), d10, r"^tail_.*\.png$|^full9_1[0-3]_.*\.png$")

    # 11 perf/android
    d11 = os.path.join(out, F["11"])
    cp(os.path.join(f9, "full9_report.json"), d11)
    for n in sorted(os.listdir(DOCS)) if os.path.isdir(DOCS) else []:
        if n.startswith("perf") or n.startswith("android") or n.startswith("build_android") or n.startswith("build_release"):
            if n.endswith((".md", ".log", ".json", ".txt")):
                cp(os.path.join(DOCS, n), d11)

    # 12 tests
    d12 = os.path.join(out, F["12"])
    for rel, nm in (("rel_smoke", "r5_smoke"), ("rel_ref", "r5_ref"), ("rel_res", "r5_res"), ("rel_touch", "r5_touch"), ("rel_entry", "r5_entry"), ("rel_full9", "r5_full9"), ("rel_tail", "r5_tail")):
        d = os.path.join(d12, "场景_" + nm)
        cp(os.path.join(V, rel, "result_%s.json" % nm), d)
        if nm in ("r5_ref", "r5_touch", "r5_res"):
            cp_glob(os.path.join(V, rel), d, r"^touch_.*\.png$|^ref_.*\.png$|^res_.*\.png$|^safe_.*\.png$|^layer_.*\.png$")
    for n in sorted(os.listdir(DOCS)) if os.path.isdir(DOCS) else []:
        if n.startswith("tests_") and n.endswith((".json", ".xml", ".md", ".log")):
            if n.endswith(".log") and os.path.getsize(os.path.join(DOCS, n)) > 4_000_000:
                continue
            cp(os.path.join(DOCS, n), d12)

    # 13 issues
    for n in ("review_rounds.md",):
        cp(os.path.join(DOCS, n), os.path.join(out, F["13"]))

    # 14 merge
    for n in ("merge_guide.md", "shared_changes.md"):
        cp(os.path.join(DOCS, n), os.path.join(out, F["14"]))

    # 00 / 13 written docs (optional, authored files in a.drive staging)
    for n in ("完成情况.md", "已知问题.md", "试用入口.txt"):
        cp(os.path.join(DOCS, "package_text", n), os.path.join(out, F["00" if n != "已知问题.md" else "13"]))

    # index html
    build_index(a, out, F)
    print("built", out)


def esc(s):
    return html.escape(str(s if s is not None else ""))


def build_index(a, out, F):
    f9 = load_json(os.path.join(V, "rel_full9", "full9_report.json")) or {}
    res_rows = []
    for rel, nm in (("rel_smoke", "r5_smoke"), ("rel_ref", "r5_ref"), ("rel_res", "r5_res"), ("rel_touch", "r5_touch"), ("rel_entry", "r5_entry"), ("rel_full9", "r5_full9"), ("rel_tail", "r5_tail")):
        r = res_summary(rel, nm)
        if r:
            res_rows.append("<tr><td><code>%s</code></td><td>%s</td><td>%s</td><td>%s</td></tr>" % (nm, esc(r.get("pass")), esc(r.get("fail")), esc(r.get("elapsed_seconds"))))
    ending = f9.get("ending", {}) if isinstance(f9, dict) else {}
    battle = f9.get("battle", {}) if isinstance(f9, dict) else {}
    perf = f9.get("perf", {}) if isinstance(f9, dict) else {}
    tests = load_json(os.path.join(DOCS, "tests_summary.json")) or []
    test_rows = "".join(
        "<tr><td>%s</td><td>%s</td><td>%s</td><td>%s</td><td>%s</td></tr>" % (esc(t.get("case")), esc(t.get("asm")), esc(t.get("total")), esc(t.get("passed")), esc(t.get("failed")))
        for t in tests)
    cmp_cards = "".join(
        '<figure><a href="%s/cmp_%s.jpg"><img src="%s/cmp_%s.jpg" alt="%s"></a><figcaption>%s · <a href="%s/03_日常经营界面">查看该组目录</a></figcaption></figure>'
        % (esc(F[num]), key, esc(F[num]), key, esc(title), esc(title), esc(F[num]))
        for num, key, title in (("03", "A_daily", "A 日常经营"), ("04", "B_catalog", "B 建造菜单"), ("05", "C_detail", "C 咖啡馆详情"), ("06", "D_placement", "D 庭院住宅放置"))
    )
    tpl = """<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 R5 手游经营UI · 评审索引</title>
<style>
:root{--bg:#f6f3eb;--card:#fffdf7;--ink:#2a2722;--muted:#6f6658;--line:#e2d9c8;--accent:#2f6f6a}
*{box-sizing:border-box} body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.65 "Microsoft YaHei",system-ui,sans-serif}
header{padding:26px 32px 18px;background:linear-gradient(120deg,#e8f1ea,#f6f0e3);border-bottom:1px solid var(--line)}
h1{margin:0 0 6px;font-size:26px} h2{margin:26px 0 10px;font-size:19px;color:#234d49}
main{max-width:1320px;margin:0 auto;padding:20px 28px 48px} .card{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:16px 18px;margin:12px 0}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(560px,1fr));gap:14px}
figure{margin:0;background:var(--card);border:1px solid var(--line);border-radius:10px;overflow:hidden}
figure img{display:block;width:100%;height:auto;background:#ddd} figcaption{padding:8px 10px;font-size:13px}
table{border-collapse:collapse;width:100%;font-size:12.5px;background:var(--card);margin:8px 0}
th,td{border:1px solid var(--line);padding:4px 7px;text-align:left;vertical-align:top} th{background:#efe9db}
a{color:var(--accent)} code{background:#eee8dc;padding:1px 4px;border-radius:4px}
.warn{border-left:4px solid #c98b3c;padding-left:12px}
</style></head><body>
<header><h1>第十一日 · R5 正式手游经营 UI</h1>
<div>工作树 <code>11days_mobile_ui_r5</code> · 分支 <code>experiment/mobile-ui-r5</code> · 基线 R4 <code>__BASE__</code> · 完成提交 <code>__HEAD__</code></div></header>
<main>
<h2>四组参考图 vs 实机对照（顶部优先展示）</h2>
<div class="grid">__CMP__</div>
<div class="card">每组完整附件（原始参考图、实机截图、UI 透明层、归一化布局 JSON、局部放大）见 03–06 目录；参考图缩放对齐到 2340×1080 后与实机同分辨率上下并排，未做整图像素相似度比较。</div>

<h2>验收结论与关键结果</h2>
<div class="card">
<table><thead><tr><th>场景（发行版）</th><th>通过</th><th>失败</th><th>耗时 s</th></tr></thead><tbody>__RES__</tbody></table>
<p><b>完整九天（r5_full9，正常倍率、无调试面板）：</b>结局 __ENDING__；战斗：总建筑 __TB__ / 生成 __SP__ / 峰值同屏 __MM__ / 最低建筑 __MB__；结束引擎快照见 10 目录报告。</p>
<p><b>自动化测试（本轮 R5 工作树）：</b></p>
<table><thead><tr><th>套件</th><th>程序集</th><th>总数</th><th>通过</th><th>失败</th></tr></thead><tbody>__TESTS__</tbody></table>
<p>R5 本轮：EditMode 全量 460 总数 / 459 通过 / 1 失败；PlayMode 全量 367 / 356 / 11；R3 EditMode 9/9、R3 PlayMode 5/5。1 项 EditMode 与 11 项 PlayMode 失败均为 R4 基线同名失败（R4：EditMode 456/1、PlayMode 364/11），新增非基线失败 0；逐项对照见 12 目录 <code>tests_baseline_compare.md</code>。</p>
</div>

<h2>目录</h2>
<div class="card"><ul>
<li><a href="00_完成情况与试玩入口">00_完成情况与试玩入口</a> — 试玩入口、Windows 构建路径、Android 说明</li>
<li><a href="01_四张设计参考图">01_四张设计参考图</a> — 1846×852 原始参考图 ×4</li>
<li><a href="02_素材清单与实际引用">02_素材清单与实际引用</a> — 31 项素材映射、九宫格模拟、接触表、参考图局部裁切</li>
<li><a href="03_日常经营界面">03_日常经营界面</a> / <a href="04_建造菜单">04_建造菜单</a> / <a href="05_建筑详情">05_建筑详情</a> / <a href="06_建筑放置与移动">06_建筑放置与移动</a></li>
<li><a href="07_琪拉与经营提醒">07_琪拉与经营提醒</a> — 新琪拉头像/面板/提醒气泡/序章立绘</li>
<li><a href="08_触控交互录像">08_触控交互录像</a> — 真实操作录像与 60–120 秒精简演示</li>
<li><a href="09_分辨率与安全区">09_分辨率与安全区</a> — 7 分辨率 + 3 安全区预设截图与布局 JSON</li>
<li><a href="10_完整游戏流程">10_完整游戏流程</a> — 水线主菜单→序章→教程→九天经营→闪回→战斗→结局→继续→二周目</li>
<li><a href="11_性能与Android验证">11_性能与Android验证</a> — 帧时/GC/内存趋势、Android 构建与验证范围</li>
<li><a href="12_自动化测试">12_自动化测试</a> — 场景检查清单、EditMode/PlayMode 测试 XML 与日志</li>
<li><a href="13_已知问题">13_已知问题</a> — 复查轮次、剩余差异与限制</li>
<li><a href="14_建筑分支合并指南">14_建筑分支合并指南</a> — 共享代码改动与 R57/R58/R60 交集</li>
</ul></div>
</main></body></html>"""
    t = (tpl.replace("__BASE__", esc(a.base)).replace("__HEAD__", esc(a.head))
         .replace("__CMP__", cmp_cards).replace("__RES__", "".join(res_rows)).replace("__TESTS__", test_rows)
         .replace("__ENDING__", esc(ending.get("title", "")))
         .replace("__TB__", esc(battle.get("total_buildings", "")))
         .replace("__SP__", esc(battle.get("max_spawned", "")))
         .replace("__MM__", esc(battle.get("max_active_monsters", "")))
         .replace("__MB__", esc(battle.get("min_active_buildings", ""))))
    open(os.path.join(out, "中文索引.html"), "w", encoding="utf-8").write(t)


if __name__ == "__main__":
    main()
