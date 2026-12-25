# -*- coding: utf-8 -*-
"""R11.6.1: assemble local cloud staging package matching the brief layout."""
import csv
import glob
import json
import os
import shutil
import sys
import time
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
OUT = ROOT / "Tools/r1161/out"
RUNS = ROOT / "_r1161/runs"
BASE_RUNS = ROOT / "_r116/runs"
BUILD = ROOT / "Builds/Windows_Unity6"
TS = sys.argv[1] if len(sys.argv) > 1 else time.strftime("%Y%m%d_%H%M")
STG = ROOT / ("_r1161/cloud/R11.6.1_方向经营与性能修复_" + TS)

D0 = "01_方向测量与反例"
D1 = "02_建筑占地复核"
D2 = "03_自然经营Day1至Day9"
D3 = "04_六种经营策略"
D4 = "05_建筑解锁与功能"
D5 = "06_性能前后对比"
D6 = "07_内存与资源调查"
D7 = "08_第十日工程修复"
D8 = "09_自动化测试"
D9 = "10_美术返修补充"
D10 = "11_实机操作证据"
SUBS = [D0, D1, D2, D3, D4, D5, D6, D7, D8, D9, D10]
STRATS = ("balanced", "residence", "commercial", "agriculture", "compact", "beautify")


def cp(src, dst, must=False):
    src = Path(src)
    dst = Path(dst)
    if not src.exists():
        if must:
            raise FileNotFoundError(str(src))
        print("MISS", src)
        return False
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def font(size):
    for p in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def webp(src, dst, max_side=1600, q=86):
    src = Path(src)
    if not src.exists():
        print("MISS", src)
        return False
    im = Image.open(src).convert("RGB")
    if max(im.size) > max_side:
        s = max_side / max(im.size)
        im = im.resize((int(im.size[0] * s), int(im.size[1] * s)), Image.LANCZOS)
    Path(dst).parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, "WEBP", quality=q, method=6)
    return True


def sheet(items, dst, cols=4, tile=(380, 214), q=84, title=""):
    items = [(l, p) for l, p in items if Path(p).exists()]
    if not items:
        print("MISS sheet", dst)
        return False
    f = font(15)
    ft = font(22)
    rows = (len(items) + cols - 1) // cols
    top = 44 if title else 8
    W = cols * tile[0] + (cols + 1) * 6
    H = top + rows * (tile[1] + 26) + 8
    im = Image.new("RGB", (W, H), (246, 245, 241))
    d = ImageDraw.Draw(im)
    if title:
        d.text((10, 8), title, font=ft, fill=(25, 25, 25))
    for i, (lab, p) in enumerate(items):
        r, c = divmod(i, cols)
        x = 6 + c * (tile[0] + 6)
        y = top + r * (tile[1] + 26)
        try:
            t = Image.open(p).convert("RGB")
            t.thumbnail(tile, Image.LANCZOS)
            im.paste(t, (x, y))
        except Exception as e:
            print("sheet err", p, e)
        d.text((x + 2, y + tile[1] + 3), lab[:40], font=f, fill=(30, 30, 30))
    Path(dst).parent.mkdir(parents=True, exist_ok=True)
    im.save(dst, "WEBP", quality=q, method=5)
    return True


def pair(a, b, dst, la="R11.6 基线", lb="R11.6.1", q=86):
    if not Path(a).exists() or not Path(b).exists():
        print("MISS pair", a, b)
        return False
    ia = Image.open(a).convert("RGB").resize((800, 450), Image.LANCZOS)
    ib = Image.open(b).convert("RGB").resize((800, 450), Image.LANCZOS)
    s = Image.new("RGB", (1600, 478), (246, 245, 241))
    s.paste(ia, (0, 28))
    s.paste(ib, (800, 28))
    d = ImageDraw.Draw(s)
    f = font(18)
    d.text((10, 4), la, font=f, fill=(30, 30, 30))
    d.text((810, 4), lb, font=f, fill=(30, 30, 30))
    Path(dst).parent.mkdir(parents=True, exist_ok=True)
    s.save(dst, "WEBP", quality=q, method=5)
    return True


def unlock_md(dst):
    rows = list(csv.DictReader(open(OUT / "R1161_unlock_audit.csv", encoding="utf-8-sig")))
    lines = ["# 八种原占位建筑解锁与功能审计", "",
             "来源：Python econlab 引擎同源探针（与游戏同一 `ER3Engine` 规则，344 格喷泉广场），逐项检查解锁日、目录可见、价格一致、合法建造/移动/旋转/拆除、存读档与第十日功能。", "",
             "| id | 名称 | 类别 | 占地 | 解锁日 | 资金 | 人口 | 可解锁 | 建造 | 移动 | 拆除 | 存读档 | 第十日 | 结论 |",
             "|---|---|---|---|---|---:|---:|---|---|---|---|---|---|---|"]
    cn = {"place_ok": "可建造", "move_ok": "可移动", "demolish_ok": "可拆除", "save_load_ok": "存读档一致"}
    for r in rows:
        ok = lambda k: "✅" if r.get(k) == "True" else "❌"
        lines.append("| %s | %s | %s | %sx%s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |" % (
            r["id"], r["name"], r["cat"], r["size"].split("x")[0], r["size"].split("x")[1] if "x" in r["size"] else "",
            r["unlock_day"], r["cost"], r["pop"], ok("unlock_ok"), ok("place_ok"), ok("move_ok"), ok("demolish_ok"),
            ok("save_load_ok"), r.get("day10_art_status", ""), r.get("status", "")))
    lines += ["", "详细字段见 `R1161_unlock_audit.csv`。真实 UI 中 `natural_day3/6/9`、`full9`、`econ_*` 实机运行验证了目录可见、真实触摸建造与存读档（见 `03_自然经营Day1至Day9` 与 `04_六种经营策略`）；移动/旋转/拆除为引擎同源探针结论，本轮真实 UI 流程未复测（已在回归说明中列为未覆盖）。"]
    Path(dst).write_text("\n".join(lines), encoding="utf-8")


def main():
    if STG.exists():
        shutil.rmtree(STG)
    for s in SUBS:
        (STG / s).mkdir(parents=True, exist_ok=True)
    # root: named CSVs/md + README
    for f in sorted(glob.glob(str(OUT / "R1161_*"))):
        cp(f, STG / Path(f).name)
    cp(ROOT / "_r1161/README_R1161.md", STG / "README.md", must=True)
    cp(ROOT / "_r1161/R1161_playmode_failures.md", STG / "R1161_playmode_failures.md", must=True)
    cp(OUT / "economy_summary.json", STG / "economy_summary.json")
    cp(OUT / "plans/plans_meta.json", STG / "plans_meta.json")
    # 01 orientation
    for f in sorted(glob.glob(str(ROOT / "_r1161/orient/overlays/*.jpg"))):
        cp(f, STG / D0 / "overlays" / Path(f).name)
    for f in sorted(glob.glob(str(ROOT / "_r1161/orient/sheet_*.webp"))):
        cp(f, STG / D0 / Path(f).name)
    cp(ROOT / "_r1161/R1161_orientation_report.md", STG / D0 / "朝向检测与量化报告.md")
    cp(OUT / "R1161_orientation_audit.csv", STG / D0 / "R1161_orientation_audit.csv")
    cp(OUT / "R1161_structure_lines.json", STG / D0 / "R1161_structure_lines.json")
    cp(OUT / "R1161_orientation_counterexamples.json", STG / D0 / "R1161_orientation_counterexamples.json")
    # 02 footprint
    cp(OUT / "R1161_footprint_audit.csv", STG / D1 / "R1161_footprint_audit.csv")
    cp(ROOT / "_r1161/R1161_footprint_note.md", STG / D1 / "占地复核说明.md")
    # 03 natural
    full9 = RUNS / "full9_r1161"
    shots = [("Day1 全景", full9 / "full9_04_town_day1.png"), ("Day3 全景", full9 / "full9_day3_town.png"),
             ("Day5 全景", full9 / "full9_day5_town.png"), ("Day7 全景", full9 / "full9_day7_town.png"),
             ("Day9 全景", full9 / "full9_day9_town.png"), ("Day10 开战", full9 / "full9_day10_r7_battle_a.png"),
             ("好结局", full9 / "full9_ending_r7_good.png"), ("序章", full9 / "full9_01_prologue_hand.png"),
             ("教程", full9 / "full9_03_tutorial.png"), ("道路", full9 / "full9_03c_tutorial_road.png"),
             ("目录", full9 / "full9_03b_tutorial_catalog.png"), ("Day2 农田", full9 / "full9_intro_day2.png")]
    sheet(shots, STG / D2 / "full9_day1-9_sheet.webp", cols=4, title="自然经营 Day1→Day9 + 第十日（r7_full9 实机触摸）")
    for lab, p in shots:
        if p.exists():
            webp(p, STG / D2 / "screenshots" / (p.stem + ".webp"))
    for f in sorted(full9.glob("result_*.json")) + [full9 / "_run.json"]:
        cp(f, STG / D2 / f.name)
    cp(ROOT / "_r1161/R1161_natural_report.md", STG / D2 / "自然经营报告.md")
    for d in (3, 6, 9):
        rd = RUNS / ("natural_day%d" % d)
        for f in rd.glob("result_*.json"):
            cp(f, STG / D2 / ("natural_day%d_result.json" % d))
        for f in rd.glob("town_report_management.json"):
            cp(f, STG / D2 / ("natural_day%d_town_report.json" % d))
    # 04 six strategies
    for s in STRATS:
        d = RUNS / ("econ_" + s)
        if not d.exists():
            print("MISS econ", s)
            continue
        pics = [("全景 Day1", d / (s + "_d1_panorama.png")), ("全景 Day3", d / (s + "_d3_panorama.png")),
                ("全景 Day5", d / (s + "_d5_panorama.png")), ("全景 Day7", d / (s + "_d7_panorama.png")),
                ("全景 Day9", d / (s + "_d9_panorama.png")), ("Day9 住宅", d / (s + "_d9_residential.png")),
                ("Day9 商业", d / (s + "_d9_commercial.png")), ("Day9 喷泉/公共", d / (s + "_d9_fountain.png")),
                ("Day9 农田", d / (s + "_d9_farmland.png")), ("Day9 海岸", d / (s + "_d9_coast.png"))]
        sheet(pics, STG / D3 / (s + "_day1-9_sheet.webp"), cols=5,
              title=s + " 真实触摸经营（Day1/3/5/7/9 全景 + Day9 特写）")
        webp(d / (s + "_d9_panorama.png"), STG / D3 / "screenshots" / (s + "_d9_panorama.webp"))
        cp(d / "plan.json", STG / D3 / "plans" / (s + "_plan.json"))
        cp(d / "town_report_management.json", STG / D3 / "reports" / ("town_report_%s.json" % s))
    cp(OUT / "R1161_economy_daily.csv", STG / D3 / "R1161_economy_daily.csv")
    cp(OUT / "economy_summary.json", STG / D3 / "economy_summary.json")
    cp(ROOT / "_r1161/R1161_economy_analysis.md", STG / D3 / "六种经营策略报告.md")
    # 05 unlock
    cp(OUT / "R1161_unlock_audit.csv", STG / D4 / "R1161_unlock_audit.csv")
    unlock_md(STG / D4 / "建筑解锁与功能审计.md")
    # 06 perf
    cp(ROOT / "_r1161/R1161_performance.md", STG / D5 / "性能尖峰与内存报告.md")
    cp(OUT / "R1161_frame_spikes.csv", STG / D5 / "R1161_frame_spikes.csv")
    cp(RUNS / "day10_battle_full9/r7_battle_report.json", STG / D5 / "day10_battle_full9_report.json")
    for n, b in (("2_early", "r8_show_clockSE_2_early.png"), ("5_ruin", "r8_show_clockSE_5_ruin.png")):
        pair(BASE_RUNS / "day10_collapse_show" / b, RUNS / "collapse_show_r1161" / b,
             STG / D5 / ("collapse_clockSE_%s_before_after.webp" % n))
    # 07 memory
    cp(ROOT / "_r1161/R1161_memory_investigation.md", STG / D6 / "内存与资源调查.md")
    cp(OUT / "R1161_memory_audit.csv", STG / D6 / "R1161_memory_audit.csv")
    # 08 day10
    cp(ROOT / "_r1161/R1161_day10_report.md", STG / D7 / "第十日修复报告.md")
    cp(OUT / "R1161_day10_mapping.csv", STG / D7 / "R1161_day10_mapping.csv")
    cp(ROOT / "_r1161/R11.7_素材规格清单.md", STG / D7 / "R11.7_素材规格清单.md")
    cp(OUT / "R1161_collapse10.csv", STG / D7 / "R1161_collapse10.csv", must=True)
    cp(RUNS / "collapse_show_r1161/r8_show.json", STG / D7 / "collapse_show_result.json")
    cp(RUNS / "collapse_show_r1161/result_r7_r8.json", STG / D7 / "collapse_show_checks.json")
    for f in sorted((RUNS / "day10_battle_full9").glob("*.png")):
        webp(f, STG / D7 / "battle_shots" / (f.stem + ".webp"))
    # 09 tests
    for f in sorted(glob.glob(str(ROOT / "_r1161/*summary*.json"))) + sorted(glob.glob(str(ROOT / "_r1161/editmode/*.xml"))) + sorted(glob.glob(str(ROOT / "_r1161/playmode/*.xml"))):
        cp(f, STG / D8 / Path(f).name)
    cp(ROOT / "_r1161/R1161_playmode_failures.md", STG / D8 / "R1161_playmode_failures.md")
    cp(RUNS / "_all.json", STG / D8 / "runs_all.json")
    cp(OUT / "R1161_battle7.csv", STG / D8 / "R1161_battle7.csv", must=True)
    cp(ROOT / "_r1161/R1161_regression.md", STG / D8 / "回归说明.md")
    # 10 art rework
    cp(OUT / "R1161_art_rework.csv", STG / D9 / "R1161_art_rework.csv")
    cp(ROOT / "_r1161/R1161_art_rework_report.md", STG / D9 / "美术返修与新增问题.md")
    cp(ROOT / "_r1161/R1161_blue_roof_stilt_house.md", STG / D9 / "蓝顶高窄住宅_stilt_house.md")
    webp(ROOT / "Assets/Art/TownArt/Sprite_Resident_02_01.png", STG / D9 / "stilt_house_sprite.webp", max_side=1200, q=90)
    webp(ROOT / "Assets/StreamingAssets/Day10R7/Art01/assets_world/house/d10_house_base_ta_resident_02_open_SE_000.png",
         STG / D9 / "stilt_house_d10_overlay_open_SE.webp", max_side=1200, q=90)
    # 11 real-input evidence
    cp(ROOT / "_r1161/R1161_real_input.md", STG / D10 / "实机操作说明.md")
    for nm, p in (("full9_tutorial", full9 / "full9_03_tutorial.png"), ("full9_road", full9 / "full9_03c_tutorial_road.png"),
                  ("full9_day3", full9 / "full9_day3_town.png"), ("full9_day9", full9 / "full9_day9_town.png"),
                  ("econ_balanced_day9", RUNS / "econ_balanced/balanced_d9_panorama.png"),
                  ("econ_residence_day9", RUNS / "econ_residence/residence_d9_panorama.png")):
        if p.exists():
            webp(p, STG / D10 / (nm + ".webp"))
    for f in sorted(glob.glob(str(ROOT / "_r1161/videos/*.mp4"))):
        cp(f, STG / D10 / Path(f).name)
    # launchers & provenance under 11
    ld = STG / D10
    for f in sorted(BUILD.glob("*R11.6.1*.bat")):
        cp(f, ld / "launchers" / f.name)
    cp(BUILD / "第十一日.provenance.json", ld / "第十一日.provenance.json")
    if (ROOT / "_r1161/launchers/verify.json").exists():
        cp(ROOT / "_r1161/launchers/launchers.csv", ld / "launchers_verify.csv")
        cp(ROOT / "_r1161/launchers/verify.json", ld / "launchers_verify.json")
    for f in sorted(glob.glob(str(ROOT / "_r1161/launchers/*.png"))):
        webp(f, ld / "launcher_screens" / (Path(f).stem + ".webp"), max_side=1280, q=82)
    (ld / "本地路径.txt").write_text(
        "工程：D:\\others\\TapTapGameJam\\11days_U6_R11\n分支：experiment/r11-player-experience\n"
        "运行输出：_r1161/runs、_r1161/saves、_r1161/editmode、_r1161/playmode、_r1161/launchers、_r1161/orient\n"
        "构建：Builds\\Windows_Unity6（第十一日.exe、第十一日.provenance.json、R11.6.1试玩存档、*R11.6.1*.bat）\n"
        "构建日志：Logs/cli/build_r1161h.log\n工具：Tools/r1161、Tools/r8、Tools/r10\n", encoding="utf-8")
    print("STAGED", STG)


if __name__ == "__main__":
    main()
