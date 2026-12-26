# -*- coding: utf-8 -*-
"""R11.7.1: Day-10 art compatibility enumeration -> R1171_day10_art_requirements.csv."""
import csv, hashlib, json, os, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "_r1171/out"
ART = ROOT / "Assets/Resources/Day10R7"
STREAM = ROOT / "Assets/StreamingAssets/Day10R7"
ALIASES = {"fish_shop": "r56_fish_shop", "flower_shop": "r56_flower_shop",
           "stilt_house": "r59_shell_cottage", "row_house": "r59_color_terrace"}
WORLD_KEY_FIX = {"stilt_house": "base_ta_resident_02", "stone_house": "base_ta_resident_03",
                 "row_house": "base_ta_resident_04", "garden_cabin": "base_r54_green_house"}
R73_KEY_FIX = {"garden_cabin": "base_r54_green_house", "stilt_house": "base_ta_resident_02",
               "harbor_hut": "base_r54_blue_house", "villa": "base_r54_garden_house"}
CATS = ["缺任何正式绑定", "需重绘损伤", "需重绘废墟", "需重制遮罩", "需重做三维倒塌", "可沿用"]
NON_TARGET = "非攻击目标无需处理"


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None


def load_defs():
    s = (ROOT / "Assets/Scripts/R6SkinCatalog.cs").read_text(encoding="utf-8")
    return re.findall(r'new Def\("([^"]+)",\s*"([^"]+)"\)', s)


def r1171_status():
    dec = {}
    for r in csv.DictReader(open(ROOT / "Tools/r1171/out/R1171_asset_decisions.csv", encoding="utf-8-sig")):
        m = re.match(r"(.+)_v(\d+)_o(\d+)$", r["sprite"])
        if m:
            key = (m.group(1), "v" + m.group(2))
        else:
            key = (r["sprite"].rsplit("_o", 1)[0], "")
        dec[key] = r["decision"]
    return dec


def main():
    man = json.load(open(ART / "art01_manifest.json", encoding="utf-8"))
    world = json.load(open(ART / "art01_world_manifest.json", encoding="utf-8"))
    collapse = json.load(open(ART / "collapse_manifest.json", encoding="utf-8"))
    r73 = json.load(open(STREAM / "R73/houses.json", encoding="utf-8"))
    wm = json.load(open(ROOT / "Assets/Resources/EconomyR3/watercolor_building_map.json", encoding="utf-8"))
    wm_by = {e["id"]: e for e in wm["entries"]}
    defs = load_defs()
    base_of = {d[0]: d[1] for d in defs}
    sm = man["stateMap"]; blds = man["buildings"]; seqs = collapse.get("sequences", {})
    houses = world.get("houses", {}); r73h = r73.get("houses", {})
    dec = r1171_status()
    audit = list(csv.DictReader(open(ROOT / "Tools/r1162b/out/R1162B_建筑方向审计.csv", encoding="utf-8-sig")))

    def resolve(lookup):
        if lookup in sm:
            v = sm[lookup]
            return (v if isinstance(v, list) else [v]), "stateMap"
        if lookup in ALIASES:
            tgt = ALIASES[lookup]
            v = sm.get(tgt)
            if v is None:
                return [], "StateMapAlias(%s->%s missing)" % (lookup, tgt)
            return (v if isinstance(v, list) else [v]), "StateMapAlias(%s->%s)" % (lookup, tgt)
        skins = [sid for sid, b in defs if b == lookup]
        rids = []
        for sid in skins:
            v = sm.get(sid) or sm.get(ALIASES.get(sid, ""))
            if v is None:
                continue
            for x in (v if isinstance(v, list) else [v]):
                if x not in rids:
                    rids.append(x)
        if rids:
            return rids, "StableSkinForBase(%s)" % ",".join(skins)
        return [], "none->fallback_dot"

    def world_key(lookup, kind, rid0):
        if kind == "skin":
            return rid0 if rid0 in houses else ""
        if lookup in WORLD_KEY_FIX:
            return WORLD_KEY_FIX[lookup]
        e = wm_by.get(lookup)
        if e and e.get("prefab"):
            pn = e["prefab"].split("/")[-1]
            if "_" in pn:
                pn = pn[:pn.rfind("_")]
            k = "base_" + pn
            return k if k in houses else ""
        return ""

    def r73_key(lookup, kind, rid0):
        if kind == "skin":
            return rid0 if rid0 in r73h else ""
        k = R73_KEY_FIX.get(lookup, "")
        return k if k in r73h else ""

    rows = []
    for a in audit:
        rid = a["resource_id"]; lookup = rid[:-5] if rid.endswith("_True") else rid
        kind = a["kind"]; cat = a["category"]
        attack = cat in ("residence", "commerce") or lookup == "heart_of_sea"
        variant = a["variant"]
        st = dec.get((lookup, variant))
        if st is None and variant:
            st = dec.get((lookup, ""))
        status = st if st else ("未返修（保留旧图）" if lookup not in dec else "未返修（该变体不在包内）")
        installed = status.startswith("installed")
        rids, how = resolve(lookup) if attack else ([], "n/a")
        sprite_path = a["sprite_path"]
        cur_sha = sha(ROOT / sprite_path)
        b_total = b_ok = bound_src_match = 0
        sprites_found = sprites_expected = 0
        missing_files = []
        dmg_states = {"damaged": 0, "critical": 0, "ruin": 0, "ruin_smolder": 0, "cracked": 0, "wreckage": 0}
        src_notes = []
        collapse3d = ""
        collapse3d_stale = False
        for r in rids:
            b = blds.get(r)
            if not b:
                continue
            b_total += 1
            src = b.get("source", "")
            exp_sha = b.get("sourceSha256", "")
            cur = sha(ROOT / src) if src and not src.startswith("source/") else None
            match = bool(exp_sha and cur == exp_sha)
            if match:
                bound_src_match += 1
            b_ok += 1
            for d, stt in b.get("states", {}).items():
                for s, info in stt.items():
                    if s in dmg_states:
                        dmg_states[s] += 1
                    rel = info if isinstance(info, str) else info.get("file")
                    if rel is None:
                        continue
                    sprites_expected += 1
                    if (STREAM / "Art01" / rel).exists():
                        sprites_found += 1
                    else:
                        missing_files.append(rel)
            if r in seqs:
                dirs = sorted(seqs[r].keys())
                collapse3d = "%s: Art03 %s" % (r, ",".join(dirs))
                collapse3d_stale = collapse3d_stale or (not match)
            if exp_sha and not match and src and not src.startswith("source/"):
                src_notes.append("%s srcSha 不匹配(%s)" % (r, src))
        if lookup == "courtyard_house" or lookup == "r53_courtyard_house":
            res = collapse.get("residenceSequences", {}).get("courtyard_house")
            if res:
                b = blds.get(res["rid"], {})
                src = b.get("source", ""); exp = b.get("sourceSha256", "")
                cur = sha(ROOT / src) if src and not src.startswith("source/") else None
                m = bool(exp and cur == exp)
                collapse3d = (collapse3d + "; " if collapse3d else "") + "courtyard_house: Art03 %s" % ",".join(res["dirs"])
                collapse3d_stale = collapse3d_stale or not m
                if not m and src and not src.startswith("source/"):
                    src_notes.append("%s srcSha 不匹配(%s)" % (res["rid"], src))
        if lookup == "heart_of_sea":
            b = blds.get("heart_of_sea", {})
            src = b.get("source", ""); exp = b.get("sourceSha256", "")
            src_notes.append("heart 源图仅存实验室(%s)，工程内无法复核 sourceSha；本轮未改动" % src)
        src_match_str = "%d/%d" % (bound_src_match, b_total) if b_total else "n/a"
        wk = world_key(lookup, kind, rids[0] if rids else "") if attack else ""
        has_world = bool(wk and wk in houses)
        ov_states = []
        if has_world:
            for stn, mp in houses[wk].get("states", {}).items():
                for d, rel in mp.items():
                    ov_states.append("Assets/StreamingAssets/Day10R7/Art01/" + rel)
        if not has_world:
            w_status = ""
        elif installed:
            w_status = "stale_R11_7_1_new_art（本轮替换底图，遮罩仍按旧图画）"
        elif (kind == "skin" and rids and any(not s.startswith("source/") for s in [blds.get(r, {}).get("source", "") for r in rids])
              and bound_src_match < b_total) or wk in ("base_ta_resident_03", "base_ta_resident_04"):
            w_status = "stale_R11_6_new_art（遮罩按 R11.6 之前旧原画生成）"
        else:
            w_status = "old_art_likely_ok（底图自 R7.1 未变，未逐像素复核）"
        rk = r73_key(lookup, kind, rids[0] if rids else "") if attack else ""
        has_r73 = bool(rk)
        if not has_r73:
            r73_status = ""
        elif installed:
            r73_status = "stale_R11_7_1_new_art（R73 注视遮罩按本轮替换前的图生成）"
        else:
            r73_status = "ok（R11.6 底图自 R73 生成后未变）"
        reqs = []
        notes = []
        if not attack:
            primary = NON_TARGET
        else:
            dmg_stale = (b_total > 0 and bound_src_match < b_total) or sprites_found < sprites_expected or any(
                (not blds.get(r, {}).get("sourceSha256")) for r in rids if r != "heart_of_sea")
            if lookup in ("stilt_house", "row_house"):
                dmg_stale = True
            if not rids or b_total == 0:
                reqs.append("缺任何正式绑定")
                notes.append("ResolveRid=null -> 战斗使用 fallback 圆点废墟，damaged/critical/ruin 全部缺失")
            if sprites_found < sprites_expected:
                reqs.append("缺任何正式绑定")
                notes.append("缺失贴图文件 %d 个" % len(missing_files))
            if lookup == "heart_of_sea":
                reqs.append("可沿用")
                notes.append("海洋之心未在本轮更换；Art01 cracked/critical/wreckage 齐备")
            else:
                if dmg_stale:
                    reqs.append("需重绘损伤")
                if dmg_stale:
                    reqs.append("需重绘废墟")
                if w_status.startswith("stale") or r73_status.startswith("stale"):
                    reqs.append("需重制遮罩")
                if collapse3d and (collapse3d_stale or installed):
                    reqs.append("需重做三维倒塌")
                if not reqs:
                    reqs.append("可沿用")
            primary = next(c for c in CATS if c in reqs)
            if installed:
                notes.append("R11.7.1 已接入新图：Art01 损伤/废墟/碎片与遮罩均基于旧图，需按新图重制")
            if lookup in ALIASES:
                notes.append("战斗别名 %s→%s" % (lookup, ALIASES[lookup]))
            if lookup in ("stilt_house", "row_house"):
                notes.append("别名借用 %s 的受损/废墟图，与底图行型不符" % ALIASES[lookup])
            if kind == "base" and how.startswith("StableSkinForBase"):
                notes.append("城镇底图=%s；战斗按 uid 绑定皮肤 %s（非底图）" % (lookup, ",".join(rids)))
            if kind == "base" and how.startswith("StateMapAlias"):
                notes.append("城镇底图=%s；战斗沿用别名 %s" % (lookup, ALIASES.get(lookup, "")))
            if kind == "skin" and lookup in ("r60_wine_bar", "r60_ice_cream", "r60_lemonade_cart") and installed:
                notes.append("Art01 2D 碎片倒塌序列（collapse.pieces）同样由旧图生成，需随损伤重建")
        if src_notes:
            notes.extend(src_notes[:3])
        rows.append(dict(
            resource_id=rid, base_id=a["base_id"], mode=a["mode"], is_true=a["is_true"], kind=kind,
            category=cat, name=a["name"], logical="%sx%s" % (a["logical_w"], a["logical_h"]),
            orientation=a["orientation"], variant=variant,
            attack_target=("yes" if attack else "no"),
            r1171_status=status, sprite_path=sprite_path, sprite_sha_after=(cur_sha[:16] if cur_sha else ""),
            alias_used=(ALIASES.get(lookup, "") if (lookup in ALIASES or any(lookup == v for v in ALIASES.values())) else ""),
            resolve_path=how, resolved_art01_rids=",".join(rids) if rids else "",
            art01_bound="%d/%d" % (b_ok, b_total) if b_total else "0/0",
            art01_sprites="%d/%d" % (sprites_found, sprites_expected) if attack and b_total else "",
            source_sha_match=src_match_str,
            damage_sprites="damaged=%d critical=%d cracked=%d" % (dmg_states["damaged"], dmg_states["critical"], dmg_states["cracked"]) if attack else "",
            ruin_sprites="ruin=%d ruin_smolder=%d wreckage=%d" % (dmg_states["ruin"], dmg_states["ruin_smolder"], dmg_states["wreckage"]) if attack else "",
            collapse2d_pieces=("yes" if any(blds.get(r, {}).get("collapse", {}).get("pieces") for r in rids) else "no") if attack else "",
            collapse3d_art03=collapse3d,
            world_overlay_key=wk, world_overlay_present=("yes" if has_world else "no"),
            world_overlay_states=";".join(ov_states),
            world_overlay_status=w_status,
            r73_overlay_key=rk, r73_overlay_status=r73_status,
            requirements=";".join(reqs), primary_category=primary,
            notes="；".join(notes),
            evidence="art01_manifest+art01_world_manifest+collapse_manifest+R73/houses.json+R6SkinCatalog+R1171 decisions",
        ))
    OUT.mkdir(parents=True, exist_ok=True)
    p = OUT / "R1171_day10_art_requirements.csv"
    with open(p, "w", newline="", encoding="utf-8-sig") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
        w.writeheader(); w.writerows(rows)
    from collections import Counter
    atk = [r for r in rows if r["attack_target"] == "yes"]
    print("rows", len(rows), "attack", len(atk), "non-target", len(rows) - len(atk))
    print("primary normal attack:", dict(Counter(r["primary_category"] for r in atk if r["mode"] == "normal")))
    print("primary NG+ attack:", dict(Counter(r["primary_category"] for r in atk if r["mode"] == "NG+")))
    print("all reqs (normal attack):", dict(Counter(x for r in atk if r["mode"] == "normal" for x in r["requirements"].split(";"))))
    print("installed rows:", [(r["resource_id"], r["variant"], r["orientation"], r["primary_category"], r["requirements"]) for r in atk if r["r1171_status"].startswith("installed")])
    print("unbound:", [(r["resource_id"], r["variant"], r["orientation"], r["resolve_path"]) for r in atk if "缺任何正式绑定" in r["requirements"]])


if __name__ == "__main__":
    main()
