# -*- coding: utf-8 -*-
"""Generate R12.3.7 Windows launchers into D-drive build dir and repo root (GBK + CRLF)."""
import os
import shutil

ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
PROFILE_ROOT = os.path.join(BUILD, "R1237试玩存档")
SEED = os.path.join(PROFILE_ROOT, "_seed", "savegame.json")
SEED_SRC = os.path.join(ROOT, "_r1237verify", "saves", "r1237_save", "savegame.json")
CRLF = chr(13) + chr(10)


def head_lines():
    return ["@echo off", "chcp 936 >nul", 'cd /d "%~dp0"', 'set "EXE=%~dp0第十一日.exe"']


def profile_bat(prof, mode, extra=""):
    lines = head_lines()
    lines.append('set "PROF=%~dp0R1237试玩存档\\' + prof + '"')
    lines.append('if not exist "%PROF%" mkdir "%PROF%"')
    if mode == "fresh":
        lines += [
            'if exist "%PROF%\\savegame.json" (',
            '  echo [R12.3.7] 已有试玩主存档，先备份再重新开始。',
            '  if exist "%PROF%\\savegame.prev.bak" copy /y "%PROF%\\savegame.prev.bak" "%PROF%\\savegame.prev2.bak" >nul',
            '  copy /y "%PROF%\\savegame.json" "%PROF%\\savegame.prev.bak" >nul',
            '  del "%PROF%\\savegame.json" >nul',
            ')',
        ]
    elif mode == "seed":
        lines.append('if not exist "%PROF%\\savegame.json" if exist "%~dp0R1237试玩存档\\_seed\\savegame.json" copy /y "%~dp0R1237试玩存档\\_seed\\savegame.json" "%PROF%\\savegame.json" >nul')
    lines.append('start "" "%EXE%" -savedir "%PROF%" ' + ((extra + " ") if extra else "") + "%*")
    return CRLF.join(lines) + CRLF


def root_bat(name):
    lines = [
        "@echo off",
        "chcp 936 >nul",
        'cd /d "%~dp0"',
        'if not exist "' + BUILD + '\\用" (',
        "  rem 构建目录检查",
        ")",
        'call "' + os.path.join(BUILD, name) + '" %*',
    ]
    # keep it simple: only call the build launcher
    lines = [
        "@echo off",
        "chcp 936 >nul",
        'cd /d "%~dp0"',
        'call "' + os.path.join(BUILD, name) + '" %*',
    ]
    return CRLF.join(lines) + CRLF


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="gbk", newline="") as f:
        f.write(text)


def main():
    os.makedirs(PROFILE_ROOT, exist_ok=True)
    if os.path.exists(SEED_SRC):
        os.makedirs(os.path.dirname(SEED), exist_ok=True)
        shutil.copyfile(SEED_SRC, SEED)
        print("seed copied")
    bats = [
        ("00_从头试玩_R1237.bat", profile_bat("试玩主存档", "fresh")),
        ("01_继续试玩_R1237.bat", profile_bat("试玩主存档", "keep")),
        ("02_设置与倍速测试_R1237.bat", profile_bat("设置与倍速测试", "seed")),
        ("03_农业与住宅收取_R1237.bat", profile_bat("农业与住宅收取", "seed")),
        ("04_日期与日结存档_R1237.bat", profile_bat("日期与日结存档", "seed")),
        ("05_动态海水展示_R1237.bat", profile_bat("动态海水展示", "seed")),
        ("06_密集城镇与琪拉_R1237.bat", profile_bat("密集城镇与琪拉", "seed")),
    ]
    for name, content in bats:
        write(os.path.join(BUILD, name), content)
        write(os.path.join(ROOT, name), root_bat(name))
        print("bat", name)
    write(os.path.join(ROOT, "点击试玩第十一日_R1237.bat"), root_bat("00_从头试玩_R1237.bat"))
    write(os.path.join(BUILD, "点击试玩第十一日_R1237.bat"), root_bat("00_从头试玩_R1237.bat"))
    print("root bats ok")


if __name__ == "__main__":
    main()
