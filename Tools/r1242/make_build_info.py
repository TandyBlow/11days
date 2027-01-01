# -*- coding: utf-8 -*-
"""Write _r1242verify/build_info.json from the actual built artifacts."""
import hashlib, io, json, os, subprocess, time

ROOT = r"D:\others\TapTapGameJam\11days_r123"
EXE = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日.exe")
GAME_DLL = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日_Data", "Managed", "Game.dll")
ASM_DLL = os.path.join(ROOT, "Builds", "Windows_Unity6", "第十一日_Data", "Managed", "Assembly-CSharp.dll")
BAK_DLL = os.path.join(ROOT, "Builds", "Windows_R1241B_keep", "第十一日_Data", "Managed", "Game.dll")
LOG = os.path.join(ROOT, "_r1242verify", "build_final.log")
OUT = os.path.join(ROOT, "_r1242verify", "build_info.json")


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


commits = []
for line in git("log", "--format=%H %ad %s", "--date=format:%Y-%m-%d %H:%M:%S", "a59c5107f25001b8f7017117a441faeab993b287..HEAD").splitlines():
    parts = line.split(" ", 3)
    if len(parts) >= 3:
        commits.append({"sha": parts[0], "date": parts[1], "time": parts[2], "subject": parts[3] if len(parts) > 3 else ""})
changed = git("diff", "--stat", "a59c5107f25001b8f7017117a441faeab993b287..HEAD").splitlines()
log_tail = ""
if os.path.exists(LOG):
    raw = open(LOG, "rb").read().decode("utf-8", "replace")
    log_tail = "\n".join(raw.splitlines()[-25:])
out = {
    "task": "R12.4.2 Feishu fixes",
    "unity_version": "6000.3.31f1",
    "branch": git("rev-parse", "--abbrev-ref", "HEAD"),
    "head": git("rev-parse", "HEAD"),
    "baseline_commit": "a59c5107f25001b8f7017117a441faeab993b287",
    "base_branch": "experiment/r1241b-ui-regression",
    "commits": commits,
    "diff_stat": changed,
    "build_method": "Unity.exe -batchmode -nographics -quit -buildTarget StandaloneWindows64 -executeMethod R7BuildTool.BuildUnity6ReleaseBatch",
    "exe": info(EXE),
    "game_dll": info(GAME_DLL),
    "assembly_csharp_dll": info(ASM_DLL),
    "baseline_backup_game_dll": info(BAK_DLL),
    "build_log": LOG,
    "build_log_tail": log_tail,
    "output_root": os.path.join(ROOT, "Builds", "Windows_Unity6"),
    "launchers": {
        "from_start": os.path.join(ROOT, "Builds", "Windows_Unity6", "00_从头试玩_R1242.bat"),
        "continue": os.path.join(ROOT, "Builds", "Windows_Unity6", "01_继续试玩_R1242.bat"),
        "launcher_dir": os.path.join(ROOT, "Builds", "Windows_Unity6", "点击试玩第十一日_R1242.bat"),
        "savedir": os.path.join(ROOT, "Builds", "Windows_Unity6", "R1242试玩存档", "试玩主存档"),
    },
}
io.open(OUT, "w", encoding="utf-8").write(json.dumps(out, ensure_ascii=False, indent=1))
print(json.dumps({"game_dll": out["game_dll"].get("sha256"), "bytes": out["game_dll"].get("bytes"), "mtime": out["game_dll"].get("mtime"), "head": out["head"]}, ensure_ascii=False))
