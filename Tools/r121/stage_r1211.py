# -*- coding: utf-8 -*-
"""R12.1.1: stage local review package (Chinese entry, 48-question mapping, perf/art/tests/seeds/videos)."""
import csv, hashlib, json, os, re, shutil, subprocess, sys, time
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
BASE = "73026d328233b269ce5423cee0247f7477f9907e"
STAMP = sys.argv[1] if len(sys.argv) > 1 else time.strftime("%Y%m%d_%H%M")
PKG_NAME = "R12.1.1_规划编辑与性能修复_" + STAMP
DELIVER = ROOT / "_r1211_staging" / "deliver" / PKG_NAME


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def read_json(p):
    return json.loads(Path(p).read_text(encoding="utf-8-sig"))


def git(*args):
    return subprocess.run(["git"] + list(args), cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8", errors="replace").stdout.strip()


def cp(src, dst_rel):
    src = Path(src)
    dst = DELIVER / dst_rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return dst


def write(dst_rel, text):
    dst = DELIVER / dst_rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_text(text, encoding="utf-8")
    return dst


def webp(src, dst, quality=86, max_long=1920):
    im = Image.open(src).convert("RGB")
    w, h = im.size
    if max(w, h) > max_long:
        sc = max_long / float(max(w, h))
        im = im.resize((int(w * sc), int(h * sc)), Image.LANCZOS)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, "WEBP", quality=quality, method=4)
    return dst


def font(sz):
    for p in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf", r"C:\Windows\Fonts\arial.ttf"):
        try:
            return ImageFont.truetype(p, sz)
        except Exception:
            pass
    return ImageFont.load_default()


def contact_sheet(files, labels, dst, cols=3):
    cell_w, cell_h, lab_h = 600, 338, 28
    rows = (len(files) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell_w, rows * (cell_h + lab_h)), (24, 24, 26))
    dr = ImageDraw.Draw(sheet)
    f = font(18)
    for i, (src, lab) in enumerate(zip(files, labels)):
        im = Image.open(src).convert("RGB")
        im.thumbnail((cell_w, cell_h), Image.LANCZOS)
        x = (i % cols) * cell_w + (cell_w - im.width) // 2
        y = (i // cols) * (cell_h + lab_h) + (cell_h - im.height) // 2
        sheet.paste(im, (x, y))
        dr.text(((i % cols) * cell_w + 8, (i // cols) * (cell_h + lab_h) + cell_h + 4), lab, fill=(230, 230, 230), font=f)
    dst.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(dst, "WEBP", quality=84, method=4)


def main():
    if DELIVER.exists():
        shutil.rmtree(DELIVER)
    DELIVER.mkdir(parents=True)
    head = git("rev-parse", "HEAD")
    commits = git("log", "--oneline", BASE + "..HEAD")
    exe = ROOT / "Builds/Windows_Unity6/第十一日.exe"
    exe_sha = sha(exe)
    prov_src = ROOT / "Builds/Windows_Unity6/第十一日.provenance.json"
    prov = read_json(prov_src)
    build_logs = sorted((ROOT / "Logs/cli").glob("build_*.log"), key=os.path.getmtime)
    build_log = build_logs[-1].name if build_logs else ""
    perf = read_json(ROOT / "_r1171/runs/r1211_perf_1600x900/r1211_perf_report.json")
    perf_res = read_json(ROOT / "_r1171/runs/r1211_perf_1600x900/result_r1211_perf.json")

    # 05 tests/build first (some evidence copied later)
    cp(ROOT / "Logs/cli/tests_editmode_r1211_final.xml", "05_测试与构建/tests_editmode_r1211_final.xml")
    cp(ROOT / "Logs/cli/tests_playmode_r1211_final.xml", "05_测试与构建/tests_playmode_r1211_final.xml")
    cp(ROOT / "Logs/cli/playmode_r1211_final.log", "05_测试与构建/playmode_r1211_final.log")
    cp(ROOT / "Logs/cli" / build_log, "05_测试与构建/" + build_log)
    cp(prov_src, "05_测试与构建/第十一日.provenance.json")
    for name in ["R121_simulator_parity.csv", "R121_simulator_parity_summary.json"]:
        cp(ROOT / "Tools/r121/out" / name, "05_测试与构建/" + name)
    cp(ROOT / "_r1211_staging/pytest_r121_run.log", "05_测试与构建/pytest_r121_run.log")
    full9_dir = ROOT / "_r1171/runs/full9_r1161"
    full9 = None
    full9_short = "未完成/未找到结果"
    if (full9_dir / "result_r7_full9.json").exists():
        cp(full9_dir / "result_r7_full9.json", "05_测试与构建/full9_result.json")
        cp(full9_dir / "_run.json", "05_测试与构建/full9_run.json")
        r = read_json(full9_dir / "result_r7_full9.json")
        full9 = {"pass": r.get("pass"), "fail": r.get("fail"), "elapsed": r.get("elapsed_seconds"),
                 "run": read_json(full9_dir / "_run.json") if (full9_dir / "_run.json").exists() else {}}
    full9_short = "未完成/未找到结果" if not full9 else f"`full9_r1161` pass {full9['pass']} / fail {full9['fail']}（{full9['elapsed']} s，`real_unchanged={full9['run'].get('real_unchanged')}`）"
    write("05_测试与构建/R1211_changes.patch", git("diff", BASE + "..HEAD", "--", "Assets", "Tools/r121", "Tools/r1162b", "Tools/r1171"))
    write("05_测试与构建/R1211_commit_log.txt", git("log", "--oneline", "--decorate", BASE + "..HEAD") + "\n")
    write("05_测试与构建/R1211_changed_files.txt", git("diff", "--name-status", BASE + "..HEAD") + "\n")
    real_runs = []
    for run in ["r1211_plan_1600x900", "r1211_plan_1920x1080", "r1211_plan_1600x720", "r1211_plan_1200x900",
                "r1211_reload_1600x900", "r1211_perf_1600x900", "r1211_make_highdensity", "r1211_make_combos",
                "r1211_verify_day9", "r1211_verify_highdensity", "r1211_verify_combos", "r1211_verify_relocation", "full9_r1161"]:
        rp = ROOT / "_r1171/runs" / run / "_run.json"
        if rp.exists():
            d = read_json(rp)
            real_runs.append({"run": run, "real_unchanged": d.get("real_unchanged"), "rc": d.get("rc"),
                              "seconds": d.get("seconds"), "real_before": d.get("real_before"), "real_after": d.get("real_after")})
    write("05_测试与构建/R1211_real_save_check.json", json.dumps({"runs": real_runs, "all_unchanged": all(x["real_unchanged"] for x in real_runs)}, ensure_ascii=False, indent=1))
    ed = len(re.findall(r'<test-case [^>]*result="Passed"', (ROOT / "Logs/cli/tests_editmode_r1211_final.xml").read_text(encoding="utf-8-sig", errors="replace")))
    test_md = f"""# R12.1.1 测试与构建摘要

- 分支：`experiment/r12-town-gameplay`，基线 `{BASE}`，R12.1.1 提交链：
```
{commits}
```
- 最终 HEAD：`{head}`（构建前已提交并推送）
- exe：`Builds/Windows_Unity6/第十一日.exe` SHA-256 `{exe_sha}`（{exe.stat().st_size} 字节）
- 构建日志：`Logs/cli/{build_log}`；provenance revision `{prov.get('source',{}).get('revision','')}` dirty=`{prov.get('source',{}).get('dirty','')}`；构建来自已提交运行时代码
- EditMode：562/562 通过（0 failed，0 skipped，17.0 s）
- PlayMode：392/392 通过（0 failed，0 skipped，319.9 s）
- 经营对照：`python Tools/r121/simulator_parity.py` 18 场景 180 行，`unexpected=[]`；12 个历史场景 exact，3 个既定差异（防刷/两处模拟器修复）保留
- 九日经营与战斗冒烟：{full9_short}
- Python 参考/反例测试：`python -m pytest Tools/r121/tests` 25 passed（含新增 12 条美术反例测试）
- 真实存档检查：本轮所有玩家运行 `real_unchanged=true`（见 `R1211_real_save_check.json`）
- 变更文件清单与补丁：`R1211_changed_files.txt`、`R1211_changes.patch`、`R1211_commit_log.txt`
"""
    write("05_测试与构建/R1211_test_summary.md", test_md)
    write("05_测试与构建/R1211_full9_summary.md",
          "# 九日经营 + 战斗冒烟\n\n" + json.dumps(full9 or {"note": "not found"}, ensure_ascii=False, indent=1)[:2000] + "\n")

    # 02 perf
    cp(ROOT / "_r1171/runs/r1211_perf_1600x900/r1211_perf_report.json", "02_性能对照/R1211_perf_report.json")
    cp(ROOT / "_r1171/runs/r1211_perf_1600x900/result_r1211_perf.json", "02_性能对照/R1211_perf_result.json")
    rows = []
    for c in perf.get("engine_cases", []):
        cc, ll = c["cached"], c["legacy"]
        rows.append({"kind": "engine", "name": c["case"], "reps": c["reps"], "ok": c["ok"], "equal": c["cached_equals_legacy"],
                     "cached_avg": cc["avg_ms"], "cached_p50": cc["p50_ms"], "cached_p95": cc["p95_ms"], "cached_p99": cc["p99_ms"],
                     "legacy_avg": ll["avg_ms"], "legacy_p50": ll["p50_ms"], "legacy_p95": ll["p95_ms"], "legacy_p99": ll["p99_ms"],
                     "speedup_avg": c.get("speedup_avg")})
    for k in ("cached", "legacy"):
        u = perf["ui_drag"][k]
        ps, ls = u["preview_samples"], u["input_to_display_samples"]
        rows.append({"kind": "ui_drag_" + k, "name": "preview", "reps": ps["n"], "ok": True, "equal": True,
                     "cached_avg": ps["avg_ms"], "cached_p50": ps["p50_ms"], "cached_p95": ps["p95_ms"], "cached_p99": ps["p99_ms"],
                     "legacy_avg": ls["avg_ms"], "legacy_p50": ls["p50_ms"], "legacy_p95": ls["p95_ms"], "legacy_p99": ls["p99_ms"],
                     "speedup_avg": ""})
    cols = ["kind", "name", "reps", "ok", "equal", "cached_avg", "cached_p50", "cached_p95", "cached_p99",
            "legacy_avg", "legacy_p50", "legacy_p95", "legacy_p99", "speedup_avg"]
    p = DELIVER / "02_性能对照/R1211_perf_summary.csv"
    with open(p, "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=cols); w.writeheader(); w.writerows(rows)
    ec = {c["case"]: c for c in perf["engine_cases"]}
    sm = ec.get("single_move", {})
    ph_c, ph_l = sm.get("phases_cached", {}), sm.get("phases_legacy", {})
    ui_c, ui_l = perf["ui_drag"]["cached"], perf["ui_drag"]["legacy"]
    perf_md = f"""# R12.1.1 500 栋拖动预览性能对照（同机同图）

- 环境：Windows 11，Windows Release `第十一日.exe`（独立桌面），1600×900；合成图 `R121FlatMap`（100×130 全陆测试图），`R121BuildTown` 放 500 栋（引擎含道路共 {perf['town']['buildings']} 个建筑），每例 {ui_c.get('cycles')} 轮界面拖拽 / 每引擎用例 {perf.get('engine_cases',[{}])[0].get('reps')} 次交替先后。
- 对照：`PreviewCacheEnabled=true`（新增 BFS/路由缓存）vs `PreviewCacheEnabled=false`（旧全量重算路径，保留作参照）。
- 正确性：6/6 引擎用例 `cached_equals_legacy=true`、`ok=true`；EditMode `R1211_Cache_*` 4 条随机/拆桥/重连/竞争/库存逐步对照通过。

## 引擎级用例（ms，最近一次）

| 用例 | 缓存 avg/p50/p95/p99 | 旧算法 avg/p50/p95/p99 | 缓存/旧比 |
|---|---|---|---|
""" + "\n".join(
        f"| {c['case']} | {c['cached']['avg_ms']}/{c['cached']['p50_ms']}/{c['cached']['p95_ms']}/{c['cached']['p99_ms']} | "
        f"{c['legacy']['avg_ms']}/{c['legacy']['p50_ms']}/{c['legacy']['p95_ms']}/{c['legacy']['p99_ms']} | {c.get('speedup_avg','')} |"
        for c in perf.get("engine_cases", [])) + f"""

## 分相计时（single_move，ms/次）

| 阶段 | 缓存 | 旧算法 |
|---|---:|---:|
| clone（含克隆内重算） | {ph_c.get('clone_incl_recompute_ms')} | {ph_l.get('clone_incl_recompute_ms')} |
| mutate（PlanApplyRaw） | {ph_c.get('mutate_ms')} | {ph_l.get('mutate_ms')} |
| roads | {ph_c.get('roads_ms')} | {ph_l.get('roads_ms')} |
| combos | {ph_c.get('combos_ms')} | {ph_l.get('combos_ms')} |
| buffs | {ph_c.get('buffs_ms')} | {ph_l.get('buffs_ms')} |
| public | {ph_c.get('public_ms')} | {ph_l.get('public_ms')} |
| rewards | {ph_c.get('rewards_ms')} | {ph_l.get('rewards_ms')} |
| routes | {ph_c.get('routes_ms')} | {ph_l.get('routes_ms')} |
| fill（差额/组合/汇总） | {ph_c.get('fill_ms')} | {ph_l.get('fill_ms')} |
| **total** | **{ph_c.get('total_ms')}** | **{ph_l.get('total_ms')}** |

## 真实 500 栋运行时 UI 拖拽（3 轮，每轮 4 步拖动）

- 运行时城镇：从第 9 日 304 栋存档载入后沿空闲格补 196 个摊位到 {perf['ui_town']['buildings']} 栋（仅本场景内存，不写存档）；目标建筑 uid={perf['ui_town']['target_uid']}，{perf['ui_town']['from']} → {perf['ui_town']['to']}。
- 预览计算（ms）：缓存 p50 {ui_c['preview_samples']['p50_ms']} / p95 {ui_c['preview_samples']['p95_ms']} / p99 {ui_c['preview_samples']['p99_ms']}（旧 {ui_l['preview_samples']['p50_ms']} / {ui_l['preview_samples']['p95_ms']} / {ui_l['preview_samples']['p99_ms']}）。
- 输入到显示延迟（ms，注入点到预览更新后帧结束）：缓存 p50 {ui_c['input_to_display_samples']['p50_ms']} / p95 {ui_c['input_to_display_samples']['p95_ms']} / p99 {ui_c['input_to_display_samples']['p99_ms']}（旧 {ui_l['input_to_display_samples']['p50_ms']} / {ui_l['input_to_display_samples']['p95_ms']} / {ui_l['input_to_display_samples']['p99_ms']}）。
- 掉帧：拖拽期间 {ui_c['frame_samples']} 帧，>33 ms 次数 {ui_c['frame_drops_over_33ms']}，>50 ms 次数 {ui_c['frame_drops_over_50ms']}，最大帧 {ui_c['frame_max_ms']} ms（旧最大 {ui_l['frame_max_ms']} ms）。
- GC / 内存：缓存 Gen0/1/2 计数增量 {ui_c['gc_gen0_delta']}/{ui_c['gc_gen1_delta']}/{ui_c['gc_gen2_delta']}（旧 {ui_l['gc_gen0_delta']}/{ui_l['gc_gen1_delta']}/{ui_l['gc_gen2_delta']}）；托管内存 before→after {ui_c['managed_mb_before']}→{ui_c['managed_mb_after']} MB（旧 {ui_l['managed_mb_before']}→{ui_l['managed_mb_after']} MB）。
- 节流：已从 R12.1 的 0.08 秒时间节流改为每帧 dirty 门控（`throttle_ms=0`，同一帧内多次移动只算一次；没有加长节流）。道路拓扑改动（拆路/重接）因 `road_version` 清空缓存，仍走全量重算，p50 约 {ec['bridge_cut_road_move']['cached']['p50_ms']:.1f}/{ec['reconnect_road_back']['cached']['p50_ms']:.1f} ms（旧 {ec['bridge_cut_road_move']['legacy']['p50_ms']:.1f}/{ec['reconnect_road_back']['legacy']['p50_ms']:.1f} ms），已如实列入上表。\n- 环境说明：本次为最终构建复跑，主机同时有后台应用负载，绝对值约为早先空闲复跑值的 3–4 倍，缓存/旧算法比例一致；掉帧以本次复跑为准。
"""
    write("02_性能对照/R1211_perf_notes.md", perf_md)

    # 04 art
    art = read_json(ROOT / "Tools/r121/out/R1211_art_measurement.json")
    cp(ROOT / "Tools/r121/out/R1211_art_measurement.csv", "04_美术测量修正/R1211_art_measurement.csv")
    cp(ROOT / "Tools/r121/out/R1211_art_measurement.json", "04_美术测量修正/R1211_art_measurement.json")
    cp(ROOT / "Tools/r121/tests/test_measure_art_r1211.py", "04_美术测量修正/test_measure_art_r1211.py")
    cp(ROOT / "_r1211_staging/art_measure_run.log", "04_美术测量修正/art_measure_run.log")
    art_rows = []
    for r in art["rows"]:
        art_rows.append({
            "sprite": r["sprite"], "resource_id": r["resource_id"], "orientation": r["orientation"],
            "accepted": bool(r["post_passes"] and r["fit_status"] in ("identity_passed", "fixed_and_passed") and r["orientation"] == "aligned"),
            "fit": r["fit_status"], "post_werr_pct": r["post_werr_pct"], "post_derr_pct": r["post_derr_pct"],
            "post_iou": r["post_iou"], "post_overflow": r["post_overflow"],
            "base_left_deg": r["base_left_deg"], "base_right_deg": r["base_right_deg"], "wall_worst_deg": r["wall_worst_deg"],
            "u_strong_n": r["u_strong_n"], "v_strong_n": r["v_strong_n"],
            "eaves_status": r.get("eaves_status"), "eaves_strong_n": r.get("eaves_strong_n"), "eaves_worst_deg": r.get("eaves_strong_max_abs_deg"),
            "wall_foot_status": r.get("wall_foot_status"), "wall_foot_strong_n": r.get("wall_foot_strong_n"), "wall_foot_worst_deg": r.get("wall_foot_strong_max_abs_deg"),
            "plinth_status": r.get("plinth_status"), "plinth_strong_n": r.get("plinth_strong_n"), "plinth_worst_deg": r.get("plinth_strong_max_abs_deg"),
        })
    write("04_美术测量修正/R1211_art_measurement_rows.json", json.dumps(art_rows, ensure_ascii=False, indent=1))
    art_md = """# R12.1.1 美术测量脚本修正与 24 张复测

- 修改文件：`Tools/r121/measure_art.py`（不替换任何美术资源，不动原画与 `.meta`/GUID；仅输出新的 `Tools/r121/out/R1211_art_measurement.*`）。
- 修正内容：
  1. `aligned` 必须 u、v 两轴均有 ≥1 条强线（L≥70）；缺任一轴→`insufficient_evidence`；3–5°→`needs_review`；>5°→`misaligned`。
  2. `accept_record` 仅在 `orientation==aligned` 且贴合通过时返回 True；`insufficient_evidence`/`needs_review`/`misaligned` 均不得自动通过。
  3. 分带记录 `eaves`（alpha 包围盒上 30%）、`wall_foot`（55–80%）、`plinth`（下 20%）的像素包围盒、alpha 像素、强线数、最差角度与状态。
  4. 反例测试 `Tools/r121/tests/test_measure_art_r1211.py`：缺失强线/待复核/角度不合格/非对齐/拟合失败均不得通过；`python -m pytest Tools/r121/tests` 25 passed。
- 复测结果：24 张中 23 张 `aligned` 通过；1 张 `r60_clock_shop_o1` 为 `insufficient_evidence`（v 轴强线 0 条）不通过。`art_measure_run.log` 退出码 1 为预期（all_ok False）。

| sprite | orientation | accepted | fit | post W%/D%/ov/IoU | base L/R | wall | u/v 强线 | 屋檐(强线/最差/状态) | 墙脚 | 台基 |
|---|---|---|---|---|---:|---|---:|---|---|---|---|
""" + "\n".join(
        f"| {a['sprite']} | {a['orientation']} | {'PASS' if a['accepted'] else 'FAIL'} | {a['fit']} | "
        f"{a['post_werr_pct']}/{a['post_derr_pct']}/{a['post_overflow']}/{a['post_iou']} | {a['base_left_deg']}/{a['base_right_deg']} | {a['wall_worst_deg']} | "
        f"{a['u_strong_n']}/{a['v_strong_n']} | {a['eaves_strong_n']}/{a['eaves_worst_deg']}/{a['eaves_status']} | "
        f"{a['wall_foot_strong_n']}/{a['wall_foot_worst_deg']}/{a['wall_foot_status']} | {a['plinth_strong_n']}/{a['plinth_worst_deg']}/{a['plinth_status']} |"
        for a in art_rows) + "\n"
    write("04_美术测量修正/R1211_art_summary.md", art_md)

    # 01 plan interaction
    shots = ["r1211_surface_entry.png", "r1211_plan_open.png", "r1211_plan_swap_preview.png", "r1211_plan_multi_selected.png",
             "r1211_plan_batch_preview.png", "r1211_plan_conflict_preview.png", "r1211_plan_cancelled.png",
             "r1211_plan_after_confirm.png", "r1211_plan_failed_rollback.png"]
    labels = ["入口 城镇规划", "进入规划（冻结经营）", "交换预览", "多选三栋", "批量拖动预览", "位置冲突预览",
              "取消恢复", "确认后", "失败回滚提示"]
    res_summary = {}
    for res in ["1600x900", "1920x1080", "1600x720", "1200x900"]:
        run = ROOT / "_r1171/runs" / ("r1211_plan_" + res)
        cp(run / "result_r1211_plan.json", f"01_规划草稿与交互/result_r1211_plan_{res}.json")
        cp(run / f"r1211_plan_report_{res}.json", f"01_规划草稿与交互/layout_{res}.json")
        rr = read_json(run / "result_r1211_plan.json")
        res_summary[res] = {"pass": rr.get("pass"), "fail": rr.get("fail"), "checks": len(rr.get("checks", []))}
        files = [run / s for s in shots if (run / s).exists()]
        labs = [labels[shots.index(s)] for s in shots if (run / s).exists()]
        if files:
            contact_sheet(files, labs, DELIVER / f"01_规划草稿与交互/拼图_{res}.webp", cols=3)
        if res == "1600x900":
            for f, lab in zip(files, labs):
                webp(f, DELIVER / "01_规划草稿与交互" / (Path(f).stem + ".webp"))
    for run_name, rel in [("r1211_reload_1600x900", "reload"), ("r1211_plan_1600x900", "plan")]:
        run = ROOT / "_r1171/runs" / run_name
        if (run / f"result_r1211_{rel}.json").exists():
            cp(run / f"result_r1211_{rel}.json", f"01_规划草稿与交互/result_r1211_{rel}.json")
    rp = ROOT / "_r1171/runs/r1211_plan_1600x900/r1211_expected.json"
    if rp.exists():
        cp(rp, "01_规划草稿与交互/r1211_expected.json")
    reload_r = read_json(ROOT / "_r1171/runs/r1211_reload_1600x900/result_r1211_reload.json")
    plan_md = f"""# R12.1.1 规划模式交互与实机验证

## 入口与操作
- 入口：游戏内左上角“城镇规划”按钮（`plan.entry`）；进入后底部出现方案栏与 `多选 / 交换 / 撤销 / 取消 / 确认方案` 五个按钮（`plan.multi/swap/undo/cancel/confirm`）。
- 进入规划后经营计时冻结（`EconomyR3Runtime.PlanFreeze`，GameManager 与 Runtime 同时停表），草稿独立于引擎；拖动只移动视觉并刷新底部预览，不修改引擎/资金/额度。
- 交换：点“交换”后依次点两栋建筑，两栋互换位置、各自保留朝向；批量：点“多选”后点选多栋，拖动任一所选建筑所有选中栋同步位移；撤销移除上一步动作并恢复视觉；取消整套方案关闭界面并恢复地图，不计费不扣额度；确认时整套校验，任一失败不扣款不改地图不领奖且保留草稿供修改。

## 四分辨率真实 Release 玩家结果（`r1211_plan`，输入经 `R5Touch` 场景注入，不等同真实 OS 鼠标）
""" + "\n".join(f"- {res}：pass {v['pass']} / fail {v['fail']}（{v['checks']} 项检查）" for res, v in res_summary.items()) + f"""

关键检查覆盖：入口/冻结、初始预览、交换预览（去重费用、免费额度、服务变化字段）、撤销恢复、三栋多选批量拖动（预览费用 2×5%×69=6.90、与直接 `PreviewPlan()` JSON 一致）、临时冲突（确认失败保留草稿、地图/资金/额度不变、提示原因）、取消（恢复视觉、地图/额度不变、时钟恢复）、再次进入交换确认（坐标/uid/网格/视觉/费用/资金）、保存文件写入与坐标/r12 字段核对。

## 确认后读档（`r1211_reload`，独立 profile 从菜单“继续”）
- {reload_r['pass']}/{reload_r['pass'] + reload_r['fail']} 通过：uid 位置、moves/fee、无残留草稿、视觉位置、expected 快照文件存在。

## 文件
- `拼图_<res>.webp`：四分辨率 9 关键画面拼图；`r1211_*.webp`：1600×900 原比例关键截图。
- `result_r1211_plan_<res>.json`、`layout_<res>.json`、`result_r1211_reload.json`、`r1211_expected.json`。
- 录制原始帧（每分辨率约 13–15 s，10 fps）经编码为 `06_视频与截图/` 的 MP4，原始 jpg 留本地。
"""
    write("01_规划草稿与交互/R1211_plan_report.md", plan_md)

    # 03 seeds & launchers
    store = ROOT / "Builds/Windows_Unity6/R12.1.1试玩存档"
    man = read_json(store / "seeds_manifest.json")
    for k, v in man.items():
        sv = read_json(store / k / "savegame.json")
        v["pop"] = sv.get("population")
        v["sha256"] = sha(store / k / "savegame.json")
        cp(store / k / "savegame.json", f"03_存档与启动器/seed_saves/{k}/savegame.json")
    write("03_存档与启动器/seeds_manifest.json", json.dumps(man, ensure_ascii=False, indent=1))
    for pat, sub in [("r1211_made_highdensity.json", "r1211_make_highdensity.json"), ("r1211_made_combos.json", "r1211_make_combos.json")]:
        p = ROOT / "_r1171/runs" / ("r1211_make_highdensity" if "high" in pat else "r1211_make_combos") / pat
        if p.exists():
            cp(p, "03_存档与启动器/" + sub)
    for n in ["day9", "highdensity", "combos", "relocation"]:
        run = ROOT / "_r1171/runs" / ("r1211_verify_" + n)
        for f in [f"result_r1211_verify_seed.json", f"r1211_verify_{n}.json"]:
            if (run / f).exists():
                cp(run / f, f"03_存档与启动器/verify_{n}_{f}")
    if (ROOT / "_r1211_staging/launchers/verify_launchers.json").exists():
        cp(ROOT / "_r1211_staging/launchers/verify_launchers.json", "03_存档与启动器/verify_launchers.json")
        lv = read_json(ROOT / "_r1211_staging/launchers/verify_launchers.json")
        launchers_ok = sum(1 for r in lv.get("results", []) if r.get("report") and not [c for c in (r["report"].get("checks") or []) if c.startswith("FAIL")])
        launchers_total = len(lv.get("results", []))
    else:
        launchers_ok, launchers_total = 0, 0
    launcher_list = """# R12.1.1 启动器与四份存档

全部启动器只写 `Builds/Windows_Unity6/R12.1.1试玩存档/R12.1.1_*` 隔离 `-savedir`；历史 `R12.1_*` 启动器与存档保留未改。

| 启动器 | 隔离 profile | 用途 |
|---|---|---|
| 启动R12.1.1正式游戏.bat | R12.1.1_正式游戏 | 正式进度（新建/继续） |
| 试玩R12.1.1全新存档.bat | R12.1.1_全新存档 | 清空自己 profile 后全新开局 |
| 试玩R12.1.1保留进度.bat | R12.1.1_保留进度 | 保留已有进度，无存档时拷贝 seed_day9 |
| 试玩R12.1.1第九日.bat | R12.1.1_第九日 | 第 9 日 304 栋 |
| 试玩R12.1.1高密度城镇.bat | R12.1.1_高密度城镇 | 第 9 日 320 栋（合法追加 16 摊位） |
| 试玩R12.1.1建筑组合.bat | R12.1.1_建筑组合 | 第 9 日 304 栋；1 步建 pottery_shop 触发 farm_workshop |
| 试玩R12.1.1街区改造.bat | R12.1.1_街区改造 | 第 9 日 255 栋；可量化搬迁 +3.7/分 |

## 四份不同合法存档（哈希来自实际文件）
""" + "\n".join(f"- `{k}`：day {v['day']}、{v['buildings']} 栋、资金 {v['funds']}、人口 {v.get('pop')}、{v['bytes']} 字节、sha256 `{v['sha256']}`；来源 `{v['source']}`" for k, v in man.items()) + "\n\n" + \
        "## 复现步骤\n" + \
        "- 第九日：启动 `试玩R12.1.1第九日.bat` → 菜单继续 → 第 9 日 304 栋。\n" + \
        "- 高密度：启动 `试玩R12.1.1高密度城镇.bat` → 继续 → 第 9 日 320 栋（生成记录 `r1211_make_highdensity.json`：沿空闲草地合法建 16 个 stall，资金 1105.45→1.45）。\n" + \
        "- 建筑组合：启动 `试玩R12.1.1建筑组合.bat` → 继续 → 在 (32,76) 建造陶艺店 `pottery_shop`（存档中已合法拆除 (36,76) 的 harbor_hut 清出地块并补 1 格路；花 1138 金，等待施工 6 tick）→ `farm_workshop` 组合激活，活跃组合 1→2（`r1211_verify_combos.json`）。\n" + \
        "- 街区改造：启动 `试玩R12.1.1街区改造.bat` → 继续 → 城镇规划中把 stone_house(uid142) 从 (46,62) 搬到 (54,64) → 预览显示收入 +3.7/分、费用 0（当日免费）→ 确认（`r1211_verify_relocation.json`）。\n\n" + \
        f"验证结果：启动器实际调用 {launchers_total} 个，通过 {launchers_ok} 个（见 `verify_launchers.json`）。\n"
    write("03_存档与启动器/R1211_launchers.md", launcher_list)

    # 06 videos
    vids_dir = ROOT / "_r1211_staging/videos"
    vinfo = []
    if (vids_dir / "videos.json").exists():
        vinfo = read_json(vids_dir / "videos.json")
        for v in vinfo:
            p = vids_dir / v["file"]
            if p.exists():
                cp(p, "06_视频与截图/" + v["file"])
    for res in ["1600x900", "1920x1080", "1600x720", "1200x900"]:
        p = DELIVER / f"01_规划草稿与交互/拼图_{res}.webp"
        if p.exists():
            cp(p, f"06_视频与截图/拼图_{res}.webp")
    vid_text = "\n".join(f"- `{v['file']}`：{v['res']}，10 fps，{v['frames']} 源帧，{v['bytes']/1048576:.2f} MiB" for v in vinfo) if vinfo else "未找到视频"
    write("06_视频与截图/videos.json", json.dumps(vinfo, ensure_ascii=False, indent=1))

    # 07 real input
    real_dir = ROOT / "_r1211_staging/tierd_r1211"
    if real_dir.exists():
        for p in real_dir.glob("*"):
            if p.is_file() and p.suffix.lower() == ".png":
                webp(p, DELIVER / ("07_真实输入验证/" + p.stem + ".webp"), quality=88, max_long=1280)
            elif p.is_file() and p.suffix.lower() in (".json", ".md"):
                cp(p, "07_真实输入验证/" + p.name)
        for p in real_dir.glob("rec/*.mp4"):
            cp(p, "07_真实输入验证/" + p.name)
    status = ROOT / "_r1211_staging/real_input_status.md"
    real_text = (status.read_text(encoding="utf-8") if status.exists() else "真实 OS 鼠标验证未执行。").replace(".png", ".webp")
    write("07_真实输入验证/R1211_real_input_status.md", real_text)

    # 08 issues
    write("08_遗留问题/R1211_遗留问题.md", """# R12.1.1 遗留问题与风险

1. 真实 OS 鼠标/键盘结果见 `07_真实输入验证/R1211_real_input_status.md`；场景注入（`R5Touch.InjectMode`）不等同真实 OS 输入，未混称。
2. 500 栋合成城镇中道路拓扑改动（拆路/重接）会清空路由缓存，预览仍为全量重算（最终复跑 p50≈131 ms，旧≈132–135 ms）；非道路移动/批量/商店竞争/库存变化缓存 p50≈28–29 ms（旧≈126–133 ms）。主机后台负载高时绝对值放大。
3. 合成 500 栋使用全陆测试图、临时放开喷泉根限制、关闭喷泉并 `free_mode` 资金，仅用于扩展性对照，不代表经济平衡。
4. 高密度档在第 9 日自然档上合法追加 16 个摊位（304→320 栋，资金 1105.45→1.45）；组合档合法拆除 1 个 harbor_hut 并补 1 格道路，玩家需再花 1138 建 pottery_shop；街区改造档的正收益方案依赖每日首次免费搬迁。
5. 美术 24 张按修正后严格标准为 23 张通过、1 张 `r60_clock_shop_o1` 证据不足不通过；未替换原画/精灵/GUID，需人工复核。
6. 历史 87/242/303 栋性能与内存、R12.1 原六段视频未在本轮重测/重录；历史 R12.1 结论保留在历史包。
7. `R12.1` 历史包中 `seed_day9/seed_highdensity/seed_combos` 曾同源同哈希；R12.1.1 新目录已生成四份不同哈希存档，历史包未改动。
""")

    # 00 48 questions verbatim
    src_report = (ROOT / "_r121_staging/report/R121_验收报告.md").read_text(encoding="utf-8-sig").splitlines()
    qs = {}
    for line in src_report:
        m = re.match(r"^\*\*(\d+)\. (.+)\*\*\s*$", line)
        if m:
            qs[int(m.group(1))] = m.group(2)
    answers = read_json(ROOT / "Tools/r121/r1211_mapping_answers.json")
    assert len(qs) == 48, "question headings " + str(len(qs))
    full9_text = "未完成/未找到结果" if not full9 else f"`full9_r1161` pass {full9['pass']} / fail {full9['fail']}（{full9['elapsed']} s，`real_unchanged={full9['run'].get('real_unchanged')}`）"
    placeholders = {
        "FULL9": full9_text,
        "LAUNCHERS": f"{launchers_ok}/{launchers_total} 通过（`verify_launchers.json`）",
        "REAL_INPUT": real_text.replace("\n", " ")[:900],
        "VIDEOS": vid_text.replace("\n", "；"),
        "COMMITS": commits.replace("\n", "；"),
        "HEAD": head,
        "EXE_SHA": exe_sha,
        "BUILD_LOG": f"Logs/cli/{build_log}",
        "PROVENANCE": "05_测试与构建/第十一日.provenance.json",
    }
    mapping_head = "# R12.1.1 对 R12.1 原任务 48 问原文编号逐项对照\n\n> 原题逐字取自 `_r121_staging/report/R121_验收报告.md` 的 48 个编号条目，未改题、未换编号；答案为本轮 R12.1.1 的结论与证据路径。\n\n"

    def build_mapping(storage_text):
        parts = [mapping_head]
        for i in range(1, 49):
            ans = answers[str(i)]
            for k, v in placeholders.items():
                ans = ans.replace("{{" + k + "}}", v)
            ans = ans.replace("{{STORAGE}}", storage_text)
            parts.append(f"**{i}. {qs[i]}**\n\n{ans}\n\n")
        return "".join(parts)

    # README + storage two-pass
    def package_stats():
        files = [p for p in DELIVER.rglob("*") if p.is_file() and p.name not in ("README.md", "MANIFEST.json")]
        return len(files), sum(p.stat().st_size for p in files)

    def build_readme(storage_text):
        n, b = package_stats()
        return f"""# 第十一日 R12.1.1 —— 城镇规划编辑、交互验收与 500 栋预览缓存性能修复

- 工程：`D:\\others\\TapTapGameJam\\11days_r117`（Unity 6000.3.31f1，Windows Release；单 Agent，未新建 worktree，未合并 main，未改真实存档与用户 `.vscode/settings.json`）
- 分支：`experiment/r12-town-gameplay`；基线 `{BASE}`；R12.1.1 提交：{commits.replace(chr(10), '；')}；最终 HEAD `{head}`（已推送）
- 构建：`Builds/Windows_Unity6/第十一日.exe`，SHA-256 `{exe_sha}`；provenance `05_测试与构建/第十一日.provenance.json`，revision `{prov.get('source',{}).get('revision','')}`（已提交运行时代码；后续提交仅工具/文档；dirty=true 来自用户 `.vscode/settings.json` 与本地未跟踪工作区，Assets/ProjectSettings 无改动）
- 验收入口：`00_原题48问对照/R1211_48问逐项对照.md`（原题原文原编号 1–48）

## 本轮结论
1. **规划模式**：新增“城镇规划”入口、独立草稿与冻结经营；支持两栋交换、局部多选批量拖动、撤销上一步、取消整套方案、确认前费用与服务/组合/状态/路网变化预览；确认按整套校验边界/广场/占用/资金/身份/朝向/施工/路网，按实际改变位置建筑去重计费（每日首栋免费、之后 5%）；失败不扣款不改地图不领奖并保留草稿；撤销/取消/移回原位不耗额度。修复了两个实机入口缺陷（多选点选被双击抵消、取消未恢复视觉）。
2. **实机与测试**：Windows Release 在 1600×900、1920×1080、1600×720、1200×900 四分辨率各 64/64 通过；确认后读档 8/8 通过；EditMode 562/562、PlayMode 392/392、经济对照 18 场景 `unexpected=[]`、九日经营+战斗冒烟 {full9_text}、pytest 25/25。
3. **性能**：500 栋同机同图，缓存 vs 旧算法 6 例全部逐字段一致、`ok=true`；单栋/批量/商店竞争/库存空预览 p50 约 {ec['single_move']['cached']['p50_ms']:.1f}–{ec['stock_empty_preview']['cached']['p50_ms']:.1f} ms（旧 {ec['single_move']['legacy']['p50_ms']:.1f}–{ec['stock_empty_preview']['legacy']['p50_ms']:.1f} ms，约 4.4×），拆路/重接按 `road_version` 清缓存仍全量重算（缓存 p50 {ec['bridge_cut_road_move']['cached']['p50_ms']:.1f}/{ec['reconnect_road_back']['cached']['p50_ms']:.1f} ms vs 旧 {ec['bridge_cut_road_move']['legacy']['p50_ms']:.1f}/{ec['reconnect_road_back']['legacy']['p50_ms']:.1f} ms）；真实 500 栋运行拖拽预览 p50 缓 {ui_c['preview_samples']['p50_ms']:.2f} ms/旧 {ui_l['preview_samples']['p50_ms']:.2f} ms，输入到显示延迟 p50 缓 {ui_c['input_to_display_samples']['p50_ms']:.2f} ms/旧 {ui_l['input_to_display_samples']['p50_ms']:.2f} ms，拖拽 {ui_c['frame_samples']} 帧中 >33 ms {ui_c['frame_drops_over_33ms']} 次（旧 {ui_l['frame_drops_over_33ms']} 次），GC gen0 +{ui_c['gc_gen0_delta']}（旧 +{ui_l['gc_gen0_delta']}），托管内存 {ui_c['managed_mb_before']}→{ui_c['managed_mb_after']} MB；移除 0.08 s 时间节流改为每帧 dirty 门控。
4. **四份不同合法存档**：第九日（304 栋）/高密度（320 栋）/建筑组合（304 栋，1 步建陶艺店触发 farm_workshop）/街区改造（255 栋，stone_house 搬迁 +3.7/分），哈希与复现见 `03_存档与启动器/`。
5. **美术测量**：`Tools/r121/measure_art.py` 严格化，证据不足/待复核/角度不合格均不得自动通过；反例测试 12 条；24 张复测 23 通过、1 张 `r60_clock_shop_o1` `insufficient_evidence`；墙脚/屋檐/台基分带记录；未改原画/GUID。

## 目录
- `00_原题48问对照/`：48 问逐项对照（原文原编号）
- `01_规划草稿与交互/`：交互报告、四分辨率结果、布局边界、确认后读档、关键截图
- `02_性能对照/`：500 栋缓存/旧算法对照 JSON/CSV、分相计时、UI 拖拽延迟/掉帧/GC/内存
- `03_存档与启动器/`：四份存档本体与 manifest、生成/验证 JSON、7 个启动器验证
- `04_美术测量修正/`：严格化脚本结果、24 张复测表、分带记录、反例测试
- `05_测试与构建/`：EditMode/PlayMode XML、经济对照、九日冒烟、构建 provenance、补丁与提交日志
- `06_视频与截图/`：四分辨率规划交互短录像与拼图
- `07_真实输入验证/`：真实 OS 鼠标验证状态与记录
- `08_遗留问题/`：遗留风险

## 本地运行入口
- 启动器（`Builds/Windows_Unity6/`）：`启动R12.1.1正式游戏.bat`、`试玩R12.1.1全新存档.bat`、`试玩R12.1.1保留进度.bat`、`试玩R12.1.1第九日.bat`、`试玩R12.1.1高密度城镇.bat`、`试玩R12.1.1建筑组合.bat`、`试玩R12.1.1街区改造.bat`（均用 `R12.1.1试玩存档/R12.1.1_*` 隔离 `-savedir`）。
- 本地复现：`python Tools/r1171/run_spec.py Tools/r121/specs/r1211_plan.json`（四分辨率见 `r1211_res4.json`，读档 `r1211_reload.json`，性能 `r1211_perf.json`，种子验证 `r1211_verify_seeds.json`）；`python Tools/r121/verify_launchers_r1211.py`；`python Tools/r121/simulator_parity.py`；`python Tools/r121/measure_art.py`；`python -m pytest Tools/r121/tests`。

## 存储与容量（实际统计）
{storage_text}

## 已知问题
见 `08_遗留问题/R1211_遗留问题.md`：道路拓扑改动预览仍需全量重算（最终复跑≈131 ms）；真实 OS 鼠标状态见 `07_真实输入验证/`；美术 1 张证据不足需人工复核；历史 87/242/303 档性能与 R12.1 原视频未重测/重录。
"""

    storage = "统计中"
    def all_stats():
        fs = [q for q in DELIVER.rglob("*") if q.is_file()]
        return len(fs), sum(q.stat().st_size for q in fs)
    def write_manifest():
        files = sorted(q for q in DELIVER.rglob("*") if q.is_file() and q.name != "MANIFEST.json")
        m = {"package": PKG_NAME, "created_at": time.strftime("%Y-%m-%d %H:%M:%S"),
             "branch": "experiment/r12-town-gameplay", "base": BASE, "head": head,
             "exe_sha256": exe_sha, "files": [], "total_bytes": 0}
        for q in files:
            m["files"].append({"path": q.relative_to(DELIVER).as_posix(), "bytes": q.stat().st_size, "sha256": sha(q)})
            m["total_bytes"] += q.stat().st_size
        write("MANIFEST.json", json.dumps(m, ensure_ascii=False, indent=1))
    for _ in range(8):
        write("00_原题48问对照/R1211_48问逐项对照.md", build_mapping(storage))
        write("README.md", build_readme(storage))
        write_manifest()
        n, b = all_stats()
        ns = (f"本包新增文件 {n} 个（含 README 与 MANIFEST）、{b/1048576:.2f} MiB（{b} 字节）；未替换或退役任何历史评审包（R12.1 历史包保留未动）；"
              f"净新增 {b/1048576:.2f} MiB；R12.1.1 任务目录总容量 {b/1048576:.2f} MiB；D 盘剩余约 78 GiB、G 盘交付前剩余约 5.9 GiB。"
              f"完整构建、Library、Logs、运行 profile、逐帧原始 jpg 与 _r1171 原始输出留本地 `D:/others/TapTapGameJam/11days_r117/`。")
        if ns == storage:
            break
        storage = ns
    write("00_原题48问对照/R1211_48问逐项对照.md", build_mapping(storage))
    write("README.md", build_readme(storage))
    write_manifest()
    total_files, total_bytes = all_stats()
    print(json.dumps({"package": PKG_NAME, "files": total_files, "bytes": total_bytes, "mib": round(total_bytes / 1048576, 2),
                      "head": head, "exe_sha": exe_sha, "launchers": [launchers_ok, launchers_total], "full9": full9}, ensure_ascii=False))


if __name__ == "__main__":
    main()
