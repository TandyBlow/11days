# -*- coding: utf-8 -*-
"""Write _r1243verify/build_info.json from actual final build artifacts and git state."""
import hashlib, io, json, os, subprocess, time

ROOT = r"D:\others\TapTapGameJam\11days_r1243"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
BASELINE = "07c61a9568e039bd3b6075a3d83781c91ddb4781"
REAL_DIR = r"C:\Users\26494\AppData\LocalLow\玉振翼工作室\第十一日"
OLD_PLAY = r"D:\others\TapTapGameJam\11days_r123\Builds\Windows_Unity6\R1242试玩存档\试玩主存档\savegame.json"
NEW_PLAY = os.path.join(BUILD, "R1243试玩存档", "试玩主存档", "savegame.json")
OUT = os.path.join(ROOT, "_r1243verify", "build_info.json")


def info(p):
    if not os.path.exists(p):
        return {"path": p, "exists": False}
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    st = os.stat(p)
    return {"path": p, "exists": True, "sha256": h.hexdigest(), "bytes": st.st_size,
            "mtime": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(st.st_mtime))}


def git(*a):
    try:
        return subprocess.check_output(["git", "-C", ROOT] + list(a), text=True, encoding="utf-8", errors="replace").strip()
    except Exception as e:
        return str(e)


def main():
    prov_path = os.path.join(BUILD, "第十一日.provenance.json")
    prov = json.load(open(prov_path, encoding="utf-8")) if os.path.exists(prov_path) else {}
    rev = (prov.get("source") or {}).get("revision", "")
    commits = []
    rng = "%s..HEAD" % BASELINE
    post_files = git("diff", "--name-only", rev + "..HEAD").splitlines() if rev else []
    for line in git("log", "--format=%H %ad %s", "--date=format:%Y-%m-%d %H:%M:%S", rng).splitlines():
        parts = line.split(" ", 3)
        if len(parts) >= 4:
            commits.append({"sha": parts[0], "date": parts[1], "time": parts[2], "subject": parts[3]})
    log_rel = (prov.get("build") or {}).get("logFile", "")
    log_abs = os.path.join(ROOT, log_rel)
    log_tail = ""
    if os.path.exists(log_abs):
        raw = open(log_abs, "rb").read().decode("utf-8", "replace")
        log_tail = "\n".join(raw.splitlines()[-30:])
    out = {
        "task": "R12.4.3 player feedback special rework",
        "unity_version": "6000.3.31f1",
        "branch": git("rev-parse", "--abbrev-ref", "HEAD"),
        "head_at_build_info": git("rev-parse", "HEAD"),
        "baseline_commit": BASELINE,
        "base_branch": "experiment/r1242-feishu-fixes",
        "build_revision": rev,
        "build_dirty": (prov.get("source") or {}).get("dirty"),
        "build_dirty_note": "本地 .vscode/settings.json 未提交且构建时存在未跟踪工作文档；构建源码=%s，构建后提交仅非游戏文件：%s" % (rev[:12], ", ".join(post_files) or "无"),
        "build_provenance": prov,
        "commits": commits,
        "diff_stat": git("diff", "--stat", BASELINE + ".." + rev).splitlines(),
        "changed_files": git("diff", "--name-only", BASELINE + ".." + rev).splitlines(),
        "build_method": "Tools/UnityCLI/u6.ps1 -Action build -> R7BuildTool.BuildUnity6ReleaseBatch",
        "output_root": BUILD,
        "exe": info(os.path.join(BUILD, "第十一日.exe")),
        "game_dll": info(os.path.join(BUILD, "第十一日_Data", "Managed", "Game.dll")),
        "assembly_csharp_dll": info(os.path.join(BUILD, "第十一日_Data", "Managed", "Assembly-CSharp.dll")),
        "unity_player_dll": info(os.path.join(BUILD, "UnityPlayer.dll")),
        "build_log": log_abs,
        "build_log_tail": log_tail,
        "launchers": {
            "from_start": os.path.join(BUILD, "00_从头试玩_R1243.bat"),
            "continue_game": os.path.join(BUILD, "01_继续试玩_R1243.bat"),
            "launcher_dir": os.path.join(BUILD, "点击试玩第十一日_R1243.bat"),
            "root_launcher": os.path.join(ROOT, "点击试玩第十一日_R1243.bat"),
            "savedir": os.path.join(BUILD, "R1243试玩存档", "试玩主存档"),
        },
        "saves": {
            "real_savegame": info(os.path.join(REAL_DIR, "savegame.json")),
            "real_savegame_bak": info(os.path.join(REAL_DIR, "savegame.json.bak")),
            "old_r1242_play_save": info(OLD_PLAY),
            "r1243_play_save": info(NEW_PLAY),
        },
        "art_input_zip": info(os.path.join(ROOT, "_r1243art", "art_input.zip")),
        "time": time.strftime("%Y-%m-%d %H:%M:%S"),
    }
    io.open(OUT, "w", encoding="utf-8").write(json.dumps(out, ensure_ascii=False, indent=1))
    print(json.dumps({"game_dll": out["game_dll"], "build_revision": rev, "commits": len(commits), "saves": {k: (v.get("sha256"), v.get("bytes")) for k, v in out["saves"].items()}}, ensure_ascii=False))


if __name__ == "__main__":
    main()
