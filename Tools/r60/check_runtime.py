# -*- coding: utf-8 -*-
"""汇总 R60 运行时验证：分区掩码、严格拒绝、布局装载一致、存读档回环（忽略计时器）、点选/透明空隙、种子统计。"""
import hashlib
import json
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C
import layoutlib as L
from zoning import get_zoning

SH = C.SHOTS
REAL_SAVE = Path(r"C:/Users/26494/AppData/LocalLow/玉振翼工作室/第十一日")


def sha(p):
    p = Path(p)
    return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"


def parse_diag(p):
    d = {"placed": [], "r60": [], "kv": {}, "sections": defaultdict(list)}
    sec = ""
    for line in Path(p).read_text(encoding="utf-8").splitlines():
        if line.startswith("# placed"):
            sec = "placed"; continue
        if line.startswith("# r60"):
            sec = "r60"; continue
        if line.startswith("#"):
            sec = line[1:].strip(); continue
        if line.startswith("B ") and sec == "placed":
            parts = line.split()
            d["placed"].append((parts[1], int(parts[2]), int(parts[3]), int(parts[4].split("=")[1]) if "=" in parts[4] else int(parts[4])))
        elif line.startswith("R60 ") and sec == "r60":
            d["r60"].append(line)
        elif "=" in line:
            for tok in line.split():
                if "=" in tok:
                    k, v = tok.split("=", 1)
                    d["kv"][k] = v
    return d


def layout_rows(path):
    items = L.load_layout(path)["buildings"]
    rows = [(it["buildingName"], it["gridX"], it["gridY"], it.get("rotation", 0)) for it in items]
    return rows


def norm_r55(rows):
    # 既有 R55 树/灌木变体 rotation 装载后归一为 0（非 R60/R56 资产）
    out = []
    drift = []
    for n, x, y, r in rows:
        if n.startswith("r55_") and r != 0:
            drift.append((n, x, y, r))
            out.append((n, x, y, 0))
        else:
            out.append((n, x, y, r))
    return out, drift


def compare_placed(source_path, diag):
    src = layout_rows(source_path)
    pl = diag["placed"]
    src_n, drift_s = norm_r55(src)
    pl_n, drift_p = norm_r55(pl)
    src_set, pl_set = Counter(src_n), Counter(pl_n)
    missing = list((src_set - pl_set).elements())
    extra = list((pl_set - src_set).elements())
    raw_missing = list((Counter(src) - Counter(pl)).elements())
    return {"entries": len(src), "placed": len(pl), "missing": len(missing), "extra": len(extra),
            "match": len(missing) == 0 and len(extra) == 0,
            "matchRaw": len(raw_missing) == 0 and len(list((Counter(pl) - Counter(src)).elements())) == 0,
            "r55VariantDrift": len(drift_s), "missingSample": missing[:5], "extraSample": extra[:5]}


def roundtrip_rows(p):
    txt = Path(p).read_text(encoding="utf-8").splitlines()
    head = txt[0]
    kv = dict(tok.split("=", 1) for tok in head.split() if "=" in tok)
    # DIFF lines contain full rows; need before/after lists to compare ignoring timer. Reconstruct by applying diffs only? Instead parse diff lines:
    diffs = []
    for l in txt[2:]:
        if not l.startswith("DIFF["):
            continue
        before = l.split("before=", 1)[1].split(" after=", 1)[0]
        after = l.split("after=", 1)[1]
        diffs.append((before.split(","), after.split(",")))
    # timer is field index 5
    non_timer = 0
    for b, a in diffs:
        bb = b[:5] + b[6:]
        aa = a[:5] + a[6:]
        if bb != aa:
            non_timer += 1
    return {"before": int(kv["before"]), "after": int(kv["after"]), "rawDiffs": int(kv["diffs"]),
            "diffsIgnoringTimer": non_timer, "equalIgnoringTimer": non_timer == 0 and kv["before"] == kv["after"],
            "equalRaw": int(kv["diffs"]) == 0 and kv["before"] == kv["after"]}


def parse_pick(p):
    lines = Path(p).read_text(encoding="utf-8").splitlines()
    rows = []
    total = {}
    for l in lines:
        if l.startswith("P "):
            toks = l.split()
            kv = dict(t.split("=", 1) for t in toks if "=" in t)
            rows.append({"name": toks[1], **{k: int(v) for k, v in kv.items() if k in ("opaque", "topSelf", "solidSelf", "occludedByOther", "opaqueOutsideCollider", "transparentInsideCollider", "transparentFalseHit", "bottomOpaque", "bottomTopSelf", "bottomOther")}})
        elif l.startswith("TOTAL "):
            total = {k: int(v) for k, v in (t.split("=", 1) for t in l.split()[1:] if "=" in t)}
    return {"rows": rows, "total": total}


def main():
    out = {}
    z = get_zoning()
    vm = z.valid_mask()
    # 1) mask
    mp = SH / "verify" / "_mask_r60.txt"
    if mp.exists():
        lines = mp.read_text(encoding="utf-8").splitlines()
        rows = [l for l in lines if len(l) == 100 and set(l) <= set("01")]
        diff = []
        rn = 0
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                rt = ch == "1"
                if rt: rn += 1
                if rt != vm[x][y]: diff.append((x, y, rt, vm[x][y]))
        out["mask"] = {"rows": len(rows), "runtimeBuildable": rn,
                       "pythonBuildable": sum(1 for x in range(C.GRID_W) for y in range(C.GRID_H) if vm[x][y]),
                       "same": len(diff) == 0, "mismatch": len(diff), "sample": diff[:5]}
    # 2) regression & verify diags
    verify = SH / "verify"
    reg = {}
    pairs = [
        ("ref_r58_town60_rev", C.LAYOUTS / "ref_r58_town60_rev.json"),
        ("ref_r58_edge_snug", C.LAYOUTS / "ref_r58_edge_snug.json"),
        ("ref_r56_town60_illegal", C.LAYOUTS / "ref_r56_town60_illegal.json"),
        ("ref_r56_random5602_illegal", C.LAYOUTS / "ref_r56_random5602_illegal.json"),
        ("ref_r56_random5605", C.LAYOUTS / "ref_r56_random5605.json"),
        ("home_street", C.LAYOUTS / "street_straight_r60.json"),
        ("home_market", C.LAYOUTS / "market_4stalls.json"),
        ("home_town", C.LAYOUTS / "town_60_buildings.json"),
        ("gallery_16", C.LAYOUTS / "gallery_16.json"),
        ("mixed_block", C.LAYOUTS / "mixed_block.json"),
    ]
    for name, lp in pairs:
        p = verify / f"_diag_{name}.txt"
        if not p.exists():
            alt = SH / "visual" / f"_diag_{name}.txt"
            p = alt if alt.exists() else p
        if not p.exists():
            continue
        dg = parse_diag(p)
        reg[name] = {"placed": len(dg["placed"]), "r58LastRejected": dg["kv"].get("r58LastRejected"),
                     "freeBuild": dg["kv"].get("freeBuild"), "r60Shops": dg["kv"].get("r60Shops"),
                     "r60Stalls": dg["kv"].get("r60Stalls"), "r56Shops": dg["kv"].get("r56Shops"),
                     "houses": dg["kv"].get("houses"), "r58Trees": dg["kv"].get("r58Trees"),
                     "r58TreesPropsCheck": dg["kv"].get("props")}
        if name.startswith("home_") or name == "gallery_16" or name == "mixed_block":
            reg[name]["compare"] = compare_placed(lp, dg)
            reg[name]["r60States"] = sorted({(l.split()[1], l.split()[3].split("=")[-1], l.split()[4], l.split()[5]) for l in dg["r60"]})
    out["regression"] = reg
    # 3) roundtrip
    rt = {}
    for folder in ("visual", "seeds"):
        for p in sorted((SH / folder).glob("_roundtrip_*.txt")):
            rt[p.stem.replace("_roundtrip_", "")] = roundtrip_rows(p)
    out["roundtrip"] = rt
    # 4) picks
    picks = {}
    for folder in ("verify", "seeds"):
        for p in sorted((SH / folder).glob("_pick_*.txt")):
            pr = parse_pick(p)
            t = pr["total"]
            picks[p.stem.replace("_pick_", "")] = {
                "total": t,
                "topSelfRatio": round(t.get("topSelf", 0) / max(1, t.get("opaque", 1)), 3),
                "bottomTopSelfRatio": round(t.get("bottomTopSelf", 0) / max(1, t.get("bottomOpaque", 1)), 3),
                "transparentFalseHit": t.get("transparentFalseHit", 0),
                "opaqueOutsideCollider": t.get("opaqueOutsideCollider", 0),
            }
    out["picks"] = picks
    # 5) seeds summary (layout + diag + roundtrip + pick)
    seeds = {}
    summary = json.loads((C.EVAL / "layout_summary.json").read_text(encoding="utf-8")) if (C.EVAL / "layout_summary.json").exists() else {}
    for i in range(20):
        seed = 5601 + i
        nm = f"r60_random_{seed}"
        lp = C.LAYOUTS / f"random_{seed}.json"
        items = L.load_layout(lp)["buildings"]
        cnt = L.counts({"buildings": items})
        names = [it["buildingName"] for it in items]
        r60 = [n for n in names if n.startswith("r60_")]
        c = Counter(names)
        dg_p = SH / "seeds" / f"_diag_{nm}.txt"
        dg = parse_diag(dg_p) if dg_p.exists() else None
        cmp = compare_placed(lp, dg) if dg else None
        pick = picks.get(nm, {})
        rt_s = rt.get(nm, {})
        oob = sum(1 for it in items if it["gridX"] < 0 or it["gridY"] < 0 or it["gridX"] + L.size_of(it["buildingName"])[0] > C.GRID_W or it["gridY"] + L.size_of(it["buildingName"])[1] > C.GRID_H)
        seeds[str(seed)] = {
            "counts": cnt, "r60Distinct": len(set(r60)), "r60Placed": len(r60),
            "topRepeated": c.most_common(3), "outOfBounds": oob,
            "auditViolations": summary.get(f"random_{seed}", {}).get("violations"),
            "placed": dg["kv"].get("placed") if dg else None,
            "r58LastRejected": dg["kv"].get("r58LastRejected") if dg else None,
            "loadMatch": cmp["match"] if cmp else None,
            "roundtrip": rt_s, "pick": pick,
        }
    out["seeds"] = seeds
    out["realSave"] = {f: sha(REAL_SAVE / f) for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}
    t16 = C.EVAL / "test_all16"
    if (t16 / "summary.json").exists():
        out["test16"] = json.loads((t16 / "summary.json").read_text(encoding="utf-8"))
        if (t16 / "result.json").exists():
            out["test16States"] = json.loads((t16 / "result.json").read_text(encoding="utf-8"))
    recm = C.SIM / "record_final/record_meta.json"
    if recm.exists():
        rm = json.loads(recm.read_text(encoding="utf-8"))
        out["record"] = {k: v for k, v in rm.items() if k not in ("savedLayout", "savedB", "savedA")}
        out["record"]["savedLayout"] = len(rm.get("savedLayout", []))
        out["record"]["savedB"] = len(rm.get("savedB", []))
    (C.EVAL / "runtime_check.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({"mask": out.get("mask")}, ensure_ascii=False))
    for k, v in reg.items():
        print(f"REG {k}: placed={v['placed']} rejected={v['r58LastRejected']} cmp={v.get('compare', {}).get('match') if v.get('compare') else '-'} shops={v.get('r60Shops')} stalls={v.get('r60Stalls')}")
    bad_rt = {k: v for k, v in rt.items() if not v["equalIgnoringTimer"]}
    print("roundtrip total", len(rt), "badIgnoringTimer", len(bad_rt), list(bad_rt.items())[:2])
    print("pick layouts", len(picks), "falseHits", sum(v["transparentFalseHit"] for v in picks.values()), "opaqueOutside", sum(v["opaqueOutsideCollider"] for v in picks.values()))
    for s, v in seeds.items():
        print(f"seed {s}: shops={v['counts']['shops']} stalls={v['counts']['stalls']} houses={v['counts']['houses']} r60Distinct={v['r60Distinct']} oob={v['outOfBounds']} loadMatch={v['loadMatch']} rtOk={v['roundtrip'].get('equalIgnoringTimer')} vis={v['pick'].get('topSelfRatio')} rej={v['r58LastRejected']}")
    if "test16" in out:
        tv = out["test16"]
        print("test16 placed=%s/%s cont=%s moved=%s demo=%s load=%s real=%s" % (tv.get("placed"), tv.get("states"), tv.get("continuous"), tv.get("moved"), tv.get("demolished"), tv.get("loadedMatch"), tv.get("realUnchanged")))
    if "record" in out:
        r = out["record"]
        print("record A=%s B=%s C1=%s C2=%s real=%s" % (r.get("savedLayout"), r.get("finalB"), r.get("layoutC1"), r.get("finalC2"), r.get("real_unchanged")))
    print("realSave", out["realSave"])


if __name__ == "__main__":
    main()
