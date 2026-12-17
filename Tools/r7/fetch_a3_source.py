# -*- coding: utf-8 -*-
"""Fetch the fixed Phase A.3 Day10Core source + recommended config into the Unity project.

Source of truth: D:/others/11days-day10-lab commit 561fbb5 (Phase A.3 delivery),
never the lab working tree (which carries later A4 experiments).
"""
import hashlib
import json
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LAB = r"D:\others\11days-day10-lab"
A3_COMMIT = "561fbb5530b515dc0aebeeb57d411c7d21d74507"
CORE_OUT = os.path.join(ROOT, "Assets", "Scripts", "Day10R7", "Core")
RES_OUT = os.path.join(ROOT, "Assets", "Resources", "Day10R7")
DRIVE_A3 = r"G:\我的云端硬盘\11days-review\Day10_R7_PhaseA3_20261217_1603\config\recommended.json"

CORE_FILES = [
    "Config.cs", "Contribution.cs", "Json.cs", "Layout.cs", "Model.cs", "SimModels.cs",
    "Simulation.cs", "Simulation.Export.cs", "Simulation.Flow.cs", "Simulation.Marks.cs",
    "Simulation.Move.cs", "SnapshotValidator.cs",
]


def git_bytes(spec):
    return subprocess.check_output(["git", "-C", LAB, "show", spec])


def sha256(b):
    return hashlib.sha256(b).hexdigest()


def main():
    os.makedirs(CORE_OUT, exist_ok=True)
    os.makedirs(RES_OUT, exist_ok=True)
    manifest = {
        "schema": "r7-day10core-source-1",
        "source_lab": LAB.replace("\\", "/"),
        "source_commit": A3_COMMIT,
        "source_branch": "experiment/day10-a3",
        "note": "Phase A.3 fixed copy; lab working tree / HEAD carries A4 experiments and is not used",
        "core_files": {},
        "config_files": {},
    }
    for name in CORE_FILES:
        b = git_bytes(A3_COMMIT + ":src/Day10Core/" + name)
        path = os.path.join(CORE_OUT, name)
        with open(path, "wb") as f:
            f.write(b)
        manifest["core_files"]["Assets/Scripts/Day10R7/Core/" + name] = {"sha256": sha256(b), "bytes": len(b)}
    for src, dst in [
        ("config/a3/recommended.json", "day10_r7_config.json"),
        ("config/a3/recommended_overrides.json", "day10_r7_config_overrides.json"),
    ]:
        b = git_bytes(A3_COMMIT + ":" + src)
        path = os.path.join(RES_OUT, dst)
        with open(path, "wb") as f:
            f.write(b)
        manifest["config_files"]["Assets/Resources/Day10R7/" + dst] = {"sha256": sha256(b), "bytes": len(b)}
    # cross-check against the delivered Drive config (content equality; line endings may differ)
    if os.path.exists(DRIVE_A3):
        drive = open(DRIVE_A3, "rb").read()
        local = open(os.path.join(RES_OUT, "day10_r7_config.json"), "rb").read()
        manifest["drive_config_crosscheck"] = {
            "path": DRIVE_A3,
            "drive_sha256": sha256(drive),
            "git_sha256": sha256(local),
            "raw_equal": drive == local,
            "json_equal": json.loads(drive) == json.loads(local),
        }
    out = os.path.join(RES_OUT, "source_manifest.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)
    print(json.dumps({"core_files": len(CORE_FILES), "config_files": 2,
                      "crosscheck": manifest.get("drive_config_crosscheck", {}).get("json_equal"),
                      "raw_equal": manifest.get("drive_config_crosscheck", {}).get("raw_equal")}, ensure_ascii=False))


if __name__ == "__main__":
    main()
