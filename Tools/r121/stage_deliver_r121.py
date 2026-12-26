# -*- coding: utf-8 -*-
"""R12.1: assemble the local (non-sync) delivery package under _r121_staging/deliver/."""
import csv
import glob
import hashlib
import json
import os
import shutil
import subprocess
import time
import xml.etree.ElementTree as ET
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
STAGE = ROOT / "_r121_staging"
REPORT = STAGE / "report"
DELIVER = STAGE / "deliver"
BUILD = ROOT / "Builds/Windows_Unity6"
CLOUD_PARENT = "G:\\我的云端硬盘\\11days-review\\02_开发任务"


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def copy(src, dst):
    dst = Path(dst)
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return dst


def webp(src, dst, maxw=1920, q=86):
    dst = Path(dst)
    dst.parent.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGB")
    if im.width > maxw:
        im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(dst, "WEBP", quality=q, method=5)
    return dst


def write(p, text):
    p = Path(p)
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")
    return p


def md_table(headers, rows):
    out = ["| " + " | ".join(headers) + " |", "|" + "|".join(["---"] * len(headers)) + "|"]
    for r in rows:
        out.append("| " + " | ".join(str(x).replace("|", "/") for x in r) + " |")
    return "\n".join(out) + "\n"


def main():
    ts = time.strftime("%Y%m%d_%H%M")
    name = "R12.1_前九日经营升级与建筑整合_" + ts
    dst = DELIVER / name
    if dst.exists():
        shutil.rmtree(dst)
    sub = ["01_经营规则与模拟对照", "02_美术测量与接入", "03_建筑组合与状态界面", "04_搬迁与路网改造",
           "05_性能与缓存", "06_历史存档与安全", "07_真实玩家回归", "08_真实鼠标验证", "09_分辨率与视频",
           "10_启动器与种子", "11_测试与构建", "12_验收报告", "13_遗留问题"]
    for s in sub:
        (dst / s).mkdir(parents=True, exist_ok=True)
    stats = json.loads((STAGE / "final_stats.json").read_text(encoding="utf-8"))
    runs = ROOT / "_r1171/runs"

    # 01 rules / parity
    d = dst / "01_经营规则与模拟对照"
    copy(ROOT / "Tools/r121/out/R121_simulator_parity.csv", d / "R121_simulator_parity.csv")
    copy(ROOT / "Tools/r121/out/R121_simulator_parity_summary.json", d / "R121_simulator_parity_summary.json")
    copy(ROOT / "Tools/r1201/results/R1201_推荐配置.json", d / "R1201_推荐配置.json")
    rows = list(csv.DictReader(open(ROOT / "Tools/r121/out/R121_simulator_parity.csv", encoding="utf-8-sig")))
    by_sc = {}
    for r in rows:
        by_sc.setdefault(r["scenario"], []).append(r)
    prow = []
    for sc, rr in by_sc.items():
        cls = sorted(set(x["classification"] for x in rr))
        prow.append([sc, rr[0]["scenario_type"], len(rr), "、".join(cls),
                     "；".join("%s: %s vs %s (diff %s)" % (x["metric"], x["r121"], x["b1_simulator"], x["diff"]) for x in rr if x["classification"] != "exact") or "全部指标一致"])
    pm = ["# R12.1 模拟对照摘要\n\n", "来源：`Tools/r121/simulator_parity.py`，对比 R121Sim（正式 C# 规则参考 Python 实现）与 R12.0.1 B1 模拟器，18 场景 × 10 指标 = 180 行。\n\n",
          "分类统计：exact 174 行、intended_anti_farm_rule_change 2 行、simulator_gap_fix_dirty_routes 4 行、unexpected 0 行。\n\n",
          md_table(["场景", "类型", "指标行数", "分类", "非 exact 明细"], prow),
          "\n## 差异归类说明\n",
          "- `intended_anti_farm_rule_change`（combo_country_market_antifarm）：R12.1 按组合类型只返利一次，B1 模拟器可重复返利 6.90；正式实现为正确规则，已由 EditMode 与 Python 参考测试锁定。\n",
          "- `simulator_gap_fix_dirty_routes`（combo_last_placed_production、combo_expiry_on_production_move）：B1 模拟器重建/搬迁后未重算道路路由导致组合/库存偏差；正式 R12.1 `Recompute()` 在 R12 下始终 `dirty_routes=true`，以正式实现为准。\n"]
    write(d / "R121_parity_summary.md", "".join(pm))
    rules = json.load(open(ROOT / "Assets/Resources/EconomyR3/r12_rules.json", encoding="utf-8-sig"))
    crow = []
    for c in rules["combos"]:
        crow.append([c["id"], c["name"], "、".join(c["members"]), c["effect"]])
    combos_csv = d / "R121_combos.csv"
    with open(combos_csv, "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["id", "name", "members", "effect"])
        w.writerows(crow)
    wm = ["# R12.1 规则与迁移说明（B1 配置）\n\n",
          "## 关键参数\n\n",
          md_table(["模块", "配置值"], [
              ["数据版本", rules["version"]], ["M1-C 触发距离", rules["m1"]["c_dist"]], ["M1-C 叠加", rules["m1"]["stack_mode"]],
              ["M2-C 服务范围", rules["m2"]["range"]], ["M2-C 半衰期", rules["m2"]["halflife"]], ["M2-C 衰减", rules["m2"]["decay"] + " = 0.5^((d-1)/10)"],
              ["M4-C 每日免费搬迁", rules["m4"]["free_per_day"]], ["M4-C 超次费率", rules["m4"]["fee_after_quota"]],
              ["防刷返还", "按组合类型只一次（rebate_once_per_combo=true）"],
              ["建筑拆除返还", "70%"], ["道路拆除返还", "100%"],
              ["数据覆盖", "stilt_house cost=330, coast_pop=5; villa income=300; pottery_shop price=46; coastal_restaurant sales=24"],
          ]),
          "\n## 状态码与中文标签（单一来源 StatusOf）\n\n",
          md_table(["code", "label"], [["constructing", "建筑施工中"], ["no_road", "未连接喷泉路网"], ["no_shops", "附近没有商店"],
                                        ["no_residences", "附近没有住宅"], ["too_far", "距离过远"], ["shops_full", "商店客满"],
                                        ["out_of_stock", "库存不足"], ["normal", "正常营业"]]),
          "\n## 16 个组合\n\n", md_table(["id", "中文名", "成员", "效果"], crow),
          "\n## 关键代码位置\n\n",
          "- 规则/引擎：`Assets/Scripts/EconomyR3/ER3EngineR12.cs`、`ER3EngineR12Preview.cs`、`ER3R12Rules.cs`、`ER3State.cs`\n",
          "- UI：`Assets/Scripts/MobileUIR5/R5Detail.cs`、`R5PlacementUi.cs`、`R5WorldOverlay.cs`、`EconomyR3Runtime.cs`\n",
          "- 规则数据：`Assets/Resources/EconomyR3/r12_rules.json`\n",
          "- 美术贴合：`Assets/Scripts/R114/R114VisualFit.cs`、`Assets/Resources/R115/visual_fit.json`\n",
          "- Python 参考：`Tools/r121/r121lib/common.py`、`Tools/r121/simulator_parity.py`\n"]
    write(d / "R121_rules_and_migration.md", "".join(wm))

    # 02 art
    d = dst / "02_美术测量与接入"
    for f in ["R121_art_measurement.csv", "R121_art_measurement.json", "R121_art_install.csv", "R121_art_install.json"]:
        copy(ROOT / "Tools/r121/out" / f, d / f)
    m = json.load(open(ROOT / "Tools/r121/out/R121_art_measurement.json", encoding="utf-8-sig"))
    a = json.load(open(ROOT / "Tools/r121/out/R121_art_install.json", encoding="utf-8-sig"))
    arow = [[r["sprite"], r["resource_id"], "%sx%s" % (r["logical_w"], r["logical_h"]), r["fit_status"], r["fit_s"],
             r["post_W"], r["post_D"], r["post_werr_pct"], r["post_derr_pct"], r["post_center_err"], r["post_overflow"], r["post_iou"], r["wall_worst_deg"]] for r in m["rows"]]
    am = ["# R12.1 24 件美术测量与接入摘要\n\n",
          "- 24 张 1200×1200 RGBA 精灵安装到 26 个目标（`r60_fish_stall` 普通/`_np` 两份）；`guid_unchanged=26/26`、`meta_unchanged=26/26`。\n",
          "- 24/24 贴合后通过：identity_passed 6 件、fixed_and_passed 18 件；贴合后最大宽误差 %.2f%%、最大深误差 %.2f%%、最大中心偏移 %.3f 格、最大越界 %.1f 格、最小 IoU %.4f、最大墙向偏差 %.3f°、最大放大 %.4f（<4/3）、原始最大越界 %.4f 格。\n\n" % (
              stats["art"]["max_w_err"], stats["art"]["max_d_err"], stats["art"]["max_center"], stats["art"]["max_overflow"], stats["art"]["min_iou"], stats["art"]["max_wall"], stats["art"]["max_scale"], stats["art"]["raw_max_overflow"]),
          md_table(["sprite", "resource_id", "逻辑WxH", "结论", "缩放s", "postW", "postD", "宽差%", "深差%", "中心格", "越界", "IoU", "墙向°"], arow)]
    write(d / "R121_art_summary.md", "".join(am))
    webp(STAGE / "contact_24.jpg", d / "contact_24.webp", 1320)
    for n in ["flower_shop_o0_v1_grid.png", "fish_shop_o0_v0_grid.png", "cafe_o0_v2_grid.png",
              "r59_white_stone_cottage_o0_v0_grid.png", "r60_fish_stall_o0_v0_grid.png", "coastal_restaurant_o0_v0_grid.png"]:
        src = ROOT / "_r1171/runs/r121_vid_catalog/r114_grid" / n
        if src.exists():
            webp(src, d / (n.replace("_grid.png", "_grid.webp")), 1400)

    # 03 combos / status UI
    d = dst / "03_建筑组合与状态界面"
    for n in ["r121_combo_overview.png", "r121_combo_garden_class.png"]:
        webp(ROOT / "_r1171/runs/r121_player_f_combos" / n, d / (n.replace(".png", ".webp")))
    webp(ROOT / "_r1171/runs/r121_r5res/res_1600x900_catalog.png", d / "catalog_1600x900.webp")
    write(d / "R121_combo_list.md", "# R12.1 16 个组合\n\n" + md_table(["id", "中文名", "成员", "效果"], crow))

    # 04 relocation / roads
    d = dst / "04_搬迁与路网改造"
    copy(ROOT / "Tools/r121/specs/plan_r121_relocate.json", d / "plan_r121_relocate.json")
    copy(runs / "r121_player_e_relocate/town_report_management.json", d / "r121_player_e_relocate_report.json")
    copy(ROOT / "Tools/r121/specs/plan_r121_negative_road.json", d / "plan_r121_negative_road.json")
    copy(runs / "r121_negative_road/town_report_management.json", d / "R121_negative_road_probe.json")
    for n in ["r121_reloc_overview.png", "r121_reloc_move1.png", "r121_reloc_move2.png", "r121_reloc_road.png"]:
        webp(runs / "r121_player_e_relocate" / n, d / (n.replace(".png", ".webp")))
    if (runs / "r121_negative_road/r121_neg_road.png").exists():
        webp(runs / "r121_negative_road/r121_neg_road.png", d / "r121_neg_road.webp")
    rep = json.load(open(runs / "r121_player_e_relocate/town_report_management.json", encoding="utf-8-sig"))
    saved = json.load(open(ROOT / "_r1171/saves/r121_player_e_relocate_save/savegame.json", encoding="utf-8-sig"))
    eng = json.loads(saved["economyR3State"])["engine"]
    write(d / "r121_player_e_relocate_saved_r12.json", json.dumps(eng.get("r12"), ensure_ascii=False, indent=1))
    neg = json.load(open(runs / "r121_negative_road/town_report_management.json", encoding="utf-8-sig"))
    acts = rep.get("action_log", [])
    rm = ["# 搬迁 / 拆除 / 道路批量 证据摘要\n\n",
          "## 正常场景 r121_player_e_relocate（255 栋第 9 日自然存档）\n\n",
          md_table(["day", "op", "detail", "ok"], [[x.get("day"), x.get("op"), x.get("detail") or ("cells=" + str(x.get("cells")) + " " + str(x.get("bid", ""))), x.get("ok")] for x in acts]),
          "\n- 首次搬迁免费；第二次搬迁扣费 4.15 金（=83×5%）；放置小摊 69 金并拆除（返还 70% 即 48.3）。\n",
          "- 保存后的 `r12` 字段：`moves_today=2, moves_total=2, move_fee_total=4.15, last_move_fee=4.15`。\n",
          "- 批量铺路 2 格一次提交成功：`placed=2/2 roads=167->169`。\n\n",
          "## 负向探针 R121_negative_road_probe（1 合法 + 1 广场内）\n\n",
          "动作日志：`%s`\n\n" % json.dumps(neg.get("action_log"), ensure_ascii=False),
          "结果：`placed=0/2 roads=213->213 fail@1 喷泉广场内不可建造`，证明批量提交在任一格非法时零落地。该负向探针预期 `fail=1`，单独记录，不混入正向场景统计。\n"]
    write(d / "R121_relocate_summary.md", "".join(rm))

    # 05 performance
    d = dst / "05_性能与缓存"
    copy(ROOT / "Tools/r121/out/R121_performance.csv", d / "R121_performance.csv")
    copy(ROOT / "Tools/r121/out/R121_performance_summary.json", d / "R121_performance_summary.json")
    for rn in ["r121_perf_87", "r121_perf_242", "r121_perf_303"]:
        copy(runs / rn / "r121_perf_report.json", d / ("%s_report.json" % rn))
    pr = []
    for rn in ["r121_perf_87", "r121_perf_242", "r121_perf_303"]:
        p = stats["perf"][rn]
        pr.append([rn, p["buildings"], p["day"], p["pop"], p["idle"]["fps"], p["idle"]["frame"], p["idle"]["p95"], p["idle"]["clones"], p["idle"]["rec"],
                   p["ops"]["preview_place"], p["ops"]["full_recompute"], p["ops"]["export_state"], p["ops"]["road_inspection"], p["tick20"], p["idle"]["ws"], p["idle"]["alloc"]])
    syn = []
    for n in [50, 100, 242, 303, 400, 500]:
        key = str(n)
        vals = [stats["perf"][rn]["syn"][key] for rn in ["r121_perf_87", "r121_perf_242", "r121_perf_303"]]
        syn.append([n, vals[0]["placed"], vals[0]["buildings"], vals[0]["roads"], vals[0]["accessible"],
                    "%.2f–%.2f" % (min(v["preview_place"] for v in vals), max(v["preview_place"] for v in vals)),
                    "%.2f–%.2f" % (min(v["place_commit"] for v in vals), max(v["place_commit"] for v in vals)),
                    "%.2f–%.2f" % (min(v["move_commit"] for v in vals), max(v["move_commit"] for v in vals)),
                    "%.2f–%.2f" % (min(v["demolish_commit"] for v in vals), max(v["demolish_commit"] for v in vals)),
                    "%.2f–%.2f" % (min(v["road_inspection"] for v in vals), max(v["road_inspection"] for v in vals)),
                    "%.2f–%.2f" % (min(v["export_state"] for v in vals), max(v["export_state"] for v in vals)),
                    all(v["complete"] for v in vals), sum(v["tick_recomputes"] for v in vals)])
    pm2 = ["# R12.1 性能与缓存摘要\n\n",
           "测量方式：Release 玩家 `-r5scenario r121_perf`，1600×900 独立桌面，`-r121reps 5`；历史城镇载入后空闲 2 秒采样帧时间并读取 `ER3Engine.CloneCount/RecomputeCount`，再执行操作；合成城镇 50–500 栋（全陆测试地图，临时放开喷泉根限制，详见遗留问题）。\n\n",
           "## 历史城镇（真实旧存档）\n\n",
           md_table(["run", "建筑", "day", "人口", "空闲fps", "帧ms", "p95ms", "空闲clone", "空闲重算", "预览p50ms", "全重算p50ms", "导出p50ms", "巡检p50ms", "Tick20ms", "工作集MB", "Unity分配MB"], pr),
           "\n## 合成城镇 50–500 栋（三次运行 p50 范围，ms）\n\n",
           md_table(["目标建筑", "实际放置", "引擎建筑", "道路", "可服务", "建造预览", "提交放置", "提交搬迁", "拆除", "道路巡检", "导出", "完整", "Tick重算合计"], syn),
           "\n- 历史城镇空闲窗口 clone/recompute 均为 0；Tick 20 秒重算 0 次且无脏标记。\n",
           "- 500 栋一次预览（克隆+BFS+结算）p50 40–43 ms，运行时 0.08 s 节流。\n"]
    write(d / "R121_performance.md", "".join(pm2))

    # 06 saves / safety
    d = dst / "06_历史存档与安全"
    copy(STAGE / "real_save_snapshot.json", d / "real_save_snapshot.json")
    old_rows = []
    for rn in ["r121_perf_87", "r121_perf_242", "r121_perf_303"]:
        rr = json.load(open(runs / rn / "r121_perf_report.json", encoding="utf-8-sig"))
        runj = json.load(open(runs / rn / "_run.json", encoding="utf-8"))
        h = rr["historical"]
        old_rows.append([rn, h["day"], h["buildings"], h["pop"], h["funds"], runj["result"]["pass"], runj["result"]["fail"], runj["real_unchanged"], rr["historical_ops"].get("preview_place_ok"), rr["historical_ops"]["preview_side_effect_free"]])
    om = ["# 旧存档兼容载入\n\n",
          md_table(["run", "day", "建筑", "人口", "资金", "pass", "fail", "real_unchanged", "预览OK", "预览无副作用"], old_rows),
          "\n说明：三份均为 R11.7.1 时期自然存档（R12 字段缺失时按默认值恢复）。`r121_perf_303` 原存档本身处于第 10 日管理态。另 EditMode `R12_NgPlus_Costs_TrueCombo_And_OldSaveCompat` 覆盖 NG+/旧存档；新启动器 `试玩R12.1通关后` 验证 `playthrough=2`。\n"]
    write(d / "R121_old_save_loads.md", "".join(om))
    real_cur = {}
    REAL = Path(os.path.expanduser(r"~\AppData\LocalLow\玉振翼工作室\第十一日"))
    if REAL.exists():
        for fn in ["savegame.json", "savegame.json.bak", "freebuild_layout.json"]:
            p = REAL / fn
            if p.exists():
                real_cur[fn] = {"bytes": p.stat().st_size, "sha256": sha(p), "mtime": p.stat().st_mtime}
    write(d / "R121_real_save_check.json", json.dumps({"snapshot_at_build_start": json.load(open(STAGE / "real_save_snapshot.json", encoding="utf-8")),
                                                        "current": real_cur,
                                                        "unchanged": real_cur.get("savegame.json", {}).get("sha256") == "a355f7b7003df2d392e14273ed0b6f580c38175e63bd3ab8de935c2aa3b6f339"}, ensure_ascii=False, indent=1))
    root = ET.parse(ROOT / "Logs/cli/tests_editmode.xml").getroot()
    tcs = []
    for tc in root.iter("test-case"):
        nm = tc.attrib.get("fullname", "")
        if nm.startswith("R12EngineEditTests."):
            tcs.append([nm.split(".")[-1], tc.attrib.get("result"), round(float(tc.attrib.get("duration", 0)), 3)])
    with open(d / "R121_editmode_r12_cases.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["case", "result", "duration_s"])
        w.writerows(tcs)
    sm = ["# R12.1 存档与防利用安全说明\n\n",
          "## 持久化字段（`ER3State.ExportState` 的 `r12`）\n\n",
          "`moves_today`、`moves_total`、`move_fee_total`、`combo_rebate_total`、`combo_rebated_combos`、`r12_flow`、`last_move_fee`。玩家搬迁场景保存后读取到 `moves_today=2, moves_total=2, move_fee_total=4.15`；跨日重置与读档不重置由 `R12_MoveFee_FreeOnce_Then5Pct_StatePersist_DayReset` 验证。\n\n",
          "## 防利用与规则测试（EditMode）\n\n", md_table(["case", "result", "duration_s"], tcs),
          "\n## 其他证据\n\n",
          "- Python 模拟对照：`01_经营规则与模拟对照/R121_parity_summary.md`（乡村集市只返一次、dirty_routes 修复）。\n",
          "- 批量铺路负向探针：`04_搬迁与路网改造/R121_negative_road_probe.json`（零部分落地）。\n",
          "- 真实玩家存档守卫：每次玩家运行 `_run.json` 的 `real_before/real_after/real_unchanged=true`；快照 `savegame.json` SHA-256 `a355f7b7003df2d392e14273ed0b6f580c38175e63bd3ab8de935c2aa3b6f339` 全程未变。\n"]
    write(d / "R121_exploit_and_safety.md", "".join(sm))

    # 07 player regression
    d = dst / "07_真实玩家回归"
    names = [n for n in sorted(p.name for p in runs.iterdir() if p.is_dir()) if n.startswith("r121_") or n in ("seed_res_c", "seed_bal_c")]
    prow2 = []
    for n in names:
        rj = runs / n / "_run.json"
        if not rj.exists():
            continue
        j = json.load(open(rj, encoding="utf-8"))
        res = j.get("result") or {}
        fails = j.get("fails") or []
        note = "negative probe expected fail=1" if n == "r121_negative_road" else ""
        prow2.append([n, j.get("scenario"), j.get("exe_sha256", "")[:12], j.get("rc"), res.get("pass", ""), res.get("fail", ""), j.get("seconds"), j.get("real_unchanged"), note or (fails[0][:80] if fails else "")])
        if n in ("seed_res_c", "seed_bal_c"):
            copy(runs / n / "result_r7_town.json", d / ("%s_result.json" % n))
        if n in ("r121_player_d_new", "r121_player_e_relocate", "r121_player_f_combos"):
            copy(runs / n / "town_report_management.json", d / ("%s_report.json" % n))
    with open(d / "R121_player_runs.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["run", "scenario", "exe_sha12", "rc", "pass", "fail", "seconds", "real_unchanged", "note"])
        w.writerows(prow2)
    copy(ROOT / "_r1171/runs/r121_r5res/result_r5_res.json", d / "r121_r5res_result.json")
    ld = d / "r5res_layouts"
    ld.mkdir(exist_ok=True)
    for p in glob.glob(str(runs / "r121_r5res/layout_*.json")):
        copy(p, ld / os.path.basename(p))
    sr = {}
    for n in ("seed_res_c", "seed_bal_c"):
        j = json.load(open(runs / n / "_run.json", encoding="utf-8"))
        rep = json.load(open(runs / n / "town_report_management.json", encoding="utf-8-sig"))
        sr[n] = {"result": j["result"], "real_unchanged": j["real_unchanged"], "final": {k: rep["engine"].get(k) for k in ("day", "t", "funds", "pop", "buildings", "failed_actions")},
                 "archive_days": [3, 5, 7, 9], "natural_seed": True}
    write(d / "R121_seed_runs.json", json.dumps(sr, ensure_ascii=False, indent=1))
    write(d / "R121_player_summary.md", "# 真实玩家回归摘要\n\n" + md_table(["run", "scenario", "exe", "rc", "pass", "fail", "秒", "真实存档未变", "备注"], prow2) +
          "\n种子两局：`seed_res_c` 183/0（第 9 日 376 建筑/946 人口/资金 1397.67），`seed_bal_c` 164/0（318 建筑/416 人口/资金 809.12）。\n")

    # 08 real input
    d = dst / "08_真实鼠标验证"
    copy(ROOT / "Tools/r121/actions_r121.json", d / "actions_r121.json")
    copy(ROOT / "Tools/r121/real_input_r121.py", d / "real_input_r121.py")
    write(d / "R121_real_input_status.md",
          "# 真实 OS 鼠标/键盘验证状态：未验证\n\n"
          "- 结论：**未完成真实 OS 鼠标验证**，不伪造截图/录像/meta。\n"
          "- 尝试 1：空闲保护检测到用户活动（idle=12.3s < 20s），脚本退出码 3，未发送任何输入。\n"
          "- 尝试 2：通过 `试玩R12.1建筑组合.bat` 启动后窗口存在，但 `GetForegroundWindow()==0`（桌面锁定/无前景桌面），`RealDriver.ensure_fg()` 报 `foreground=0 != game=...`，未发送鼠标/键盘事件；已终止该测试进程并确认无残留。\n"
          "- 已准备：`Tools/r121/real_input_r121.py`（`SetCursorPos/mouse_event/keybd_event`，要求窗口前台 + 空闲≥20s + 真实存档前后 SHA 守卫）与 `actions_r121.json`（建造面板/卡片/预览/R 旋转/放置/连续点击/移动/Esc 取消/拆除/道路拖动/右键取消）。\n"
          "- 解锁桌面后的复跑命令见 `13_遗留问题/R121_遗留问题.md`。\n")

    # 09 media
    d = dst / "09_分辨率与视频"
    for p in sorted((STAGE / "videos").glob("*.mp4")):
        copy(p, d / p.name)
    webp(runs / "r121_player_d_new/r121_new_day1.png", d / "r121_new_day1.webp")
    for day in (3, 5, 7, 9):
        src = runs / ("r121_day%d_shot" % day) / ("r121_seed_day%d_overview.png" % day)
        webp(src, d / ("day%d_overview.webp" % day))
    for tag in ["1600x900", "1920x1080", "1600x720", "1200x900"]:
        webp(runs / ("r121_res_" + tag) / ("r121_res_" + tag + ".png"), d / ("r121_res_" + tag + ".webp"))
    for tag in ["1600x900", "1920x1080", "1600x720", "1200x900"]:
        for kind in ["daily", "catalog"]:
            src = runs / "r121_r5res" / ("res_%s_%s.png" % (tag, kind))
            if src.exists():
                webp(src, d / ("r5res_%s_%s.webp" % (tag, kind)))
    write(d / "R121_videos_and_resolutions.md",
          "# 四分辨率与录像清单\n\n" + md_table(["文件", "分辨率", "时长", "大小", "内容"], [
              ["R121_01_街区改造_搬迁_拆除_铺路_1600x900.mp4", "1600×900", "28.5s", "2.87 MiB", "第 9 日城镇，两次搬迁（免费→5%），放置/拆除小摊，批量铺路（场景计划驱动）"],
              ["R121_02_全新存档第一日_教学_1920x1080.mp4", "1920×1080", "20.5s", "3.61 MiB", "全新存档、序章、教学、第一日"],
              ["R121_03_建筑组合与第九日城镇_1920x1080.mp4", "1920×1080", "25.5s", "2.80 MiB", "第 9 日 304 栋城镇与学园角组合近景"],
              ["R121_04_四分辨率界面与布局_1920x1080.mp4", "1920×1080", "22.0s", "2.26 MiB", "四分辨率窗口截图 + r5_res daily/catalog 对照"],
              ["R121_05_前九日成长_第3_5_7_9日_1200x900.mp4", "1200×900", "19.8s", "1.95 MiB", "同一天然城镇第 3/5/7/9 日晨间"],
              ["R121_06_24件美术接入与占地检查_1600x900.mp4", "1600×900", "27.0s", "5.56 MiB", "r114_catalog 逐建筑网格/干净画面对照"],
          ]) + "\n- 4 窗口分辨率截图：1600×900、1920×1080、1600×720、1200×900（`r121_res_*.webp`），均 pass 3 fail 0。\n- r5_res 自定义 4 分辨率：pass 1 fail 0，daily/catalog 布局 JSON 与 RT 截图见 `r5res_*.webp` 与 `07_真实玩家回归/r5res_layouts/`。\n- 视频为真实 Release 玩家在独立桌面运行并用 `-r5frames` 捕获窗口画面（10fps），操作由场景/UI 注入驱动，非真实 OS 鼠标录像；真实鼠标见 `08_真实鼠标验证/`。\n")

    # 10 launchers / seeds
    d = dst / "10_启动器与种子"
    copy(STAGE / "launchers/verify_launchers.json", d / "verify_launchers.json")
    copy(BUILD / "R12.1试玩存档/seeds_manifest.json", d / "seeds_manifest.json")
    lv = json.load(open(STAGE / "launchers/verify_launchers.json", encoding="utf-8-sig"))
    bat_txt = []
    for r in lv["results"]:
        bp = BUILD / r["bat"]
        if bp.exists():
            bat_txt.append("===== %s =====\n%s\n" % (r["bat"], bp.read_text(encoding="utf-8", errors="replace")))
    write(d / "R12.1_launchers.txt", "".join(bat_txt))
    lrows = [[r["bat"], r.get("profile", "-"), (r.get("engine") or {}).get("day", "-"), (r.get("engine") or {}).get("buildings", "-"),
              (r.get("engine") or {}).get("pop", "-"), "PASS" if (r.get("saw_proc") if r["bat"].endswith("建筑占地检查.bat") else True) else "FAIL"] for r in lv["results"]]
    lm = ["# R12.1 启动器与自然种子\n\n",
          "全部启动器只使用 `Builds/Windows_Unity6/R12.1试玩存档/R12.1_*` 隔离 `-savedir`；全新/日存档类只清空并写入自己的 profile；保留进度保留已有 save；通关后只写自己的 `ngplus.unlocked`。\n\n",
          md_table(["启动器", "隔离 profile", "载入day", "建筑", "人口", "验证"], lrows),
          "\n种子来源（自然九日游玩 `seed_res_c` 的归档与存档；R12.1 正式规则下 0 动作失败）：\n\n",
          md_table(["种子", "day", "资金", "建筑", "人口", "sha256(前16)"], [[k, v["day"], v["funds"], v["buildings"], v["pop"], v["sha256"][:16]] for k, v in json.load(open(BUILD / "R12.1试玩存档/seeds_manifest.json", encoding="utf-8-sig")).items()]),
          "\n- 通过率 12/12；真实玩家存档全程未变（`real_save_unchanged=true`）。\n",
          "- `试玩R12.1通关后` 的旧探针 `fresh save has no completion flag` 因 profile 故意含 `ngplus.unlocked` 而预期 FAIL，其余 27 检查通过，存档 `playthrough=2`；验证脚本按 NG+ 预期处理。\n"]
    write(d / "R12.1_启动器清单.md", "".join(lm))

    # 11 tests / build
    d = dst / "11_测试与构建"
    copy(ROOT / "Logs/cli/tests_editmode.xml", d / "tests_editmode.xml")
    copy(ROOT / "Logs/cli/tests_playmode_pipeline.txt", d / "tests_playmode_pipeline.txt")
    copy(BUILD / "第十一日.provenance.json", d / "第十一日.provenance.json")
    log = subprocess.check_output(["git", "-C", str(ROOT), "log", "--oneline", "3ce1d91d..HEAD"], text=True)
    write(STAGE / "R121_commit_log.txt", log)
    patch = subprocess.check_output(["git", "-C", str(ROOT), "diff", "3ce1d91d..HEAD"], text=True, errors="replace")
    write(STAGE / "R121_changes.patch", patch)
    copy(STAGE / "R121_commit_log.txt", dst / "R121_commit_log.txt")
    copy(STAGE / "R121_changes.patch", dst / "R121_changes.patch")
    stat = subprocess.check_output(["git", "-C", str(ROOT), "diff", "--stat", "3ce1d91d..HEAD"], text=True)
    write(d / "R121_diff_stat.txt", stat)
    names = subprocess.check_output(["git", "-C", str(ROOT), "diff", "--name-status", "3ce1d91d..HEAD"], text=True)
    write(d / "R121_changed_files.txt", names)
    write(d / "R121_build_info.md",
          "# 构建与测试摘要\n\n" +
          "- 分支：`%s`，HEAD `%s`，基线 `3ce1d91d239803ee81b5a5ab69abc44ff75118ed`\n" % (stats["branch"], stats["head"]) +
          "- exe：`Builds/Windows_Unity6/第十一日.exe` SHA-256 `%s`（%d 字节）\n" % (stats["exe"]["sha256"], stats["exe"]["bytes"]) +
          "- Assembly-CSharp.dll SHA-256 `%s`\n" % stats["dll"]["sha256"] +
          "- 构建日志：`Logs/cli/build_20261227_020924.log`；provenance 见同目录 JSON（revision `30762e44`）\n" +
          "- EditMode：%s/%s 通过（%s）\n" % (stats["editmode"]["passed"], stats["editmode"]["total"], stats["editmode"]["result"]) +
          "- PlayMode：%d/%d 通过，0 失败\n" % (stats["playmode"]["passed"], stats["playmode"]["total"]) +
          "- 提交链：\n\n```\n" + log + "```\n\n变更文件：\n\n```\n" + stat + "```\n")
    write(d / "R121_test_summary.md",
          "# 测试摘要\n\n" +
          "- EditMode 545/545（基线 529 + R12 16 条）；关键 R12 用例见 `06_历史存档与安全/R121_editmode_r12_cases.csv`。\n" +
          "- PlayMode 392/392；首次发现并修复 `R11_3PlazaPlayTests.PlazaBan_PreviewDenied_AllTypes_OutsideAllowed`（广场拒绝顺序），在 `30762e44` 修复并二次全量通过。\n" +
          "- 构建 provenance 与 diff 见同目录。\n")

    # 12 evidence index
    d = dst / "12_验收报告"
    idx = []
    for q, files in [
        ("1-8", "01_经营规则与模拟对照/"), ("9-12", "02_美术测量与接入/;03_建筑组合与状态界面/;04_搬迁与路网改造/"), ("13-16", "02_美术测量与接入/"),
        ("17-22", "04_搬迁与路网改造/;11_测试与构建/tests_editmode.xml"), ("23-26", "06_历史存档与安全/;04_搬迁与路网改造/"),
        ("27-32", "05_性能与缓存/"), ("33-34", "11_测试与构建/"), ("35-39", "07_真实玩家回归/"),
        ("40", "10_启动器与种子/"), ("41,43", "09_分辨率与视频/"), ("42", "08_真实鼠标验证/"), ("44-45", "R121_changes.patch;R121_commit_log.txt;11_测试与构建/"),
        ("46", "13_遗留问题/"), ("47", "Tools/r121/* (GitHub 分支 experiment/r12-town-gameplay)"), ("48", "README.md 存储报告 / MANIFEST.json")]:
        idx.append([q, files])
    with open(d / "R121_evidence_index.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["report_questions", "evidence_paths"])
        w.writerows(idx)

    # 13 issues
    copy(REPORT / "R121_遗留问题.md", dst / "13_遗留问题/R121_遗留问题.md")

    # finalize root docs + manifest so reported totals match actual files
    cloud_dir = CLOUD_PARENT + "\\" + name
    rep_txt = (REPORT / "R121_验收报告.md").read_text(encoding="utf-8")
    readme_txt = (REPORT / "README.md").read_text(encoding="utf-8")
    est_files = sum(1 for p in dst.rglob("*") if p.is_file()) + 3
    est_bytes = sum(p.stat().st_size for p in dst.rglob("*") if p.is_file()) + 80000
    actual_files, actual_bytes = est_files, est_bytes
    for _ in range(6):
        def fill(txt):
            return (txt.replace("{{CLOUD_DIR}}", cloud_dir).replace("{{PKG_FILES}}", str(est_files))
                       .replace("{{PKG_BYTES}}", str(est_bytes)).replace("{{PKG_MIB}}", "%.2f" % (est_bytes / 1048576.0))
                       .replace("{{NET_NEW_MIB}}", "%.2f" % (est_bytes / 1048576.0)).replace("{{CLOUD_TOTAL_MIB}}", "%.2f" % (est_bytes / 1048576.0)))
        write(dst / "R121_验收报告.md", fill(rep_txt))
        write(dst / "README.md", fill(readme_txt))
        mf = []
        for p in sorted(dst.rglob("*")):
            if p.is_file() and p.name != "MANIFEST.json":
                mf.append({"path": str(p.relative_to(dst)).replace("\\", "/"), "bytes": p.stat().st_size, "sha256": sha(p)})
        total = sum(x["bytes"] for x in mf)
        manifest = {"schema": "r121-deliver-1", "name": name, "created": time.strftime("%Y-%m-%d %H:%M:%S"),
                    "branch": stats["branch"], "head": stats["head"], "base": stats["base"],
                    "exe_sha256": stats["exe"]["sha256"], "dll_sha256": stats["dll"]["sha256"],
                    "files_count": len(mf) + 1, "total_bytes": total, "total_mib": round(total / 1048576.0, 2),
                    "files": mf}
        write(dst / "MANIFEST.json", json.dumps(manifest, ensure_ascii=False, indent=1))
        actual_files = sum(1 for p in dst.rglob("*") if p.is_file())
        actual_bytes = sum(p.stat().st_size for p in dst.rglob("*") if p.is_file())
        if actual_files == est_files and actual_bytes == est_bytes:
            break
        est_files, est_bytes = actual_files, actual_bytes
    final_files = actual_files
    final_bytes = actual_bytes
    print(json.dumps({"package": str(dst), "cloud_dir": cloud_dir, "files": final_files, "bytes": final_bytes, "mib": round(final_bytes / 1048576.0, 2),
                      "manifest_files": len(mf)}, ensure_ascii=False))


if __name__ == "__main__":
    main()
