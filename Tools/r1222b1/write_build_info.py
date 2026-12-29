# -*- coding: utf-8 -*-
"""Write docs/r12222b1/build/build_info.json for the final build (build10) and the sample build (build9)."""
import hashlib
import json
import os
import subprocess

WT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BD = os.path.join(WT, "docs", "r12222b1", "build")
EXE = os.path.join(WT, "Builds", "Windows_Unity6", "第十一日.exe")
DLL = os.path.join(WT, "Builds", "Windows_Unity6", "第十一日_Data", "Managed", "Game.dll")


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def git(*a):
    return subprocess.check_output(["git"] + list(a), cwd=WT, text=True).strip()


def prov(name):
    p = json.load(open(os.path.join(BD, name), encoding="utf-8"))
    return {"built_at": p["startedAt"] + " .. " + p["endedAt"], "revision": p["source"]["revision"],
            "dirty": p["source"]["dirty"], "log_file": p["build"].get("logFile")}


p10 = prov("provenance10.json")
p9 = prov("provenance9.json")
info = {
    "built_at": p10["built_at"],
    "unity": {"version": "6000.3.31f1", "changeset": "52445af23368", "architecture": "x86_64"},
    "target": "StandaloneWindows64",
    "method": "R7BuildTool.BuildUnity6ReleaseBatch",
    "exe": EXE,
    "exe_sha256": sha(EXE),
    "exe_bytes": os.path.getsize(EXE),
    "game_dll": DLL,
    "game_dll_sha256": sha(DLL),
    "game_dll_bytes": os.path.getsize(DLL),
    "provenance_revision": {"vcs": "git", "revision": p10["revision"], "dirty": p10["dirty"]},
    "log_file": p10["log_file"],
    "log_sha256": sha(os.path.join(BD, "build10.log")),
    "build_commit": p10["revision"],
    "note": "build10 current: autoSlot pan avoids recorded HUD rects (parity_full9 run). exe is a launcher stub; user code lives in Game.dll. provenance dirty=true = committed driver sources + .vscode/settings.json. Samples B_plan_01/02 C_plan_01/02 were collected on build9 (see samples_build).",
    "disk_free_gb_after_build": 21.35,
    "samples_build": {
        "label": "build9",
        "game_dll_sha256": "d59db6573e8ee2587c9277115a450e9e1b461c43446075b8467c14a972ec2be5",
        "build_commit": "5358e2931714a9684ed8a67005426f5d3ae41690",
        "built_at": p9["built_at"],
        "provenance": "provenance9.json",
        "log_sha256": sha(os.path.join(BD, "build9.log")),
        "note": "B_plan_01/02, C_plan_01/02 full9 runs; differs from build10 only in the autoSlot pan-avoidance branch of F9PlaceBuildStep (not used by plan runs)."
    },
    "prev_builds": [
        {"label": "build1", "game_dll_sha256": "f0b1a40ed494112f530af35135d1d0360d86e31e61a7958ff681ec2cf5f0e680",
         "build_commit": "65923b5ebc226823f40671f87d30c981bc2b4c7f", "note": "probe_01: safe pan target + panTries cap"},
        {"label": "build2", "game_dll_sha256": "e54b88d80391e3d1c32d26e5faeb2a510075f669b77e61961687715fdd30eb86",
         "build_commit": "a0ddc7ddbcf90555dfbc8dcaaaf191bd9f6d6c6f", "note": "probe_02: probe order (road first)"},
        {"label": "build3", "game_dll_sha256": "d412bd22560acb434bb7dafeb94d624f23212c36ae765e9d9459f251dd5f0399",
         "build_commit": "e3e3c73e2c6b8f2f4ceb04ccbeb7dbf2dd805fba", "note": "probe_03: whole-chunk pan target"},
        {"label": "build4", "game_dll_sha256": "5f783035efe4faa9e51690ce13e08980343133ab88edf1e0937c7b8511e98332",
         "build_commit": "ab1cfafc672dbd0e34e6148833abefb264e44ac8", "note": "probe_04: road Step actT split + post-up path check"},
        {"label": "build5", "game_dll_sha256": "76b0cb51f589726f9461e12ecafea1974e03195e6bff9438c1a5b5183116ae36",
         "build_commit": "f8491ba029d402a3ad678cb5480e31423441e0d2", "note": "probe_05: exact engine tick on effect records"},
        {"label": "build6", "game_dll_sha256": "cc32ed933747bed9cf47043d97145613d2d133a8a493cb06854610b59d59d026",
         "build_commit": "e463cd14eb905bdb87bdf976cae0d07e1eeb67f9", "note": "probe_06: pre-card pan targets footprint center; attempt1 samples (preview blocked by placement HUD, ghost detail)"},
        {"label": "build7", "game_dll_sha256": "86d1b366e8ffe25fc7b960e9a1d66d1d8b473e3c1522116305126dfba83f88fc",
         "build_commit": "bf19bdd001b57e8f1479a8fc1a2cb81f4071d9b8", "note": "diag_build7_cplan01: UI gating diagnostics"},
        {"label": "build8", "game_dll_sha256": "7e7624a3498254a2bc1b4412d11a96c83ae3d713b401305cd759438e00d7ede6",
         "build_commit": "a56e388b52d777e79af8b0f5f019d821851218fa", "note": "attempt2: ghost-tap guard + preview defer retry"},
        {"label": "build9", "game_dll_sha256": "d59db6573e8ee2587c9277115a450e9e1b461c43446075b8467c14a972ec2be5",
         "build_commit": "5358e2931714a9684ed8a67005426f5d3ae41690", "note": "attempt3 + four valid samples: blocked HUD rect avoidance"},
        {"label": "build10", "game_dll_sha256": "f5272b3e5a0c6ac9e06ec447d6f2504a343702f6adaa687e3ce2b7150d5defd3",
         "build_commit": "e30ef1c271a79e8de605105885f82e4ce2a17b3a", "note": "parity_full9: autoSlot pan avoidance"}
    ],
    "source_sha256": {r: sha(os.path.join(WT, r)) for r in (
        "Assets/Scripts/MobileUIR5/R5ScenarioRunner.R1222B1.cs",
        "Assets/Scripts/MobileUIR5/R5ScenarioRunner.Full9.cs",
        "Assets/Scripts/MobileUIR5/R5ScenarioRunner.cs")},
    "head_now": git("rev-parse", "HEAD"),
}
with open(os.path.join(BD, "build_info.json"), "w", encoding="utf-8") as f:
    json.dump(info, f, ensure_ascii=False, indent=1)
print("build_info ok", info["game_dll_sha256"][:8], info["samples_build"]["game_dll_sha256"][:8])
