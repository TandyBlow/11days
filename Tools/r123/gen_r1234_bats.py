# -*- coding: utf-8 -*-
"""Generate R12.3.4 Windows launchers into build dir and worktree root."""
import os

ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
CRLF = chr(13) + chr(10)


def head_lines():
    return ["@echo off", "chcp 936 >nul", 'cd /d "%~dp0"', 'set "EXE=%~dp0第十一日.exe"']


def profile_bat(prof, fresh=False, extra=""):
    lines = head_lines()
    lines.append('set "PROF=%~dp0R1234试玩存档\\' + prof + '"')
    lines.append('if not exist "%PROF%" mkdir "%PROF%"')
    if fresh:
        lines.append('if exist "%PROF%\\savegame.json" (')
        lines.append('  echo [R12.3.4] 已有存档，备份后重新开始。')
        lines.append('  if exist "%PROF%\\savegame.prev.bak" copy /y "%PROF%\\savegame.prev.bak" "%PROF%\\savegame.older.bak" >nul')
        lines.append('  copy /y "%PROF%\\savegame.json" "%PROF%\\savegame.prev.bak" >nul')
        lines.append('  del "%PROF%\\savegame.json" >nul')
        lines.append(")")
    lines.append('start "" "%EXE%" -savedir "%PROF%" ' + ((extra + ' ') if extra else '') + '%*')
    return CRLF.join(lines) + CRLF


def scenario_bat(name, prof, scenario, extra=""):
    lines = head_lines()
    lines.append('set "PROF=%~dp0R1234试玩存档\\' + prof + '"')
    lines.append('set "OUT=%~dp0R1234启动器输出\\' + name + '"')
    lines.append('if not exist "%PROF%" mkdir "%PROF%"')
    lines.append('if not exist "%OUT%" mkdir "%OUT%"')
    lines.append('start "" "%EXE%" -savedir "%PROF%" -r5scenario ' + scenario + ' -r5out "%OUT%" ' + ((extra + ' ') if extra else '') + '%*')
    return CRLF.join(lines) + CRLF


def root_bat():
    lines = [
        "@echo off",
        "chcp 936 >nul",
        'cd /d "%~dp0"',
        'set "EXE=%~dp0Builds\\Windows_Unity6\\第十一日.exe"',
        'if not exist "%EXE%" (',
        "  echo 找不到 Builds\\Windows_Unity6\\第十一日.exe",
        "  pause",
        "  exit /b 1",
        ")",
        'call "%~dp0Builds\\Windows_Unity6\\00_全新开始_R1234.bat" %*',
    ]
    return CRLF.join(lines) + CRLF


def main():
    os.makedirs(BUILD, exist_ok=True)
    bats = [
        ("00_全新开始_R1234.bat", profile_bat("主存档", fresh=True)),
        ("01_继续游戏_R1234.bat", profile_bat("主存档", fresh=False)),
        ("02_施工展示_R1234.bat", scenario_bat("02_施工展示", "02_施工展示", "r123_const_art")),
        ("03_手动经营_R1234.bat", profile_bat("手动经营", fresh=False)),
        ("04_道路接缝_R1234.bat", scenario_bat("04_道路接缝", "04_道路接缝", "r123_seams")),
        ("05_高密度_R1234.bat", profile_bat("高密度", fresh=False, extra="-r7Town debug_Town100")),
    ]
    for name, content in bats:
        with open(os.path.join(BUILD, name), "w", encoding="gbk", newline="") as f:
            f.write(content)
        print("bat", name)
    with open(os.path.join(ROOT, "点击试玩第十一日_R1234.bat"), "w", encoding="gbk", newline="") as f:
        f.write(root_bat())
    print("root bat ok")


if __name__ == "__main__":
    main()
