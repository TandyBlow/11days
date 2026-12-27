# -*- coding: utf-8 -*-
"""R12.1.2: write the 11 isolated-profile Windows launchers into Builds/Windows_Unity6/."""
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1.2试玩存档"
OLD = BUILD / "R12.1.1试玩存档"
HDR = '@echo off\r\nchcp 65001 >nul\r\ncd /d "%~dp0"\r\n'
ROOTDIR = 'set "ROOT=%~dp0R12.1.2试玩存档"\r\n'


def exe(extra="", profile=True):
    if profile:
        return 'start "" "%~dp0第十一日.exe" -savedir "%PROF%" ' + (extra + " " if extra else "") + "%*\r\n"
    return 'start "" "%~dp0第十一日.exe" ' + (extra + " " if extra else "") + "%*\r\n"


def plain(profile):
    return ROOTDIR + 'set "PROF=%ROOT%\\R12.1.2_' + profile + '"\r\nif not exist "%PROF%" mkdir "%PROF%"\r\n'


def seed_fresh(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.2_' + profile + '"\r\n'
            'if not exist "%SEED%\\savegame.json" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n')


def seed_keep(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.2_' + profile + '"\r\n'
            'if not exist "%PROF%" mkdir "%PROF%"\r\n'
            'if not exist "%PROF%\\savegame.json" if exist "%SEED%\\savegame.json" copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n')


FILES = {
    "启动R12.1.2正式游戏.bat": HDR + exe("", False),
    "试玩R12.1.2全新存档.bat": HDR + plain("全新存档") + 'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n' + exe(),
    "试玩R12.1.2保留进度.bat": HDR + seed_keep("保留进度", "seed_day9") + exe(),
    "试玩R12.1.2第九日.bat": HDR + seed_fresh("第九日", "seed_day9") + exe(),
    "试玩R12.1.2通关后.bat": HDR + plain("通关后") + 'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\ntype nul > "%PROF%\\ngplus.unlocked"\r\n' + exe(),
    "试玩R12.1.2高密度城镇.bat": HDR + seed_fresh("高密度城镇", "seed_highdensity") + exe(),
    "试玩R12.1.2第十日胜利.bat": HDR + plain("第十日胜利") + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\nmkdir \"%PROF%\"\r\n" + exe("-r7Town formal_natural_full9"),
    "试玩R12.1.2第十日失败.bat": HDR + plain("第十日失败") + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\nmkdir \"%PROF%\"\r\n" + exe("-r7Town formal_peripheral_residential -r7Speed 2"),
    "试玩R12.1.2住宅开门演出.bat": HDR + plain("住宅开门演出") + "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\nmkdir \"%PROF%\"\r\n" + exe("-r7Town formal_residential_dense -r7openingdemo"),
    "试玩R12.1.2建筑破坏检查.bat": HDR + plain("建筑破坏检查") + exe("-r1212inspect"),
    "试玩R12.1.2多建筑倒塌.bat": HDR + plain("多建筑倒塌") + exe("-r7Town test_r1212_seqmix -r1212inspect -r1212collapse 8 -r1212auto"),
}


def main():
    STORE.mkdir(parents=True, exist_ok=True)
    for seed in ("seed_day9", "seed_highdensity"):
        src = OLD / seed
        dst = STORE / seed
        if src.exists() and not dst.exists():
            shutil.copytree(src, dst)
            print("copied seed", seed)
    for name, body in FILES.items():
        (BUILD / name).write_bytes(body.encode("utf-8"))
        print("wrote", name)


if __name__ == "__main__":
    main()
