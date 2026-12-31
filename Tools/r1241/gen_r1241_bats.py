# -*- coding: utf-8 -*-
"""Generate R12.4.1 Windows trial launchers into D-drive build dir and repo root (GBK + CRLF)."""
import os, sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
CRLF = chr(13) + chr(10)


def profile_bat(prof, mode):
    lines = ["@echo off", "chcp 936 >nul", 'cd /d "%~dp0"', 'set "EXE=%~dp0第十一日.exe"',
             'set "PROF=%~dp0R1241试玩存档\\' + prof + '"',
             'if not exist "%PROF%" mkdir "%PROF%"']
    if mode == "fresh":
        lines += [
            'if exist "%PROF%\\savegame.json" (',
            '  echo [R12.4.1] 已有试玩存档，先备份再重新开始。',
            '  if exist "%PROF%\\savegame.prev.bak" copy /y "%PROF%\\savegame.prev.bak" "%PROF%\\savegame.prev2.bak" >nul',
            '  copy /y "%PROF%\\savegame.json" "%PROF%\\savegame.prev.bak" >nul',
            '  del "%PROF%\\savegame.json" >nul',
            ')',
        ]
    lines.append('start "" "%EXE%" -savedir "%PROF%" %*')
    return CRLF.join(lines) + CRLF


def root_bat(name):
    return CRLF.join(["@echo off", "chcp 936 >nul", 'cd /d "%~dp0"',
                      'call "' + os.path.join(BUILD, name) + '" %*']) + CRLF


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="gbk", newline="") as f:
        f.write(text)


def main():
    os.makedirs(os.path.join(BUILD, "R1241试玩存档"), exist_ok=True)
    bats = [
        ("00_从头试玩_R1241.bat", profile_bat("试玩主存档", "fresh")),
        ("01_继续试玩_R1241.bat", profile_bat("试玩主存档", "keep")),
    ]
    for name, content in bats:
        write(os.path.join(BUILD, name), content)
        write(os.path.join(ROOT, name), root_bat(name))
        print("bat", name)
    write(os.path.join(ROOT, "点击试玩第十一日_R1241.bat"), root_bat("00_从头试玩_R1241.bat"))
    write(os.path.join(BUILD, "点击试玩第十一日_R1241.bat"), root_bat("00_从头试玩_R1241.bat"))
    print("ok")


if __name__ == "__main__":
    main()
