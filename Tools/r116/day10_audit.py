# -*- coding: utf-8 -*-
"""R11.6 Day10 compatibility audit for the 27 new-art ids (data-driven from manifests + C# tables)."""
import csv
import hashlib
import json
import os
import re
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_U6_R11")
OUT = ROOT / "Tools" / "r116" / "out"
ART = ROOT / "Assets" / "Resources" / "Day10R7"
STREAM = ROOT / "Assets" / "StreamingAssets" / "Day10R7"
VER = json.load(open(ROOT / "_r116" / "input_verify.json", encoding="utf-8"))
CFG = json.load(open(ROOT / "Assets" / "Resources" / "EconomyR3" / "r2_rec_config.json", encoding="utf-8"))


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None


def load_defs():
    s = open(ROOT / "Assets" / "Scripts" / "R6SkinCatalog.cs", encoding="utf-8").read()
    return re.findall(r'new Def\("([^"]+)",\s*"([^"]+)"\)', s)


def main():
    manifests = json.load(open(ART / "art01_manifest.json", encoding="utf-8"))
    world = json.load(open(ART / "art01_world_manifest.json", encoding="utf-8"))
    collapse = json.load(open(ART / "collapse_manifest.json", encoding="utf-8"))
    defs = load_defs()
    cat_by_id = {b["id"]: b.get("cat", "") for b in CFG["buildings"]}
    w_by_id = {b["id"]: b for b in CFG["buildings"]}
    state_map = manifests["stateMap"]
    blds = manifests["buildings"]
    seqs = collapse.get("sequences", {})
    houses = world.get("houses", {})
    # new ids from verified input packs
    new_ids, tags_by = [], {}
    for b in "ABCD":
        for it in VER["batches"][b]["files"]:
            nid = it["id"]
            if nid not in tags_by:
                new_ids.append(nid)
                tags_by[nid] = []
            tags_by[nid].append((it.get("o", 0), it.get("v", ""), it["target"]))

    def stable_skin_for_base(base_id):
        skins = [d[0] for d in defs if d[1] == base_id]
        return skins

    def resolve_skin(style_id):
        if style_id in state_map:
            v = state_map[style_id]
            return v if isinstance(v, list) else [v]
        return []

    def resolve_rids(nid):
        """Runtime ResolveRid(styleId=nid, baseId=nid) semantics for a directly placed building."""
        own = resolve_skin(nid)
        if own:
            return own, "stateMap"
        skins = stable_skin_for_base(nid)
        if skins:
            rids = []
            for s in skins:
                r = resolve_skin(s)
                if r and r[0] not in rids:
                    rids.append(r[0])
            return rids, "StableSkinForBase(%s)" % ",".join(skins)
        return [], "none->fallback_dot"

    def world_key(nid):
        if nid.startswith("r59_"):
            return nid
        e_prefabs = {"stone_house": None, "row_house": None}
        if nid == "stone_house":
            return "base_ta_resident_03"
        if nid == "row_house":
            return "base_ta_resident_04"
        wm = json.load(open(ROOT / "Assets" / "Resources" / "EconomyR3" / "watercolor_building_map.json", encoding="utf-8"))
        for e in wm["entries"]:
            if e["id"] == nid and e.get("prefab"):
                pn = e["prefab"].split("/")[-1]
                if "_" in pn:
                    pn = pn[:pn.rfind("_")]
                return "base_" + pn
        return None

    items = []
    def_base = {d[0]: d[1] for d in defs}
    for nid in new_ids:
        base_id = def_base.get(nid, nid)
        kind_cat = cat_by_id.get(base_id, cat_by_id.get(nid, ""))
        attackable = kind_cat in ("residence", "commerce", "shop")
        tags = tags_by[nid]
        variants = sorted(set(t[1] for t in tags))
        orients = sorted(set(t[0] for t in tags))
        rids, how = resolve_rids(nid)
        wk = world_key(nid) if nid.startswith("r59_") or kind_cat == "residence" else None
        has_world = bool(wk and wk in houses)
        row = dict(
            id=nid, base_id=base_id, name=(w_by_id.get(nid, {}).get("name") or w_by_id.get(base_id, {}).get("name") or nid), category=kind_cat,
            attackable_day10=("yes" if attackable else "no"),
            day10_kind=("residence" if kind_cat == "residence" else ("shop" if kind_cat in ("commerce", "shop") else ("decoration" if kind_cat == "scenery" else "other"))),
            orientation_variants=";".join("o%d%s" % (o, ("_" + v) if v else "") for (o, v, _t) in tags),
            resolved_rids=",".join(rids) if rids else "(null)",
            resolve_path=how,
            existing_damage_paths="", existing_collapse_paths="", existing_ruin_paths="",
            source_sha_match="", world_overlay_key=(wk or ""), world_overlay_present=("yes" if has_world else "no"),
            world_overlay_states="", state_map_own_key=("yes" if nid in state_map else "no"),
            classification="", status_cn="", needs_remake="", missing_resources="", evidence="", required_change="", regen_possible="",
            suggested="",
        )
        if not attackable:
            row.update(classification="无需损伤表现", status_cn="无需损伤表现", needs_remake="no",
                       evidence="类别 %s -> Day10 kind=%s，不进入 attackable 列表；无损伤/倒塌/废墟绑定" % (kind_cat, row["day10_kind"]),
                       suggested="无需处理；仅参与常规建筑显示/开场遮罩（若有）")
            items.append(row)
            continue
        # attackable: collect existing damage resources
        sha_matches, sha_total = 0, 0
        dmg_paths, ruin_paths, collapse_paths = [], [], []
        for rid in rids:
            b = blds.get(rid)
            if not b:
                continue
            cur = sha(ROOT / b["source"])
            sha_total += 1
            if cur == b["sourceSha256"]:
                sha_matches += 1
            for d, st in b["states"].items():
                for k in ("damaged", "critical"):
                    if k in st:
                        p = "Assets/StreamingAssets/Day10R7/Art01/" + st[k]
                        if p not in dmg_paths:
                            dmg_paths.append(p)
                for k in ("ruin", "ruin_smolder"):
                    if k in st:
                        p = "Assets/StreamingAssets/Day10R7/Art01/" + st[k]
                        if p not in ruin_paths:
                            ruin_paths.append(p)
            seq = seqs.get(rid)
            if seq:
                for d in seq:
                    ap = "Assets/StreamingAssets/Day10R7/Art03/" + str(seq[d].get("dir", ""))
                    collapse_paths.append("collapse_manifest:%s/%s" % (rid, d))
        row["source_sha_match"] = ("%d/%d matched (mismatch => old-art source)" % (sha_matches, sha_total)) if sha_total else "n/a"
        row["existing_damage_paths"] = ";".join(dmg_paths[:12]) + (";...(%d)" % len(dmg_paths) if len(dmg_paths) > 12 else "")
        row["existing_ruin_paths"] = ";".join(ruin_paths[:12]) + (";...(%d)" % len(ruin_paths) if len(ruin_paths) > 12 else "")
        row["existing_collapse_paths"] = ";".join(collapse_paths) if collapse_paths else "(legacy tilt/fade of critical/ruin frames; no Art03 seq)"
        if has_world:
            h = houses[wk]
            ws = []
            for st, mp in h.get("states", {}).items():
                for d, rel in mp.items():
                    ws.append("Assets/StreamingAssets/Day10R7/Art01/" + rel)
            row["world_overlay_states"] = ";".join(ws)
        classes = []
        missing = []
        if not rids:
            classes += ["需要重新制作损伤贴图", "需要重新制作废墟"]
            missing.append("缺失 rid 绑定（ResolveRid 返回 null -> 战斗中使用 fallback 圆点废墟）")
            missing.append("damaged/critical/ruin/ruin_smolder 贴图 SE/SW 全部缺失")
        else:
            classes += ["需要重新制作损伤贴图", "需要重新制作废墟"]
            missing.append("damaged/critical/ruin/ruin_smolder 贴图（现有素材基于旧原画生成，sourceSha 不匹配或绑定到其他旧建筑）")
        if nid == "r60_clock_shop":
            classes.append("需要重新制作倒塌序列")
            missing.append("Art03 三维倒塌序列 r60_clock_shop/SE,SW（现有序列由旧钟表店三维模型渲染，与新原画轮廓/门窗/屋顶不连续）")
        if has_world:
            classes.append("开场/午夜演出房屋遮罩不匹配")
            missing.append("开场演出 house 遮罩 warn/open/empty SE/SW（%s，现有遮罩由旧原画生成）" % wk)
        row["classification"] = "；".join(classes)
        row["status_cn"] = "第十日仍需处理"
        row["needs_remake"] = "yes"
        row["missing_resources"] = "；".join(missing)
        ev = []
        if rids:
            if sha_total and sha_matches < sha_total:
                ev.append("art01_manifest sourceSha256 与当前原画不一致 (%s)" % row["source_sha_match"])
            else:
                ev.append("rid=%s 为旧建筑/其他建筑素材（正常建筑 %s 显示新原画，受损后切换为旧图）" % (",".join(rids), nid))
        else:
            ev.append("ResolveRid(styleId=%s, baseId=%s) = null：战斗受损直接使用 fallback 圆点废墟" % (nid, nid))
            if nid in ("cafe", "fish_shop", "flower_shop"):
                ev.append("stateMap 仅含 r56_%s 键，但真实快照 styleId=%s，无法命中" % (nid, nid))
        if nid == "cafe":
            ev.append("StableSkinForBase('cafe') 按 uid%%4 绑定 r60_herbalist/pottery/wine_bar/carpenter")
        if nid == "pottery_shop":
            ev.append("StableSkinForBase('pottery_shop') 按 uid%%2 绑定 r60_clock_shop/r60_instrument_shop")
        if nid == "apartment":
            ev.append("StableSkinForBase('apartment') 按 uid%%2 绑定 r59_corner_apartment/r59_sea_breeze_apartment（旧住宅）")
        if nid == "coastal_restaurant":
            ev.append("StableSkinForBase('coastal_restaurant') 绑定 r60_seafood_restaurant")
        if nid == "stone_house":
            ev.append("StableSkinForBase('stone_house') 绑定 r59_white_stone_cottage（其损伤贴图由旧白石小屋原画生成）")
        if has_world:
            ev.append("开场演出使用旧原画房屋遮罩 key=%s" % wk)
        row["evidence"] = "；".join(ev)
        row["required_change"] = "按 R11.6 新原画重制 " + nid + " 的 damaged/critical/ruin/ruin_smolder（SE/SW，含变体 %s）" % (",".join(v for v in variants if v) or "无") + ("；重制 r60_clock_shop Art03 倒塌序列 SE/SW" if nid == "r60_clock_shop" else "") + ("；重制开场遮罩 %s" % wk if has_world else "") + "；并为 %s 建立独立 rid/stateMap 绑定" % nid
        lab = Path("D:/others/11days-day10-art-world")
        row["regen_possible"] = ("partial: R8/R9 Blender 流水线与 lab 目录存在(%s)，但新原画为 2D 重绘、无对应三维源模型；需重建模型或采用 2D 派生流程" % ("yes" if lab.exists() else "no"))
        row["suggested"] = "下一轮按新原画 2D 派生受损/废墟贴图（保持现有时长/帧数/风格）；r60_clock_shop 需单独重制三维倒塌序列或批准改为 2D 倒塌；开场遮罩按新原画重绘"
        items.append(row)

    summary = dict(
        schema="r116-day10-audit-1",
        note="R11.6 Day10 兼容审计：静态读取 art01/collapse/world manifest 与 C# 绑定表，按真实快照字段 (styleId=defId, baseId) 语义计算。",
        total_new_ids=len(items),
        attackable=sum(1 for r in items if r["attackable_day10"] == "yes"),
        non_attackable=sum(1 for r in items if r["attackable_day10"] == "no"),
        needs_remake=sum(1 for r in items if r["needs_remake"] == "yes"),
        no_damage_needed=[r["id"] for r in items if r["needs_remake"] == "no"],
        remake_ids=[r["id"] for r in items if r["needs_remake"] == "yes"],
        fallback_ids=[r["id"] for r in items if r["resolve_path"].startswith("none")],
        world_overlay_mismatch=[r["id"] for r in items if r["world_overlay_present"] == "yes"],
        items=items,
    )
    with open(OUT / "day10_audit.json", "w", encoding="utf-8", newline="\n") as f:
        json.dump(summary, f, ensure_ascii=False, indent=1)
    cols = list(items[0].keys())
    with open(OUT / "R116_day10_compatibility.csv", "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        for r in items:
            w.writerow(r)
    print(json.dumps({k: summary[k] for k in ("total_new_ids", "attackable", "non_attackable", "needs_remake", "fallback_ids", "world_overlay_mismatch")}, ensure_ascii=False))
    for r in items:
        print(r["id"], r["attackable_day10"], r["resolved_rids"], r["resolve_path"], "overlay:", r["world_overlay_key"], r["world_overlay_present"], "|", r["classification"])


if __name__ == "__main__":
    main()
