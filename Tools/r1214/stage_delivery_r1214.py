# -*- coding: utf-8 -*-
"""Stage the R12.1.4 review package locally (WebP/JPG/MP4 only; no builds or raw frames)."""
import json, shutil, time
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1214/out"
RUN = ROOT / "_r1214/run"
NAME = "R12.1.4_动画接入与实机验收_" + time.strftime("%Y%m%d_%H%M")
DST = ROOT / "_r1214/stage_delivery" / NAME


def cp(src, dst):
    src = Path(src)
    if not src.exists():
        print("MISSING", src)
        return False
    dst = DST / dst
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def webp(src, dst, max_long=1600, quality=86):
    src = Path(src)
    if not src.exists():
        print("MISSING", src)
        return False
    im = Image.open(src).convert("RGB")
    if max(im.size) > max_long:
        im.thumbnail((max_long, max_long), Image.LANCZOS)
    dst = DST / dst
    dst.parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, "WEBP", quality=quality, method=4)
    return True


def main():
    if DST.exists():
        shutil.rmtree(DST)
    DST.mkdir(parents=True)
    # 01 A/B audit
    for n in ("R1214_art03_mapping.csv", "R1214_animation_sync.csv", "R1214_art03_audit.json", "R1214_jump_audit.csv",
              "R1214_install_art03_report.json"):
        cp(OUT / n, "01_AB批倒塌审计/" + n)
    for n in ("R1214_art03_audit.json", "R1214_jump_audit.csv", "R1214_post_sync_audit.json"):
        cp(ROOT / "_r1214/audit" / n, "01_AB批倒塌审计/" + n)
    for d in ("contacts", "contacts_installed"):
        sd = ROOT / "_r1214/audit" / d
        if sd.exists():
            for p in sorted(sd.glob("*")):
                if p.is_file():
                    cp(p, "01_AB批倒塌审计/%s/%s" % (d, p.name))
    # 02 C audit
    for n in ("R1214_C_mapping.csv", "R1214_C_sync.csv", "R1214_C_install_report.json"):
        cp(OUT / n, "02_C批审计/" + n)
    cp(ROOT / "_r1214/c_batch/incoming/R1214_C_README.md", "02_C批审计/R1214_C_README.md")
    for p in sorted((OUT / "runtime_sheets").glob("shots_c_fourstates_*.jpg")):
        cp(p, "02_C批审计/" + p.name)
    # 03 pottery old vs new
    for p in sorted((ROOT / "_r1214/stage/pottery").glob("*")):
        if p.is_file():
            cp(p, "03_陶艺店0.167s对比/" + p.name)
    # 04 collapse runtime
    for pat in ("shots_ab_fourstates_*.jpg", "group_*.jpg", "shots_g_true_*.jpg"):
        for p in sorted((OUT / "runtime_sheets").glob(pat)):
            cp(p, "04_倒塌实机与压力/" + p.name)
    for p in sorted((RUN / "regress/final/shots_f_town/shots/town").glob("*.png")) if (RUN / "regress/final/shots_f_town/shots/town").exists() else []:
        webp(p, "04_倒塌实机与压力/F_" + p.stem + ".webp")
    # 05 perf
    for n in ("R1214_perf_3groups.json", "R1214_perf_3groups.md", "R1214_perf_spikes.csv"):
        cp(OUT / n, "05_性能三组/" + n)
    for g in ("old", "unopt", "opt"):
        cp(RUN / "perf" / g / "summary.json", "05_性能三组/perf_%s_summary.json" % g)
    ps = RUN / "parity/parity_summary.json"
    if ps.exists():
        d = json.loads(ps.read_text(encoding="utf-8"))
        nb = [{k: r[k] for k in ("fixture", "normal_battle_perf")} for r in d]
        (DST / "05_性能三组/R1214_normal_battle_perf.json").write_text(json.dumps(nb, ensure_ascii=False, indent=1), encoding="utf-8")
    # 06 full9 + building stats
    for n in ("full9_report.json", "result_r7_full9.json", "r7_battle_report.json"):
        cp(RUN / "full9" / n, "06_九日自然与逐栋/" + n)
    for p in sorted(OUT.glob("R1214_building_*.csv")):
        cp(p, "06_九日自然与逐栋/" + p.name)
    cp(OUT / "R1214_building_stats_summary.json", "06_九日自然与逐栋/R1214_building_stats_summary.json")
    for n in ("full9_00_menu.png", "full9_day1_town.png", "full9_day9_town.png", "full9_day10_r7_battle_a.png",
              "full9_day10_r7_battle_b.png", "full9_ending_r7_bad.png", "full9_menu_after_ending.png",
              "full9_10_ng_menu.png", "full9_ngplus_true_placement.png"):
        webp(RUN / "full9" / n, "06_九日自然与逐栋/full9_" + Path(n).stem + ".webp")
    # 07 parity/regress/E/F/G/I/J/inspect
    cp(ps, "07_七城对照与回归/parity_summary.json") if ps.exists() else None
    merges = []
    for tag in ("final", "final2"):
        sf = RUN / "regress" / tag / "summary.json"
        if sf.exists():
            for r in json.loads(sf.read_text(encoding="utf-8")):
                if r["name"] not in [x["name"] for x in merges] or tag == "final2":
                    merges = [x for x in merges if x["name"] != r["name"]] + [dict(r, tag=tag)]
    (DST / "07_七城对照与回归/R1214_runtime_regress_summary.json").write_text(json.dumps(merges, ensure_ascii=False, indent=1), encoding="utf-8")
    cp(RUN / "inspect_selftest/_run.json", "07_七城对照与回归/inspect_selftest_run.json")
    cp(RUN / "inspect_selftest/inspect_selftest.json", "07_七城对照与回归/inspect_selftest.json")
    cp(RUN / "pytest_full_final.txt", "07_七城对照与回归/pytest_full_final.txt")
    for n in ("_run.json", "result_r7_town.json", "r7_battle_report.json"):
        cp(RUN / "e_natural/run" / n, "07_七城对照与回归/E_" + n)
    for n in ("battle_01_start.png", "battle_02_mid.png", "battle_03_ending.png"):
        webp(RUN / "e_natural/run" / n, "07_七城对照与回归/E_" + Path(n).stem + ".webp")
    cp(OUT / "e_frames_sheet.jpg", "07_七城对照与回归/E_frames_sheet.jpg") if (OUT / "e_frames_sheet.jpg").exists() else None
    cp(OUT / "E_natural_battle_25s_720p30.mp4", "07_七城对照与回归/E_natural_battle_25s_720p30.mp4")
    # 08 real mouse
    vids = OUT / "real_videos"
    if vids.exists():
        for p in sorted(vids.glob("*.mp4")):
            cp(p, "08_真实输入验收/" + p.name)
    real_sel = {
        "main": ["e02_combo_book.png", "e04_kira_click.png", "e05_catalog.png"],
        "plan_recon": ["e02_plan_open.png", "e05_swap_pick2.png", "e06_detail_expanded.png", "e07_compare_original.png",
                       "e08_undo_swap.png", "e10_multi_selected.png", "e11_batch_drag_detail.png", "e14_cancel.png"],
        "plan_confirm": ["e05_swap_pick2.png", "e06_detail_expanded.png", "e07_compare_original.png", "e09_confirmed.png"],
        "plan_reload": ["e01_town_reloaded.png", "e02_plan_reopened.png"],
        "status": ["e02_status_icon_click.png"],
    }
    for run_tag, names in real_sel.items():
        for n in names:
            p = RUN / "real" / run_tag / n
            if p.exists():
                webp(p, "08_真实输入验收/%s_%s.webp" % (run_tag, Path(n).stem))
        cp(RUN / "real" / run_tag / "tierd_meta.json", "08_真实输入验收/%s_tierd_meta.json" % run_tag)
    # 09 four resolutions
    cp(RUN / "plan_res/summary.json", "09_四分辨率/plan_res_summary.json")
    for tag in ("1600x900", "1920x1080", "1600x720", "1200x900"):
        od = RUN / "plan_res" / tag / "out"
        if not od.exists():
            continue
        for n in ("result_r1211_plan.json", "r1211_plan_report_%s.json" % tag, "layout_plan_mode_%s.json" % tag):
            cp(od / n, "09_四分辨率/%s/%s" % (tag, n))
        for n in ("r1211_surface_entry.png", "r1211_plan_open.png", "r1211_plan_swap_preview.png",
                  "r1211_plan_conflict_preview.png", "r1211_plan_after_confirm.png"):
            webp(od / n, "09_四分辨率/%s/%s.webp" % (tag, Path(n).stem))
    # 10 tests/build
    cp(ROOT / "Logs/cli/tests_editmode_r1214_final.xml", "10_测试与构建/tests_editmode_r1214_final.xml")
    cp(ROOT / "Logs/cli/tests_playmode_r1214_final.txt", "10_测试与构建/tests_playmode_r1214_final.txt")
    cp(RUN / "pytest_full_final.txt", "10_测试与构建/pytest_full_final.txt")
    cp(ROOT / "Builds/Windows_Unity6/第十一日.provenance.json", "10_测试与构建/build_provenance.json")
    cp(ROOT / "Logs/cli/build_20261228_145530.log", "10_测试与构建/build_20261228_145530.log")
    cp(RUN / "launchers/verify_launchers.json", "10_测试与构建/verify_launchers.json")
    cp(RUN / "build_final2.log", "10_测试与构建/build_cli_stdout.txt")
    # 11 launchers
    cp(RUN / "launchers/verify_launchers.json", "11_试玩入口/verify_launchers.json")
    print("STAGED", DST)
    print("FILES", sum(1 for p in DST.rglob("*") if p.is_file()), "BYTES", sum(p.stat().st_size for p in DST.rglob("*") if p.is_file()))


if __name__ == "__main__":
    main()
