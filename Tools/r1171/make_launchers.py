# -*- coding: utf-8 -*-
"""R11.7.1: write the 8 Windows launchers into Builds/Windows_Unity6/."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
HDR = '@echo off\r\nchcp 65001 >nul\r\ncd /d "%~dp0"\r\n'
EXE = 'start "" "%~dp0第十一日.exe" -savedir "%PROF%" %*'


def seed_block(name, seed):
    d = "%~dp0R11.7.1试玩存档\\"
    return ('set "SEED=' + d + seed + '"\r\nset "PROF=' + d + name + '"\r\n'
            'if not exist "%SEED%\\savegame.json" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n')


FILES = {
    "启动R11.7.1正式游戏.bat": HDR + 'set "PROF=%~dp0R11.7.1试玩存档\\R11.7.1_正式游戏"\r\nif not exist "%PROF%" mkdir "%PROF%"\r\n' + EXE + '\r\n',
    "试玩R11.7.1全新存档.bat": HDR + 'set "PROF=%~dp0R11.7.1试玩存档\\R11.7.1_全新存档"\r\nif exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n' + EXE + '\r\n',
    "试玩R11.7.1保留进度.bat": HDR + 'set "PROF=%~dp0R11.7.1试玩存档\\R11.7.1_保留进度"\r\nset "SEED=%~dp0R11.7.1试玩存档\\seed_organic_day9"\r\n'
        'if not exist "%PROF%" mkdir "%PROF%"\r\nif not exist "%PROF%\\savegame.json" (\r\n  if exist "%SEED%\\savegame.json" copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n)\r\n' + EXE + '\r\n',
    "试玩R11.7.1通关后.bat": HDR + 'set "PROF=%~dp0R11.7.1试玩存档\\R11.7.1_通关后"\r\nif exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\ntype nul > "%PROF%\\ngplus.unlocked"\r\n' + EXE + '\r\n',
    "试玩R11.7.1新建筑展示.bat": HDR + seed_block("R11.7.1_新建筑展示", "seed_showcase") + EXE + '\r\n',
    "试玩R11.7.1高密度城镇.bat": HDR + seed_block("R11.7.1_高密度城镇", "seed_highdensity") + EXE + '\r\n',
    "试玩R11.7.1建筑检查.bat": HDR + 'set "PROF=%~dp0R11.7.1试玩存档\\R11.7.1_全建筑检查"\r\nif not exist "%PROF%" mkdir "%PROF%"\r\n'
        'start "" "%~dp0第十一日.exe" -r1171inspect -savedir "%PROF%" %*\r\n',
    "试玩R11.7.1第十日.bat": HDR + seed_block("R11.7.1_第十日", "seed_day10ready") + EXE + '\r\n',
}


def main():
    for name, body in FILES.items():
        (BUILD / name).write_text(body, encoding="utf-8")
        print("wrote", name)


if __name__ == "__main__":
    main()
