# -*- coding: utf-8 -*-
"""R11.6.1: assemble local cloud staging package (Drive-ready, no web page)."""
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
STG = ROOT / "_r1161/cloud/R11.6.1_方向经营与性能修复_" + (sys.argv[1] if len(sys.argv) > 1 else time.strftime("%Y%m%d_%H%M"))
BUILD = ROOT / "Builds/Windows_Unity6"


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


def pair(a, b, dst, la="修复前 R11.6", lb="修复后 R11.6.1", q=86):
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


SUBS = ["00_说明", "01_朝向审计", "02_经营流程", "03_性能", "04_第十日", "05_回归测试", "06_构建与入口",
        "07_试玩与录像", "08_PlayMode分诊", "09_原始数据", "10_本地证据位置"]


def main():
    if STG.exists():
        shutil.rmtree(STG)
    for s in SUBS:
        (STG / s).mkdir(parents=True, exist_ok=True)
    # CSVs / reports to package root
    for f in sorted(glob.glob(str(OUT / "R1161_*"))):
        cp(f, STG / Path(f).name)
    # 01 orientation
    for f in sorted(glob.glob(str(ROOT / "_r1161/orient/overlays/*.jpg"))):
        cp(f, STG / "01_朝向审计/overlays" / Path(f).name)
    cp(ROOT / "_r1161/R1161_orientation_report.md", STG / "01_朝向审计/朝向检测与量化报告.md")
    # 02 economy
    for s in ("balanced", "residence", "commercial", "agriculture", "compact", "beautify"):
        d = RUNS / ("econ_" + s)
        for png in sorted(d.glob("*.png")):
            webp(png, STG / "02_经营流程/screenshots" / (png.stem + ".webp"))
        pics = [("全景 Day1", d / (s + "_d1_panorama.png")), ("全景 Day3", d / (s + "_d3_panorama.png")),
                ("全景 Day5", d / (s + "_d5_panorama.png")), ("全景 Day7", d / (s + "_d7_panorama.png")),
                ("全景 Day9", d / (s + "_d9_panorama.png")), ("住宅", d / (s + "_d9_residential.png")),
                ("商业", d / (s + "_d9_commercial.png")), ("喷泉", d / (s + "_d9_fountain.png")),
                ("农田", d / (s + "_d9_farmland.png")), ("海岸", d / (s + "_d9_coast.png"))]
        sheet(pics, STG / "02_经营流程" / ("%s_day1-9_sheet.webp" % s), cols=5, title=s + " 经营实机（Day1/3/5/7/9 + Day9 特写）")
    cp(OUT / "R1161_economy_daily.csv", STG / "02_经营流程/R1161_economy_daily.csv")
    cp(OUT / "economy_summary.json", STG / "02_经营流程/economy_summary.json")
    # 03 perf
    cp(OUT / "R1161_frame_spikes.csv", STG / "03_性能/R1161_frame_spikes.csv")
    cp(OUT / "R1161_memory_audit.csv", STG / "03_性能/R1161_memory_audit.csv")
    cp(RUNS / "day10_battle_full9/r7_battle_report.json", STG / "03_性能/day10_battle_full9_report.json")
    cp(RUNS / "collapse_show_r1161/result_r7_r8.json", STG / "03_性能/collapse_show_result.json")
    if (BASE_RUNS / "day10_collapse_show").exists():
        for n, b in (("2_early", "r8_show_clockSE_2_early.png"), ("5_ruin", "r8_show_clockSE_5_ruin.png")):
            pair(BASE_RUNS / "day10_collapse_show" / b, RUNS / "collapse_show_r1161" / b,
                 STG / "03_性能/collapse_clockSE_%s_before_after.webp" % n)
    # 04 day10
    cp(OUT / "R1161_day10_mapping.csv", STG / "04_第十日/R1161_day10_mapping.csv")
    cp(ROOT / "_r1161/R11.7_素材规格清单.md", STG / "04_第十日/R11.7_素材规格清单.md")
    for f in sorted((RUNS / "day10_battle_full9").glob("*.png")):
        webp(f, STG / "04_第十日/battle_shots" / (f.stem + ".webp"))
    # 05 regression
    for f in sorted(glob.glob(str(ROOT / "_r1161/*summary*.json"))) + sorted(glob.glob(str(ROOT / "_r1161/editmode/*.xml"))):
        cp(f, STG / "05_回归测试" / Path(f).name)
    cp(RUNS / "_all.json", STG / "05_回归测试/runs_all.json")
    # 06 build & launchers
    for f in sorted(BUILD.glob("*R11.6.1*.bat")):
        cp(f, STG / "06_构建与入口/launchers" / f.name)
    cp(BUILD / "第十一日.provenance.json", STG / "06_构建与入口/第十一日.provenance.json")
    if (ROOT / "_r1161/launchers/launchers.csv").exists():
        cp(ROOT / "_r1161/launchers/launchers.csv", STG / "06_构建与入口/launchers_verify.csv")
        cp(ROOT / "_r1161/launchers/verify.json", STG / "06_构建与入口/launchers_verify.json")
    # 07 videos/screens
    for v in sorted(glob.glob(str(ROOT / "_r1161/videos/*.mp4"))):
        cp(v, STG / "07_试玩与录像" / Path(v).name)
    full9 = RUNS / "full9_r1161"
    if full9.exists():
        shots = [("Day1", full9 / "full9_04_town_day1.png"), ("Day3", full9 / "full9_day3_town.png"),
                 ("Day5", full9 / "full9_day5_town.png"), ("Day7", full9 / "full9_day7_town.png"),
                 ("Day9", full9 / "full9_day9_town.png"), ("Day10 开战", full9 / "full9_day10_r7_battle_a.png"),
                 ("结局", full9 / "full9_ending_r7_good.png")]
        sheet(shots, STG / "07_试玩与录像/full9_natural_run_sheet.webp", cols=4, title="自然流程九日 + 第十日（r7_full9 实机）")
    # 08 playmode
    cp(ROOT / "_r1161/R1161_playmode_failures.md", STG / "08_PlayMode分诊/R1161_playmode_failures.md")
    for f in glob.glob(str(ROOT / "_r1161/*playmode*")):
        cp(f, STG / "08_PlayMode分诊" / Path(f).name)
    # 09 raw
    cp(OUT / "plans/plans_meta.json", STG / "09_原始数据/plans_meta.json")
    for s in ("balanced", "residence", "commercial", "agriculture", "compact", "beautify"):
        cp(RUNS / ("econ_" + s) / "town_report_management.json", STG / "09_原始数据" / ("town_report_econ_%s.json" % s))
    for f in sorted((RUNS / "day10_battle_full9").glob("result_*.json")):
        cp(f, STG / "09_原始数据" / f.name)
    # 10 local paths
    (STG / "10_本地证据位置/本地路径.txt").write_text(
        "工程：D:\\others\\TapTapGameJam\\11days_U6_R11\n分支：experiment/r11-player-experience\n"
        "运行输出：_r1161/runs、_r1161/saves、_r1161/editmode、_r1161/playmode、_r1161/launchers、_r1161/orient\n"
        "构建：Builds\\Windows_Unity6（第十一日.exe、*.provenance.json、R11.6.1试玩存档）\n"
        "构建日志：Logs/cli/build_r1161.log\n工具：Tools/r1161、Tools/r8、Tools/r10\n", encoding="utf-8")
    print("STAGED", STG)


if __name__ == "__main__":
    main()
