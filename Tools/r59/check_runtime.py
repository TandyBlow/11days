# -*- coding: utf-8 -*-
"""汇总 R59 运行时验证：分区掩码、严格拒绝、布局装载、存读档回环、点选透明、20 组种子统计、60/100 栋户型分布。"""
import hashlib
import json
import re
import sys
from collections import Counter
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
    d = {"placed": [], "r59": [], "kv": {}}
    sec = ""
    for line in Path(p).read_text(encoding="utf-8").splitlines():
        if line.startswith("# placed"):
            sec = "placed"; continue
        if line.startswith("# r59"):
            sec = "r59"; continue
        if line.startswith("#"):
            sec = line[1:].strip(); continue
        if line.startswith("B ") and sec == "placed":
            parts = line.split()
            d["placed"].append((parts[1], int(parts[2]), int(parts[3]), int(parts[4].split("=")[1]) if "=" in parts[4] else int(parts[4])))
        elif line.startswith("R59 ") and sec == "r59":
            d["r59"].append(line)
        elif "=" in line and not line.startswith(("R59 ", "R60 ", "DIFF", "shot=")):
            for tok in line.split():
                if "=" in tok:
                    k, v = tok.split("=", 1)
                    d["kv"][k] = v
    return d


def layout_rows(path):
    items = L.load_layout(path)["buildings"]
    return [(it["buildingName"], it["gridX"], it["gridY"], it.get("rotation", 0)) for it in items]


def norm_r55(rows):
    out = []
    drift = []
    for n, x, y, r in rows:
        if n.startswith("r55_") and r != 0:
            drift.append((n, x, y, r))
            out.append((n, x, y, 0))
        else:
            out.append((n, x, y, r))
    return out, drift


def compat_name(n):
    return "r58_tree_round_2x2" if n == "r55_tree_pine_2x2" else n


def compare_placed(source_path, diag):
    src = layout_rows(source_path)
    pl = diag["placed"]
    src = [(compat_name(n), x, y, r) for n, x, y, r in src]
    pl = [(compat_name(n), x, y, r) for n, x, y, r in pl]
    src_n, drift_s = norm_r55(src)
    pl_n, drift_p = norm_r55(pl)
    missing = list((Counter(src_n) - Counter(pl_n)).elements())
    extra = list((Counter(pl_n) - Counter(src_n)).elements())
    return {"entries": len(src), "placed": len(pl), "missing": len(missing), "extra": len(extra),
            "match": len(missing) == 0 and len(extra) == 0,
            "r55VariantDrift": len(drift_s), "missingSample": missing[:5], "extraSample": extra[:5]}


def roundtrip_rows(p):
    txt = Path(p).read_text(encoding="utf-8").splitlines()
    head = txt[0]
    kv = dict(tok.split("=", 1) for tok in head.split() if "=" in tok)
    diffs = []
    for l in txt[2:]:
        if not l.startswith("DIFF["):
            continue
        before = l.split("before=", 1)[1].split(" after=", 1)[0]
        after = l.split("after=", 1)[1]
        diffs.append((before.split(","), after.split(",")))
    non_timer = 0
    rot_diffs = 0
    for b, a in diffs:
        bb = b[:5] + b[6:]
        aa = a[:5] + a[6:]
        if bb != aa:
            non_timer += 1
        if len(b) > 3 and len(a) > 3 and b[3] != a[3]:
            rot_diffs += 1
    return {"before": int(kv["before"]), "after": int(kv["after"]), "rawDiffs": int(kv["diffs"]),
            "diffsIgnoringTimer": non_timer, "rotationDiffs": rot_diffs,
            "equalIgnoringTimer": non_timer == 0 and kv["before"] == kv["after"] and rot_diffs == 0,
            "equalRaw": int(kv["diffs"]) == 0 and kv["before"] == kv["after"]}


def parse_pick(p):
    lines = Path(p).read_text(encoding="utf-8").splitlines()
    rows = []
    total = {}
    for l in lines:
        if l.startswith("P "):
            toks = l.split()
            kv = dict(t.split("=", 1) for t in toks if "=" in t)
            rows.append({"name": toks[1], **{k: int(v) for k, v in kv.items() if k in (
                "opaque", "topSelf", "pickSelf", "solidSelf", "occludedByOther", "opaqueOutsideCollider",
                "transparentInsideCollider", "transparentFalseHit", "bottomOpaque", "bottomTopSelf", "bottomOther")}})
        elif l.startswith("TOTAL "):
            total = {k: int(v) for k, v in (t.split("=", 1) for t in l.split()[1:] if "=" in t)}
    return {"rows": rows, "total": total}


def r59_detail_check(diag, layout_path):
    src = {(x, y): (n, r) for n, x, y, r in layout_rows(layout_path)}
    bad = []
    for line in diag["r59"]:
        m = re.search(r"R59 (\S+) \((\d+),(\d+)\) base=(\d+)x(\d+) fp=(\d+)x(\d+) .* state=(-?\d+) sprite=(\S+)", line)
        if not m:
            bad.append("parse:" + line[:80]); continue
        name, x, y, bw, bh, fw, fh, st, spr = m.group(1), int(m.group(2)), int(m.group(3)), int(m.group(4)), int(m.group(5)), int(m.group(6)), int(m.group(7)), int(m.group(8)), m.group(9)
        ew, eh = L.size_of(name, st)
        if (fw, fh) != (ew, eh):
            bad.append(f"fp {name} ({x},{y}) state={st} fp={fw}x{fh} expected={ew}x{eh}")
        if (x, y) not in src or src[(x, y)][0] != name or src[(x, y)][1] != st:
            bad.append(f"state {name} ({x},{y}) state={st} src={src.get((x, y))}")
        if not spr.endswith(f"_o{st & 1}"):
            bad.append(f"sprite {name} state={st} sprite={spr}")
    return {"r59Rows": len(diag["r59"]), "ok": len(bad) == 0, "bad": bad[:5]}


def adjacency_same_style(items):
    occ = {}
    for it in items:
        if not it["buildingName"].startswith("r59_"):
            continue
        w, h = L.size_of(it["buildingName"], it.get("rotation", 0))
        for dx in range(w):
            for dy in range(h):
                occ[(it["gridX"] + dx, it["gridY"] + dy)] = (it["buildingName"], it["gridX"], it["gridY"])
    pairs = set()
    same = 0
    for (x, y), (nm, ox, oy) in occ.items():
        for nx, ny in ((x + 1, y), (x, y + 1)):
            o = occ.get((nx, ny))
            if not o or o[1:] == (ox, oy):
                continue
            key = tuple(sorted([(ox, oy), o[1:]]))
            if key in pairs:
                continue
            pairs.add(key)
            if o[0] == nm:
                same += 1
    return {"adjacentPairs": len(pairs), "sameStylePairs": same}


def house_stats(items):
    r59 = [it for it in items if it["buildingName"].startswith("r59_")]
    tags = [it["buildingName"] for it in r59]
    c = Counter(tags)
    adj = adjacency_same_style(items)
    return {"r59Count": len(r59), "distinctStyles": len(c), "topRepeated": c.most_common(3),
            "sameStyleAdjacentPairs": adj["sameStylePairs"], "adjacentPairs": adj["adjacentPairs"],
            "states": dict(Counter(int(it.get("rotation", 0)) & 1 for it in r59))}


def main():
    out = {}
    z = get_zoning()
    vm = z.valid_mask()
    mp = SH / "verify" / "_mask_r59.txt"
    if mp.exists():
        lines = mp.read_text(encoding="utf-8").splitlines()
        rows = [l for l in lines if len(l) == 100 and set(l) <= set("01")]
        diff = []
        rn = 0
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                rt = ch == "1"
                if rt:
                    rn += 1
                if rt != vm[x][y]:
                    diff.append((x, y, rt, vm[x][y]))
        out["mask"] = {"rows": len(rows), "runtimeBuildable": rn,
                       "pythonBuildable": sum(1 for x in range(C.GRID_W) for y in range(C.GRID_H) if vm[x][y]),
                       "same": len(diff) == 0, "mismatch": len(diff), "sample": diff[:5]}
    # verify diags
    verify = SH / "verify"
    reg = {}
    pairs = [
        ("gallery_16_o0", C.LAYOUTS / "gallery_16_o0.json"),
        ("gallery_16_o1", C.LAYOUTS / "gallery_16_o1.json"),
        ("town_60_before", C.LAYOUTS / "town_60_before.json"),
        ("town_60_after", C.LAYOUTS / "town_60_after.json"),
        ("town_100", C.LAYOUTS / "town_100.json"),
        ("residential_district", C.LAYOUTS / "residential_district.json"),
        ("street_side", C.LAYOUTS / "street_side.json"),
        ("dense_residential", C.LAYOUTS / "dense_residential.json"),
        ("garden_district", C.LAYOUTS / "garden_district.json"),
        ("mixed_commercial", C.LAYOUTS / "mixed_commercial.json"),
        ("edge_east_valid", C.LAYOUTS / "edge_east_valid.json"),
        ("ref_r58_town60_rev", C.LAYOUTS / "ref_r58_town60_rev.json"),
        ("ref_r58_edge_snug", C.LAYOUTS / "ref_r58_edge_snug.json"),
        ("ref_r56_random5605", C.LAYOUTS / "ref_r56_random5605.json"),
        ("ref_r56_town60_illegal", C.LAYOUTS / "ref_r56_town60_illegal.json"),
        ("ref_r56_random5602_illegal", C.LAYOUTS / "ref_r56_random5602_illegal.json"),
    ]
    for name, lp in pairs:
        p = verify / f"_diag_{name}.txt"
        if not p.exists():
            continue
        dg = parse_diag(p)
        kv = dg["kv"]
        rec = {"placed": len(dg["placed"]), "r58LastRejected": int(kv.get("r58LastRejected", 0)),
               "freeBuild": kv.get("freeBuild"), "r59Houses": int(kv.get("r59Houses", 0)),
               "houses": int(kv.get("houses", 0)), "r60Shops": int(kv.get("r60Shops", 0)),
               "r60Stalls": int(kv.get("r60Stalls", 0)), "r56Shops": int(kv.get("r56Shops", 0)),
               "r58Trees": int(kv.get("r58Trees", 0)), "props": int(kv.get("props", 0))}
        if name not in ("ref_r56_town60_illegal", "ref_r56_random5602_illegal"):
            rec["compare"] = compare_placed(lp, dg)
            rec["r59Detail"] = r59_detail_check(dg, lp)
        else:
            rec["sourceEntries"] = len(layout_rows(lp))
        reg[name] = rec
    # extra verify shots (illegal R59 swap test, boundary 10)
    for name, lp in [("edge_east_illegal", C.LAYOUTS / "edge_east_illegal.json"),
                     ("swap_10_corner_valid", C.LAYOUTS / "swap_10_corner_valid.json"),
                     ("swap_10_overlap_illegal", C.LAYOUTS / "swap_10_overlap_illegal.json"),
                     ("tree_occlusion", C.LAYOUTS / "tree_occlusion.json")]:
        p = verify / f"_diag_{name}.txt"
        if not p.exists():
            continue
        dg = parse_diag(p)
        kv = dg["kv"]
        rec = {"placed": len(dg["placed"]), "r58LastRejected": int(kv.get("r58LastRejected", 0)),
               "r59Houses": int(kv.get("r59Houses", 0))}
        rec["compare"] = compare_placed(lp, dg)
        rec["r59Detail"] = r59_detail_check(dg, lp)
        reg[name] = rec
    out["verify"] = reg
    # roundtrip
    rt = {}
    for folder in ("verify", "seeds"):
        for p in sorted((SH / folder).glob("_roundtrip_*.txt")):
            rt[p.stem.replace("_roundtrip_", "")] = roundtrip_rows(p)
    out["roundtrip"] = rt
    # picks
    picks = {}
    for folder in ("verify", "seeds"):
        for p in sorted((SH / folder).glob("_pick_*.txt")):
            pr = parse_pick(p)
            t = pr["total"]
            picks[p.stem.replace("_pick_", "")] = {
                "total": t,
                "topSelfRatio": round(t.get("topSelf", 0) / max(1, t.get("opaque", 1)), 3),
                "pickSelfRatio": round(t.get("pickSelf", 0) / max(1, t.get("opaque", 1)), 3),
                "bottomTopSelfRatio": round(t.get("bottomTopSelf", 0) / max(1, t.get("bottomOpaque", 1)), 3),
                "transparentFalseHit": t.get("transparentFalseHit", 0),
                "opaqueOutsideCollider": t.get("opaqueOutsideCollider", 0),
            }
    out["picks"] = picks
    # layout stats for main layouts
    summary = json.loads((C.EVAL / "layout_summary.json").read_text(encoding="utf-8")) if (C.EVAL / "layout_summary.json").exists() else {}
    stats = {}
    for nm in ["gallery_16_o0", "gallery_16_o1", "residential_district", "street_side", "dense_residential",
               "garden_district", "mixed_commercial", "town_60_before", "town_60_after", "town_100", "edge_east_valid"]:
        lp = C.LAYOUTS / (nm + ".json")
        if not lp.exists():
            continue
        items = L.load_layout(lp)["buildings"]
        st = house_stats(items)
        st["counts"] = L.counts({"buildings": items})
        st["violations"] = L.audit({"buildings": items}, z)["violationCount"]
        stats[nm] = st
    out["layouts"] = stats
    # seeds summary
    seeds = {}
    agg = {"seeds": 0, "violations": 0, "sameStyleAdjacentPairs": 0, "adjacentPairs": 0,
           "distinctStylesSum": 0, "r59Count": 0, "loadMatch": 0, "roundtripOk": 0}
    for i in range(20):
        seed = 5601 + i
        nm = f"r59_random_{seed}"
        lp = C.LAYOUTS / f"random_{seed}.json"
        items = L.load_layout(lp)["buildings"]
        cnt = L.counts({"buildings": items})
        hs = house_stats(items)
        audit = L.audit({"buildings": items}, z)
        dg_p = SH / "seeds" / f"_diag_{nm}.txt"
        dg = parse_diag(dg_p) if dg_p.exists() else None
        cmp = compare_placed(lp, dg) if dg else None
        detail = r59_detail_check(dg, lp) if dg else None
        rt_s = rt.get(nm, {})
        pick = picks.get(nm, {})
        rec = {"counts": cnt, **hs, "auditViolations": audit["violationCount"],
               "loadMatch": cmp["match"] if cmp else None, "loadDetailOk": detail["ok"] if detail else None,
               "roundtrip": rt_s, "pick": pick}
        seeds[str(seed)] = rec
        agg["seeds"] += 1
        agg["violations"] += audit["violationCount"]
        agg["sameStyleAdjacentPairs"] += hs["sameStyleAdjacentPairs"]
        agg["adjacentPairs"] += hs["adjacentPairs"]
        agg["distinctStylesSum"] += hs["distinctStyles"]
        agg["r59Count"] += hs["r59Count"]
        agg["loadMatch"] += 1 if (cmp and cmp["match"]) else 0
        agg["roundtripOk"] += 1 if rt_s.get("equalIgnoringTimer") else 0
    out["seeds"] = seeds
    out["seedsSummary"] = agg
    # 60-town substitution log
    sub = C.EVAL / "town60_substitution.json"
    if sub.exists():
        out["town60Substitution"] = json.loads(sub.read_text(encoding="utf-8"))
    out["realSave"] = {f: sha(REAL_SAVE / f) for f in ("savegame.json", "freebuild_layout.json", "freebuild_saved.json")}
    t16 = C.EVAL / "test_all16"
    if (t16 / "summary.json").exists():
        out["test16"] = json.loads((t16 / "summary.json").read_text(encoding="utf-8"))
    # perf summary
    perf = {}
    for p in sorted((SH / "perf").glob("_perf_*.txt")):
        kv = {}
        for line in p.read_text(encoding="utf-8").splitlines():
            for tok in line.split():
                if "=" in tok and not line.startswith(("shot=", "device=")):
                    k, v = tok.split("=", 1)
                    kv[k] = v
        perf[p.stem.replace("_perf_", "")] = kv
    out["perf"] = perf
    (C.EVAL / "verify_runtime.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps({
        "mask": out.get("mask"),
        "verify": {k: {kk: v.get(kk) for kk in ("placed", "r58LastRejected", "r59Houses", "compare", "r59Detail")} for k, v in reg.items()},
        "roundtrip": {k: (v["equalIgnoringTimer"], v["diffsIgnoringTimer"], v["before"], v["after"]) for k, v in rt.items()},
        "picks": {k: (v["topSelfRatio"], v["bottomTopSelfRatio"], v["transparentFalseHit"]) for k, v in picks.items() if not k.startswith("r59_random")},
        "seedsSummary": agg,
    }, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
