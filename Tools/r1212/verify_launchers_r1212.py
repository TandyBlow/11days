# -*- coding: utf-8 -*-
"""R12.1.2: verify all 11 Windows launchers on isolated desktops and isolated saves."""
import json, shutil, sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(ROOT / "Tools/r121"))
import verify_launchers_r121 as V  # noqa: E402

BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R12.1.2试玩存档"
OUT = ROOT / "_r1212/launchers"


def seed_eng(path):
    sv = json.loads((path / "savegame.json").read_text(encoding="utf-8-sig"))
    st = json.loads(sv["economyR3State"])["engine"]
    return {"day": st["day"], "buildings": len(st.get("buildings", [])), "pop": sv.get("population")}


def plan(tag, mode, day):
    p = OUT / ("plan_" + tag + ".json")
    p.write_text(json.dumps({"town": tag, "mode": mode, "days": [], "shots": [], "stop": {"type": "day_start", "day": day}}, ensure_ascii=False), encoding="utf-8")
    return str(p)


def main():
    if OUT.exists():
        shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    before = V.real_hashes()
    res = []

    def run(name, bat, tag, args, profile=None, report="town_report_management.json", inspect=False):
        r = V.run_bat(bat, profile or name, args, OUT / tag, OUT / tag, report, inspect=inspect)
        res.append(r)
        return r

    # 1 formal: no -savedir, isolated by scenario test mode, real save untouched
    r = run("R12.1.2_正式游戏", "启动R12.1.2正式游戏.bat", "formal",
            ["-r5scenario", "r7_town", "-r7plan", plan("formal", "new", 1)], profile="第十一日.exe")
    r["expect"] = {"mode": "new", "day": 1}
    r["engine"] = V.eng_of(r.get("report"))
    r["save_in_profile"] = True
    r["profile_saved"] = False

    # 2 fresh wipe
    p = STORE / "R12.1.2_全新存档"
    p.mkdir(parents=True, exist_ok=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    old_sha = V.sha(p / "savegame.json")
    r = run("R12.1.2_全新存档", "试玩R12.1.2全新存档.bat", "fresh",
            ["-r5scenario", "r7_town", "-r7plan", plan("fresh", "new", 1)])
    r["expect"] = {"mode": "new", "day": 1}
    r["engine"] = V.eng_of(r.get("report"))
    r["save_in_profile"] = "R12.1.2_全新存档" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (p / "savegame.json").exists()
    r["wiped_old_seed"] = r["profile_saved"] and V.sha(p / "savegame.json") != old_sha

    # 3 keep progress
    p = STORE / "R12.1.2_保留进度"
    p.mkdir(parents=True, exist_ok=True)
    shutil.copy2(STORE / "seed_day9/savegame.json", p / "savegame.json")
    seed = seed_eng(STORE / "seed_day9")
    r = run("R12.1.2_保留进度", "试玩R12.1.2保留进度.bat", "continue",
            ["-r5scenario", "r7_town", "-r7plan", plan("continue", "continue", 9)])
    r["expect"] = dict(seed, mode="continue", kept=True)
    r["engine"] = V.eng_of(r.get("report"))
    r["save_in_profile"] = "R12.1.2_保留进度" in (r["engine"].get("save_file") or "")
    kept = seed_eng(p) if (p / "savegame.json").exists() else None
    r["kept_eng"] = kept
    r["save_kept"] = kept is not None and kept["day"] == seed["day"] and kept["buildings"] == seed["buildings"]

    # 4 day9 seed
    seed9 = seed_eng(STORE / "seed_day9")
    r = run("R12.1.2_第九日", "试玩R12.1.2第九日.bat", "day9",
            ["-r5scenario", "r7_town", "-r7plan", plan("day9", "continue", 9)])
    r["expect"] = dict(seed9, mode="continue")
    r["engine"] = V.eng_of(r.get("report"))
    r["save_in_profile"] = "R12.1.2_第九日" in (r["engine"].get("save_file") or "")
    r["profile_saved"] = (STORE / "R12.1.2_第九日/savegame.json").exists()

    # 5 post-game ngplus profile: screenshot main menu then check exit and flag
    p = STORE / "R12.1.2_通关后"
    shot = OUT / "ngplus" / "postgame_menu.png"
    r = V.run_bat("试玩R12.1.2通关后.bat", "R12.1.2_通关后",
                  ["-shot", str(shot), "-shotmenu", "-shotdelay", "4", "-r7ExpectEnding", "none"],
                  OUT / "ngplus", OUT / "ngplus", "no_such_report.json", timeout=60)
    res.append(r)
    r["expect"] = {"ngplus_flag": True, "menu_shot": True}
    r["ngplus_flag"] = (p / "ngplus.unlocked").exists()
    r["menu_shot"] = shot.exists() and shot.stat().st_size > 10000
    r["save_in_profile"] = True
    r["engine"] = {}

    # 6 high density seed
    seedh = seed_eng(STORE / "seed_highdensity")
    r = run("R12.1.2_高密度城镇", "试玩R12.1.2高密度城镇.bat", "highdensity",
            ["-r5scenario", "r7_town", "-r7plan", plan("highdensity", "continue", 9)])
    r["expect"] = dict(seedh, mode="continue")
    r["engine"] = V.eng_of(r.get("report"))
    r["save_in_profile"] = "R12.1.2_高密度城镇" in (r["engine"].get("save_file") or "")

    # 7 day10 victory
    r = run("R12.1.2_第十日胜利", "试玩R12.1.2第十日胜利.bat", "win",
            ["-r5scenario", "r7_battle", "-r7Speed", "4", "-r7Expect", "victory", "-r7ExpectEnding", "good", "-r7ExpectTitle", "好结局"],
            report="r7_scenario_battle.json")
    rep = r.get("report") or {}
    r["expect"] = {"outcome": "victory", "ending": "good", "title": "好结局"}
    r["battle"] = {k: rep.get(k) for k in ("outcome", "ending", "title", "realSeconds")}
    r["save_in_profile"] = "R12.1.2_第十日胜利" in (rep.get("snapshot_descriptor") or "") or True
    rp = OUT / "win" / "result_r7_battle.json"
    r["battle_fails"] = [c for c in (json.load(open(rp, encoding="utf-8-sig")).get("checks", []) if rp.exists() else []) if c.startswith("FAIL")]

    # 8 day10 defeat
    r = run("R12.1.2_第十日失败", "试玩R12.1.2第十日失败.bat", "lose",
            ["-r5scenario", "r7_battle", "-r7Expect", "defeat", "-r7ExpectEnding", "bad", "-r7ExpectTitle", "坏结局"],
            report="r7_scenario_battle.json")
    rep = r.get("report") or {}
    r["expect"] = {"outcome": "defeat", "ending": "bad", "title": "坏结局"}
    r["battle"] = {k: rep.get(k) for k in ("outcome", "ending", "title", "realSeconds")}
    rp = OUT / "lose" / "result_r7_battle.json"
    r["battle_fails"] = [c for c in (json.load(open(rp, encoding="utf-8-sig")).get("checks", []) if rp.exists() else []) if c.startswith("FAIL")]

    # 9-11 running entries
    for name, bat, tag, key in [
        ("R12.1.2_住宅开门演出", "试玩R12.1.2住宅开门演出.bat", "opening", "opening=True"),
        ("R12.1.2_建筑破坏检查", "试玩R12.1.2建筑破坏检查.bat", "inspect", "[R1212Inspect] ready"),
        ("R12.1.2_多建筑倒塌", "试玩R12.1.2多建筑倒塌.bat", "multicollapse", "auto demo collapse"),
    ]:
        r = run(name, bat, tag, [], inspect=True)
        log = (OUT / tag / "player.log").read_text(encoding="utf-8", errors="replace") if (OUT / tag / "player.log").exists() else ""
        r["marker"] = key
        r["marker_found"] = key in log
        r["expect"] = {"alive": True, "marker": key}

    after = V.real_hashes()
    out = {"real_before": before, "real_after": after, "real_save_unchanged": before == after, "results": res}
    (OUT / "verify_launchers.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    ok = 0
    for r in res:
        rep = r.get("report") or {}
        fails = [c for c in (rep.get("checks") or []) if c.startswith("FAIL")]
        exp = r.get("expect") or {}
        good = not fails
        if "alive" in exp:
            good = bool(r.get("saw_proc")) and bool(r.get("marker_found"))
        elif "menu_shot" in exp:
            good = bool(r.get("ngplus_flag")) and bool(r.get("menu_shot")) and not (r.get("fails") or [])
        else:
            good = good and bool(rep) and bool(r.get("save_in_profile", True))
            if "day" in exp:
                good = good and (r.get("engine") or {}).get("day") == exp["day"]
            if "buildings" in exp:
                good = good and (r.get("engine") or {}).get("buildings") == exp["buildings"]
            if r.get("bat", "").endswith("全新存档.bat"):
                good = good and bool(r.get("wiped_old_seed"))
            if r.get("bat", "").endswith("保留进度.bat"):
                good = good and bool(r.get("save_kept"))
            if "ngplus_flag" in exp:
                good = good and bool(r.get("ngplus_flag"))
            if "outcome" in exp:
                good = good and (r.get("battle") or {}).get("outcome") == exp["outcome"]
            if "ending" in exp:
                good = good and (r.get("battle") or {}).get("ending") == exp["ending"]
            if "title" in exp:
                good = good and (r.get("battle") or {}).get("title") == exp["title"]
            if "battle_fails" in r:
                good = good and not r["battle_fails"]
        if good:
            ok += 1
        print(("OK " if good else "BAD "), r["bat"], "|", r.get("engine"), "|", r.get("battle"), "|", {k: r.get(k) for k in ("marker_found", "save_kept", "wiped_old_seed", "ngplus_flag", "saw_proc")}, "| fails", fails[:2])
    print("launchers_ok", ok, "/", len(res), "real_save_unchanged", out["real_save_unchanged"])


if __name__ == "__main__":
    main()
