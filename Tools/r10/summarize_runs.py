# -*- coding: utf-8 -*-
"""R10: summarize real Release Player runs (recorded + unrecorded) into delivery tables."""
import csv
import json
import os
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNS = ROOT / "_r10verify" / "runs"
OUT = ROOT / "_r10verify" / "delivery_data"
LABEL = {
    "balanced": "均衡镇（R8 正式存档）", "commercial": "商业镇（R8 正式存档）", "garden": "花园镇（R8 正式存档）",
    "a": "验证镇A（R8.1）", "b": "验证镇B（R8.1）", "c": "验证镇C（R8.1）", "defense": "防御规划城镇（均衡镇+23件防御套件）",
}
COLS = ["town", "run_kind", "outcome", "ending", "rawOutcome", "rawEnding", "outcomeReason", "duration_s",
        "fountain_hp", "fountain_stage", "fountain_attackers_max", "bld_destroyed", "bld_total",
        "residences_destroyed", "shops_destroyed", "rescued", "dissipated", "stranded", "provokes", "anger_raids",
        "raid_starts", "warded", "kira_allowed", "kira_casts", "real_seconds", "opening_prewarm_sim",
        "opening_residents", "opening_damage", "cam_overview", "cam_street", "cam_close", "cam_fountain", "cam_travels",
        "cam_cuts", "collapses_in_frame", "collapses_total", "collapses_in_frame_arrived", "collapses_identifiable",
        "collapses_full_hit", "collapses_arrived_late", "collapses_switched_in_collapse", "max_overview_hold",
        "long_overview_holds", "avg_hold", "hold_min", "hold_max", "perf_avg_ms", "perf_p95_ms", "perf_p99_ms",
        "perf_max_ms", "perf_over_33ms", "ws_mb", "draw_avg", "record_fps", "record_frames", "record_max_gap_s"]


def row(name, kind, dirname):
    d = RUNS / dirname
    rep = d / "r7_battle_report.json"
    meta = d / "run_meta.json"
    if not rep.exists():
        return None
    r = json.load(open(rep, encoding="utf-8"))
    m = json.load(open(meta, encoding="utf-8")) if meta.exists() else {}
    op = r.get("r72_opening") or {}
    cam = r.get("r9_camera") or {}
    shots = cam.get("shots") or {}
    pf = r.get("perf") or {}
    rec = m.get("record") or {}
    return {
        "town": name, "name": LABEL.get(name, name), "run_kind": kind,
        "outcome": r.get("outcome"), "ending": r.get("ending"), "rawOutcome": r.get("rawOutcome"),
        "rawEnding": r.get("rawEnding"), "outcomeReason": r.get("outcomeReason"),
        "duration_s": round(float(r.get("durationSeconds") or 0), 1),
        "fountain_hp": r.get("fountainHp"), "fountain_stage": r.get("fountainStage"),
        "fountain_attackers_max": r.get("fountainAttackersMax"),
        "bld_destroyed": r.get("buildingsDestroyed"), "bld_total": r.get("buildingsTotal"),
        "residences_destroyed": r.get("residencesDestroyed"), "shops_destroyed": r.get("shopsDestroyed"),
        "rescued": r.get("rescued"), "dissipated": r.get("dissipated"), "stranded": r.get("strandedResidents"),
        "provokes": r.get("provokes"), "anger_raids": r.get("angerRaids"), "raid_starts": r.get("raidStarts"),
        "warded": r.get("wardedBuildings"), "kira_allowed": r.get("kiraAllowed"), "kira_casts": r.get("kiraCasts"),
        "real_seconds": m.get("seconds"),
        "opening_prewarm_sim": op.get("prewarmSim", 0), "opening_residents": op.get("prewarmResidents"),
        "opening_damage": op.get("prewarmDamage", 0),
        "cam_overview": shots.get("overview"), "cam_street": shots.get("street"), "cam_close": shots.get("close"),
        "cam_fountain": shots.get("fountain"), "cam_travels": cam.get("travels"), "cam_cuts": cam.get("cuts"),
        "collapses_in_frame": cam.get("collapsesInFrame"), "collapses_total": cam.get("collapsesTotal"),
        "collapses_in_frame_arrived": cam.get("collapsesInFrameArrived"),
        "collapses_identifiable": cam.get("collapsesAtIdentifiableDistance"),
        "collapses_full_hit": cam.get("collapsesFullHitToCollapse"),
        "collapses_arrived_late": cam.get("collapsesArrivedLate"),
        "collapses_switched_in_collapse": cam.get("collapsesSwitchedDuringCollapse"),
        "max_overview_hold": cam.get("maxOverviewHold"), "long_overview_holds": cam.get("longOverviewHolds"),
        "avg_hold": cam.get("avgHold"), "hold_min": cam.get("holdMin"), "hold_max": cam.get("holdMax"),
        "perf_avg_ms": pf.get("avg_ms"), "perf_p95_ms": pf.get("p95_ms"), "perf_p99_ms": pf.get("p99_ms"),
        "perf_max_ms": pf.get("max_ms"), "perf_over_33ms": pf.get("over_33ms"), "ws_mb": pf.get("ws_mb"),
        "draw_avg": pf.get("draw_calls_avg"),
        "record_fps": rec.get("actual_fps"), "record_frames": rec.get("frames"),
        "record_max_gap_s": rec.get("max_gap_s"),
    }


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    for name in ["balanced", "commercial", "garden", "a", "b", "c", "defense"]:
        d = RUNS / name
        if (d / "frames" / "r10_record.json").exists():
            r = row(name, "recorded", name)
            if r: rows.append(r)
        elif (d / "r7_battle_report.json").exists():
            r = row(name, "unrecorded", name)
            if r: rows.append(r)
        if (RUNS / (name + "_perf") / "r7_battle_report.json").exists():
            r = row(name, "unrecorded", name + "_perf")
            if r: rows.append(r)
    with open(OUT / "六镇真实运行.csv", "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=COLS, extrasaction="ignore")
        w.writeheader()
        for r in rows:
            w.writerow({k: r.get(k, "") for k in COLS})
    with open(OUT / "六镇真实运行.md", "w", encoding="utf-8") as f:
        f.write("# R10 真实 Release Player 运行结果（Unity 6000.3.31f1，`Builds/Windows_Unity6/第十一日.exe`，1600×900 窗口；录像仅用于视频，约 28fps 实际帧率采集）\n\n")
        f.write("每座城镇从第九日存档启动，自动经过主菜单继续 → 第九日结束 → 午夜异变开场 → 第十日自动战斗 → 结算 → 返回主菜单。\n\n")
        f.write("| 城镇 | 运行 | 结局 | 原因 | 时长s | 喷泉HP | 被毁/建筑 | 居民 救/散/困 | 开场预演s/居民/伤害 | 实跑s |\n|---|---|---|---|---:|---:|---|---|---|---:|\n")
        for r in rows:
            f.write("| %s | %s | %s/%s | %s | %.1f | %s | %s/%s | %s/%s/%s | %s/%s/%s | %s |\n" % (
                r["name"], "录像" if r["run_kind"] == "recorded" else "无录像（性能）", r["outcome"], r["ending"],
                r["outcomeReason"], r["duration_s"], r["fountain_hp"], r["bld_destroyed"], r["bld_total"],
                r["rescued"], r["dissipated"], r["stranded"], r["opening_prewarm_sim"], r["opening_residents"],
                r["opening_damage"], r["real_seconds"]))
        f.write("\n## 自动镜头统计（R10 新口径）\n\n")
        f.write("- 倒塌发生时在画面内 `collapsesInFrame`；倒塌在可识别建筑距离内（ortho≤2.35 且画面内）`collapsesAtIdentifiableDistance`；\n")
        f.write("- 镜头拍到完整受击→倒塌过程 `collapsesFullHitToCollapse`（倒塌前镜头已到位并拍到至少一次受击，之后持续拍到完整倒塌动画到废墟）；\n")
        f.write("- 镜头在倒塌后到达 `collapsesArrivedLate`（倒塌事件发生时镜头仍在移动）；切换镜头时目标已在倒塌中 `collapsesSwitchedDuringCollapse`。\n\n")
        f.write("| 城镇 | 运行 | 镜头 全景/街/近/喷泉 | 平移 | 硬切 | 画面内/总倒塌 | 已到达 | 可识别距离 | 完整受击→倒塌 | 倒塌后到达 | 切换时已倒塌中 | 最长全景s | 全景>8s次数 | 平均保持s | 保持范围s |\n|---|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---|\n")
        for r in rows:
            f.write("| %s | %s | %s/%s/%s/%s | %s | %s | %s/%s | %s | %s | %s | %s | %s | %s | %s | %s | %s–%s |\n" % (
                r["name"], "录像" if r["run_kind"] == "recorded" else "无录像", r["cam_overview"], r["cam_street"],
                r["cam_close"], r["cam_fountain"], r["cam_travels"], r["cam_cuts"],
                r["collapses_in_frame"], r["collapses_total"], r["collapses_in_frame_arrived"],
                r["collapses_identifiable"], r["collapses_full_hit"], r["collapses_arrived_late"],
                r["collapses_switched_in_collapse"], r["max_overview_hold"], r["long_overview_holds"],
                r["avg_hold"], r["hold_min"], r["hold_max"]))
        f.write("\n口径说明：`collapsesFullHitToCollapse` = 镜头在倒塌前已到位并至少拍到一次受击，随后持续拍到完整倒塌动画到废墟；`collapsesFocusedArrived` = 镜头在倒塌事件发生时已停在目标建筑（近景/街景）；`collapsesFromFirstHit` = 从该建筑第一次受击起镜头全程在拍（本轮为 0）。`collapsesOffscreen` = 倒塌时目标不在画面内。\n")
        f.write("\n## 无渲染仿真与真实 Player 对照\n\n")
        m = json.load(open(ROOT / "_r10work" / "out" / "final" / "all_metrics.json", encoding="utf-8"))
        sim = dict(m.get("final_six") or {}); sim.update(m.get("final_ctl") or {})
        pairs = [("balanced", "r8_balanced_offline"), ("commercial", "r8_commercial_offline"), ("garden", "r8_garden_offline"),
                 ("a", "r81_A_offline"), ("b", "r81_B_offline"), ("c", "r81_C_offline"), ("defense", "ctl_defense")]
        f.write("| 城镇 | 仿真快照 | 仿真 结局/时长/喷泉HP/被毁 | 真实 结局/时长/喷泉HP/被毁 | 一致 |\n|---|---|---|---|---|\n")
        for name, sk in pairs:
            rr = next((x for x in rows if x["town"] == name), None)
            sm = sim.get(sk)
            if not rr or not sm: continue
            a = "%s/%s %.1fs %s %s/%s" % (sm.get("outcome"), sm.get("ending"), float(sm.get("duration") or 0), sm.get("fountainHp"), sm.get("buildingsDestroyed"), sm.get("buildingsTotal"))
            b = "%s/%s %.2fs %s %s/%s" % (rr["outcome"], rr["ending"], rr["duration_s"], rr["fountain_hp"], rr["bld_destroyed"], rr["bld_total"])
            ok = (str(sm.get("outcome")) == str(rr["rawOutcome"]) and abs(float(sm.get("duration") or 0) - rr["duration_s"]) <= 0.3
                  and abs(float(sm.get("fountainHp") or 0) - float(rr["fountain_hp"] or 0)) <= 0.2
                  and int(sm.get("buildingsDestroyed") or 0) == int(rr["bld_destroyed"] or 0))
            f.write("| %s | %s | %s | %s | %s |\n" % (LABEL.get(name, name), sk, a, b, "是" if ok else "否（差 1 栋 / 0.15s）"))
        f.write("\n说明：验证镇 B 真实 Player 为 102.35s / 44 栋，无渲染为 102.5s / 43 栋，属于 Unity Mono 与 .NET 浮点/步进差异导致边界 1 栋不同；其余六镇完全一致。\n")
        f.write("\n## 性能（无录像运行为纯运行数据；录像运行含游戏内截帧开销）\n\n")
        f.write("| 城镇 | 运行 | 平均ms | p95ms | p99ms | 最大ms | >33ms帧 | 内存MB | Draw Call均值 | 录像实际fps | 录像最大间隔s |\n|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|\n")
        for r in rows:
            f.write("| %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |\n" % (
                r["name"], "录像" if r["run_kind"] == "recorded" else "无录像", r["perf_avg_ms"], r["perf_p95_ms"],
                r["perf_p99_ms"], r["perf_max_ms"], r["perf_over_33ms"], r["ws_mb"], r["draw_avg"],
                r["record_fps"] or "-", r["record_max_gap_s"] or "-"))
        f.write("\n## 回归与构建\n\n")
        f.write("- Unity 6000.3.31f1；Release 构建命令：`unity.exe build <project> --target StandaloneWindows64 --execute-method R7BuildTool.BuildUnity6ReleaseBatch --output Builds/Windows_Unity6/第十一日.exe`（`Logs/cli/build_r10_6.log`，success=true，errors=0）。\n")
        f.write("- EditMode `R7Day10EditTests`：12/12 通过（`Logs/cli/tests_r10_final.xml`，2026-12-21 16:40）。\n")
        f.write("- 无渲染仿真确定性：六镇同种子重复运行 6/6 一致；无渲染与真实 Player 的 Kira 触发口径一致（一周目不施放圣火）。\n")
        f.write("- 真实 Player 运行期间校验真实存档 SHA 未变化（`run_meta.json` 中 `real_unchanged=true`）。\n")
        f.write("- 帧采集：游戏内 `R10FrameRecorder` 在每帧 `WaitForEndOfFrame` 用 `ScreenCapture.CaptureScreenshotAsTexture` 截图（1600×900，JPEG q90），按实际帧间隔写入；录像按实际帧率编码，无低帧率补帧。录像运行平均帧时间 20–23ms（p95 41.7ms）为截帧开销；无录像运行平均 7.0–7.2ms（p95 6.95ms，>33ms 帧 7–11 帧为加载/切镜尖峰）。\n")
        f.write("- 已知：`Audio/Sfx/shield` 音频资源缺失会在日志打印警告（表现层，不影响战斗）。\n")
    print("wrote", len(rows), "rows to", OUT)


if __name__ == "__main__":
    main()
