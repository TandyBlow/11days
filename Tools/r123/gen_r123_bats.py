# -*- coding: utf-8 -*-
"""Generate R12.3 Windows launcher bats into the build directory and worktree root."""
import os
import sys

ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")

HEAD = """@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=%~dp0第十一日.exe"
"""


def profile_bat(name, prof, fresh=False, extra=""):
    lines = [HEAD.rstrip("\n")]
    lines.append('set "PROF=%~dp0R123试玩存档\\' + prof + '"')
    lines.append('if not exist "%PROF%" mkdir "%PROF%"')
    if fresh:
        lines.append('if exist "%PROF%\\savegame.json" (')
        lines.append("  echo [R12.3] 检测到已有试玩存档，先备份为 savegame.prev.bak，再从头开始。")
        lines.append('  if exist "%PROF%\\savegame.prev.bak" copy /y "%PROF%\\savegame.prev.bak" "%PROF%\\savegame.older.bak" >nul')
        lines.append('  copy /y "%PROF%\\savegame.json" "%PROF%\\savegame.prev.bak" >nul')
        lines.append('  del "%PROF%\\savegame.json" >nul')
        lines.append(")")
    lines.append('start "" "%EXE%" -savedir "%PROF%" ' + extra + '%*')
    return "\r\n".join(lines) + "\r\n"


ROOT_BAT = """@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "EXE=%~dp0Builds\\Windows_Unity6\\第十一日.exe"
if not exist "%EXE%" (
  echo 找不到 Builds\\Windows_Unity6\\第十一日.exe，请先完成 Windows 构建。
  pause
  exit /b 1
)
set "PROF=%~dp0Builds\\Windows_Unity6\\R123试玩存档\\主存档"
if not exist "%PROF%" mkdir "%PROF%"
start "" "%EXE%" -savedir "%PROF%" %*
"""


def main():
    os.makedirs(BUILD, exist_ok=True)
    main_prof = "主存档"
    bats = [
        ("00_从头试玩_R123.bat", profile_bat("00", main_prof, fresh=True)),
        ("01_继续试玩_R123.bat", profile_bat("01", main_prof, fresh=False)),
        ("02_主菜单与启动Logo_R123.bat", profile_bat("02", "02_主菜单与启动Logo")),
        ("03_建筑居中放置与拖动_R123.bat", profile_bat("03", "03_建筑放置")),
        ("04_道路两段确认_R123.bat", profile_bat("04", "04_道路两段确认")),
        ("05_手动经营与状态图标_R123.bat", profile_bat("05", "05_手动经营")),
        ("06_第十日入口_R123.bat", profile_bat("06", "06_第十日入口")),
        ("07_喷泉道路衔接测试_R123.bat", profile_bat("07", "07_喷泉道路衔接")),
    ]
    for name, content in bats:
        with open(os.path.join(BUILD, name), "w", encoding="utf-8", newline="") as f:
            f.write(content)
        print("bat", name)
    with open(os.path.join(ROOT, "点击试玩第十一日_R123.bat"), "w", encoding="utf-8", newline="") as f:
        f.write(ROOT_BAT)
    print("root bat ok")


if __name__ == "__main__":
    main()
