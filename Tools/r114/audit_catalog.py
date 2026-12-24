# -*- coding: utf-8 -*-
"""R11.4 只读审计：解析正式目录、Prefab、Sprite 与逻辑占地的几何关系。"""
import json
import math
import os
import re
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets"
OUT = ROOT / "_r114" / "audit"
OUT.mkdir(parents=True, exist_ok=True)

CELL = 0.2
HALF_CELL_PX = 0.2 * math.sqrt(2.0) / 2.0 / (0.2 / 100.0)  # 70.710678
ANCHOR = (600.0, 1150.0)


def build_guid_map():
    g = {}
    for root, _, files in os.walk(ASSETS):
        for f in files:
            if not f.endswith(".meta"):
                continue
            p = os.path.join(root, f)
            t = open(p, encoding="utf-8", errors="replace").read()
            m = re.search(r"^guid: ([0-9a-f]+)", t, re.M)
            if m:
                g[m.group(1)] = os.path.normpath(p[:-5]).replace(os.sep, "/")
    return g


def field(t, key, default=None):
    m = re.search(r"^\s*" + re.escape(key) + r": (.*)$", t, re.M)
    return m.group(1).strip() if m else default


def unquote(s):
    if s is None:
        return None
    if s.startswith('"') and s.endswith('"'):
        try:
            return json.loads(s)
        except Exception:
            return s[1:-1]
    return s


def parse_data(path):
    t = open(path, encoding="utf-8", errors="replace").read()
    pref = re.search(r"prefab: \{fileID: \d+, guid: ([0-9a-f]+)", t)
    return {
        "path": str(Path(path).relative_to(ROOT)).replace(os.sep, "/"),
        "name": field(t, "m_Name"),
        "buildingName": unquote(field(t, "buildingName")),
        "prefabGuid": pref.group(1) if pref else None,
        "width": int(field(t, "width", 0)),
        "height": int(field(t, "height", 0)),
        "buildingType": int(field(t, "buildingType", 0)),
        "cost": int(field(t, "cost", 0)),
        "unlockDay": int(field(t, "unlockDay", 1)),
        "isTrueVersion": int(field(t, "isTrueVersion", 0)),
        "isSpecialReplacement": int(field(t, "isSpecialReplacement", 0)),
        "newGamePlusOnly": int(field(t, "newGamePlusOnly", 0)),
        "doesNotBecomeTower": int(field(t, "doesNotBecomeTower", 0)),
        "towerRole": int(field(t, "towerRole", 0)),
    }


def parse_prefab(path, guids):
    t = open(path, encoding="utf-8", errors="replace").read()
    blocks = re.split(r"(?=^--- !u!)", t, flags=re.M)
    go_names = {}
    comps = {}
    for b in blocks:
        m = re.match(r"--- !u!(\d+) &(\d+)", b)
        if not m:
            continue
        cid, fid = int(m.group(1)), m.group(2)
        if cid == 1:
            go_names[fid] = field(b, "m_Name")
        comps[fid] = (cid, b)
    root_go = None
    # first GameObject matching file name or first transform with no father
    root_tr = None
    for fid, (cid, b) in comps.items():
        if cid == 4 and re.search(r"m_Father: \{fileID: 0\}", b):
            root_tr = fid
            m = re.search(r"m_GameObject: \{fileID: (\d+)\}", b)
            if m:
                root_go = m.group(1)
            break
    out = {"path": str(Path(path).relative_to(ROOT)).replace(os.sep, "/"), "rootScale": None,
           "sprite": None, "sprites": [], "collider": None, "components": [], "children": []}
    if root_tr is None:
        return out
    rc = comps[root_tr][1]
    sm = re.search(r"m_LocalScale: \{x: ([-\d.e]+), y: ([-\d.e]+)", rc)
    if sm:
        out["rootScale"] = [float(sm.group(1)), float(sm.group(2))]
    rp = re.search(r"m_LocalPosition: \{x: ([-\d.e]+), y: ([-\d.e]+)", rc)
    out["rootPos"] = [float(rp.group(1)), float(rp.group(2))] if rp else None
    # collect all transforms (relative to root: children mostly local identity/offset)
    tr_by_go = {}
    for fid, (cid, b) in comps.items():
        if cid == 4:
            gm = re.search(r"m_GameObject: \{fileID: (\d+)\}", b)
            if gm:
                pos = re.search(r"m_LocalPosition: \{x: ([-\d.e]+), y: ([-\d.e]+)", b)
                sc = re.search(r"m_LocalScale: \{x: ([-\d.e]+), y: ([-\d.e]+)", b)
                fa = re.search(r"m_Father: \{fileID: (\d+)\}", b)
                tr_by_go[gm.group(1)] = {"tr": fid, "pos": [float(pos.group(1)), float(pos.group(2))] if pos else [0, 0],
                                         "scale": [float(sc.group(1)), float(sc.group(2))] if sc else [1, 1],
                                         "father": fa.group(1) if fa else "0"}
    # all renderers and components attached to root GO and descendants
    for fid, (cid, b) in comps.items():
        if cid in (212, 114, 65, 64, 58):
            gm = re.search(r"m_GameObject: \{fileID: (\d+)\}", b)
            if not gm:
                continue
            go = gm.group(1)
            nm = go_names.get(go, "?")
            if cid == 212:
                spg = re.search(r"m_Sprite: \{fileID: \d+, guid: ([0-9a-f]+)", b)
                sz = re.search(r"m_Size: \{x: ([-\d.e]+), y: ([-\d.e]+)", b)
                s = {"go": nm, "guid": spg.group(1) if spg else None,
                     "path": guids.get(spg.group(1)) if spg else None,
                     "size": [float(sz.group(1)), float(sz.group(2))] if sz else None,
                     "sortingOrder": int(field(b, "m_SortingOrder", 0)),
                     "localPos": tr_by_go.get(go, {}).get("pos", [0, 0]),
                     "localScale": tr_by_go.get(go, {}).get("scale", [1, 1])}
                out["sprites"].append(s)
                if go == root_go:
                    out["sprite"] = s
            elif cid == 65:
                sz = re.search(r"m_Size: \{x: ([-\d.e]+), y: ([-\d.e]+), z: ([-\d.e]+)\}", b)
                ce = re.search(r"m_Center: \{x: ([-\d.e]+), y: ([-\d.e]+)", b)
                out["collider"] = {"size": [float(sz.group(1)), float(sz.group(2))] if sz else None,
                                   "center": [float(ce.group(1)), float(ce.group(2))] if ce else None}
            elif cid == 114:
                script = re.search(r"m_Script: \{fileID: \d+, guid: ([0-9a-f]+)", b)
                d = {"go": nm, "scriptGuid": script.group(1) if script else None}
                for k in ["kind", "groupCn", "swapFootprint", "autotile", "lamp", "layeredAnim",
                          "spritePrefix", "sourceEntranceRight", "variantCount", "r60Mode", "r60Stall",
                          "r59Mode", "r59SwapFootprint", "r61Mode", "r61Autotile",
                          "colliderCenter0", "colliderSize0", "colliderCenter1", "colliderSize1",
                          "bubbleY0", "bubbleY1"]:
                    mm = re.search(r"^\s*" + k + r": (.*)$", b, re.M)
                    if mm:
                        d[k] = mm.group(1).strip()
                out["components"].append(d)
    out["children"] = [n for n in [x["go"] for x in out["sprites"]] if n != go_names.get(root_go)]
    return out


def sprite_meta(path):
    meta = open(path + ".meta", encoding="utf-8", errors="replace").read()
    return {
        "ppu": float(field(meta, "spritePixelsToUnits", 100)),
        "pivot": field(meta, "spritePivot"),
        "alignment": field(meta, "spriteAlignment"),
    }


def alpha_stats(png):
    import numpy as np
    im = Image.open(png).convert("RGBA")
    w, h = im.size
    a = np.asarray(im)[:, :, 3]
    ys, xs = np.where(a >= 32)
    l, r, t, b = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
    band = a[max(0, b - 18):b + 1, :] >= 32
    by, bx = np.where(band)
    if len(bx):
        wsum = a[max(0, b - 18):b + 1, :][band].astype(float)
        cx = float((bx * wsum).sum() / wsum.sum())
        cy = float(((by + max(0, b - 18)) * wsum).sum() / wsum.sum())
        contact = [round(cx, 1), round(cy, 1)]
    else:
        contact = None
    cols = np.where((a >= 32).any(axis=0))[0]
    return {"size": [w, h], "bbox": [l, t, r, b],
            "bbox_wh": [r - l + 1, b - t + 1],
            "contact_centroid": contact,
            "bottommost": [int(cols.min()), int(cols.max())]}


def poly_points(w, h):
    # footprint corners relative to anchor (top-origin pixels; +y down)
    return [
        (ANCHOR[0], ANCHOR[1]),
        (ANCHOR[0] + w * HALF_CELL_PX, ANCHOR[1] - w * HALF_CELL_PX * 0.5),
        (ANCHOR[0] + (w - h) * HALF_CELL_PX, ANCHOR[1] - (w + h) * HALF_CELL_PX * 0.5),
        (ANCHOR[0] - h * HALF_CELL_PX, ANCHOR[1] - h * HALF_CELL_PX * 0.5),
    ]


def point_in_poly(x, y, poly):
    inside = False
    n = len(poly)
    j = n - 1
    for i in range(n):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if ((yi > y) != (yj > y)) and (x < (xj - xi) * (y - yi) / (yj - yi + 1e-12) + xi):
            inside = not inside
        j = i
    return inside


def polygon_stats(png, logical_w, logical_h, alpha_bbox):
    import numpy as np
    from PIL import ImageDraw
    im = Image.open(png).convert("RGBA")
    arr = np.asarray(im)
    h, w = arr.shape[:2]
    a = arr[:, :, 3]
    poly = poly_points(logical_w, logical_h)
    pm = Image.new("L", (w, h), 0)
    ImageDraw.Draw(pm).polygon([(float(x), float(y)) for x, y in poly], fill=255)
    mask = np.asarray(pm) > 0
    opaque = a >= 32
    inside_px = int(mask.sum())
    opaque_in = int((opaque & mask).sum())
    ys = np.where(mask.any(axis=1))[0]
    gy = int(ys.min() + (ys.max() - ys.min()) * 0.60) if len(ys) else 0
    gmask = mask.copy()
    gmask[:gy, :] = False
    g_inside = int(gmask.sum())
    g_opaque = int((opaque & gmask).sum())
    total_opaque = int((a >= 64).sum())
    opaque_out = int(((a >= 64) & ~mask).sum())
    return {
        "footprintPx": {"w": round((logical_w + logical_h) * HALF_CELL_PX, 1),
                        "h": round((logical_w + logical_h) * HALF_CELL_PX * 0.5, 1)},
        "poly": [[round(a, 1), round(b, 1)] for a, b in poly],
        "polyCoverage": round(opaque_in / max(1, inside_px), 3),
        "groundCoverage": round(g_opaque / max(1, g_inside), 3),
        "opaqueOutsidePoly": opaque_out,
        "opaqueOutsideRatio": round(opaque_out / max(1, total_opaque), 3),
    }


def main():
    guids = build_guid_map()
    data_by_guid = {}
    all_data = {}
    for p in ASSETS.glob("**/*.asset"):
        txt = open(p, encoding="utf-8", errors="replace").read()
        if "buildingName:" not in txt:
            continue
        d = parse_data(p)
        d["guid"] = re.search(r"^guid: ([0-9a-f]+)", open(str(p) + ".meta", encoding="utf-8", errors="replace").read(), re.M).group(1)
        data_by_guid[d["guid"]] = d
        all_data[d["name"]] = d

    # R3 database GUID list
    db_t = open(ASSETS / "Resources/EconomyR3/BuildingDatabaseR3.asset", encoding="utf-8").read()
    db_guids = re.findall(r"- \{fileID: 11400000, guid: ([0-9a-f]+), type: 2\}", db_t)
    r3 = [data_by_guid[g] for g in db_guids if g in data_by_guid]
    cfg = json.load(open(ASSETS / "Resources/EconomyR3/r2_rec_config.json", encoding="utf-8"))
    defs = {b["id"]: b for b in cfg["buildings"]}
    wmap = {e["id"]: e for e in json.load(open(ASSETS / "Resources/EconomyR3/watercolor_building_map.json", encoding="utf-8"))["entries"]}
    r61 = {e["id"]: e for e in json.load(open(ASSETS / "Resources/R61/r61_decoration_economy.json", encoding="utf-8"))["entries"]}

    # R6SkinCatalog Defs from C# (simple regex)
    skin_src = open(ASSETS / "Scripts/R6SkinCatalog.cs", encoding="utf-8").read()
    skins = re.findall(r'new Def\("([^"]+)", "([^"]+)"\)', skin_src)

    catalog = []
    for d in r3:
        name = d["name"]
        cfgd = defs.get(name, {})
        e = wmap.get(name)
        prefab_path = None
        visual_prefab = None
        raw_data = None
        source = "R3"
        if e and e.get("prefab"):
            rp = ASSETS / "Resources" / (e["prefab"] + ".prefab")
            if rp.exists():
                prefab_path = rp
                visual_prefab = e["prefab"]
                source = e["source"]
        if prefab_path is None and d.get("prefabGuid") in guids:
            pp = ROOT / guids[d["prefabGuid"]]
            if pp.exists():
                prefab_path = pp
        # runtime footprint: R3 config def w/h
        w = int(cfgd.get("w", d["width"]))
        h = int(cfgd.get("h", d["height"]))
        catalog.append({"id": name, "kind": "base", "source": source, "category": cfgd.get("cat", "?"),
                        "name": d["buildingName"], "defW": w, "defH": h, "dataW": d["width"], "dataH": d["height"],
                        "rawData": d, "rawPrefab": visual_prefab, "prefabPath": str(prefab_path.relative_to(ROOT)).replace(os.sep, "/") if prefab_path else None,
                        "trueEligible": bool(cfgd.get("true_eligible")), "isSkin": False})

    for sid, base in skins:
        src = all_data.get(sid)
        base_entry = next((x for x in catalog if x["id"] == base and x["kind"] == "base"), None)
        if not src or not base_entry:
            print("WARN skin missing", sid, base)
            continue
        rdir = "R59" if sid.startswith("r59_") else "R60"
        prefab_path = ROOT / guids.get(src["prefabGuid"], "")
        catalog.append({"id": sid, "kind": "skin", "source": rdir, "category": base_entry["category"],
                        "name": src["buildingName"], "baseId": base,
                        "defW": base_entry["defW"], "defH": base_entry["defH"],
                        "dataW": src["width"], "dataH": src["height"],
                        "rawData": src, "rawPrefab": f"{rdir}/Prefabs/{sid}",
                        "prefabPath": str(prefab_path.relative_to(ROOT)).replace(os.sep, "/") if prefab_path.exists() else None,
                        "trueEligible": base_entry["trueEligible"], "isSkin": True})

    for sid, e in r61.items():
        src = all_data.get(sid)
        if not src:
            print("WARN r61 missing", sid)
            continue
        prefab_path = ROOT / guids.get(src["prefabGuid"], "")
        catalog.append({"id": sid, "kind": "r61", "source": "R61", "category": "scenery", "name": src["buildingName"],
                        "defW": int(e["w"]), "defH": int(e["h"]), "dataW": src["width"], "dataH": src["height"],
                        "rawData": src, "rawPrefab": f"R61/Prefabs/{sid}",
                        "prefabPath": str(prefab_path.relative_to(ROOT)).replace(os.sep, "/") if prefab_path.exists() else None,
                        "trueEligible": False, "isSkin": False,
                        "swap": bool(e.get("swap_footprint")), "autotile": bool(e.get("autotile"))})

    # NG+ true variants mirror base and skins (same prefab, same footprint)
    for x in list(catalog):
        if x["trueEligible"]:
            y = dict(x)
            y["id"] = x["id"] + "_True"
            y["kind"] = "true"
            y["name"] = (x["name"] or "") + "·真"
            y["baseId"] = x["id"]
            catalog.append(y)

    # inspect prefabs/sprites
    for x in catalog:
        pp = x.get("prefabPath")
        if not pp or not (ROOT / pp).exists():
            x["error"] = "prefab missing"
            continue
        pf = parse_prefab(ROOT / pp, guids)
        x["prefab"] = pf
        sp = pf.get("sprite")
        if not sp or not sp.get("path") or not (ROOT / sp["path"]).exists():
            x["error"] = "sprite missing"
            continue
        sp_path = ROOT / sp["path"]
        x["sprite"] = sp["path"]
        x["spriteMeta"] = sprite_meta(str(sp_path))
        st = alpha_stats(str(sp_path))
        x["alpha"] = st
        scale = pf.get("rootScale") or [1, 1]
        x["worldBBox"] = [round(st["bbox_wh"][0] * abs(scale[0]) * 0.002, 3),
                          round(st["bbox_wh"][1] * abs(scale[1]) * 0.002, 3)]
        x["geom"] = polygon_stats(str(sp_path), x["defW"], x["defH"], st["bbox"])
        # raw cells from data if present
        x["dataCells"] = f'{x["dataW"]}x{x["dataH"]}'
        x["defCells"] = f'{x["defW"]}x{x["defH"]}'
        x["rawVsRuntime"] = (x["dataW"] != x["defW"] or x["dataH"] != x["defH"])

    # save trimmed summary
    slim = []
    for x in catalog:
        s = {k: x.get(k) for k in ["id", "kind", "source", "category", "name", "baseId", "defW", "defH", "dataW", "dataH",
                                    "defCells", "dataCells", "rawVsRuntime", "rawPrefab", "prefabPath", "sprite", "error",
                                    "trueEligible", "swap", "autotile"]}
        s["rootScale"] = (x.get("prefab") or {}).get("rootScale")
        s["sprites"] = [{"go": q["go"], "path": q["path"], "size": q["size"], "localPos": q["localPos"], "localScale": q["localScale"]}
                        for q in (x.get("prefab") or {}).get("sprites", [])]
        s["collider"] = (x.get("prefab") or {}).get("collider")
        s["components"] = (x.get("prefab") or {}).get("components")
        s["alpha"] = x.get("alpha")
        s["worldBBox"] = x.get("worldBBox")
        s["geom"] = x.get("geom")
        slim.append(s)
    (OUT / "catalog.json").write_text(json.dumps(slim, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"catalog={len(catalog)} base={sum(1 for x in catalog if x['kind']=='base')} skin={sum(1 for x in catalog if x['kind']=='skin')} r61={sum(1 for x in catalog if x['kind']=='r61')} true={sum(1 for x in catalog if x['kind']=='true')}")
    print("errors:", [(x['id'], x.get('error')) for x in catalog if x.get('error')])
    print("\n=== raw data cells differ from runtime footprint ===")
    for x in catalog:
        if x["kind"] != "true" and x.get("rawVsRuntime"):
            g = x.get("geom") or {}
            print(f'{x["kind"]:5s} {x["id"]:28s} runtime={x["defCells"]:4s} raw={x["dataCells"]:4s} ' +
                  (f'bbox={x.get("worldBBox")} fpW={g.get("footprintPx",{}).get("w")} cov={g.get("polyCoverage")}' if g else str(x.get("error"))))
    print("\n=== all ===")
    for x in catalog:
        if x["kind"] == "true":
            continue
        g = x.get("geom") or {}
        a = x.get("alpha") or {}
        print(f'{x["kind"]:5s} {x["id"]:28s} {x["defCells"]:4s} raw={x["dataCells"]:4s} spr={str(x.get("sprite","")).split("/")[-1]:38s} '
              f'bb={a.get("bbox_wh")} fpW={g.get("footprintPx",{}).get("w")} cov={g.get("polyCoverage")} gcov={g.get("groundCoverage")} out={g.get("opaqueOutsideRatio")}')


if __name__ == "__main__":
    main()
