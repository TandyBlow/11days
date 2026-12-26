# -*- coding: utf-8 -*-
"""Assemble the R12.0 delivery package locally (staging) and copy to Google Drive review folder."""
import argparse
import hashlib
import json
import os
import shutil
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
LOCAL = os.path.join(ROOT, "_r120", "full")
DELIVER_ROOT = os.path.join(ROOT, "_r120", "deliver")
G_ROOT = r"G:\我的云端硬盘\11days-review\02_开发任务"

SUBDIRS = ["00_实验结论与推荐方案", "01_正式基线与一致性验证", "02_建筑组合", "03_道路服务距离",
           "04_建筑差异化", "05_街区改造", "06_机制组合与消融", "07_建造决策案例", "08_不同策略九日布局",
           "09_第十日战斗关联", "10_R12.1正式设计建议"]
ROOT_FILES = ["README.md", "R120_实验结论.md", "R120_机制对比.csv", "R120_策略对比.csv", "R120_建筑价值.csv",
              "R120_逐日经营.csv", "R120_决策案例.csv", "R120_改造价值.csv", "R120_战斗关联.csv",
              "R120_参数敏感性.csv", "R120_推荐配置.json", "R120_R12.1设计建议.md", "MANIFEST.json"]


def _copy(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if os.path.isfile(src):
        shutil.copy2(src, dst)


def _size_dir(d):
    n = 0
    b = 0
    for root, _dirs, files in os.walk(d):
        for f in files:
            n += 1
            b += os.path.getsize(os.path.join(root, f))
    return n, b


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--timestamp", default=time.strftime("%Y%m%d_%H%M"))
    ap.add_argument("--no-drive", action="store_true")
    a = ap.parse_args()
    name = "R12.0_经营机制模拟实验_" + a.timestamp
    stage = os.path.join(DELIVER_ROOT, name)
    if os.path.exists(stage):
        shutil.rmtree(stage)
    for sd in SUBDIRS:
        os.makedirs(os.path.join(stage, sd), exist_ok=True)
    # root files from report output (Tools/r120/results) + MANIFEST generated there
    res = os.path.join(HERE, "results")
    for f in ROOT_FILES:
        p = os.path.join(res, f)
        if os.path.isfile(p):
            _copy(p, os.path.join(stage, f))
    # per-folder copies (selection done by report.py into Tools/r120/results/pkg/)
    pkg = os.path.join(res, "pkg")
    if os.path.isdir(pkg):
        for sd in SUBDIRS:
            src = os.path.join(pkg, sd)
            if os.path.isdir(src):
                for fn in sorted(os.listdir(src)):
                    _copy(os.path.join(src, fn), os.path.join(stage, sd, fn))
    # manifest refresh
    files = []
    for root, _dirs, fs in os.walk(stage):
        for f in sorted(fs):
            if f == "MANIFEST.json":
                continue
            fp = os.path.join(root, f)
            rel = os.path.relpath(fp, stage).replace("\\", "/")
            h = hashlib.sha256()
            with open(fp, "rb") as fh:
                for chunk in iter(lambda: fh.read(65536), b""):
                    h.update(chunk)
            files.append({"path": rel, "bytes": os.path.getsize(fp), "sha256": h.hexdigest()})
    n_files, n_bytes = _size_dir(stage)
    man = {"schema": "r120-delivery-manifest-1", "package": name, "files": files,
           "file_count": n_files, "total_bytes": n_bytes, "total_mib": round(n_bytes / 1048576.0, 2)}
    with open(os.path.join(stage, "MANIFEST.json"), "w", encoding="utf-8") as f:
        json.dump(man, f, ensure_ascii=False, indent=1)
    with open(os.path.join(res, "MANIFEST.json"), "w", encoding="utf-8") as f:
        json.dump(man, f, ensure_ascii=False, indent=1)
    print("staged", stage, n_files, "files", round(n_bytes / 1048576.0, 2), "MiB")
    if not a.no_drive:
        os.makedirs(G_ROOT, exist_ok=True)
        dst = os.path.join(G_ROOT, name)
        if os.path.exists(dst):
            print("drive target exists, not overwriting:", dst)
        else:
            shutil.copytree(stage, dst)
            d_n, d_b = _size_dir(dst)
            print("copied to drive", dst, d_n, "files", round(d_b / 1048576.0, 2), "MiB")
            try:
                st = shutil.disk_usage("G:\\")
                print("G free MiB", round(st.free / 1048576.0, 1))
            except Exception as e:
                print("G usage unknown", e)
    try:
        st = shutil.disk_usage("D:\\")
        print("D free GiB", round(st.free / 1073741824.0, 2))
    except Exception:
        pass


if __name__ == "__main__":
    main()
