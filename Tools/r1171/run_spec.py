# -*- coding: utf-8 -*-
"""R11.6.2-B Release-player spec driver (isolated desktop, isolated saves)."""
import json, os, shutil, subprocess, sys, time
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
import os as _os
EXE = Path(_os.environ.get("R1162_EXE") or (ROOT / "Builds/Windows_Unity6/第十一日.exe"))
RUNS = ROOT / "_r1171/runs"
SAVES = ROOT / "_r1171/saves"


def prep(sp):
    name = sp["name"]
    out = RUNS / name
    if out.exists():
        shutil.rmtree(out)
    out.mkdir(parents=True)
    save = SAVES / sp.get("save_name", name + "_save")
    if save.exists() and not sp.get("keep_save"):
        shutil.rmtree(save)
    save.mkdir(parents=True, exist_ok=True)
    seed = sp.get("seed")
    if seed:
        src = Path(seed)
        if not src.is_absolute():
            src = ROOT / src
        for f in ("savegame.json", "savegame.json.bak", "ngplus.unlocked", "freebuild_layout.json"):
            if (src / f).exists():
                shutil.copy2(src / f, save / f)
    args = [sys.executable, str(HERE.parent / "r1162b" / "iso_runner.py"), sp["scenario"],
            "--exe", str(EXE), "--out", str(out), "--save", str(save), "--no-mutex",
            "--width", str(sp.get("width", 1600)), "--height", str(sp.get("height", 900)),
            "--timeout", str(sp.get("timeout", 600)), "--no-clean-out"]
    if sp.get("fresh_save"):
        args.append("--fresh-save")
    extra = list(sp.get("args", []))
    plan = sp.get("plan")
    if isinstance(plan, str):
        plan = json.load(open(ROOT / plan, encoding="utf-8"))
    if plan is not None:
        pp = out / "plan.json"
        json.dump(plan, open(pp, "w", encoding="utf-8"), ensure_ascii=False)
        extra += ["-r7plan", str(pp)]
    if extra:
        args += ["--"] + extra
    return name, out, save, args


def main():
    spec = json.load(open(sys.argv[1], encoding="utf-8"))
    only = set(sys.argv[2:])
    for sp in spec:
        if only and sp["name"] not in only:
            continue
        name, out, save, args = prep(sp)
        t0 = time.time()
        rc = subprocess.run(args).returncode
        print(json.dumps({"name": name, "driver_rc": rc, "seconds": round(time.time() - t0, 1)}, ensure_ascii=False), flush=True)


if __name__ == "__main__":
    main()
