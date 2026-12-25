# -*- coding: utf-8 -*-
"""R11.6.1: write launchers (7 trial + 3 natural-save) into Builds/Windows_Unity6."""
import os
import shutil
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R11.6.1试玩存档"
OLD = BUILD / "R11.6试玩存档"
NAT = ROOT / "_r1161/saves"
HEAD = '@echo off\nchcp 65001 >nul\ncd /d "%~dp0"\n'


def w(name, body):
    (BUILD / name).write_text(HEAD + body.replace("\n", "\r\n"), encoding="utf-8")


def seed_bat(bat, prof, seed_dir, label):
    return (f'set "SEED=%~dp0{STORE.name}\\{seed_dir}"\n'
            f'set "PROF=%~dp0{STORE.name}\\{prof}"\n'
            'if not exist "%SEED%\\savegame.json" (\n  echo 缺少存档种子\n  pause\n  exit /b 1\n)\n'
            'if exist "%PROF%" rmdir /s /q "%PROF%"\nmkdir "%PROF%"\n'
            'copy /y "%SEED%\\savegame.json" "%PROF%\\savegame.json" >nul\n'
            'if exist "%SEED%\\savegame.json.bak" copy /y "%SEED%\\savegame.json.bak" "%PROF%\\savegame.json.bak" >nul\n'
            'if exist "%SEED%\\ngplus.unlocked" copy /y "%SEED%\\ngplus.unlocked" "%PROF%\\ngplus.unlocked" >nul\n'
            'start "" "%~dp0第十一日.exe" -savedir "%PROF%"\n')


def main():
    STORE.mkdir(parents=True, exist_ok=True)
    for src, dst in ((OLD / "seed_dense", STORE / "seed_dense"), (OLD / "seed_showcase", STORE / "seed_showcase")):
        if src.exists() and not dst.exists():
            shutil.copytree(src, dst)
    natural = {}
    for d in (3, 6, 9):
        src = NAT / ("natural_day%d" % d)
        dst = STORE / ("seed_natural_day%d" % d)
        if (src / "savegame.json").exists():
            if dst.exists():
                shutil.rmtree(dst)
            dst.mkdir(parents=True)
            for f in ("savegame.json", "savegame.json.bak"):
                if (src / f).exists():
                    shutil.copy2(src / f, dst / f)
            natural[d] = True
        else:
            natural[d] = False
            print("!! missing natural day", d, src)
    w("启动R11.6.1正式游戏.bat", 'start "" "%~dp0第十一日.exe"\n')
    w("试玩R11.6.1全新存档.bat",
      f'set "PROF=%~dp0{STORE.name}\\R11.6.1试玩_全新存档"\nif exist "%PROF%" rmdir /s /q "%PROF%"\nmkdir "%PROF%"\nstart "" "%~dp0第十一日.exe" -savedir "%PROF%"\n')
    w("试玩R11.6.1保留进度.bat",
      f'set "PROF=%~dp0{STORE.name}\\R11.6.1试玩_保留进度"\nif not exist "%PROF%" mkdir "%PROF%"\nstart "" "%~dp0第十一日.exe" -savedir "%PROF%"\n')
    w("试玩R11.6.1通关后.bat",
      f'set "PROF=%~dp0{STORE.name}\\R11.6.1试玩_通关后"\nif exist "%PROF%" rmdir /s /q "%PROF%"\nmkdir "%PROF%"\ntype nul > "%PROF%\\ngplus.unlocked"\nstart "" "%~dp0第十一日.exe" -savedir "%PROF%"\n')
    w("试玩R11.6.1高密度城镇.bat", seed_bat("", "R11.6.1试玩_高密度城镇", "seed_dense", "dense"))
    w("试玩R11.6.1新建筑展示.bat", seed_bat("", "R11.6.1试玩_新建筑展示", "seed_showcase", "showcase"))
    w("建筑占地检查R11.6.1.bat",
      f'set "PROF=%~dp0{STORE.name}\\R11.6.1试玩_建筑占地检查"\nif not exist "%PROF%" mkdir "%PROF%"\nstart "" "%~dp0第十一日.exe" -r115inspect -savedir "%PROF%"\n')
    for d in (3, 6, 9):
        if natural[d]:
            w("试玩R11.6.1自然进度_第%d天.bat" % d, seed_bat("", "R11.6.1试玩_自然进度_第%d天" % d, "seed_natural_day%d" % d, "natural"))
    print("launchers written:", sorted(p.name for p in BUILD.glob("*R11.6.1*.bat")))


if __name__ == "__main__":
    main()
