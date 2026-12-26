# -*- coding: utf-8 -*-
"""R11.7.1: build launcher seed saves under Builds/Windows_Unity6/R11.7.1试玩存档/."""
import csv, json, re, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "Builds/Windows_Unity6"
STORE = BUILD / "R11.7.1试玩存档"
R117 = BUILD / "R11.7试玩存档"

SKINS = {}
for m in re.finditer(r'new Def\("([^"]+)",\s*"([^"]+)"\)', (ROOT / "Assets/Scripts/R6SkinCatalog.cs").read_text(encoding="utf-8")):
    SKINS[m.group(1)] = m.group(2)
CFG = {b["id"]: b for b in json.load(open(ROOT / "Assets/Resources/EconomyR3/r2_rec_config.json", encoding="utf-8"))["buildings"]}
EXTRA = {"clock_tower": (2, 2), "apartment": (6, 6), "fish_shop": (4, 4), "flower_shop": (4, 3), "pottery_shop": (4, 4),
         "stone_house": (4, 4), "row_house": (8, 4), "coastal_restaurant": (8, 6), "harbor_hut": (3, 3)}
# 追加到展示种子的 9 个新建筑（覆盖 6 个已接入 id 的两朝向）
ADDS = [("stilt_house", 0), ("stilt_house", 1), ("garden_cabin", 0), ("garden_cabin", 1), ("clinic", 1),
        ("r60_wine_bar", 1), ("r60_ice_cream", 0), ("r60_lemonade_cart", 0), ("r60_lemonade_cart", 1)]


def base_of(name):
    return SKINS.get(name, name)


def dims(name, rot):
    b = base_of(name)
    w, h = (CFG[b]["w"], CFG[b]["h"]) if b in CFG else EXTRA[b]
    return (h, w) if rot % 2 else (w, h)


def add_showcase(src, dst):
    sv = json.loads(src.read_text(encoding="utf-8-sig"))
    st = json.loads(sv["economyR3State"])
    eng = st["engine"]
    occ = set()
    for x in sv["placedBuildings"]:
        w, h = dims(x["buildingName"], x["rotation"])
        for dx in range(-1, w + 1):
            for dy in range(-1, h + 1):
                occ.add((x["gridX"] + dx, x["gridY"] + dy))
    for dx in range(-11, 12):
        for dy in range(-11, 12):
            if dx * dx + dy * dy <= 100:
                occ.add((31 + dx, 56 + dy))
    tpl_p = dict(sv["placedBuildings"][0])
    tpl_b = {}
    for b in eng["buildings"]:
        tpl_b.setdefault(b["bid"], b)
    added = []
    items = sorted(ADDS, key=lambda it: -dims(it[0], it[1])[0] * dims(it[0], it[1])[1])
    for name, rot in items:
        b = base_of(name)
        w, h = dims(name, rot)
        cands = [(x, y) for x in range(6, 50) for y in range(14, 50)] + [(x, y) for x in range(2, 98) for y in range(2, 126)]
        pick = None
        for x, y in cands:
            if x + w > 98 or y + h > 126:
                continue
            if all((x + dx, y + dy) not in occ for dx in range(w) for dy in range(h)):
                pick = (x, y)
                break
        assert pick, name
        x, y = pick
        for dx in range(-1, w + 1):
            for dy in range(-1, h + 1):
                occ.add((x + dx, y + dy))
        p = dict(tpl_p)
        p.update(buildingName=name, gridX=x, gridY=y, currentState=3, rotation=rot, timer=0.0, stockCounter=0, constructionStage=-1)
        sv["placedBuildings"].append(p)
        tpl = dict(tpl_b.get(b) or tpl_b["clinic"])
        uid = eng["next_uid"]; eng["next_uid"] = uid + 1
        tpl.update(uid=uid, bid=b, x=x, y=y, rot=rot, state=1, finish_at=960, paid=CFG[b]["cost"] if b in CFG else 0,
                   income_total=0, day_income=0, stocked_out=False, restock_at=-1, shortage_t=0, shortage_active=False,
                   down_until=-1, moved_at=-1, is_gift=False, crop=None, next_yield=None)
        eng["buildings"].append(tpl)
        added.append({"name": name, "bid": b, "x": x, "y": y, "rot": rot, "uid": uid})
    skins = st.setdefault("r6_skins", {})
    for a in added:
        if a["name"].startswith("r60_"):
            skins[str(a["uid"])] = a["name"]
    sv["economyR3State"] = json.dumps(st, ensure_ascii=False)
    for k in ("r60_lemonade_cart", "r60_wine_bar", "r60_ice_cream"):
        if k not in sv["unlockedBuildingNames"]:
            sv["unlockedBuildingNames"].append(k)
    dst.mkdir(parents=True, exist_ok=True)
    (dst / "savegame.json").write_text(json.dumps(sv, ensure_ascii=False), encoding="utf-8")
    return added


def main():
    if STORE.exists():
        shutil.rmtree(STORE)
    STORE.mkdir(parents=True)
    for n in ("seed_organic_day9", "seed_highdensity"):
        shutil.copytree(R117 / n, STORE / n)
    added = add_showcase(BUILD / "R11.6试玩存档/seed_showcase/savegame.json", STORE / "seed_showcase")
    shutil.copytree(ROOT / "_r1162b/saves/build8_a_save", STORE / "seed_day10ready", dirs_exist_ok=True)
    (STORE / "seed_showcase_added.json").write_text(json.dumps(added, ensure_ascii=False, indent=1), encoding="utf-8")
    for a in added:
        print(a)
    print("seeds:", [p.name for p in STORE.iterdir() if p.is_dir()])


if __name__ == "__main__":
    main()
