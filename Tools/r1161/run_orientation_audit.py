# -*- coding: utf-8 -*-
"""R11.6.1 朝向复测：多方法结构证据 + 显式遮挡标注，禁止按角度推断遮挡。"""
import csv
import json
import os
import re
import sys
from collections import Counter
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import orient_lib as O  # noqa: E402

OUT = HERE / "out"
OV = ROOT / "_r1161" / "orient" / "overlays"
OCC_WORDS = ("遮挡", "被屋顶", "被屋面", "被花架", "被花藤")


def edge_occlusion(basis, edge):
    """Explicit manual occlusion note only when the annotation says the edge is hidden."""
    if not basis:
        return ""
    if edge == "back":
        if any(k in basis for k in ("后墙", "后侧", "屋顶遮挡", "屋面遮挡", "花架遮挡", "屋面遮挡")):
            return "manual annotation: " + basis
        return ""
    if edge in ("front", "left", "right"):
        key = {"front": "前", "left": "左", "right": "右"}[edge]
        for seg in re.split("[；;，,]", basis):
            if key in seg and any(k in seg for k in OCC_WORDS):
                pre = seg.split("遮挡")[0]
                if ("后" + key) in seg or ("后侧" + key) in seg or pre.rstrip().endswith("后") or ("后" in pre and key not in pre):
                    return "manual annotation: " + seg.strip()
    return ""


def measure_edge(src, segs, body, edge, logical, threshold):
    u0, v0, u1, v1 = body
    fam = "u" if edge in ("front", "back") else "v"
    if edge == "front":
        p1, p2 = (u0, v0), (u1, v0)
    elif edge == "left":
        p1, p2 = (u0, v0), (u0, v1)
    elif edge == "right":
        p1, p2 = (u1, v0), (u1, v1)
    else:
        p1, p2 = (u0, v1), (u1, v1)
    srcs = []
    rv = O.measure_ground_robust(segs, p1, p2, fam, tube=0.20)
    if rv.get("reliable"):
        srcs.append(dict(method="lsd_angle_vote", angle=rv["measured_deg"], length=rv["length_px"],
                         coverage=rv["coverage"], n=rv["n_segments"], line_uv=rv.get("line_uv"), line_px=rv.get("line_px")))
    rt = O.measure_ground(segs, p1, p2, fam, tube=0.20)
    if rt.get("reliable"):
        srcs.append(dict(method="lsd_tls", angle=rt["measured_deg"], length=rt["length_px"],
                         coverage=rt["coverage"], n=rt["n_segments"], line_uv=rt.get("line_uv"), line_px=rt.get("line_px")))
    rg = O.measure_gradient(src, body, edge, logical)
    if rg and rg.get("ok"):
        srcs.append(dict(method="gradient", angle=rg["angle_deg"], length=0.0, coverage=0.0, n=rg["n"], line_uv=None, line_px=None))
    res = dict(edge=edge, family=fam, hint=[list(p1), list(p2)], sources=srcs,
               measured_deg=None, confidence="none", verdict=None, evidence="", occlusion="")
    if not srcs:
        res["verdict"] = "insufficient_evidence"
        res["evidence"] = "no reliable structure line (lsd vote/tls/gradient below threshold)"
        return res
    if len(srcs) == 1:
        s = srcs[0]
        res["measured_deg"] = round(s["angle"], 3)
        res["confidence"] = "medium" if s["method"].startswith("lsd") else "low"
        res["evidence"] = "%s single-source L=%.0fpx n=%d" % (s["method"], s["length"], s["n"])
        res["line_uv"] = s.get("line_uv")
        res["line_px"] = s.get("line_px")
    else:
        angles = [s["angle"] for s in srcs]
        spread = max(angles) - min(angles)
        if spread <= 2.5:
            res["measured_deg"] = round(sum(angles) / len(angles), 3)
            res["confidence"] = "high"
            res["evidence"] = "multi-method agree (%s) spread=%.2f" % ("+".join(s["method"] for s in srcs), spread)
            best = next((s for s in srcs if s["method"] == "lsd_angle_vote"), srcs[0])
            res["line_uv"] = best.get("line_uv")
            res["line_px"] = best.get("line_px")
        else:
            groups = []
            for s in srcs:
                g = [s] + [t for t in srcs if t is not s and abs(t["angle"] - s["angle"]) <= 2.5]
                groups.append(g)
            best = max(groups, key=len)
            if len(best) >= 2:
                res["measured_deg"] = round(sum(s["angle"] for s in best) / len(best), 3)
                res["confidence"] = "high"
                res["evidence"] = "agreeing subset (%s) vs outlier %s" % (
                    "+".join(s["method"] for s in best),
                    ",".join("%s=%+.2f" % (s["method"], s["angle"]) for s in srcs if s not in best))
                res["line_uv"] = best[0].get("line_uv")
                res["line_px"] = best[0].get("line_px")
            else:
                res["verdict"] = "needs_art_review"
                res["confidence"] = "conflict"
                res["evidence"] = "measurement conflict: " + ", ".join("%s=%+.2f" % (s["method"], s["angle"]) for s in srcs)
                return res
    res["error_deg"] = res["measured_deg"]
    res["verdict"] = O.ALIGNED if abs(res["measured_deg"]) <= threshold else O.MISALIGNED
    return res


def measure_vertical(segs, min_len=18.0):
    vs = [s for s in segs if abs(s["vertical_dev"]) <= 10.0 and s["L"] >= min_len]
    tot = sum(s["L"] for s in vs)
    if len(vs) < 4 or tot < 120.0:
        return dict(verdict="insufficient_evidence", median_abs_deg=None, length_px=round(tot, 1), n=len(vs),
                    evidence="near-vertical LSD too few (n=%d L=%.0fpx < 120)" % (len(vs), tot))
    vals = [abs(s["vertical_dev"]) for s in vs]
    wts = [s["L"] for s in vs]
    med = O._wmedian(vals, wts)
    v = "aligned" if med <= 2.5 else "misaligned"
    return dict(verdict=v, median_abs_deg=round(med, 2), length_px=round(tot, 1), n=len(vs),
                evidence="near-vertical LSD n=%d L=%.0fpx weighted-median |dev|=%.2f" % (len(vs), tot, med))


def aggregate_texture(edges, vert):
    vs = [e["verdict"] for e in edges.values()]
    if "misaligned" in vs:
        return "misaligned"
    if "needs_art_review" in vs:
        return "needs_art_review"
    if "aligned" in vs:
        if all(edges[e]["verdict"] == "aligned" for e in ("front", "left")):
            return "aligned"
        if "not_applicable" in vs:
            vs2 = [v for v in vs if v != "not_applicable"]
            if all(v == "aligned" for v in vs2):
                return "aligned"
        return "aligned_with_unmeasured_edges"
    if "occluded" in vs:
        return "occluded"
    if vs and all(v in ("insufficient_evidence", "not_applicable") for v in vs):
        return "insufficient_evidence" if "insufficient_evidence" in vs else "not_applicable"
    return "not_applicable"


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    OV.mkdir(parents=True, exist_ok=True)
    VER = json.load(open(ROOT / "_r116/input_verify.json", encoding="utf-8"))
    ANN = json.load(open(ROOT / "Tools/r116/new_annotations.json", encoding="utf-8"))
    old = {r["uid"]: r for r in csv.DictReader(open(ROOT / "Tools/r116/out/R116_orientation_audit.csv", encoding="utf-8-sig"))}
    rows, detail = [], {}
    for b in ("A", "B", "C", "D"):
        for it in VER["batches"][b]["files"]:
            tg = ("%s_%s_%s_o%d" % (b, it["id"], it["v"], it.get("o", 0))) if (b == "B" and it.get("v")) else ("%s_%s_o%d" % (b, it["id"], it.get("o", 0)))
            a = ANN[tg]
            src = it["src"] if os.path.exists(it["src"]) else it["target"]
            logical = (int(it["w"]), int(it["d"]))
            thr = float(old.get(tg, {}).get("threshold_deg", 3.0))
            segs = O.detect_segments(src, min_len=12)
            body = a["body"]
            basis = a.get("basis", "")
            edges = {}
            if "花车" in basis:
                for e in ("front", "left", "right"):
                    edges[e] = dict(edge=e, verdict="not_applicable", measured_deg=None, confidence="none",
                                    evidence="short flower cart: no wall baseline; ground contact measured in footprint audit")
            elif tg == "C_bench_o0":
                for e in ("front", "left", "right"):
                    edges[e] = dict(edge=e, verdict="not_applicable", measured_deg=None, confidence="none",
                                    evidence="bench feet axis measured in footprint audit (seat axis -2.02deg <= 5deg)")
            elif tg == "D_well_o0":
                for e in ("front", "left", "right"):
                    edges[e] = dict(edge=e, verdict="not_applicable", measured_deg=None, confidence="none",
                                    evidence="well: curved cylinder; base footprint line 0.007deg in footprint audit")
            else:
                edge_list = ("front", "left", "right") if "右" in basis else ("front", "left")
                for edge in edge_list:
                    r = measure_edge(src, segs, body, edge, logical, thr)
                    occ = edge_occlusion(basis, edge)
                    if r["verdict"] == "insufficient_evidence" and occ:
                        r["verdict"] = "occluded"
                        r["occlusion"] = occ
                    elif occ and r["verdict"] != "aligned":
                        r["occlusion"] = occ
                    edges[edge] = r
                if "right" not in edges:
                    edges["right"] = dict(edge="right", verdict="not_applicable", measured_deg=None, confidence="none",
                                          evidence="right edge not annotated in R11.6 manual hints")
            occ_back = edge_occlusion(basis, "back")
            if occ_back:
                edges["back"] = dict(edge="back", verdict="occluded", measured_deg=None, confidence="none",
                                     evidence="annotated occluder; not measured", occlusion=occ_back)
            else:
                edges["back"] = dict(edge="back", verdict="not_applicable", measured_deg=None, confidence="none",
                                     evidence="back edge not annotated with occluder")
            vert = measure_vertical(segs)
            tv = aggregate_texture({k: v for k, v in edges.items() if k != "back"}, vert)
            detail[tg] = dict(uid=tg, id=it["id"], batch=b, logical=list(logical), threshold_deg=thr,
                              src=(os.path.relpath(src, ROOT).replace("\\", "/") if os.path.splitdrive(src)[0].upper() == os.path.splitdrive(str(ROOT))[0].upper() else src), body=body, basis=basis,
                              edges=edges, vertical=vert, verdict=tv)
            o = old.get(tg, {})
            def ed(edge, key):
                return edges[edge].get(key, "")
            rows.append(dict(
                uid=tg, id=it["id"], batch=b, logical="%dx%d" % logical, threshold_deg=thr,
                front_verdict=ed("front", "verdict"), front_deg=ed("front", "measured_deg"), front_conf=ed("front", "confidence"),
                left_verdict=ed("left", "verdict"), left_deg=ed("left", "measured_deg"), left_conf=ed("left", "confidence"),
                right_verdict=ed("right", "verdict"), right_deg=ed("right", "measured_deg"), right_conf=ed("right", "confidence"),
                back_verdict=ed("back", "verdict"), back_occlusion=ed("back", "occlusion"),
                vertical_verdict=vert["verdict"], vertical_median_abs_deg=vert.get("median_abs_deg", ""),
                texture_verdict=tv,
                occlusion_notes=" | ".join(sorted(set(e.get("occlusion", "") for e in edges.values() if e.get("occlusion")))),
                evidence=ed("front", "evidence") + " ;; " + ed("left", "evidence") + " ;; " + ed("right", "evidence"),
                old_front_deg=o.get("front_angle_deg", ""), old_front_verdict=o.get("front_verdict", ""),
                old_left_deg=o.get("left_angle_deg", ""), old_left_verdict=o.get("left_verdict", ""),
                old_status=o.get("status", ""),
            ))
            if os.path.exists(src):
                sts = []
                for e in edges.values():
                    if e.get("line_uv"):
                        sts.append(dict(name=e["edge"], family=e["family"], line_uv=e["line_uv"],
                                        error_deg=e.get("measured_deg") or 0.0, length_px=0, verdict=e["verdict"]))
                O.render_review(src, OV / (tg + ".jpg"), "%s %s thr=%.0f" % (tg, tv, thr), structures=sts, logical=logical)
    cols = list(rows[0].keys())
    with open(OUT / "R1161_orientation_audit.csv", "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        for r in rows:
            w.writerow(r)
    json.dump(detail, open(OUT / "R1161_structure_lines.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("texture verdicts:", Counter(r["texture_verdict"] for r in rows))
    print("edge verdicts:", Counter((k, r[k + "_verdict"]) for r in rows for k in ("front", "left", "right")))
    print("vertical:", Counter(r["vertical_verdict"] for r in rows))
    for r in rows:
        if r["texture_verdict"] in ("misaligned", "needs_art_review"):
            print(" ", r["uid"], r["texture_verdict"], "F", r["front_deg"], r["front_verdict"], "L", r["left_deg"], r["left_verdict"], "R", r["right_deg"], r["right_verdict"])
    print("wrote", OUT / "R1161_orientation_audit.csv")


if __name__ == "__main__":
    main()
