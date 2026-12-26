# -*- coding: utf-8 -*-
"""R11.7.1: assemble local delivery staging dir and MANIFEST.json."""
import hashlib, json, os, shutil, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1171/out"
DOCS = ROOT / "_r1171/stage_docs"
MEDIA = ROOT / "_r1171/media"
RUNS = ROOT / "_r1171/runs"
BUILD = ROOT / "Builds/Windows_Unity6"
STAMP = sys.argv[1] if len(sys.argv) > 1 else time.strftime("%Y%m%d_%H%M")
STAGE = ROOT / "_r1171/deliver" / ("R11.7.1_建筑返修接入与体验验收_" + STAMP)


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def cp(src, dst):
    src, dst = Path(src), Path(dst)
    if not src.exists():
        print("MISSING", src)
        return
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)


def main():
    if STAGE.exists():
        shutil.rmtree(STAGE)
    STAGE.mkdir(parents=True)
    # root files
    for f in ["README.md", "R1171_regression.md"]:
        cp(DOCS / f, STAGE / f)
    for f in ["R1171_asset_decisions.csv", "R1171_geometry_audit.csv", "R1171_remaining_art.csv",
              "R1171_day10_art_requirements.csv", "R1171_performance.csv", "R1171_memory_cycles.csv"]:
        cp(OUT / f, STAGE / f)
    # 00 report
    cp(DOCS / "00_验收报告.md", STAGE / "00_验收报告/00_验收报告.md")
    # 01
    d = STAGE / "01_测量与接入"
    for f in ["R1171_mapping.csv", "R1171_visual_fit_updates.json"]:
        cp(OUT / f, d / f)
    cp(DOCS / "01_测量与接入方法.md", d / "01_测量与接入方法.md")
    for p in sorted((MEDIA / "01_测量与接入").glob("*")):
        cp(p, d / "附注图" / p.name)
    # 02
    d = STAGE / "02_新旧对比截图"
    cp(DOCS / "02_新旧对比与高密度说明.md", d / "02_新旧对比与高密度说明.md")
    for p in sorted((MEDIA / "02_新旧对比截图").glob("*")):
        cp(p, d / p.name)
    # 03
    d = STAGE / "03_高密度与光照"
    for p in sorted((MEDIA / "03_高密度与光照").rglob("*")):
        if p.is_file():
            cp(p, d / p.relative_to(MEDIA / "03_高密度与光照"))
    # 04
    d = STAGE / "04_真实输入验证"
    cp(DOCS / "04_真实输入验证.md", d / "04_真实输入验证.md")
    for p in sorted((MEDIA / "04_真实输入验证").glob("*")):
        cp(p, d / p.name)
    for tag, sub in [("tierd_final", "新构建/tierd_meta.json"), ("tierd_baseline", "R11.7基线/tierd_meta.json")]:
        cp(ROOT / "_r1171" / tag / "tierd_meta.json", d / sub)
    cp(ROOT / "Tools/r1171/actions_6.json", d / "新构建/actions_6.json")
    cp(ROOT / "Tools/r1171/tierd_ext.py", d / "tierd_ext.py")
    # 05
    d = STAGE / "05_性能与内存"
    cp(DOCS / "05_性能与内存说明.md", d / "05_性能与内存说明.md")
    for src, name in [
        (RUNS / "r1171_perf/r1171_perf_report.json", "r1171_perf_report.json"),
        (RUNS / "r1171_perf/r7_battle_report.json", "r1171_perf_r7_battle_report.json"),
        (RUNS / "day10_battle_full9_compat/r7_battle_report.json", "day10_battle_full9_compat_r7_battle_report.json"),
        (RUNS / "day10_battle_full9_r1162/r7_battle_report.json", "day10_battle_full9_r1162_r7_battle_report.json"),
        (RUNS / "r1162_cycles_r1171/cycles_report.json", "cycles_report_R11.7.1.json"),
        (RUNS / "old_cycles_r1171/cycles_report.json", "cycles_report_R11.7_baseline.json"),
    ]:
        cp(src, d / name)
    # 06
    d = STAGE / "06_回归测试"
    cp(DOCS / "R1171_regression.md", d / "R1171_regression.md")
    cp(DOCS / "R1171_regression.md", STAGE / "R1171_regression.md")
    for f in ["editmode_final_r1171.txt", "playmode_final_r1171.txt"]:
        cp(ROOT / "_r1171/logs" / f, d / f)
    res = d / "运行结果"
    res.mkdir(parents=True, exist_ok=True)
    for run in sorted(RUNS.iterdir()):
        if not run.is_dir() or run.name == "before_build8":
            continue
        for p in list(run.glob("result_*.json")) + [run / "_run.json"]:
            if p.exists():
                cp(p, res / (run.name + "__" + p.name))
    # 07
    d = STAGE / "07_试玩入口与构建"
    cp(DOCS / "07_试玩入口说明.md", d / "07_试玩入口说明.md")
    cp(ROOT / "_r1171/launchers/verify_launchers.json", d / "verify_launchers.json")
    cp(BUILD / "第十一日.provenance.json", d / "第十一日.provenance.json")
    for bat in ["启动R11.7.1正式游戏.bat", "试玩R11.7.1全新存档.bat", "试玩R11.7.1保留进度.bat", "试玩R11.7.1通关后.bat",
                "试玩R11.7.1新建筑展示.bat", "试玩R11.7.1高密度城镇.bat", "试玩R11.7.1建筑检查.bat", "试玩R11.7.1第十日.bat"]:
        cp(BUILD / bat, d / "launchers" / bat)
    prov = json.loads((BUILD / "第十一日.provenance.json").read_text(encoding="utf-8"))
    bh = {"exe_sha256": sha(BUILD / "第十一日.exe"), "exe_size": (BUILD / "第十一日.exe").stat().st_size,
          "assembly_sha256": sha(BUILD / "第十一日_Data/Managed/Assembly-CSharp.dll"),
          "provenance": {"outcome": prov.get("outcome"), "startedAt": prov.get("startedAt"), "endedAt": prov.get("endedAt"),
                         "revision": prov.get("source", {}).get("revision"), "dirty": prov.get("source", {}).get("dirty")}}
    (d / "build_hashes.json").write_text(json.dumps(bh, ensure_ascii=False, indent=1), encoding="utf-8")
    # 08
    d = STAGE / "08_后续美术返修输入"
    cp(OUT / "R1171_remaining_art.csv", d / "R1171_remaining_art.csv")
    cp(OUT / "R1171_day10_art_requirements.csv", d / "R1171_day10_art_requirements.csv")
    cp(DOCS / "08_后续美术返修输入.md", d / "08_后续美术返修输入.md")
    # MANIFEST
    files = []
    for p in sorted(STAGE.rglob("*")):
        if p.is_file() and p.name != "MANIFEST.json":
            files.append({"path": p.relative_to(STAGE).as_posix(), "size": p.stat().st_size, "sha256": sha(p)})
    import subprocess
    head = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "HEAD"], capture_output=True, text=True).stdout.strip()
    man = {"schema": "r1171-manifest-1", "round": "R11.7.1", "stamp": STAMP, "folder": STAGE.name,
           "branch": "experiment/r11-player-experience-r117", "head": head,
           "baseline_sha": "96829529d4a3922e6f9f3ebb8a2f12c0484c6e5f",
           "runtime_build_revision": prov.get("source", {}).get("revision"),
           "file_count": len(files), "total_bytes": sum(f["size"] for f in files), "files": files}
    (STAGE / "MANIFEST.json").write_text(json.dumps(man, ensure_ascii=False, indent=1), encoding="utf-8")
    print("STAGE", STAGE)
    print("files", len(files) + 1, "MiB", round(man["total_bytes"] / 1048576, 2))


if __name__ == "__main__":
    main()
