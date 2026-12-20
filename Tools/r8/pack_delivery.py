# -*- coding: utf-8 -*-
"""R8: stage the Google Drive delivery folder from _r8verify + docs/r8 (no Drive writes here)."""
import glob
import json
import os
import shutil
import subprocess
import sys
import time

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
VER = os.path.join(ROOT, "_r8verify")
DOCS = os.path.join(ROOT, "docs", "r8")
TS = sys.argv[1] if len(sys.argv) > 1 else time.strftime("%Y%m%d_%H%M")
STAGE = os.path.join(VER, "delivery", "经营密度重构_R8_" + TS)
TOWNS = ("balanced", "commercial", "garden")


def cp(src, rel):
    if not os.path.exists(src):
        print("  MISSING", os.path.relpath(src, ROOT))
        return False
    dst = os.path.join(STAGE, rel)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)
    return True


def webp(src, rel, q=88):
    if not os.path.exists(src):
        print("  MISSING", os.path.relpath(src, ROOT))
        return False
    im = Image.open(src).convert("RGB")
    if max(im.size) > 1920:
        k = 1920.0 / max(im.size)
        im = im.resize((int(im.width * k), int(im.height * k)), Image.LANCZOS)
    dst = os.path.join(STAGE, rel)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    im.save(dst, "WEBP", quality=q, method=6)
    return True


def main():
    if os.path.isdir(STAGE):
        shutil.rmtree(STAGE)
    os.makedirs(STAGE)
    for s in TOWNS:
        # 截图
        if s == "balanced":
            for p in sorted(glob.glob(os.path.join(VER, s, "manage", "balanced_d*.png"))):
                webp(p, "截图/balanced_实机全流程/" + os.path.basename(p).replace(".png", ".webp"))
        else:
            for p in sorted(glob.glob(os.path.join(VER, s, "shots", "%s_d9_*.png" % s))):
                webp(p, "截图/%s_实机读档/" % s + os.path.basename(p).replace(".png", ".webp"))
        for p in sorted(glob.glob(os.path.join(VER, s, "battle", "battle_*.png"))):
            nm = os.path.basename(p)
            if nm == "battle_01_start.png":
                continue
            webp(p, "截图/第十日战斗_实机/%s_%s" % (s, nm.replace(".png", ".webp")))
        # 存档
        if s == "balanced":
            cp(os.path.join(VER, s, "save_day9", "savegame.json"), "存档/balanced/savegame.json")
        else:
            cp(os.path.join(VER, s, "offline_save", "savegame.json"), "存档/%s/savegame.json" % s)
            cp(os.path.join(VER, s, "offline_save", "savegame_meta.json"), "存档/%s/savegame_meta.json" % s)
        # 原始数据
        rd = "原始数据/%s/" % s
        for rel in ("manage/town_report_management.json", "manage/_run.json", "manage/result_r7_town.json",
                    "battle/town_report_battle.json", "battle/_run.json", "battle/result_r7_town.json",
                    "shots/town_report_management.json", "shots/_run.json", "shots/result_r7_town.json",
                    "offline_save/savegame_meta.json", "offline_save/day9_town_%s.json" % s):
            cp(os.path.join(VER, s, rel), rd + rel)
        for pl in ("plan_%s.json" % s, "plan_%s_view.json" % s, "plan_%s_battle.json" % s):
            cp(os.path.join(DOCS, "plans", pl), rd + "plans/" + pl)
    cp(os.path.join(DOCS, "plans", "plans_meta.json"), "原始数据/对照/plans_meta.json")
    cp(os.path.join(DOCS, "plans", "views_meta.json"), "原始数据/对照/views_meta.json")
    for rel in ("compare.json", "audit_final.json", "final_balanced.json", "final_commercial.json", "final_garden.json"):
        cp(os.path.join(DOCS, rel), "原始数据/对照/" + rel)
    for p in sorted(glob.glob(os.path.join(VER, "state_check", "*.json"))):
        cp(p, "原始数据/对照/state_check/" + os.path.basename(p))
    for p in sorted(glob.glob(os.path.join(VER, "day10_sim", "snapshots", "*.json"))):
        cp(p, "原始数据/对照/day10_snapshots/" + os.path.basename(p))
    cp(os.path.join(DOCS, "unlock_names_day9.json"), "原始数据/对照/unlock_names_day9.json")
    for s in TOWNS:
        p = os.path.join(VER, "day10_sim", "destroy_out", "r8_%s_offline_seed20261217.json" % s)
        cp(p, "原始数据/对照/第十日无渲染_%s.json" % s)
    # 脚本
    for p in sorted(glob.glob(os.path.join(ROOT, "Tools", "r8", "*.py"))):
        cp(p, "脚本/r8/" + os.path.basename(p))
    for rel in ("Tools/r8/state_check/Program.cs", "Tools/r8/state_check/StateCheck.csproj",
                "Tools/r8/destroy_runner/Program.cs", "Tools/r8/destroy_runner/DestroyRunner.csproj",
                "Tools/r7/export_day9_town.py", "Tools/r7/convert_day9_to_day10.py",
                "Tools/r8/snapshots_manifest.json"):
        cp(os.path.join(ROOT, rel), "脚本/" + rel)
    # code patch + log
    paths = ["Assets/Scripts", "Assets/Tests", "Assets/Resources/EconomyR3/r2_rec_config.json",
             "Assets/Resources/R61/r61_decoration_economy.json", "Tools/EconomyR3/econlab/versions.py",
             "Tools/EconomyR3/econlab/engine.py", "Tools/EconomyR3/gen_realmap.py", "Tools/r8", "Tools/r7"]
    patch = subprocess.check_output(["git", "-C", ROOT, "diff", "ecdd4a55", "HEAD", "--"] + paths)
    log = subprocess.check_output(["git", "-C", ROOT, "log", "--oneline", "ecdd4a55..HEAD"]).decode("utf-8")
    os.makedirs(os.path.join(STAGE, "脚本"), exist_ok=True)
    with open(os.path.join(STAGE, "脚本", "r8_code_changes.patch"), "wb") as f:
        f.write(patch)
    with open(os.path.join(STAGE, "脚本", "git_log.txt"), "w", encoding="utf-8") as f:
        f.write(log)
    # stats
    stats = {}
    for dp, dn, fn in os.walk(STAGE):
        for f in fn:
            ap = os.path.join(dp, f)
            top = os.path.relpath(ap, STAGE).split(os.sep)[0]
            e = stats.setdefault(top, [0, 0])
            e[0] += 1
            e[1] += os.path.getsize(ap)
    total = sum(v[1] for v in stats.values())
    print("STAGE", STAGE)
    for k in sorted(stats):
        print("  %-24s %4d files %8.2f MB" % (k, stats[k][0], stats[k][1] / 1048576.0))
    print("  TOTAL %d files %.2f MB, patch %.1f KB" % (sum(v[0] for v in stats.values()), total / 1048576.0, len(patch) / 1024.0))


if __name__ == "__main__":
    main()
