# -*- coding: utf-8 -*-
"""R12.1.1: launch each Windows launcher on an isolated desktop and verify the isolated save result."""
import json, os, shutil, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import verify_launchers_r121 as V  # noqa: E402

BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1.1试玩存档"
OUT = ROOT / "_r1211_staging/launchers"


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    before = V.real_hashes()
    res = []

    def plan(tag, mode, day):
        p = OUT / ("plan_" + tag + ".json")
        p.write_text(json.dumps({"town": tag, "mode": mode, "days": [], "shots": [],
                                 "stop": {"type": "day_start", "day": day}}, ensure_ascii=False), encoding="utf-8")
        return str(p)

    def run(name, bat, tag, args):
        r = V.run_bat(bat, name, args, OUT / tag, OUT / tag, "town_report_management.json")
        res.append(r)
        return r

    # formal persistent profile
    p = STORE / "R12.1.1_正式游戏"
    if p.exists():
        shutil.rmtree(p)
    r = run("R12.1.1_正式游戏", "启动R12.1.1正式游戏.bat", "formal",
            ["-r5scenario", "r7_town", "-r7plan", plan("formal", "new", 1)])
    r["expect"] = {"mode": "new_tutorial", "day": 1, "save_in_profile": True}
    r["engine"] = V.eng_of(r["report"])
    r["save_in_profile"] = "R12.1.1_正式游戏" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (p / "savegame.json").exists()

    # fresh save wipes pre-existing profile save
    p = STORE / "R12.1.1_全新存档"
    if p.exists():
        shutil.rmtree(p)
    p.mkdir(parents=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    old_sha = V.sha(p / "savegame.json")
    r = run("R12.1.1_全新存档", "试玩R12.1.1全新存档.bat", "fresh",
            ["-r5scenario", "r7_town", "-r7plan", plan("fresh", "new", 1)])
    r["expect"] = {"mode": "new_wiped", "day": 1, "save_in_profile": True}
    r["engine"] = V.eng_of(r["report"])
    r["save_in_profile"] = "R12.1.1_全新存档" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (p / "savegame.json").exists()
    r["wiped_old_seed"] = (p / "savegame.json").exists() and V.sha(p / "savegame.json") != old_sha

    # keep progress keeps existing save unchanged
    p = STORE / "R12.1.1_保留进度"
    p.mkdir(parents=True, exist_ok=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    seed_sha = V.sha(p / "savegame.json")
    r = run("R12.1.1_保留进度", "试玩R12.1.1保留进度.bat", "continue",
            ["-r5scenario", "r7_town", "-r7plan", plan("continue", "continue", 9)])
    r["expect"] = dict(V.seed_eng(STORE / "seed_day9"), mode="continue", save_kept=True)
    r["engine"] = V.eng_of(r["report"])
    r["save_in_profile"] = "R12.1.1_保留进度" in (r["engine"].get("save_file") or "")
    after_sha = V.sha(p / "savegame.json") if (p / "savegame.json").exists() else ""
    kept_eng = None
    if after_sha:
        sv = json.loads((p / "savegame.json").read_text(encoding="utf-8-sig"))
        st = json.loads(sv["economyR3State"])["engine"]
        kept_eng = {"day": st["day"], "buildings": len(st.get("buildings", []))}
    r["save_sha_before"] = seed_sha
    r["save_sha_after"] = after_sha
    r["kept_eng"] = kept_eng
    # launcher keeps existing profile; continued game may autosave new progress, so verify state kept not bytes
    r["save_kept"] = kept_eng is not None and kept_eng["day"] == 9 and kept_eng["buildings"] == 304

    # four seed launchers
    for name, bat, seed, tag in [
        ("R12.1.1_第九日", "试玩R12.1.1第九日.bat", "seed_day9", "day9"),
        ("R12.1.1_高密度城镇", "试玩R12.1.1高密度城镇.bat", "seed_highdensity", "highdensity"),
        ("R12.1.1_建筑组合", "试玩R12.1.1建筑组合.bat", "seed_combos", "combos"),
        ("R12.1.1_街区改造", "试玩R12.1.1街区改造.bat", "seed_relocation", "relocation"),
    ]:
        r = run(name, bat, tag, ["-r5scenario", "r7_town", "-r7plan", plan(tag, "continue", 9)])
        r["expect"] = dict(V.seed_eng(STORE / seed), mode="continue", day=9)
        r["engine"] = V.eng_of(r["report"])
        r["save_in_profile"] = name in (r["engine"].get("save_file") or "")
        r["profile_saved"] = (STORE / name / "savegame.json").exists()

    after = V.real_hashes()
    out = {"real_before": before, "real_after": after, "real_save_unchanged": before == after, "results": res}
    (OUT / "verify_launchers.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    ok = 0
    for r in res:
        rep = r.get("report") or {}
        fails = [c for c in (rep.get("checks") or []) if c.startswith("FAIL")]
        good = bool(rep) and not fails and r.get("save_in_profile", True)
        exp = r.get("expect") or {}
        if "day" in exp:
            good = good and r["engine"].get("day") == exp.get("day")
        if "buildings" in exp:
            good = good and r["engine"].get("buildings") == exp.get("buildings")
        if r.get("bat", "").endswith("全新存档.bat"):
            good = good and bool(r.get("wiped_old_seed"))
        if r.get("bat", "").endswith("保留进度.bat"):
            good = good and bool(r.get("save_kept"))
        if good:
            ok += 1
        print(("OK " if good else "BAD "), r["bat"], "| eng", r.get("engine"), "| expect", exp,
              "| saved", r.get("profile_saved"), "| kept", r.get("save_kept"), "| wiped", r.get("wiped_old_seed"))
    print("launchers_ok", ok, "/", len(res), "real_save_unchanged", out["real_save_unchanged"])


if __name__ == "__main__":
    main()
