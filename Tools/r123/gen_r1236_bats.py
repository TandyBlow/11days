# -*- coding: utf-8 -*-
"""Generate R12.3.6 Windows launchers into build dir and worktree root (GBK + CRLF)."""
import os
import shutil
import sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
DEFAULT_BUILD = r"C:\11days_R1236\Windows_Unity6"
SEED_SRC = {
    "seed_town": r"C:\UnityLibs\r123\_r123verify\final_tut1\save\savegame.json",
    "seed_town2": r"C:\UnityLibs\r123\_r123verify\final_e2e\save\savegame.json",
    "seed_dense": r"C:\UnityLibs\r123\_r123verify\full9_residence\save\savegame.json",
}
CRLF = chr(13) + chr(10)


def head_lines():
    return ["@echo off", "chcp 936 >nul", 'cd /d "%~dp0"', 'set "EXE=%~dp0第十一日.exe"']


def backup_block(prof, tag):
    return [
        'if not exist "%PROF%" mkdir "%PROF%"',
        'if exist "%PROF%\\savegame.json" (',
        '  echo [' + tag + '] 已有试玩存档，先备份再重新开始。',
        '  if exist "%PROF%\\savegame.prev.bak" copy /y "%PROF%\\savegame.prev.bak" "%PROF%\\savegame.prev2.bak" >nul',
        '  copy /y "%PROF%\\savegame.json" "%PROF%\\savegame.prev.bak" >nul',
        '  del "%PROF%\\savegame.json" >nul',
        ')',
    ]


def start_line(extra=""):
    return 'start "" "%EXE%" -savedir "%PROF%" ' + ((extra + ' ') if extra else '') + '%*'


def profile_bat(prof, mode="keep", extra=""):
    lines = head_lines()
    lines.append('set "PROF=%~dp0R1236试玩存档\\' + prof + '"')
    if mode == "fresh":
        lines += backup_block(prof, "R12.3.6")
    else:
        lines.append('if not exist "%PROF%" mkdir "%PROF%"')
    if mode.startswith("seed:"):
        seed = mode.split(":", 1)[1]
        lines.append('if not exist "%PROF%\\savegame.json" if exist "%~dp0R1236试玩存档\\' + seed +
                     '\\savegame.json" copy /y "%~dp0R1236试玩存档\\' + seed + '\\savegame.json" "%PROF%\\savegame.json" >nul')
    lines.append(start_line(extra))
    return CRLF.join(lines) + CRLF


def root_bat(build, name):
    lines = [
        "@echo off",
        "chcp 936 >nul",
        'cd /d "%~dp0"',
        'if not exist "' + os.path.join(build, "第十一日.exe") + '" (',
        "  echo 找不到构建: " + build,
        "  pause",
        "  exit /b 1",
        ")",
        'call "' + os.path.join(build, name) + '" %*',
    ]
    return CRLF.join(lines) + CRLF


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="gbk", newline="") as f:
        f.write(text)


def main():
    build = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_BUILD
    profile_root = os.path.join(build, "R1236试玩存档")
    for name, src in SEED_SRC.items():
        if os.path.exists(src):
            d = os.path.join(profile_root, name)
            os.makedirs(d, exist_ok=True)
            shutil.copyfile(src, os.path.join(d, "savegame.json"))
            print("seed", name)
    bats = [
        ("00_从头试玩_R1236.bat", profile_bat("试玩主存档", "fresh")),
        ("01_继续试玩_R1236.bat", profile_bat("试玩主存档", "keep")),
        ("02_主菜单与序章_R1236.bat", profile_bat("主菜单与序章", "fresh")),
        ("03_建筑与道路放置_R1236.bat", profile_bat("建筑与道路放置", "seed:seed_town")),
        ("04_施工动画与直接点击_R1236.bat", profile_bat("施工动画与直接点击", "seed:seed_town2")),
        ("05_密集街区与状态图标_R1236.bat", profile_bat("密集街区与状态图标", "seed:seed_dense")),
    ]
    for name, content in bats:
        write(os.path.join(build, name), content)
        write(os.path.join(ROOT, name), root_bat(build, name))
        print("bat", name)
    write(os.path.join(ROOT, "点击试玩第十一日_R1236.bat"), root_bat(build, "00_从头试玩_R1236.bat"))
    write(os.path.join(build, "点击试玩第十一日_R1236.bat"), root_bat(build, "00_从头试玩_R1236.bat"))
    print("root bats ok")


if __name__ == "__main__":
    main()
