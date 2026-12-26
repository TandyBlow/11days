# -*- coding: utf-8 -*-
"""R12.1: collect natural 9-day seed saves produced by player runs into Builds/Windows_Unity6/R12.1试玩存档/."""
import hashlib
import json
import os
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1试玩存档"
RUNS = ROOT / "_r1171/runs"


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def info(src):
    sv = json.loads(src.read_text(encoding="utf-8-sig"))
    st = json.loads(sv["economyR3State"])["engine"]
    return {"day": st["day"], "t": st["t"], "funds": round(st["funds"], 2), "buildings": len(st.get("buildings", [])),
            "pop": sv.get("population"), "sha256": sha(src), "bytes": src.stat().st_size}


def main():
    STORE.mkdir(parents=True, exist_ok=True)
    plan = {
        "seed_day3": RUNS / "seed_res_c" / "save_day3.json",
        "seed_day5": RUNS / "seed_res_c" / "save_day5.json",
        "seed_day7": RUNS / "seed_res_c" / "save_day7.json",
        "seed_day9": RUNS / "seed_res_c" / "save_day9.json",
        "seed_highdensity": RUNS / "seed_res_c" / "save_day9.json",
        "seed_combos": RUNS / "seed_res_c" / "save_day9.json",
        "seed_relocation": RUNS / "seed_bal_c" / "save_day9.json",
    }
    manifest = {}
    for name, src in plan.items():
        if not src.exists():
            raise SystemExit("missing seed source: " + str(src))
        dst = STORE / name / "savegame.json"
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)
        manifest[name] = dict(info(dst), source=str(src.relative_to(ROOT)).replace("\\", "/"))
        print(name, manifest[name])
    (STORE / "seeds_manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
