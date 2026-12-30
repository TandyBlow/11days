# -*- coding: utf-8 -*-
"""Generate R12.3.7-B isolated launchers (build dir + root pointer)."""
import io, os, shutil

ROOT = r"D:\others\TapTapGameJam\11days_r123"
BUILD = os.path.join(ROOT, "Builds", "Windows_Unity6")
V = os.path.join(ROOT, "_r1237bverify")
PLAY = os.path.join(BUILD, "R1237B试玩存档")
SEED = os.path.join(PLAY, "_seed")

HEAD = "@echo off\r\nchcp 936 >nul\r\ncd /d \"%~dp0\"\r\nset \"EXE=%~dp0第十一日.exe\"\r\n"


def fresh(name, title, seed=None):
    prof = "%~dp0R1237B试玩存档\\" + name
    s = HEAD + "set \"PROF=" + prof + "\"\r\nif not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
    if seed is None:
        s += ("if exist \"%PROF%\\savegame.json\" (\r\n"
              "  echo [R12.3.7-B] 已有存档，先备份再重新开始。\r\n"
              "  if exist \"%PROF%\\savegame.json.bak\" copy /y \"%PROF%\\savegame.json.bak\" \"%PROF%\\savegame.prev2.bak\" >nul\r\n"
              "  copy /y \"%PROF%\\savegame.json\" \"%PROF%\\savegame.prev.bak\" >nul\r\n"
              "  del \"%PROF%\\savegame.json\" >nul\r\n"
              "  del \"%PROF%\\savegame.json.bak\" >nul\r\n"
              ")\r\n")
    else:
        s += ("if not exist \"%PROF%\\savegame.json\" copy /y \"%~dp0R1237B试玩存档\\_seed\\" + seed + "\" \"%PROF%\\savegame.json\" >nul\r\n")
    s += "start \"\" \"%EXE%\" -savedir \"%PROF%\" %*\r\n"
    return s


def keep(name, seed=None, backup=False):
    prof = "%~dp0R1237B试玩存档\\" + name
    s = HEAD + "set \"PROF=" + prof + "\"\r\nif not exist \"%PROF%\" mkdir \"%PROF%\"\r\n"
    if backup:
        s += ("if exist \"%PROF%\\savegame.json\" copy /y \"%PROF%\\savegame.json\" \"%PROF%\\savegame.prev.bak\" >nul\r\n")
    if seed:
        s += ("if not exist \"%PROF%\\savegame.json\" copy /y \"%~dp0R1237B试玩存档\\_seed\\" + seed + "\" \"%PROF%\\savegame.json\" >nul\r\n")
    s += "start \"\" \"%EXE%\" -savedir \"%PROF%\" %*\r\n"
    return s


BATS = [
    ("00_从头试玩_R1237B.bat", fresh("00_从头试玩", None)),
    ("01_继续试玩_R1237B.bat", keep("01_继续试玩", "day2.json", True)),
    ("02_暂停教程测试_R1237B.bat", fresh("02_暂停教程", None)),
    ("03_农业图标展示_R1237B.bat", keep("03_农业图标", "organic_day9.json", True)),
    ("04_第三日结束前_R1237B.bat", keep("04_第三日结束前", "day3.json")),
    ("05_第九日结束前_R1237B.bat", keep("05_第九日结束前", "organic_day9.json")),
    ("06_第十日读档_R1237B.bat", keep("06_第十日读档", "day10_checkpoint.json")),
]


def main():
    os.makedirs(SEED, exist_ok=True)
    for dst, src in [
        ("day2.json", os.path.join(V, "seeds", "seed_day2_v5.json")),
        ("day3.json", os.path.join(V, "seeds", "savegame.day3.json")),
        ("organic_day9.json", os.path.join(V, "seeds", "seed_day9_v4.json")),
        ("day10_checkpoint.json", os.path.join(V, "saves", "day10", "savegame.json")),
    ]:
        shutil.copyfile(src, os.path.join(SEED, dst))
    for fn, text in BATS:
        with open(os.path.join(BUILD, fn), "wb") as f:
            f.write(text.encode("gbk"))
        print("wrote", fn, len(text))
    root_bat = ("@echo off\r\nchcp 936 >nul\r\ncd /d \"%~dp0\"\r\ncall \"%~dp0Builds\\Windows_Unity6\\00_从头试玩_R1237B.bat\" %*\r\n")
    with open(os.path.join(ROOT, "点击试玩第十一日_R1237B.bat"), "wb") as f:
        f.write(root_bat.encode("gbk"))
    print("wrote root launcher")


if __name__ == "__main__":
    main()
