# -*- coding: utf-8 -*-
"""Stage the R11.6.2-B Google Drive review package locally, then verify counts/bytes/hashes."""
import hashlib, json, os, shutil, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tools/r1162b/out"
MEDIA = ROOT / "_r1162b/deliver_media"
RUNS = ROOT / "_r1162b/runs"
TAG = sys.argv[1] if len(sys.argv) > 1 else "20261226_0200"
NAME = "R11.6.2-B_建筑与经营审查_" + TAG
STAGE = ROOT / "_r1162b/deliver" / NAME


def cp(src, rel):
    src = Path(src)
    if not src.exists():
        print("MISSING", src)
        return False
    dst = STAGE / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    return True


def cpdir(src, rel, pattern=None):
    src = Path(src)
    if not src.exists():
        print("MISSING DIR", src)
        return 0
    n = 0
    for f in sorted(src.iterdir()):
        if not f.is_file():
            continue
        if pattern and not f.name.lower().endswith(pattern):
            continue
        dst = STAGE / rel / f.name
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(f, dst)
        n += 1
    return n


def main():
    if STAGE.exists():
        shutil.rmtree(STAGE)
    for sub in ["00_结论与问题优先级", "01_全建筑方向与占地审计", "02_旧建筑美术返修输入", "03_R11.6.1数据纠错",
                "04_真实经营与操作体验", "05_十种经营策略", "06_逐建筑价值", "07_经营节奏", "08_第十日布局价值",
                "09_程序回归与性能", "10_试玩入口与复现方式"]:
        (STAGE / sub).mkdir(parents=True, exist_ok=True)
    # root
    for f in ["README.md", "R1162B_建筑方向审计.csv", "R1162B_建筑返修清单.csv", "R1162B_九日经营逐日数据.csv",
              "R1162B_策略汇总.csv", "R1162B_建筑经济价值.csv", "R1162B_资金对账.csv", "R1162B_经营节奏.csv",
              "R1162B_第十日战斗结果.csv", "R1162B_问题优先级.md", "R1162B_R12设计依据.md", "R1162B_审计逐条回答.md"]:
        cp(OUT / f, f)
    cp(OUT / "R1162B_配对实验_合并.csv", "R1162B_配对实验.csv")
    # 00
    for f in ["R1162B_问题优先级.md", "R1162B_审计逐条回答.md", "R1162B_R12设计依据.md"]:
        cp(OUT / f, "00_结论与问题优先级/" + f)
    # 01
    for f in ["R1162B_建筑方向审计.csv", "R1162B_建筑方向审计_精灵.csv", "R1162B_主体底板统计.csv", "R1162B_audit_buildings_summary.json"]:
        cp(OUT / f, "01_全建筑方向与占地审计/" + f)
    # 02
    cp(OUT / "R1162B_建筑返修清单.csv", "02_旧建筑美术返修输入/R1162B_建筑返修清单.csv")
    cpdir(MEDIA / "02_旧建筑美术返修输入", "02_旧建筑美术返修输入/叠加证据")
    # 03
    for f in ["R1162B_经济审计纠错.md", "R1162B_九日经营时间点.csv", "R1162B_九日累计与资产.csv", "R1162B_资金对账.csv", "R1162B_九日经营逐日数据.csv"]:
        cp(OUT / f, "03_R11.6.1数据纠错/" + f)
    # 04
    for b in ["a", "b", "c"]:
        cp(RUNS / ("build8_" + b) / "build8_report.json", "04_真实经营与操作体验/build8_%s_report.json" % b)
        cp(RUNS / ("build8_" + b) / "_run.json", "04_真实经营与操作体验/build8_%s_run.json" % b)
    cp(OUT / "R1162B_操作体验清单.md", "04_真实经营与操作体验/R1162B_操作体验清单.md")
    cpdir(MEDIA / "04_真实经营与操作体验/建筑UI", "04_真实经营与操作体验/建筑UI")
    cp(OUT / "R1162B_市场UI连续操作_C类.mp4", "04_真实经营与操作体验/R1162B_市场UI连续操作_C类.mp4")
    cp(RUNS / "build8_market_video/build8_report.json", "04_真实经营与操作体验/build8_market_video_report.json")
    tdir = ROOT / "_r1162b/tierd"
    if (tdir / "tierd_meta.json").exists():
        cp(tdir / "tierd_meta.json", "04_真实经营与操作体验/真实鼠标键盘/tierd_meta.json")
    elif (tdir / "player.log").exists():
        cp(tdir / "player.log", "04_真实经营与操作体验/D类真实鼠标键盘_尝试日志_player.log")
    # 05
    for f in ["R1162B_策略汇总.csv", "R1162B_九日经营逐日数据.csv", "R1162B_九日累计与资产.csv"]:
        cp(OUT / f, "05_十种经营策略/" + f)
    cpdir(MEDIA / "05_十种经营策略/接触表", "05_十种经营策略/接触表")
    cpdir(MEDIA / "05_十种经营策略/第九日全岛", "05_十种经营策略/第九日全岛")
    cpdir(MEDIA / "05_十种经营策略/第九日街区", "05_十种经营策略/第九日街区")
    cpdir(OUT / "plans", "05_十种经营策略/plans")
    # 06
    for f in ["R1162B_建筑经济价值.csv", "R1162B_配对实验.csv"]:
        cp(OUT / f, "06_逐建筑价值/" + ("R1162B_配对实验_建筑经济.csv" if f == "R1162B_配对实验.csv" else f))
    cp(ROOT / "_r1162b/pairs/paired.json", "06_逐建筑价值/paired.json")
    # 07
    for f in ["R1162B_经营节奏.csv", "pacing_agg.json"]:
        cp(OUT / f, "07_经营节奏/" + f)
    # 08
    for f in ["R1162B_第十日战斗结果.csv", "R1162B_配对实验_战斗.csv"]:
        cp(OUT / f, "08_第十日布局价值/" + f)
    cpdir(MEDIA / "08_第十日布局价值/十策略战斗", "08_第十日布局价值/十策略战斗")
    cpdir(MEDIA / "08_第十日布局价值/配对布局", "08_第十日布局价值/配对布局")
    if (ROOT / "_r1162b/layoutpairs").exists():
        for p in sorted((ROOT / "_r1162b/layoutpairs").glob("*.json")):
            cp(p, "08_第十日布局价值/布局快照与清单/" + p.name)
    # 09
    for f in ["editmode_final.xml", "playmode_final.xml"]:
        cp(ROOT / "_r1162b/tests" / f, "09_程序回归与性能/" + f)
    for f in ["R1162B_回归测试摘要.md", "R1162B_首战尖峰定位.md", "spike_audit.json"]:
        cp(OUT / f, "09_程序回归与性能/" + f)
    cp(RUNS / "r1162_cycles/cycles_report.json", "09_程序回归与性能/cycles_report.json")
    cp(RUNS / "r1162_cycles/_run.json", "09_程序回归与性能/cycles_run.json")
    cp(OUT / "R1162B_场景回归结果.json", "09_程序回归与性能/R1162B_场景回归结果.json", ) if (OUT / "R1162B_场景回归结果.json").exists() else None
    # 10
    for f in ["R1162B_复现命令.md", "R1162B_试玩入口说明.md"]:
        cp(OUT / f, "10_试玩入口与复现方式/" + f)
    if (ROOT / "_r1162b/launchers/verify_launchers.json").exists():
        cp(ROOT / "_r1162b/launchers/verify_launchers.json", "10_试玩入口与复现方式/verify_launchers.json")
        cp(ROOT / "_r1162b/launchers/real_save_hash_evidence.json", "10_试玩入口与复现方式/real_save_hash_evidence.json")
        for p in (ROOT / "_r1162b/launchers").glob("shot_*.png"):
            from PIL import Image
            Image.open(p).convert("RGB").save(STAGE / "10_试玩入口与复现方式" / (p.stem + ".webp"), "WEBP", quality=86, method=5)
    # manifest
    files = []
    for dp, _, fs in os.walk(STAGE):
        for f in sorted(fs):
            p = Path(dp) / f
            h = hashlib.sha256(p.read_bytes()).hexdigest()
            files.append({"path": str(p.relative_to(STAGE)).replace("\\", "/"), "bytes": p.stat().st_size, "sha256": h})
    total = sum(x["bytes"] for x in files)
    (STAGE / "MANIFEST.json").write_text(json.dumps({"tag": TAG, "files": len(files), "bytes": total, "items": files}, ensure_ascii=False, indent=1), encoding="utf-8")
    print("STAGE", STAGE)
    print("files", len(files), "bytes", total, "MiB", round(total / 1048576, 2))
    return STAGE


if __name__ == "__main__":
    main()
