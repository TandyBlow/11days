# -*- coding: utf-8 -*-
"""R12.1.3 smoke-verify the 17 isolated Windows launchers on isolated desktops."""
import base64, json, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r121"))
import verify_launchers_r121 as V  # noqa: E402


PROFILES = {
    "fresh": "全新存档", "continue": "保留进度", "ngplus": "通关后", "highdensity": "高密度城镇",
    "combos": "建筑组合", "relocation": "街区改造", "kira": "琪拉互动", "status": "建筑状态",
    "day9": "第九日", "win": "第十日胜利", "lose": "第十日失败", "multicollapse": "多建筑倒塌",
    "inspect": "返修建筑检查", "opening": "八种住宅开门", "opening2": "院落住宅出生",
    "pottery": "陶艺店倒塌", "ruin": "废墟集中检查",
}


# Encoded command avoids ANSI mangling; the launcher savedir name is Chinese.
def _procs(profile):
    tag = profile.split("R12.1.3_", 1)[-1]
    ps = ("Get-CimInstance Win32_Process -Filter \"Name='第十一日.exe'\" | Where-Object { $_.CommandLine -like '*"
          + "R12.1.3_" + PROFILES.get(tag, tag) + "*' } | ForEach-Object { $_.ProcessId }")
    enc = base64.b64encode(ps.encode("utf-16-le")).decode("ascii")
    r = subprocess.run(["powershell", "-NoProfile", "-EncodedCommand", enc], capture_output=True, text=True,
                       encoding="utf-8", errors="replace")
    return [int(x) for x in (r.stdout or "").split() if x.strip().isdigit()]

BUILD = ROOT / "Builds/Windows_Unity6"
OUT = ROOT / "_r1213/run/launchers"

CASES = [
    ("试玩R12.1.3全新存档.bat", "fresh", ""),
    ("试玩R12.1.3保留进度.bat", "continue", ""),
    ("试玩R12.1.3通关后.bat", "ngplus", ""),
    ("试玩R12.1.3高密度城镇.bat", "highdensity", ""),
    ("试玩R12.1.3建筑组合.bat", "combos", ""),
    ("试玩R12.1.3街区改造.bat", "relocation", ""),
    ("试玩R12.1.3琪拉互动.bat", "kira", ""),
    ("试玩R12.1.3建筑状态.bat", "status", ""),
    ("试玩R12.1.3第九日.bat", "day9", ""),
    ("试玩R12.1.3第十日胜利.bat", "win", ""),
    ("试玩R12.1.3第十日失败.bat", "lose", ""),
    ("试玩R12.1.3多建筑倒塌.bat", "multicollapse", "auto demo collapse"),
    ("试玩R12.1.3返修建筑检查.bat", "inspect", "[R1212Inspect] ready"),
    ("试玩R12.1.3八种住宅开门.bat", "opening", "opening=True"),
    ("试玩R12.1.3院落住宅出生.bat", "opening2", "opening=True"),
    ("试玩R12.1.3陶艺店倒塌.bat", "pottery", "[R1212Inspect] ready"),
    ("试玩R12.1.3废墟集中检查.bat", "ruin", "[R1212Inspect] ready"),
]


def main():
    V.procs = _procs
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    before = V.real_hashes()
    res = []
    for bat, tag, marker in CASES:
        r = V.run_bat(bat, "R12.1.3_" + tag, [], OUT / tag, OUT / tag, "no_such_report.json", timeout=40, inspect=True)
        logp = OUT / tag / "player.log"
        log = logp.read_text(encoding="utf-8", errors="replace") if logp.exists() else ""
        r["marker"] = marker
        r["marker_found"] = (marker in log) if marker else True
        r["bat_exists"] = (BUILD / bat).exists()
        res.append(r)
        print(json.dumps({k: r.get(k) for k in ("bat", "seconds", "alive", "log", "marker_found")}, ensure_ascii=False), flush=True)
    after = V.real_hashes()
    out = {"real_before": before, "real_after": after, "real_save_unchanged": before == after,
           "formal_launcher_exists": (BUILD / "启动R12.1.3正式游戏.bat").exists(),
           "results": res}
    (OUT / "verify_launchers.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print("real_save_unchanged", out["real_save_unchanged"], "formal_exists", out["formal_launcher_exists"])


if __name__ == "__main__":
    main()
