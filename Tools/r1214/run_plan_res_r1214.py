# -*- coding: utf-8 -*-
"""R12.1.4: run injected r1211_plan at four resolutions with isolated seed saves."""
import json, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
ISO = ROOT / "Tools/r1162b/iso_runner.py"
EXE = ROOT / "Builds/Windows_Unity6/第十一日.exe"
SEED = ROOT / "Builds/Windows_Unity6_R12.1.3/R12.1.3试玩存档/seed_relocation"
OUT = ROOT / "_r1214/run/plan_res"


def main():
    res = []
    for w, h in ((1600, 900), (1920, 1080), (1600, 720), (1200, 900)):
        tag = "%dx%d" % (w, h)
        out = OUT / tag / "out"
        save = OUT / tag / "save"
        for d in (out, save):
            if d.exists():
                shutil.rmtree(d)
            d.mkdir(parents=True)
        for n in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
            if (SEED / n).exists():
                shutil.copy2(SEED / n, save / n)
        cmd = [sys.executable, str(ISO), "r1211_plan", "--exe", str(EXE), "--out", str(out), "--save", str(save),
               "--width", str(w), "--height", str(h), "--timeout", "240", "--no-mutex"]
        t0 = time.time()
        p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=360)
        run = json.loads((out / "_run.json").read_text(encoding="utf-8-sig")) if (out / "_run.json").exists() else {}
        rec = {"resolution": tag, "rc": p.returncode, "seconds": round(time.time() - t0, 1),
               "result": run.get("result"), "fails": run.get("fails"), "real_unchanged": run.get("real_unchanged")}
        res.append(rec)
        print(json.dumps(rec, ensure_ascii=False), flush=True)
    (OUT / "summary.json").write_text(json.dumps(res, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
