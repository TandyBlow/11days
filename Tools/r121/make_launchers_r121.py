# -*- coding: utf-8 -*-
"""R12.1: write the 12 Windows launchers into Builds/Windows_Unity6/ (isolated -savedir profiles)."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
HDR = '@echo off\r\nchcp 65001 >nul\r\ncd /d "%~dp0"\r\n'
EXE = 'start "" "%~dp0第十一日.exe" -savedir "%PROF%" %*'
ROOTDIR = 'set "ROOT=%~dp0R12.1试玩存档"\r\n'


def seed_fresh(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1_' + profile + '"\r\n'
            'if not exist "%SEED%\\savegame.json" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n')


def seed_keep(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1_' + profile + '"\r\n'
            'if not exist "%PROF%" mkdir "%PROF%"\r\n'
            'if not exist "%PROF%\\savegame.json" if exist "%SEED%\\savegame.json" copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n')


def plain(profile):
    return ROOTDIR + 'set "PROF=%ROOT%\\R12.1_' + profile + '"\r\nif not exist "%PROF%" mkdir "%PROF%"\r\n'


FILES = {
    "启动R12.1正式游戏.bat": HDR + plain("正式游戏") + EXE + "\r\n",
    "试玩R12.1全新存档.bat": HDR + plain("全新存档") + 'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n' + EXE + "\r\n",
    "试玩R12.1保留进度.bat": HDR + seed_keep("保留进度", "seed_day9") + EXE + "\r\n",
    "试玩R12.1第三日.bat": HDR + seed_fresh("第三日", "seed_day3") + EXE + "\r\n",
    "试玩R12.1第五日.bat": HDR + seed_fresh("第五日", "seed_day5") + EXE + "\r\n",
    "试玩R12.1第七日.bat": HDR + seed_fresh("第七日", "seed_day7") + EXE + "\r\n",
    "试玩R12.1第九日.bat": HDR + seed_fresh("第九日", "seed_day9") + EXE + "\r\n",
    "试玩R12.1通关后.bat": HDR + plain("通关后") + 'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\ntype nul > "%PROF%\\ngplus.unlocked"\r\n' + EXE + "\r\n",
    "试玩R12.1街区改造.bat": HDR + seed_fresh("街区改造", "seed_relocation") + EXE + "\r\n",
    "试玩R12.1建筑组合.bat": HDR + seed_fresh("建筑组合", "seed_combos") + EXE + "\r\n",
    "试玩R12.1高密度城镇.bat": HDR + seed_fresh("高密度城镇", "seed_highdensity") + EXE + "\r\n",
    "试玩R12.1建筑占地检查.bat": HDR + plain("建筑占地检查") + 'start "" "%~dp0第十一日.exe" -r1171inspect -savedir "%PROF%" %*\r\n',
}


def main():
    for name, body in FILES.items():
        (BUILD / name).write_bytes(body.encode("utf-8"))
        print("wrote", name)


if __name__ == "__main__":
    main()
