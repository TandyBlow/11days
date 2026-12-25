# -*- coding: utf-8 -*-
"""R11.6.2-B Task I: seed copies + Windows launchers in Builds/Windows_Unity6."""
import os, shutil, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
STORE = os.path.join(BUILD, "R11.6.2-B试玩存档")
RUNS = os.path.join(ROOT, "_r1162b", "runs")

SEEDS = {
    "natural_day3": ("新有机", "new_organic", "save_day3.json"),
    "natural_day6": ("新有机", "new_organic", "save_day6.json"),
    "natural_day9": ("新有机", "new_organic", "save_day9.json"),
    "prosperous": ("住宅繁荣", "fix_new_residence_c", "save_day9.json"),
    "defense": ("防御", "new_defense", "save_day9.json"),
    "compact": ("紧凑", "new_compact_c", "save_day9.json"),
}


def copy_seeds():
    info = {}
    for key, (label, run, fname) in SEEDS.items():
        src = os.path.join(RUNS, run, fname)
        if not os.path.exists(src):
            raise SystemExit("missing seed %s (%s)" % (src, label))
        dst = os.path.join(STORE, "seed_" + key)
        os.makedirs(dst, exist_ok=True)
        shutil.copy2(src, os.path.join(dst, "savegame.json"))
        info[key] = {"label": label, "run": run, "file": fname, "bytes": os.path.getsize(src)}
    return info


def write(name, text):
    p = os.path.join(BUILD, name)
    with open(p, "w", encoding="utf-8", newline="\r\n") as f:
        f.write(text)
    return p


def seed_bat(title, key, include_store_saves=False):
    prof = "R11.6.2-B试玩_" + title
    seeddir = "seed_" + key
    extra = ""
    if include_store_saves:
        extra = ('if exist "%SEED%\\savegame.json.bak" copy /y "%SEED%\\savegame.json.bak" "%PROF%\\savegame.json.bak" >nul\r\n'
                 'if exist "%SEED%\\ngplus.unlocked" copy /y "%SEED%\\ngplus.unlocked" "%PROF%\\ngplus.unlocked" >nul\r\n')
    tpl = (
        "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
        "set \"SEED=%~dp0R11.6.2-B试玩存档\\{SEEDDIR}\"\r\n"
        "set \"PROF=%~dp0R11.6.2-B试玩存档\\{PROF}\"\r\n"
        "if not exist \"%SEED%\\savegame.json\" (\r\n  echo 缺少存档种子\r\n  pause\r\n  exit /b 1\r\n)\r\n"
        "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
        "mkdir \"%PROF%\"\r\n"
        "copy /y \"%SEED%\\savegame.json\" \"%PROF%\\savegame.json\" >nul\r\n"
        "{EXTRA}"
        "start \"\" \"%~dp0第十一日.exe\" -savedir \"%PROF%\" %*\r\n"
    )
    return tpl.replace("{SEEDDIR}", seeddir).replace("{PROF}", prof).replace("{EXTRA}", extra)


def main():
    os.makedirs(STORE, exist_ok=True)
    info = copy_seeds()
    made = []
    made.append(write("试玩R11.6.2-B全新存档.bat",
        "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
        "set \"PROF=%~dp0R11.6.2-B试玩存档\\R11.6.2-B试玩_全新存档\"\r\n"
        "if exist \"%PROF%\" rmdir /s /q \"%PROF%\"\r\n"
        "mkdir \"%PROF%\"\r\n"
        "start \"\" \"%~dp0第十一日.exe\" -savedir \"%PROF%\" %*\r\n"))
    made.append(write("试玩R11.6.2-B保留进度.bat",
        "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
        "set \"PROF=%~dp0R11.6.2-B试玩存档\\R11.6.2-B试玩_保留进度\"\r\n"
        "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
        "start \"\" \"%~dp0第十一日.exe\" -savedir \"%PROF%\" %*\r\n"))
    pairs = [
        ("自然经营第三日", "natural_day3"),
        ("自然经营第六日", "natural_day6"),
        ("自然经营第九日", "natural_day9"),
        ("繁荣城镇", "prosperous"),
        ("防御城镇", "defense"),
        ("紧凑城镇", "compact"),
    ]
    for title, key in pairs:
        made.append(write("试玩R11.6.2-B%s.bat" % title, seed_bat(title, key, True)))
    made.append(write("建筑检查R11.6.2-B.bat",
        "@echo off\r\nchcp 65001 >nul\r\ncd /d \"%~dp0\"\r\n"
        "set \"PROF=%~dp0R11.6.2-B试玩存档\\R11.6.2-B试玩_建筑检查\"\r\n"
        "if not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
        "start \"\" \"%~dp0第十一日.exe\" -r115inspect -savedir \"%PROF%\" %*\r\n"))
    print("launchers written", len(made))
    for p in made:
        print(" ", os.path.basename(p))
    print("seeds", info)


if __name__ == "__main__":
    main()
