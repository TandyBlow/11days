# -*- coding: utf-8 -*-
"""Stage the slim R12.0.1 review package locally and copy it to Google Drive with verification."""
import hashlib
import io
import json
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
RESULTS = os.path.join(ROOT, "Tools", "r1201", "results")
DELIVER_LOCAL = os.path.join(ROOT, "_r1201", "deliver")
G_BASE = r"G:\我的云端硬盘\11days-review\02_开发任务"

README = """# R12.0.1 街区发展、建设取舍与第十日攻防模拟实验 — 评审入口

本包是 R12.0.1 后续模拟实验的精简评审交付（中文 Markdown 入口，非网页）。完整原始数据与日志保留在本地
`D:\\others\\TapTapGameJam\\11days_r117\\_r1201\\`，未上传。

## 先读

1. `00_实验结论.md`：40 个设计问题的回答、值得开发/被否定的机制、推荐参数、未解决问题。
2. `README.md`：本文件（包结构、分支与提交、复现命令）。
3. `04_街区改造/地图对照说明.md` 与 `04_街区改造/maps/`：16 组前后地图对照与选择理由。
4. `10_联合实验/R1201_推荐配置.json`：推荐规则参数 JSON（仅模拟结论，未改正式游戏）。

## 代码状态

- 仓库：`D:\\others\\TapTapGameJam\\11days_r117`（worktree）
- 分支：`experiment/r12-economy-lab`
- 基线：`25131d6d2358e61c4dd02897cddbc29fbf3cfe89`（R12.0）
- 本包对应提交与变更文件清单见 `13_测试与复现/GIT_INFO.md`；源码副本见 `13_测试与复现/src/`。
- 未修改正式游戏规则/配置/Unity 场景/Prefab/存档结构；未接入新美术；未合并 main。

## 目录

| 目录 | 内容 |
|---|---|
| 00_实验结论.md | 40 问回答、机制取舍、推荐配置、遗留问题 |
| 01_基线复核/ | R12.0 审计、B0/B1/B1_r120_orig 复核 |
| 02_动态街区需求/ | D0–D4 分区、A–E 生成、奖励、求解器、稳定性 |
| 03_建筑组合/ | 16+8+4 组合目录、C0–C7、距离/叠加/奖励、刷取 |
| 04_街区改造/ | 39 状态 P0–P11、费用方案、人工压力档位 |
| 05_建筑差异化与农业/ | 购买原因、替代、边际、功能定位、农业 A0–A6 |
| 06_记忆机制/ | K0–K8、保留规则、刷取检查 |
| 07_攻击规模/ | T0–T8、人口档位、第九日拆改极端态 |
| 08_记忆与塔防/ | F0–F10 × T 规则、强度、叠加、局部/全局 |
| 09_对抗策略与漏洞/ | 41 个命名策略、自动搜索/验证/留出 |
| 10_联合实验/ | B0–B10 经济与战斗、配对差 |
| 11_操作与性能/ | 操作节拍模型、桌面隔离性能计时 |
| 12_推荐配置/ | R1201_推荐配置.json |
| 13_测试与复现/ | 复现命令、测试文件、源码副本、Git 信息 |

## 复现

见 `13_测试与复现/README.md`；完整命令见源码副本中的 `Tools/r1201/README.md`。
"""


def _hash(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def _copy(src, dst_dir, src_results=RESULTS):
    if not os.path.exists(src):
        print("MISSING skip", src)
        return None
    os.makedirs(dst_dir, exist_ok=True)
    dst = os.path.join(dst_dir, os.path.basename(src))
    shutil.copyfile(src, dst)
    return dst


def _git_info():
    import subprocess
    def run(args):
        try:
            return subprocess.run(["git"] + args, cwd=ROOT, capture_output=True, text=True,
                                  encoding="utf-8", errors="replace").stdout.strip()
        except Exception as e:
            return "ERR " + str(e)
    lines = ["# Git 信息", "",
             "- 分支：`%s`" % run(["rev-parse", "--abbrev-ref", "HEAD"]),
             "- 当前 HEAD：`%s`" % run(["rev-parse", "HEAD"]),
             "- R12.0 基线：`25131d6d2358e61c4dd02897cddbc29fbf3cfe89`", "",
             "## 提交日志（基线之后）", "```", run(["log", "--oneline", "25131d6d..HEAD"]), "```", "",
             "## 相对基线变更文件", "```", run(["diff", "--stat", "25131d6d..HEAD"]), "```", ""]
    return "\n".join(lines)


def stage():
    name = "R12.0.1_街区记忆与攻防模拟_" + time.strftime("%Y%m%d_%H%M")
    local_root = os.path.join(DELIVER_LOCAL, name)
    if os.path.isdir(local_root):
        shutil.rmtree(local_root)
    os.makedirs(local_root)
    R = RESULTS
    io.open(os.path.join(local_root, "README.md"), "w", encoding="utf-8", newline="\n").write(README)
    _copy(os.path.join(R, "R1201_实验结论.md"), local_root)
    if not os.path.exists(os.path.join(local_root, "00_实验结论.md")):
        _copy(os.path.join(R, "R1201_实验结论.md"), local_root)
        try:
            os.rename(os.path.join(local_root, "R1201_实验结论.md"), os.path.join(local_root, "00_实验结论.md"))
        except Exception:
            pass
    folders = {
        "01_基线复核": ["R1201_基线复核.md", "R1201_phase0_baseline.csv", "R1201_r120_audit.json"],
        "02_动态街区需求": ["R1201_district_needs_summary.md", "R1201_district_needs.csv", "R1201_district_needs_agg.csv",
                       "R1201_district_stability_summary.csv", "R1201_district_stability.csv"],
        "03_建筑组合": ["R1201_combinations_summary.md", "R1201_combinations.csv", "R1201_combinations_agg.csv",
                       "R1201_combinations_catalog.csv", "R1201_combinations_discovery.csv", "R1201_combinations_farming.csv"],
        "04_街区改造": ["R1201_redevelopment_summary.md", "R1201_redevelopment.csv", "R1201_redevelopment_agg.csv",
                        "R1201_redevelopment_state_value.csv", "R1201_redev_maps.csv"],
        "05_建筑差异化与农业": ["R1201_building_roles_summary.md", "R1201_building_roles.csv", "R1201_building_marginal.csv",
                          "R1201_building_substitution.csv", "R1201_building_orientations.csv", "R1201_agri_variants.csv"],
        "06_记忆机制": ["R1201_memory_summary.md", "R1201_memories.csv", "R1201_memories_agg.csv",
                      "R1201_memory_retention.csv", "R1201_memory_exploits.csv"],
        "07_攻击规模": ["R1201_attack_scaling_summary.md", "R1201_attack_scaling.csv", "R1201_attack_scaling_pop.csv",
                      "R1201_attack_scaling_demolition.csv", "R1201_attack_scaling_rules.csv"],
        "08_记忆与塔防": ["R1201_memory_battle_summary.md", "R1201_memory_battle.csv", "R1201_memory_battle_strength.csv",
                      "R1201_memory_battle_stacking.csv", "R1201_memory_battle_localglobal.csv"],
        "09_对抗策略与漏洞": ["R1201_adversarial_summary.md", "R1201_adversarial.csv", "R1201_adversarial_objectives.csv",
                      "R1201_adversarial_search.csv"],
        "10_联合实验": ["R1201_joint_summary.md", "R1201_joint.csv", "R1201_joint_by_strategy.csv",
                      "R1201_joint_paired.csv", "R1201_joint_battles.csv", "R1201_joint_battles_agg.csv"],
        "12_推荐配置": ["R1201_推荐配置.json"],
        "11_操作与性能": ["R1201_mobile_perf_summary.md", "R1201_mobile_ops.csv", "R1201_mobile_ops_agg.csv",
                        "R1201_perf_bench.csv"],
    }
    for sub, files in folders.items():
        for fn in files:
            _copy(os.path.join(R, fn), os.path.join(local_root, sub))
    # map folder
    maps_src = os.path.join(R, "R1201_redev_maps")
    maps_dst = os.path.join(local_root, "04_街区改造", "maps")
    os.makedirs(maps_dst, exist_ok=True)
    if os.path.isdir(maps_src):
        for fn in sorted(os.listdir(maps_src)):
            if fn.lower().endswith(".png"):
                shutil.copyfile(os.path.join(maps_src, fn), os.path.join(maps_dst, fn))
    exp = os.path.join(R, "R1201_redev_maps_说明.md")
    if os.path.exists(exp):
        _copy(exp, os.path.join(local_root, "04_街区改造"))
        try:
            os.rename(os.path.join(local_root, "04_街区改造", "R1201_redev_maps_说明.md"),
                      os.path.join(local_root, "04_街区改造", "地图对照说明.md"))
        except Exception:
            pass
    # tests & reproduce
    tdir = os.path.join(local_root, "13_测试与复现")
    os.makedirs(tdir, exist_ok=True)
    for rel in ["Tools/r1201/README.md", "Tools/r1201/tests/test_r1201.py", "Tools/r120/tests/test_r120.py"]:
        src = os.path.join(ROOT, rel)
        if os.path.exists(src):
            d = os.path.join(tdir, "src", os.path.dirname(rel))
            os.makedirs(d, exist_ok=True)
            shutil.copyfile(src, os.path.join(tdir, "src", rel))
    for rel in ["Tools/r1201/r1201lib/common.py", "Tools/r1201/r1201lib/sim_ext.py", "Tools/r1201/r1201lib/districts.py",
                "Tools/r1201/r1201lib/combos2.py", "Tools/r1201/r1201lib/redev2.py", "Tools/r1201/r1201lib/roles.py",
                "Tools/r1201/r1201lib/memory.py", "Tools/r1201/r1201lib/battle2.py", "Tools/r1201/r1201lib/attack_scale.py",
                "Tools/r1201/r1201lib/memory_battle.py", "Tools/r1201/r1201lib/econ2.py", "Tools/r1201/r1201lib/adversarial.py",
                "Tools/r1201/r1201lib/joint.py", "Tools/r1201/r1201lib/mobile_perf.py", "Tools/r1201/cs/ExpHooks.cs",
                "Tools/r1201/cs/Runner.cs", "Tools/r1201/cs/prepare_cs.py",
                "Tools/r1201/run_phase0.py", "Tools/r1201/run_phase1.py", "Tools/r1201/run_phase2.py",
                "Tools/r1201/run_phase3.py", "Tools/r1201/run_phase4.py", "Tools/r1201/run_phase5.py",
                "Tools/r1201/run_phase6.py", "Tools/r1201/run_phase7.py", "Tools/r1201/run_phase8.py",
                "Tools/r1201/run_phase9.py", "Tools/r1201/run_phase10.py"]:
        src = os.path.join(ROOT, rel)
        if os.path.exists(src):
            dst = os.path.join(tdir, "src", rel)
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.copyfile(src, dst)
    io.open(os.path.join(tdir, "GIT_INFO.md"), "w", encoding="utf-8", newline="\n").write(_git_info())
    repro = """# 测试与复现

- 测试：`python -m pytest Tools/r120/tests -q`、`python -m pytest Tools/r1201/tests -q`（R12.0 回归见 `R1201_测试记录.md`）。
- 复现命令、种子与配置见 `src/Tools/r1201/README.md`。
- 源码副本在 `src/Tools/r1201/` 与 `src/Tools/r120/tests/test_r120.py`；完整运行后原始记录（逐局 JSONL、战斗输出、日志、快照）
  保留在本地 `D:\\others\\TapTapGameJam\\11days_r117\\_r1201\\`。
- 本包只含精简后的汇总 CSV、摘要 Markdown、推荐配置 JSON、测试记录与 16 组前后地图 PNG；完整逐局 CSV、全量搜索候选与构建产物未上传。
"""
    io.open(os.path.join(tdir, "README.md"), "w", encoding="utf-8", newline="\n").write(repro)
    for _fn in ("R1201_测试记录.md", "R1201_样本统计.json"):
        if os.path.exists(os.path.join(R, _fn)):
            _copy(os.path.join(R, _fn), tdir)
    # manifest
    files = []
    total = 0
    for dp, dn, fn in os.walk(local_root):
        for f in sorted(fn):
            p = os.path.join(dp, f)
            sz = os.path.getsize(p)
            total += sz
            files.append({"path": os.path.relpath(p, local_root).replace("\\", "/"), "bytes": sz, "sha256": _hash(p)})
    man = {"package": name, "created": time.strftime("%Y-%m-%d %H:%M:%S"), "file_count": len(files),
           "total_bytes": total, "total_mib": round(total / 1048576.0, 2), "files": files}
    io.open(os.path.join(local_root, "MANIFEST.json"), "w", encoding="utf-8", newline="\n").write(
        json.dumps(man, ensure_ascii=False, indent=1))
    print("staged", local_root, "files", len(files), "MiB", man["total_mib"])
    return local_root, man


def copy_to_drive(local_root, name):
    dst = os.path.join(G_BASE, name)
    if os.path.exists(dst):
        raise SystemExit("target exists: " + dst)
    os.makedirs(dst, exist_ok=False)
    ok = 0
    bad = []
    for dp, dn, fn in os.walk(local_root):
        rel = os.path.relpath(dp, local_root)
        target_dir = dst if rel == "." else os.path.join(dst, rel)
        os.makedirs(target_dir, exist_ok=True)
        for f in fn:
            s = os.path.join(dp, f)
            t = os.path.join(target_dir, f)
            shutil.copyfile(s, t)
            if _hash(s) == _hash(t):
                ok += 1
            else:
                bad.append(os.path.join(rel, f))
    print("copied", ok, "bad", bad)
    if bad:
        raise SystemExit("hash mismatch")
    man = json.load(io.open(os.path.join(dst, "MANIFEST.json"), encoding="utf-8"))
    n = 0
    sz = 0
    for dp, dn, fn in os.walk(dst):
        for f in fn:
            n += 1
            sz += os.path.getsize(os.path.join(dp, f))
    print("drive", dst, "files", n, "bytes", sz, "manifest", man["file_count"], man["total_bytes"])
    return dst, n, sz


def main():
    if "--stage-only" in sys.argv:
        stage()
        return
    local_root, man = stage()
    name = man["package"]
    if man["total_mib"] > 30.0:
        print("WARNING: package exceeds 30 MiB:", man["total_mib"])
    dst, n, sz = copy_to_drive(local_root, name)
    print("DONE", dst, n, sz)


if __name__ == "__main__":
    main()
