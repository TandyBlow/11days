# -*- coding: utf-8 -*-
"""Write the 13 R12.1.3 launchers plus 5 reworked-art inspection launchers with isolated saves."""
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1.3试玩存档"
ARCH = ROOT / "Builds/Windows_Unity6_R12.1.2"
HDR = '@echo off\r\nchcp 65001 >nul\r\ncd /d "%~dp0"\r\n'
ROOTDIR = 'set "ROOT=%~dp0R12.1.3试玩存档"\r\n'


def exe(extra="", profile=True):
    if profile:
        return 'start "" "%~dp0第十一日.exe" -savedir "%PROF%" ' + (extra + " " if extra else "") + "%*\r\n"
    return 'start "" "%~dp0第十一日.exe" ' + (extra + " " if extra else "") + "%*\r\n"


def plain(profile, extra=""):
    return ROOTDIR + 'set "PROF=%ROOT%\\R12.1.3_' + profile + '"\r\nif exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n' + exe(extra)


def seed_fresh(profile, seed, extra=""):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.3_' + profile + '"\r\n'
            'if not exist "%SEED%\\savegame.json" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n'
            'if exist "%SEED%\\savegame.json.bak" copy /y "%SEED%\\savegame.json.bak" "%PROF%\\savegame.json.bak" >nul\r\n'
            'if exist "%SEED%\\ngplus.unlocked" copy /y "%SEED%\\ngplus.unlocked" "%PROF%\\ngplus.unlocked" >nul\r\n'
            + exe(extra))


def seed_keep(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.3_' + profile + '"\r\n'
            'if not exist "%PROF%" mkdir "%PROF%"\r\n'
            'if not exist "%PROF%\\savegame.json" if exist "%SEED%\\savegame.json" copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n'
            + exe())


FILES = {
    "启动R12.1.3正式游戏.bat": HDR + exe("", False),
    "试玩R12.1.3全新存档.bat": HDR + plain("全新存档"),
    "试玩R12.1.3保留进度.bat": HDR + seed_keep("保留进度", "seed_day9"),
    "试玩R12.1.3通关后.bat": HDR + plain("通关后").replace('mkdir "%PROF%"\r\n', 'mkdir "%PROF%"\r\ntype nul > "%PROF%\\ngplus.unlocked"\r\n'),
    "试玩R12.1.3高密度城镇.bat": HDR + seed_fresh("高密度城镇", "seed_highdensity"),
    "试玩R12.1.3建筑组合.bat": HDR + seed_fresh("建筑组合", "seed_combos"),
    "试玩R12.1.3街区改造.bat": HDR + seed_fresh("街区改造", "seed_relocation"),
    "试玩R12.1.3琪拉互动.bat": HDR + seed_fresh("琪拉互动", "seed_day9"),
    "试玩R12.1.3建筑状态.bat": HDR + seed_fresh("建筑状态", "seed_highdensity"),
    "试玩R12.1.3第九日.bat": HDR + seed_fresh("第九日", "seed_day9"),
    "试玩R12.1.3第十日胜利.bat": HDR + plain("第十日胜利", "-r7Town formal_natural_full9"),
    "试玩R12.1.3第十日失败.bat": HDR + plain("第十日失败", "-r7Town formal_peripheral_residential -r7Speed 2"),
    "试玩R12.1.3多建筑倒塌.bat": HDR + plain("多建筑倒塌", "-r7Town test_r1212_seqmix -r1212inspect -r1212collapse 8 -r1212auto"),
    "试玩R12.1.3返修建筑检查.bat": HDR + plain("返修建筑检查", "-r1212inspect"),
    "试玩R12.1.3八种住宅开门.bat": HDR + plain("八种住宅开门", "-r7Town test_r1213_town -r7openingdemo"),
    "试玩R12.1.3院落住宅出生.bat": HDR + plain("院落住宅出生", "-r7Town test_r1213_town -r7openingdemo -r7Seed 7"),
    "试玩R12.1.3陶艺店倒塌.bat": HDR + plain("陶艺店倒塌", "-r7Town test_r1212_inspect -r1212inspect -r1212select \"pottery_shop#SE\" -r1212auto"),
    "试玩R12.1.3废墟集中检查.bat": HDR + plain("废墟集中检查", "-r7Town test_r1213_houses -r1212inspect -r1212select \"bakery#SE\" -r1212state ruin"),
}


def copy_seed(src, dst):
    if not src.exists():
        print("seed source missing", src)
        return
    dst.mkdir(parents=True, exist_ok=True)
    for n in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
        if (src / n).exists():
            shutil.copy2(src / n, dst / n)


def main():
    STORE.mkdir(parents=True, exist_ok=True)
    copy_seed(ARCH / "R12.1.2试玩存档/seed_day9", STORE / "seed_day9")
    copy_seed(ARCH / "R12.1.2试玩存档/seed_highdensity", STORE / "seed_highdensity")
    copy_seed(ARCH / "R12.1.1试玩存档/seed_combos", STORE / "seed_combos")
    copy_seed(ARCH / "R12.1.1试玩存档/seed_relocation", STORE / "seed_relocation")
    for name, body in FILES.items():
        (BUILD / name).write_bytes(body.encode("utf-8"))
        print("wrote", name)


if __name__ == "__main__":
    main()
