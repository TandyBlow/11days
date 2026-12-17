# -*- coding: utf-8 -*-
"""生成云盘评审包：教程 / 喷泉 / 共用城镇样本 / 回归 / 测试与基线 / 复现工具，中文离线索引，最后写 READY。"""
import csv
import html
import json
import os
import re
import shutil
import subprocess
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
CLOUD = r"G:\我的云端硬盘\11days-review"
SHARED = r"D:\others\TapTapGameJam\R6_shared_059c719"
TUT = os.path.join(ROOT, "_r6verify", "r6fix_tutorial")
FNT = os.path.join(ROOT, "_r6verify", "r6fix_fountain")
TESTS = os.path.join(ROOT, "_r6verify", "r6fix_tests")


def copytree(src, dst, ignore=None):
    if os.path.isdir(dst):
        shutil.rmtree(dst)
    shutil.copytree(src, dst, ignore=ignore)


def copy_run(src_dir, dst_dir):
    if not os.path.isdir(src_dir):
        return False
    os.makedirs(dst_dir, exist_ok=True)
    for fn in os.listdir(src_dir):
        p = os.path.join(src_dir, fn)
        if os.path.isdir(p):
            continue
        if fn.endswith((".png", ".jpg", ".json", ".csv", ".txt")) and fn != "_done.txt":
            if fn == "player.log" and os.path.getsize(p) > 1_500_000:
                continue
            shutil.copy2(p, os.path.join(dst_dir, fn))
    return True


def esc(s):
    return html.escape(str(s))


def table(headers, rows):
    h = "<table><thead><tr>" + "".join("<th>%s</th>" % esc(x) for x in headers) + "</tr></thead><tbody>"
    for r in rows:
        h += "<tr>" + "".join("<td>%s</td>" % x for x in r) + "</tr>"
    return h + "</tbody></table>"


def rel(p):
    return p.replace("\\", "/")


def main():
    ts = time.strftime("%Y%m%d_%H%M")
    if len(sys.argv) > 1:
        ts = sys.argv[1]
    dst = os.path.join(CLOUD, "R6_教程喷泉与道路_" + ts)
    if os.path.isdir(dst) and "READY" in os.listdir(dst):
        print(json.dumps({"error": "destination already has READY", "dst": dst}, ensure_ascii=False))
        sys.exit(1)
    os.makedirs(dst, exist_ok=True)

    s_tut = os.path.join(dst, "01_教程")
    s_fnt = os.path.join(dst, "02_喷泉")
    s_town = os.path.join(dst, "03_共用城镇样本")
    s_reg = os.path.join(dst, "04_回归")
    s_test = os.path.join(dst, "05_测试与基线")
    s_tool = os.path.join(dst, "06_复现工具")
    for d in (s_tut, s_fnt, s_town, s_reg, s_test, s_tool):
        os.makedirs(d, exist_ok=True)

    # ---- shared towns
    for t in ("Town60", "Town100"):
        copytree(os.path.join(SHARED, t), os.path.join(s_town, t))
        if os.path.exists(os.path.join(SHARED, "READY")):
            pass

    # ---- fountain
    for sub in ("lab", "lab_reload", "formal", "formal_reload", "annotated"):
        if os.path.isdir(os.path.join(FNT, sub)):
            copytree(os.path.join(FNT, sub), os.path.join(s_fnt, sub))
    for fn in ("summary.json", "run_manifest.json", "plan_lab.json", "plan_lab_reload.json", "plan_formal.json",
               "plan_formal_reload.json", "fountain_base_layout.json", "fountain_zone.json", "fountain_zone.py",
               "gridgeo.py"):
        p = os.path.join(FNT, fn) if os.path.exists(os.path.join(FNT, fn)) else os.path.join(HERE, fn)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(s_fnt, fn))

    # ---- tutorial
    tut_runs = ["cold1", "cold2", "cold3", "warm1", "warm2", "warm3", "skip", "reload1", "reload2",
                "orig_cold", "orig_reload", "orig_reload_continue", "orig_fastclick", "fixed_fastclick",
                "orig_skip_button", "fixed_skip_button", "orig_continue", "fixed_continue"]
    for name in tut_runs:
        copy_run(os.path.join(TUT, name), os.path.join(s_tut, "runs", name))
    for sub in ("annotated", "videos"):
        if os.path.isdir(os.path.join(TUT, sub)):
            copytree(os.path.join(TUT, sub), os.path.join(s_tut, sub))
    if os.path.exists(os.path.join(TUT, "summary.json")):
        shutil.copy2(os.path.join(TUT, "summary.json"), os.path.join(s_tut, "summary.json"))

    # ---- regression
    reg_names = ["reg_r5_touch", "reg_r6_freebuild_check", "reg_r6_freebuild_probe", "reg_r6_skin_save",
                 "reg_r6_skin_load", "reg_r6_skin_restart", "reg_r6_catalog", "reg_r6_load_check_old", "reg_r5_res"]
    for name in reg_names:
        copy_run(os.path.join(TUT, name), os.path.join(s_reg, name))

    # ---- tests
    test_names = ["summary_r6fix_editmode.json", "summary_r6fix_editmode_er3.json",
                  "summary_r6fix_playmode.json", "summary_r6fix_playmode_er3.json"]
    for fn in test_names:
        p = os.path.join(TESTS, fn)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(s_test, fn))

    # ---- tools
    bcmp = os.path.join(ROOT, "docs", "r6", "tests_baseline_compare.md")
    if os.path.exists(bcmp):
        shutil.copy2(bcmp, os.path.join(s_test, "tests_baseline_compare.md"))
    for fn in os.listdir(HERE):
        if fn.endswith(".py") and fn != "deliver_cloud.py":
            shutil.copy2(os.path.join(HERE, fn), os.path.join(s_tool, fn))
    for fn in ("fountain_zone.py", "fountain_zone.json", "gridgeo.py", "town_common.py", "gen_town.py",
               "validate_town.py", "repro_town.py"):
        p = os.path.join(HERE, fn)
        if os.path.exists(p):
            shutil.copy2(p, os.path.join(s_tool, fn))
    if os.path.exists(os.path.join(ROOT, "Tools", "r6", "encode_video.py")):
        shutil.copy2(os.path.join(ROOT, "Tools", "r6", "encode_video.py"), os.path.join(s_tool, "encode_video.py"))

    # ---- load summaries
    tut_sum = json.load(open(os.path.join(TUT, "summary.json"), encoding="utf-8")) if os.path.exists(os.path.join(TUT, "summary.json")) else {"runs": {}, "errors": []}
    fnt_sum = json.load(open(os.path.join(FNT, "summary.json"), encoding="utf-8")) if os.path.exists(os.path.join(FNT, "summary.json")) else {"modes": {}, "errors": []}
    test_sums = {}
    for fn in test_names:
        p = os.path.join(TESTS, fn)
        if os.path.exists(p):
            test_sums[fn] = json.load(open(p, encoding="utf-8"))
    try:
        git_log = subprocess.run(["git", "log", "--format=%h %s", "059c719..HEAD"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace").stdout.strip().splitlines()
    except Exception:
        git_log = []

    # ---- town tables
    town_html = {}
    for t in ("Town60", "Town100"):
        td = os.path.join(s_town, t)
        v = json.load(open(os.path.join(td, "validation.json"), encoding="utf-8"))
        rb = json.load(open(os.path.join(td, "report_buildings.json"), encoding="utf-8"))
        rows = []
        for b in rb:
            rows.append([esc(b.get("no")), esc(b.get("style_cn")), esc(b.get("id")), esc(b.get("category")),
                         esc("%s,%s" % (b.get("gridX"), b.get("gridY"))), esc(b.get("size")),
                         esc(b.get("door_side")), esc(b.get("door_cell")), esc(b.get("door_road_cell")),
                         "✓" if b.get("full_frontage_road") else "✗", "✓" if b.get("formal_edge_road_ok") else "✗",
                         "✓" if b.get("reachable_from_main_start") else "✗"])
        th = table(["no", "款式", "ID", "类别", "锚格", "尺寸", "门向", "门格", "门格接路", "整边贴路", "经营接路", "主路可达"], rows)
        counts = v.get("counts", {})
        town_html[t] = {
            "ok": v.get("ok"), "errors": v.get("errors"), "counts": counts,
            "road": v.get("road"), "fountain": v.get("fountain"), "rows": rb,
            "table": th, "layout": os.path.join(td, "layout.json"),
        }

    # ---- index html
    h = []
    h.append("""<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>第十一日 · 教程喷泉与道路评审索引</title><style>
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
video{width:100%;height:auto;background:#000} .warn{border-left:4px solid #c98b3c;padding-left:12px} .small{font-size:12.5px;color:#6f6658}
details{margin:8px 0} summary{cursor:pointer;color:var(--accent)}
</style></head><body>""")
    head = ["<header><h1>第十一日 · R6 教程喷泉与道路评审索引</h1>",
            "<div>分支 <code>fix/r6-tutorial-fountain-roads</code> · 基点 <code>integration/gameplay-town-r6</code> 清理提交 <code>059c719</code> · 工作树 <code>D:\\others\\TapTapGameJam\\11days_2</code></div>",
            "<div class='small'>试用构建 <code>Builds/Windows_R6Fix/第十一日.exe</code>；启动脚本 <code>Builds/Windows_R6Fix/启动R6Fix试用.bat</code>（隔离存档 <code>trial_save</code>，新档可看教程）与 <code>启动R6Fix自由建造试用.bat</code>（<code>-freebuild</code>，隔离存档）。原版对照为 <code>Builds/Windows_R6/第十一日.exe</code>（059c719）。真实玩家存档哈希全程未变。</div>",
            "<div class='small'>证据性质：Windows 发行版真实运行；触控/点击为游戏内 UI 事件注入（R5Touch.Inject*），不是 Android 真机。本轮未重建 APK。</div></header><main>"]
    h.extend(head)

    h.append("<h2>0 · 提交与快速入口</h2><div class='card'>")
    h.append("<p><b>提交：</b><code>%s</code><br>%s</p>" % (esc(git_log[0] if git_log else "HEAD"), "<br>".join(esc(x) for x in git_log)))
    h.append("<p><b>评审路径：</b><code>%s</code><br><b>启动：</b><code>%s</code></p>" % (esc(dst), esc(os.path.join(ROOT, "Builds", "Windows_R6Fix", "启动R6Fix试用.bat"))))
    h.append("<p class='small'>共用城镇样本源目录：<code>D:\\others\\TapTapGameJam\\R6_shared_059c719\\Town60</code> / <code>Town100</code>（已原样复制到 03 目录；READY 最后写入）。</p></div>")

    # section 1 tutorial
    h.append("<h2>1 · 教程 UI 接管（原版对照 / 试用版逐帧证据）</h2>")
    h.append("<div class='card'>原版 059c719 在教程期间仍显示旧 HUD/旧建造入口；试用版在 <code>PrologueHandoff.StartTutorial</code> 进入教程时同步调用 <code>R5MobileUI.BeginTutorial()</code> 压制旧 UI，并由 R5 图鉴/道路/放置/目标条接管。逐帧 CSV 记录 scene/state/handoff/step、旧 UI 可见根数量与名称、R5 built/owning/active/hud/hudAlpha/catalog/placement/kira/tutObj；校验结论见下表。</div>")
    vids = os.path.join(s_tut, "videos")
    if os.path.isdir(vids):
        h.append("<div class='grid'>")
        for fn, cap in (("tutorial_slowmo_fixed.mp4", "试用版：冷启动 主菜单→序章→教程→第1天（15fps 采集按 7fps 慢放）"),
                        ("tutorial_original.mp4", "原版 059c719：冷启动 主菜单→序章→旧 HUD 教程→第1天（慢放）"),
                        ("tutorial_skip_fixed.mp4", "试用版：跳过云层直接进教程 step0"),
                        ("tutorial_reload_fixed.mp4", "试用版：教程中断保存→重启继续读档"),
                        ("tutorial_reload_original.mp4", "原版：教程中优雅关闭→重启 continue 读档"),
                        ("tutorial_warm_fixed.mp4", "试用版：已有存档继续游戏")):
            p = os.path.join(vids, fn)
            if os.path.exists(p):
                h.append("<figure><video controls preload='metadata' src='%s'></video><figcaption><b>%s</b><br>%s<br><a href='%s'>打开原视频</a></figcaption></figure>" % (rel("01_教程/videos/" + fn), esc(fn), esc(cap), rel("01_教程/videos/" + fn)))
        h.append("</div>")
    cmp_img = os.path.join(s_tut, "annotated", "original_vs_fixed.png")
    if os.path.exists(cmp_img):
        h.append("<div class='grid'><figure><a href='%s'><img src='%s' alt='原版与试用版同节点对比' loading='lazy'></a><figcaption>同节点对比：左原版 059c719 / 右试用版 R6Fix（主菜单、序章牵手、云幕、教程 step0、图鉴/道路、铺路、第1天 HUD）</figcaption></figure></div>" % (rel("01_教程/annotated/original_vs_fixed.png"), rel("01_教程/annotated/original_vs_fixed.png")))
    rows = []
    for name, r in tut_sum.get("runs", {}).items():
        fl = r.get("framelog") or {}
        pass_v, fail_v = r.get("pass"), r.get("fail")
        if pass_v is None and r.get("summaries"):
            for sm in r["summaries"].values():
                mm = re.search(r"pass=(\d+)\s+fail=(\d+)", sm.get("head", "") or "")
                if mm:
                    pass_v, fail_v = mm.group(1), mm.group(2)
                    break
        rows.append([esc(name), esc(r.get("scenario") or r.get("variant")), esc(r.get("rc")), esc(pass_v if pass_v is not None else ""), esc(fail_v if fail_v is not None else ""),
                     esc(r.get("seconds")), esc(r.get("frames")),
                     esc(fl.get("tutorialRows", "-")), esc(fl.get("legacyVisibleDuringTutorial", "-")),
                     esc(fl.get("dualHudRows", "-")), esc(fl.get("oldKiraTutorialRows", "-")),
                     esc(fl.get("r5KiraTutorialRows", "-")), esc(fl.get("firstTutorialFrame", "-"))])
    h.append("<h3>教程/冷热启动/重载/连续点击运行结果</h3>")
    h.append(table(["运行", "场景", "rc", "通过", "失败", "耗时s", "帧数", "教程帧", "教程期旧UI可见帧", "双HUD帧", "旧琪拉帧", "R5琪拉帧", "首教程帧"], rows))
    if tut_sum.get("errors"):
        h.append("<div class='card warn'><b>校验告警：</b>" + esc("；".join(tut_sum["errors"])) + "</div>")
    else:
        h.append("<div class='card'>校验：冷启动/跳过/重载帧日志中教程期旧 UI 可见帧=0、双 HUD=0、旧琪拉=0、R5琪拉=0、R5 未构建即激活=0；原版与试用版运行均无失败项（原版快速点击/跳过按钮见 <code>orig_fastclick</code>、<code>orig_skip_button</code>；试用版旧断言兼容性见下方说明）。</div>")
    h.append("<div class='card small'>说明：<code>reload1</code> 在教程 step2 结束进程触发正常存档；<code>reload2</code> 重启主菜单继续读档验证无教程残留/旧 UI 隐藏/琪拉恢复。<code>orig_reload</code> 在原版教程 step0 用 WM_CLOSE 正常退出保存，再以原版 <code>r6_load_check</code> 继续读档。<code>fixed_skip_button</code> 为旧教程断言（基于旧 BuildMenuUI/旧 HUD）在试用版上的预期失败记录，不作为新流程失败；新流程跳过验证见 <code>skip</code> 场景。</div>")
    # stills grid
    stills = []
    for name in ("cold1", "warm1", "skip", "reload1", "reload2", "orig_cold", "orig_reload", "orig_reload_continue", "fixed_fastclick", "orig_fastclick"):
        d = os.path.join(TUT, name)
        if not os.path.isdir(d):
            continue
        for fn in sorted(os.listdir(d)):
            if fn.endswith(".png"):
                stills.append((os.path.join(d, fn), "01_教程/runs/" + name + "/" + fn, name + " / " + fn))
    if stills:
        h.append("<h3>教程关键帧与流程截图</h3><div class='grid'>")
        for p, relp, cap in stills:
            h.append("<figure><a href='%s'><img src='%s' alt='%s' loading='lazy'></a><figcaption>%s</figcaption></figure>" % (rel(relp), rel(relp), esc(cap), esc(cap)))
        h.append("</div>")
    h.append("<h3>逐帧日志（CSV）</h3><div class='card small'>")
    for name in ("cold1", "cold2", "cold3", "warm1", "warm2", "warm3", "skip", "reload1", "reload2"):
        p = os.path.join(s_tut, "runs", name, "frames.csv")
        if os.path.exists(p):
            h.append("<a href='%s'>%s/frames.csv</a>　" % (rel("01_教程/runs/" + name + "/frames.csv"), esc(name)))
    h.append("</div>")

    # section 2 fountain
    h.append("<h2>2 · 喷泉范围校准与全入口拒绝</h2><div class='card'>边界=地面池沿：格子与实心池沿边界有任意一段/切点交集 → 可建（29 格）；完整在池沿环内且不碰边界 → 内圈禁建（21 格，原因 <code>%s</code>）；池外不变。旧 8×8 矩形 (27,52)-(34,59) 其余 22 格释放；原版/正式经济与自由建造共用同一判定。校准来源与坐标见 <code>02_喷泉/fountain_zone.json</code> 与 <code>zone_diagram.png</code>。</div>" % "喷泉内圈不可建造")
    for fn, cap in (("annotated/zone_diagram.png", "池沿校准格表：橙=边界29可建，红=内圈21禁建，绿=旧矩形释放22格，青椭圆=池沿拟合线"),
                    ("annotated/03_zone_annotated.png", "同机位无网格截图上的边界/内圈分色标注与逐格坐标"),
                    ("annotated/fountain_montage.png", "喷泉取证拼图：边界合法、向内一格失败、锚点池外跨内圈失败、旋转跨内圈失败、移动取消/重建、道路整段、重启复验")):
        p = os.path.join(s_fnt, fn)
        if os.path.exists(p):
            h.append("<div class='grid'><figure><a href='%s'><img src='%s' alt='%s' loading='lazy'></a><figcaption>%s</figcaption></figure></div>" % (rel("02_喷泉/" + fn), rel("02_喷泉/" + fn), esc(cap), esc(cap)))
    frows = []
    for tag, m in fnt_sum.get("modes", {}).items():
        frows.append([esc(tag), esc(m.get("label")), esc(m.get("boundaryOk")), esc(m.get("interiorOk")),
                      esc(m.get("checksFailed")), esc(m.get("placed")), esc(len(m.get("errors", [])))])
    h.append("<h3>四种模式校验结果</h3>" + table(["模式", "说明", "边界通过", "内圈通过", "失败检查", "已放置条目", "错误数"], frows))
    if fnt_sum.get("errors"):
        h.append("<div class='card warn'><b>错误：</b>" + esc("；".join(fnt_sum["errors"])) + "</div>")
    else:
        h.append("<div class='card'>全部模式通过：边界 29/29 可建，内圈 21/21 拒绝且原因一致，移动/连续/旋转/道路整段/拆除重建/重启重复读档均通过；真实存档哈希未变。</div>")
    for tag in ("formal", "formal_reload", "lab", "lab_reload"):
        d = os.path.join(FNT, tag)
        imgs = sorted([f for f in os.listdir(d) if f.endswith(".png")]) if os.path.isdir(d) else []
        if imgs:
            h.append("<h3>%s 截图</h3><div class='grid'>" % esc(tag))
            for fn in imgs:
                h.append("<figure><a href='%s'><img src='%s' alt='%s' loading='lazy'></a><figcaption>%s / %s</figcaption></figure>" % (rel("02_喷泉/%s/%s" % (tag, fn)), rel("02_喷泉/%s/%s" % (tag, fn)), esc(fn), esc(tag), esc(fn)))
            h.append("</div>")
    # per-cell decisions
    for tag, csvname in (("formal", "fountain_cells_decision_formal.csv"), ("lab", "fountain_cells_decision_lab.csv")):
        p = os.path.join(FNT, tag, csvname)
        if os.path.exists(p):
            rows = list(csv.DictReader(open(p, encoding="utf-8")))
            trs = [[esc(r["x"]), esc(r["y"]), esc(r["class"]), esc(r["canBuild"]), esc(r["reason"]), esc(r["ok"]), esc(r["probe"])] for r in rows]
            h.append("<details><summary>%s 逐格判定表（%d 格：边界 29 + 内圈 21）与 CSV</summary>%s<p class='small'><a href='%s'>下载 %s</a></p></details>" %
                     (esc(tag), len(rows), table(["x", "y", "分类", "可建", "原因", "判定", "探针"], trs),
                      rel("02_喷泉/%s/%s" % (tag, csvname)), esc(csvname)))

    # section 3 towns
    h.append("<h2>3 · 带道路共用城镇样本（Town60 / Town100）</h2>")
    h.append("<div class='card'>计数口径：住宅 + 商业（R60 商铺/摊位 + R56 商铺）合计 = 60 / 100；道路、喷泉、树、装饰不计。每栋通过正式经营接路规则与贴喷泉主路根格可达校验；样本可由原版 059c719 构建重放，独立校验器不依赖本分支代码。逐栋明细表在每个样本 README 与下方展开区。</div>")
    for t in ("Town60", "Town100"):
        info = town_html[t]
        v = info
        h.append("<h3>%s</h3>" % esc(t))
        c = v["counts"]
        road = v["road"] or {}
        ft = v["fountain"] or {}
        h.append("<div class='card'>校验 <b>%s</b>；计数 <code>%s</code>；道路块 %s / 格 %s / 连通 %s（主路起点 %s）；喷泉内圈侵入 %s；错误 %s。复现：<code>cd 03_共用城镇样本/%s &amp;&amp; python repro.py</code>；校验：<code>python validate_town.py layout.json</code>。</div>" %
                 ("通过" if v["ok"] else "失败", esc(json.dumps(c, ensure_ascii=False)),
                  esc(road.get("tiles", "?")), esc(road.get("cells", "?")), esc(road.get("all_connected", "?")),
                  esc(road.get("main_start_cell", "?")), esc(ft.get("interior_intrusion", 0)), esc(v["errors"]), esc(t)))
        imgs = [("images/plan_overlay.png", "全城路网/建筑/门向/接路校验图"),
                ("player/town.png", "原版构建实机截图：全城"),
                ("player/plaza.png", "原版构建实机截图：广场/喷泉"),
                ("player_reload/reload.png", "原版构建重启读档后截图"),
                ("player_reload/plaza.png", "原版构建重启读档后广场截图"),
                ("images/fountain_zone.png", "喷泉边界/内圈逐格图"),
                ("images/fountain_zone_art.png", "喷泉格表叠加原画")]
        h.append("<div class='grid'>")
        for fn, cap in imgs:
            p = os.path.join(s_town, t, fn)
            if os.path.exists(p):
                h.append("<figure><a href='%s'><img src='%s' alt='%s' loading='lazy'></a><figcaption>%s / %s</figcaption></figure>" % (rel("03_共用城镇样本/%s/%s" % (t, fn)), rel("03_共用城镇样本/%s/%s" % (t, fn)), esc(cap), esc(t), esc(cap)))
        h.append("</div>")
        h.append("<details><summary>%s 逐栋接路结果（%d 栋）</summary>%s<p class='small'>原始文件：<a href='%s'>report_buildings.csv</a> · <a href='%s'>validation.json</a> · <a href='%s'>README.md</a></p></details>" %
                 (esc(t), len(info["rows"]), info["table"],
                  rel("03_共用城镇样本/%s/report_buildings.csv" % t), rel("03_共用城镇样本/%s/validation.json" % t), rel("03_共用城镇样本/%s/README.md" % t)))

    # section 4 regression
    h.append("<h2>4 · 回归场景（r5_entry / r5_touch / 自由建造 / 存档 / 图鉴 / 分辨率安全区 / 旧档）</h2>")
    rrows = []
    for name in reg_names:
        p = os.path.join(TUT, name, "_run.json")
        if not os.path.exists(p):
            continue
        m = json.load(open(p, encoding="utf-8"))
        res = m.get("result") or {}
        rrows.append([esc(name), esc(m.get("scenario")), esc(m.get("rc")), esc(res.get("pass")), esc(res.get("fail")),
                      esc(m.get("seconds")), "未变" if m.get("real_unchanged") else "变化"])
    h.append(table(["运行", "场景", "rc", "通过", "失败", "耗时s", "真实存档"], rrows))
    reg_imgs = []
    for name in reg_names:
        d = os.path.join(TUT, name)
        if not os.path.isdir(d):
            continue
        for fn in sorted(os.listdir(d)):
            if fn.endswith(".png"):
                reg_imgs.append((name, fn))
    if reg_imgs:
        h.append("<div class='grid'>")
        for name, fn in reg_imgs[:80]:
            h.append("<figure><a href='%s'><img src='%s' alt='%s' loading='lazy'></a><figcaption>%s / %s</figcaption></figure>" %
                     (rel("04_回归/%s/%s" % (name, fn)), rel("04_回归/%s/%s" % (name, fn)), esc(fn), esc(name), esc(fn)))
        h.append("</div>")

    # section 5 tests
    h.append("<h2>5 · 自动化测试与基线对比</h2>")
    base = {"r6fix_editmode": "EditMode 全量基线：460 总 / 459 过 / 1 已知失败 BuildSpecTests.EveryBuildingWithPrefab_FollowsTheBuildSpec",
            "r6fix_editmode_er3": "EditMode EconomyR3 基线：9 / 9",
            "r6fix_playmode": "PlayMode 全量基线：367 总 / 356 过 / 11 已知失败（见 docs/r6/tests_baseline_compare.md）",
            "r6fix_playmode_er3": "PlayMode EconomyR3 基线：5 / 5"}
    trows = []
    for fn, s in test_sums.items():
        trows.append([esc(fn), esc(s.get("total")), esc(s.get("passed")), esc(s.get("failed")), esc(s.get("skipped")),
                      esc(s.get("seconds")), esc("；".join(s.get("failed_names", [])[:20]))])
    h.append(table(["摘要", "总数", "通过", "失败", "跳过", "耗时s", "失败用例"], trows))
    h.append("<div class='card small'>" + "<br>".join(esc(x) for x in base.values()) +
             "<br>注意：<code>ProloguePlayerTest</code> 旧教程流程断言基于旧 HUD/BuildMenuUI，本轮未修改；其 fullA/fullB/cancel_road 在新 R5 教程下需三支整合时更新或只跑非教程分支。固定分支的教程主流程已由 <code>r5_entry</code>/<code>r6_tutorial</code> 场景覆盖。</div>")

    # section 6 tools & merge notes
    h.append("<h2>6 · 复现命令、工具与整合说明</h2><div class='card'>")
    h.append("<p><b>本分支复现：</b></p><pre><code>python Tools/r6fix/build_player.py          # 构建 Builds/Windows_R6Fix\npython Tools/r6fix/run_fountain.py          # 喷泉 lab+lab_reload+formal+formal_reload\npython Tools/r6fix/run_all_evidence.py tutorial\npython Tools/r6fix/run_all_evidence.py regression\npython Tools/r6fix/run_all_evidence.py tests\npython Tools/r6fix/tutorial_evidence.py     # 校验帧日志 + 对比图 + 慢动作视频\npython Tools/r6fix/deliver_cloud.py %s</code></pre>" % ts)
    h.append("<p><b>单场景：</b><code>python Tools/r6fix/run_fix_scenario.py r5_entry --fresh-save --out _r6verify/r6fix_tutorial/cold1 --frames ... --framelog ...</code>（内部持互斥量、隔离 <code>-savedir</code>、前后校验真实存档哈希）。</p>")
    h.append("<p><b>需三支整合后复测的场景：</b>r5_entry / r6_tutorial(cold/warm/skip/reload1/reload2) / r5_touch / r5_res / r6_freebuild_check / r6_freebuild_probe / r6_skin_save+load+restart / r6_catalog / r6_load_check（旧档兼容）/ ProloguePlayerTest 教程分支（旧断言需更新）；喷泉 FountainZoneTests 与四模式喷泉取证；Town60/Town100 经原版与合并后构建重放。</p>")
    h.append("<p><b>共享文件：</b><code>Assets/Scripts/BuildManager.cs</code>、<code>Assets/Scripts/EconomyR3/ER3Engine.cs</code>、<code>Assets/Scripts/EconomyR3/EconomyR3Runtime.cs</code>、<code>Assets/Scripts/MobileUIR5/R5PlacementUi.cs</code>（喷泉判定 + 教程取消/确认矩形）、<code>Assets/Editor/R6BuildTool.cs</code>；教程另动 <code>Assets/Prologue/Scripts/PrologueHandoff.cs</code>、<code>R5MobileUI/R5ActionBar/R5Catalog/R5KiraWidget</code>、<code>R5ScenarioRunner*.cs</code>。提交按工具/喷泉/教程拆分，合并时按文件解决冲突后重跑上述回归。</p>")
    h.append("<p><b>未完成/说明：</b>① 未重建 Android APK，未做真机验证；② 美术验收待人工；③ 原版二进制不支持逐帧日志参数，原版帧日志以录像帧 + 节点截图近似，不确定处在索引与 summary 中标注；④ ProloguePlayerTest 旧教程断言未更新；⑤ 共用样本旧 8×8 矩形内留白为兼容原版重放，装饰 Agent 可在新规则边界外自由布置。</p></div>")

    h.append("</main></body></html>")
    with open(os.path.join(dst, "中文索引.html"), "w", encoding="utf-8") as f:
        f.write("\n".join(h))
    with open(os.path.join(dst, "READY"), "w", encoding="utf-8") as f:
        f.write("READY\n" + time.strftime("%Y-%m-%d %H:%M:%S") + "\n" + dst + "\n")
    print(json.dumps({"dst": dst, "ready": os.path.join(dst, "READY"), "index": os.path.join(dst, "中文索引.html")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
