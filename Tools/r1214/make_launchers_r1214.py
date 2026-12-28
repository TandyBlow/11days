# -*- coding: utf-8 -*-
"""R12.1.4: keep R12.1.3 launchers and add 6 R12.1.4 isolated launchers."""
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
ARCH = ROOT / "Builds/Windows_Unity6_R12.1.3"
STORE131 = BUILD / "R12.1.3试玩存档"
STORE141 = BUILD / "R12.1.4试玩存档"
HDR = '@echo off\r\nchcp 65001 >nul\r\ncd /d "%~dp0"\r\n'
ROOTDIR = 'set "ROOT=%~dp0R12.1.4试玩存档"\r\n'


def exe(extra="", profile=True):
    if profile:
        return 'start "" "%~dp0第十一日.exe" -savedir "%PROF%" ' + (extra + " " if extra else "") + "%*\r\n"
    return 'start "" "%~dp0第十一日.exe" ' + (extra + " " if extra else "") + "%*\r\n"


def plain(profile, extra=""):
    return ROOTDIR + 'set "PROF=%ROOT%\\R12.1.4_' + profile + '"\r\nif exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n' + exe(extra)


def seed_fresh(profile, seed, extra=""):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.4_' + profile + '"\r\n'
            'if not exist "%SEED%\\savegame.json" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\r\nmkdir "%PROF%"\r\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n'
            'if exist "%SEED%\\savegame.json.bak" copy /y "%SEED%\\savegame.json.bak" "%PROF%\\savegame.json.bak" >nul\r\n'
            'if exist "%SEED%\\ngplus.unlocked" copy /y "%SEED%\\ngplus.unlocked" "%PROF%\\ngplus.unlocked" >nul\r\n'
            + exe(extra))


def seed_keep(profile, seed):
    return (ROOTDIR + 'set "SEED=%ROOT%\\' + seed + '"\r\nset "PROF=%ROOT%\\R12.1.4_' + profile + '"\r\n'
            'if not exist "%PROF%" mkdir "%PROF%"\r\n'
            'if not exist "%PROF%\\savegame.json" if exist "%SEED%\\savegame.json" copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\r\n'
            + exe())


FILES = {
    "试玩R12.1.4全新存档.bat": HDR + plain("全新存档"),
    "试玩R12.1.4保留进度.bat": HDR + seed_keep("保留进度", "seed_day9"),
    "试玩R12.1.4规划.bat": HDR + seed_fresh("规划", "seed_relocation"),
    "试玩R12.1.4倒塌画廊.bat": HDR + plain("倒塌画廊", '-r7Town test_r1212_inspect -r1212inspect -r1212select "pottery_shop#SE" -r1212auto'),
    "试玩R12.1.4并发压力.bat": HDR + plain("并发压力", '-r7Town test_r1212_inspect -r1212inspect -r1212collapse 16 -r1212auto'),
    "试玩R12.1.4第九日入口.bat": HDR + seed_fresh("第九日入口", "seed_day9"),
}


def main():
    BUILD.mkdir(parents=True, exist_ok=True)
    # keep R12.1.3 launchers + seeds verbatim in the new build
    if ARCH.exists():
        for bat in sorted(ARCH.glob("*.bat")):
            shutil.copy2(bat, BUILD / bat.name)
        src_store = ARCH / "R12.1.3试玩存档"
        if src_store.exists():
            shutil.copytree(src_store, STORE131, dirs_exist_ok=True)
    STORE141.mkdir(parents=True, exist_ok=True)
    for seed in ("seed_day9", "seed_highdensity", "seed_combos", "seed_relocation"):
        src = STORE131 / seed
        dst = STORE141 / seed
        if src.exists():
            dst.mkdir(parents=True, exist_ok=True)
            for n in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
                if (src / n).exists():
                    shutil.copy2(src / n, dst / n)
        else:
            print("seed source missing", src)
    for name, body in FILES.items():
        (BUILD / name).write_bytes(body.encode("utf-8"))
        print("wrote", name)
    print("R12.1.3 bats kept", len(list(BUILD.glob("试玩R12.1.3*.bat"))) + len(list(BUILD.glob("启动R12.1.3*.bat"))))
    print("R12.1.4 bats", len(list(BUILD.glob("试玩R12.1.4*.bat"))))


if __name__ == "__main__":
    main()
