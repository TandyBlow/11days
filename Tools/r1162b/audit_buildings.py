# -*- coding: utf-8 -*-
"""R11.6.2-B 全建筑目录/朝向/占地审计：新 53 精灵复核 3/5 度阈值，旧 104 精灵图像结构线补测。"""
import csv, json, math, os, re, sys
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, os.path.join(ROOT, "Tools", "r1161"))
import orient_lib as O  # noqa: E402
import run_orientation_audit as ROA  # noqa: E402

OUT = os.path.join(HERE, "out")
OV = os.path.join(ROOT, "_r1162b", "orient", "old_overlays")
os.makedirs(OUT, exist_ok=True)
os.makedirs(OV, exist_ok=True)


def num(s):
    try:
        return float(s)
    except Exception:
        return None


def classify_edges(edges):
    """edges: {edge: (deg or None, state)} state in ok/na/occ/ins."""
    degs = [abs(d) for e, (d, st) in edges.items() if d is not None and st == "ok"]
    if any(d > 5.0 for d in degs):
        return "misaligned", round(max(degs), 3)
    if any(d > 3.0 for d in degs):
        return "needs_art_review", round(max(degs), 3)
    if degs:
        states = [st for e, (d, st) in edges.items() if e in ("front", "left", "right")]
        if all(st in ("ok", "occ", "na") for st in states):
            return "aligned", round(max(degs), 3)
        return "aligned_with_unmeasured_edges", round(max(degs), 3)
    if any(st == "occ" for d, st in edges.values()):
        return "needs_art_review", None
    return "insufficient_evidence", None


def load_old_measure(new_ids):
    ann = json.load(open(os.path.join(ROOT, "Tools/r115/out/R115_ground_annotations.json"), encoding="utf-8-sig"))["assets"]
    by_key = {}
    for a in ann:
        v = a.get("variant", 0)
        try:
            v = int(v)
        except Exception:
            v = 0
        by_key[(a["id"], int(a.get("orientation", 0) or 0), v)] = a
    man = list(csv.DictReader(open(os.path.join(ROOT, "Tools/r116/out/R116_asset_manifest.csv"), encoding="utf-8-sig")))
    res = {}
    for r in man:
        if r["mode"] != "normal" or r["source"] != "R115_retained":
            continue
        rid = r["resource_id"]
        if rid in new_ids:
            continue
        ori = int(r["orientation"] or 0)
        var = 0 if not r["variant"] else int(r["variant"].replace("v", "") or 0)
        a = by_key.get((rid, ori, var)) or by_key.get((rid, ori, 0))
        uid = "%s@o%d%s" % (rid, ori, "" if var == 0 else "v%d" % var)
        if a is None:
            res[rid + "@o%d" % ori] = dict(uid=uid, sprite=r["sprite_path"], verdict="insufficient_evidence", error=None,
                                           note="no R115 annotation", edges={}, logical=None, overlay="")
            continue
        src = os.path.join(ROOT, r["sprite_path"].replace("/", os.sep))
        logical = (int(a.get("logicalW") or r["logical_w"] or 0), int(a.get("logicalH") or r["logical_h"] or 0))
        if a.get("groundShape") == "placeholder" or not os.path.exists(src):
            res[rid + "@o%d" % ori] = dict(uid=uid, sprite=r["sprite_path"], verdict="insufficient_evidence", error=None,
                                           note="placeholder icon (non-formal art); no structure lines", edges={}, logical=logical, overlay="")
            continue
        bc = a["boundsCells"]
        body = [bc["uMin"], bc["vMin"], bc["uMax"], bc["vMax"]]
        segs = O.detect_segments(src, min_len=12)
        edges = {}
        structs = []
        for edge in ("front", "left", "right"):
            m = ROA.measure_edge(src, segs, body, edge, logical, 5.0)
            v = m["verdict"]
            if v == "aligned":
                st = "ok"
            elif v == "misaligned":
                st = "ok"
            elif v == "needs_art_review":
                st = "ins" if m.get("measured_deg") is None else "ok"
            else:
                st = "ins"
            edges[edge] = dict(deg=m.get("measured_deg"), state=st, conf=m.get("confidence"), evidence=m.get("evidence", ""),
                               line_uv=m.get("line_uv"), method_verdict=v)
            if m.get("line_uv"):
                structs.append(dict(name=edge, family=m.get("family"), line_uv=m["line_uv"],
                                    error_deg=m.get("measured_deg") or 0.0, length_px=0, verdict=v))
        vert = ROA.measure_vertical(segs)
        cls, err = classify_edges({e: (d["deg"], d["state"]) for e, d in edges.items()})
        base_deg = None
        gv = a.get("groundVerticesCells") or []
        if len(gv) >= 4:
            u0, v0 = gv[0]
            u1, v1 = gv[1]
            base_deg = round(math.degrees(math.atan2(v1 - v0, u1 - u0)), 3)
        ov = ""
        if cls in ("misaligned", "needs_art_review") or rid in ("stilt_house", "villa", "courtyard_house", "harbor_hut",
                                                               "garden_cabin", "stone_house", "row_house", "apartment",
                                                               "clinic", "market", "clock_tower", "lookout", "well"):
            try:
                name = "%s.jpg" % uid.replace("@", "_").replace("v", "")
                O.render_review(src, os.path.join(OV, name), "%s %s thr=5" % (uid, cls), structures=structs, logical=logical)
                ov = os.path.relpath(os.path.join(OV, name), ROOT).replace("\\", "/")
            except Exception as ex:
                ov = "render_failed:%s" % str(ex)[:60]
        res[rid + "@o%d" % ori] = dict(uid=uid, sprite=r["sprite_path"], verdict=cls, error=err, edges=edges,
                                       vertical=vert, logical=logical, overlay=ov, body_hint=body,
                                       basis=a.get("basis", ""), base_dir_deg=base_deg)
        print("  old", uid, cls, err, {e: (round(d["deg"], 2) if d["deg"] is not None else None) for e, d in edges.items()}, flush=True)
    return res


def load_new_audit():
    rows = list(csv.DictReader(open(os.path.join(ROOT, "Tools/r1161/out/R1161_orientation_audit.csv"), encoding="utf-8-sig")))
    det = json.load(open(os.path.join(ROOT, "Tools/r1161/out/R1161_structure_lines.json"), encoding="utf-8"))
    out = {}
    id_set = set()
    for r in rows:
        uid = r["uid"]
        d = det.get(uid, {})
        body = d.get("body")
        edges = {}
        for e in ("front", "left", "right"):
            v = r[e + "_verdict"]
            deg = num(r[e + "_deg"])
            if v in ("aligned", "misaligned") and deg is not None:
                st = "ok"
            elif v == "not_applicable":
                st = "na"
            elif v == "occluded":
                st = "occ"
            elif v == "needs_art_review":
                st = "ok" if deg is not None else "ins"
            else:
                st = "ins"
            edges[e] = dict(deg=deg, state=st, conf=r[e + "_conf"], evidence="", method_verdict=v)
        if r["texture_verdict"] == "not_applicable":
            cls, err = "not_applicable", None
        elif r["texture_verdict"] == "misaligned" and not any(e["state"] == "ok" and e["deg"] is not None and abs(e["deg"]) > 5 for e in edges.values()):
            cls = "needs_art_review"
            err = None
        else:
            cls, err = classify_edges({e: (v["deg"], v["state"]) for e, v in edges.items()})
            if cls == "insufficient_evidence" and r["texture_verdict"] == "needs_art_review":
                cls = "needs_art_review"
        key = "%s_o%s%s" % (r["id"], d.get("o", "0") if isinstance(d, dict) else "0", "")
        rid = r["id"]
        o = int(uid.split("_o")[-1]) if "_o" in uid else 0
        var = ""
        mv = re.search(r"_v(\d+)_o\d+$", uid)
        if mv:
            var = "v" + mv.group(1)
            if var == "v0":
                var = ""
        out[(rid, o, var)] = dict(uid=uid, verdict=cls, error=err, edges=edges,
                                  r1161_verdict=r["texture_verdict"], r1161_threshold=r["threshold_deg"],
                                  vertical=r["vertical_verdict"], vertical_deg=r["vertical_median_abs_deg"],
                                  occlusion_notes=r["occlusion_notes"], evidence=r["evidence"], body=body,
                                  logical=r["logical"], overlay="_r1161/orient/overlays/%s.jpg" % uid)
        id_set.add(rid)
    return out, id_set


def main():
    man = list(csv.DictReader(open(os.path.join(ROOT, "Tools/r116/out/R116_asset_manifest.csv"), encoding="utf-8-sig")))
    fp = {r["resource_id"] + "|" + r["mode"] + "|" + r["orientation"] + "|" + r["variant"]: r
          for r in csv.DictReader(open(os.path.join(ROOT, "Tools/r1161/out/R1161_footprint_audit.csv"), encoding="utf-8-sig"))}
    cat = {c["id"]: c for c in json.load(open(os.path.join(ROOT, "Tools/r115/input/catalog_r114.json"), encoding="utf-8-sig"))}
    d10 = {}
    p = os.path.join(ROOT, "Tools/r1161/out/R1161_day10_mapping.csv")
    if os.path.exists(p):
        for r in csv.DictReader(open(p, encoding="utf-8-sig")):
            d10[r["id"]] = r
    print("[new] re-verdict R1161 53 sprites with 3/5 deg bands", flush=True)
    new_audit, new_ids = load_new_audit()
    print("[old] measuring old sprites", flush=True)
    old_audit = load_old_measure(new_ids)
    rows = []
    for r in man:
        rid, ori, var = r["resource_id"], int(r["orientation"] or 0), r["variant"] or ""
        base = rid.replace("_True", "")
        var_norm = "" if var in ("", "v0") else var
        key_new = (base, ori, var_norm)
        if key_new in new_audit:
            au = new_audit[key_new]
            src_kind = "R1161"
        else:
            au = old_audit.get(rid + "@o%d" % ori) or old_audit.get(base + "@o%d" % ori)
            src_kind = "R1162B_old"
            if au is None:
                au = dict(uid=rid + "@o%d" % ori, verdict="insufficient_evidence", error=None, edges={}, overlay="")
        fpr = fp.get("|".join([rid, r["mode"], r["orientation"], r["variant"]]), {})
        ce = cat.get(rid) or cat.get(base) or {}
        ed = au.get("edges", {})
        degs = {e: ed[e].get("deg") if isinstance(ed.get(e), dict) else None for e in ("front", "left", "right")}
        d10r = d10.get(base, {})
        rows.append({
            "resource_id": rid, "base_id": r["base_id"], "display_id": r["display_id"], "mode": r["mode"],
            "is_true": r["is_true"], "kind": r["kind"], "category": r["category"], "name": r["name"],
            "sprite_uid": au.get("uid", ""), "sprite_path": r["sprite_path"],
            "prefab_path": ce.get("prefabPath", ""), "raw_prefab": ce.get("rawPrefab", ""),
            "logical_w": r["logical_w"], "logical_h": r["logical_h"], "orientation": r["orientation"],
            "variant": r["variant"], "runtime_scale": r["runtime_scale"], "dx": r["dx"], "dy": r["dy"],
            "cls": r["cls"], "footprint_rule": r["rule"], "access_status": r["access_status"],
            "measured_w": r["measured_w"], "measured_d": r["measured_d"], "width_err": r["width_err"],
            "depth_err": r["depth_err"], "center_offset": r["center_offset"], "max_overflow": r["max_overflow"],
            "iou": r["iou"], "footprint_status": fpr.get("status_cn", r["footprint_status"]),
            "body_fill": fpr.get("body_fill", ""), "compound_fill": fpr.get("compound_fill", ""),
            "blank_flags": fpr.get("blank_flags", ""), "footprint_basis": fpr.get("basis", ""),
            "orientation_audit_source": src_kind,
            "orientation_verdict": ("not_applicable" if (r["category"] == "scenery" or r["kind"] == "r61") else au.get("verdict", "")),
            "orientation_raw_measure": ("" if r["category"] == "scenery" else au.get("verdict", "")),
            "orientation_note": ("scenery/decor: house-body orientation audit not applicable; separate decor rules" if r["category"] == "scenery" else ""),
            "orientation_error_deg": "" if au.get("error") is None else au.get("error"),
            "front_deg": "" if degs["front"] is None else round(degs["front"], 3),
            "left_deg": "" if degs["left"] is None else round(degs["left"], 3),
            "right_deg": "" if degs["right"] is None else round(degs["right"], 3),
            "r1161_texture_verdict": au.get("r1161_verdict", ""),
            "occlusion_notes": au.get("occlusion_notes", ""), "vertical": au.get("vertical", "") if isinstance(au.get("vertical"), str) else (au.get("vertical") or {}).get("verdict", ""),
            "evidence_overlay": au.get("overlay", ""),
            "day10_art01_bound": d10r.get("art01_bound_after", ""), "day10_remaining_missing": d10r.get("remaining_missing", r.get("day10_status", "")),
            "final_status": r["final_status"], "source": r["source"],
        })
    cols = list(rows[0].keys())
    outp = os.path.join(OUT, "R1162B_建筑方向审计.csv")
    with open(outp, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        for x in rows:
            w.writerow(x)
    normal = [x for x in rows if x["mode"] == "normal"]
    print("normal rows", len(normal), "verdicts", Counter(x["orientation_verdict"] for x in normal))
    print("all rows", len(rows), "verdicts", Counter(x["orientation_verdict"] for x in rows))
    by_uid = {}
    for x in normal:
        by_uid[x["sprite_uid"]] = x["orientation_verdict"]
    print("unique sprites", len(by_uid), Counter(by_uid.values()))
    # sprite-level audit file
    sp_rows = [x for x in normal]
    with open(os.path.join(OUT, "R1162B_建筑方向审计_精灵.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        for x in sp_rows:
            w.writerow(x)
    rework = make_rework(rows, new_audit, old_audit)
    print("rework rows", len(rework), Counter(x["issue_type"] for x in rework))
    with open(os.path.join(OUT, "R1162B_建筑返修清单.csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rework[0].keys()))
        w.writeheader()
        for x in rework:
            w.writerow(x)
    json.dump({"old_audit": old_audit, "summary": {"normal_rows": len(normal), "all_rows": len(rows),
              "verdicts_normal": dict(Counter(x["orientation_verdict"] for x in normal)),
              "verdicts_unique_sprite": dict(Counter(by_uid.values()))}},
              open(os.path.join(OUT, "R1162B_audit_buildings_summary.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("wrote", outp)


SPECIAL = {
    "stilt_house": ("造型/占地不匹配 + 蓝顶高瘦旧图", "4x4 逻辑占地与高瘦蓝顶主体比例失衡、屋顶/立面细节与同批 R53/R54 建筑不一致；R11.6.1 记录为蓝顶高瘦待重绘。", "高脚屋轮廓与临海架空特征", "是（全量输入重绘）"),
    "villa": ("旧图与新版水彩风格不一致", "R54 旧庭院别墅，体量 8x8 且主体占比偏低；R11.6 未在新美术批次重绘。", "双坡屋顶、独立庭院布局", "是（按 8x8 逻辑占地校准主体占比）"),
    "courtyard_house": ("旧图与新版水彩风格不一致", "R53 旧四合院，主体/院墙占比及倒角需要复核；旧朝向审计不足。", "回字院落、内院留白", "是（保留可经营内院功能）"),
    "harbor_hut": ("早期旧图，主体偏小/风格未统一", "R54 早期 4x4 渔屋，与 R59 系列同类相比细节密度低。", "滨海小屋轮廓与木栈道", "建议重绘（低优先级）"),
    "garden_cabin": ("早期旧图，风格未统一", "R54 早期 6x6 木屋，与 R59 花园住宅系列风格差异明显。", "花园木屋体块与屋顶配色", "建议重绘（低优先级）"),
}


def make_rework(rows, new_audit, old_audit):
    out = []
    seen = set()
    normal = [x for x in rows if x["mode"] == "normal"]
    # R1161 art rework (37)
    p = os.path.join(ROOT, "Tools/r1161/out/R1161_art_rework.csv")
    if os.path.exists(p):
        for r in csv.DictReader(open(p, encoding="utf-8-sig")):
            m = next((x for x in normal if x["base_id"] == r["id"] and x["orientation"] == r["orientation"] and x["variant"] == r["variant"]), None)
            if m is None:
                m = next((x for x in normal if x["base_id"] == r["id"] and x["orientation"] == r["orientation"]), None)
            if m is None:
                continue
            key = m["resource_id"]
            seen.add(key)
            out.append(dict(resource_id=m["resource_id"], name=m["name"], sprite_uid=m["sprite_uid"], sprite_path=m["sprite_path"],
                            logical="%sx%s" % (m["logical_w"], m["logical_h"]), orientation=m["orientation"], variant=m["variant"],
                            issue_type="新美术朝向/结构（" + r.get("issue_type", "") + "）", orientation_verdict=r.get("texture_verdict", ""),
                            orientation_error_deg="F=%s L=%s R=%s" % (r.get("front_deg", ""), r.get("left_deg", ""), r.get("right_deg", "")),
                            footprint_status=m["footprint_status"], blank_flags=m["blank_flags"],
                            cause="R11.6.1 实测主要墙脚线超出 3°/5° 阈值或来源冲突；原画/精灵结构线与 2:1 等距网格不一致。",
                            keep_features=r.get("required_change", "保留原建筑功能体块与门窗/屋顶主要识别特征"),
                            redraw_required="是（结构线校正或重绘）", evidence_overlay=r.get("rework_dir", m["evidence_overlay"]),
                            priority=r.get("status_cn", ""), next_round="R11.6.2-A"))
    # design decision footprints (blank bases)
    p = os.path.join(ROOT, "Tools/r1161/out/R1161_footprint_audit.csv")
    if os.path.exists(p):
        for r in csv.DictReader(open(p, encoding="utf-8-sig")):
            if r["status"] != "needs_design_decision":
                continue
            m = next((x for x in normal if x["resource_id"] == r["resource_id"]), None)
            if m is None or m["resource_id"] in seen:
                continue
            seen.add(m["resource_id"])
            out.append(dict(resource_id=m["resource_id"], name=m["name"], sprite_uid=m["sprite_uid"], sprite_path=m["sprite_path"],
                            logical="%sx%s" % (m["logical_w"], m["logical_h"]), orientation=m["orientation"], variant=m["variant"],
                            issue_type="空白底板/功能庭院设计确认", orientation_verdict=m["orientation_verdict"],
                            orientation_error_deg="F=%s L=%s R=%s" % (m["front_deg"], m["left_deg"], m["right_deg"]),
                            footprint_status=r["status_cn"], blank_flags=r["blank_flags"],
                            cause="主体填充 %.3f / 复合填充 %.3f；空白庭院为设计特征，非程序缺陷，需确认是否保留。" % (float(r["body_fill"] or 0), float(r["compound_fill"] or 0)),
                            keep_features="保留功能庭院/前院留白与入口通道",
                            redraw_required="否（方向与占地按实测通过；仅需美术确认留白是否合理）",
                            evidence_overlay=m["evidence_overlay"], priority="待设计确认", next_round="R11.6.2-A"))
    # placeholder old buildings
    annp = json.load(open(os.path.join(ROOT, "Tools/r115/out/R115_ground_annotations.json"), encoding="utf-8-sig"))["assets"]
    ph_ids = set(a["id"] for a in annp if a.get("groundShape") == "placeholder")
    for x in normal:
        if (x["base_id"] in ph_ids or "Placeholder" in x["sprite_path"]) and ("Placeholder" in x["sprite_path"] or x["source"] == "R115_retained"):
            if x["resource_id"] in seen:
                continue
            seen.add(x["resource_id"])
            out.append(dict(resource_id=x["resource_id"], name=x["name"], sprite_uid=x["sprite_uid"], sprite_path=x["sprite_path"],
                            logical="%sx%s" % (x["logical_w"], x["logical_h"]), orientation=x["orientation"], variant=x["variant"],
                            issue_type="占位图标（非正式美术）", orientation_verdict="insufficient_evidence", orientation_error_deg="",
                            footprint_status=x["footprint_status"], blank_flags=x["blank_flags"],
                            cause="仍使用占位图标，无法测量主体方向/结构。",
                            keep_features="现有正式逻辑占地与功能数值", redraw_required="是（正式原画）",
                            evidence_overlay="", priority="R11.6.2-A 必做", next_round="R11.6.2-A"))
    # eight legacy placeholder buildings (old R3 placeholder art)
    for a in annp:
        if a.get("groundShape") != "placeholder":
            continue
        rid = a["id"]
        m = next((x for x in normal if x["base_id"] == rid), None)
        out.append(dict(resource_id=rid, name=a.get("name", rid),
                        sprite_uid=a["uid"], sprite_path=a.get("file", ""),
                        logical=("%sx%s" % (m["logical_w"], m["logical_h"])) if m else "%sx%s" % (a.get("logicalW", ""), a.get("logicalH", "")),
                        orientation=str(a.get("orientation", 0)), variant=str(a.get("variant", 0) or 0),
                        issue_type="原始占位美术（8 个旧占位建筑之一）", orientation_verdict="not_applicable",
                        orientation_error_deg="", footprint_status=(m["footprint_status"] if m else ""), blank_flags=(m["blank_flags"] if m else ""),
                        cause="旧 prefab 曾使用 r3_placeholder_*.png；R11.6 已接新精灵（%s），需核对外观引用与旧占位残留。" % (m["sprite_path"] if m else "未知"),
                        keep_features="逻辑占地/功能/数值不变；保留建筑名称与类别", redraw_required="否（已接 R11.6 新图；核对旧占位引用）",
                        evidence_overlay=(m["evidence_overlay"] if m else ""), priority="R11.6.2-A 核对", next_round="R11.6.2-A"))
    # old flagged measurements
    for k, a in old_audit.items():
        if a["verdict"] in ("misaligned", "needs_art_review"):
            m = next((x for x in normal if x["sprite_uid"] == k or (x["resource_id"] == k.split("@")[0] and x["orientation"] == k.split("@o")[-1][0])), None)
            if m is not None and (m["category"] == "scenery" or m["kind"] == "r61"):
                continue
            if m is None or m["resource_id"] in seen:
                continue
            seen.add(m["resource_id"])
            out.append(dict(resource_id=m["resource_id"], name=m["name"], sprite_uid=k, sprite_path=m["sprite_path"],
                            logical="%sx%s" % (m["logical_w"], m["logical_h"]), orientation=m["orientation"], variant=m["variant"],
                            issue_type="旧图（R54/R53/早期）结构线超出阈值", orientation_verdict=a["verdict"],
                            orientation_error_deg=str(a.get("error")), footprint_status=m["footprint_status"],
                            blank_flags=m["blank_flags"], cause="旧精灵墙脚/立面结构线与 2:1 地图轴误差超阈值（>3° 或 >5°）。",
                            keep_features="原有建筑体块/屋顶/门窗识别特征", redraw_required="是（校正角度或重绘）",
                            evidence_overlay=a.get("overlay", ""), priority="R11.6.2-A 重点", next_round="R11.6.2-A"))
    # special old buildings
    for rid, (iss, cause, keep, redraw) in SPECIAL.items():
        if rid in seen:
            continue
        m = next((x for x in normal if x["resource_id"] == rid), None)
        if m is None:
            continue
        seen.add(rid)
        out.append(dict(resource_id=rid, name=m["name"], sprite_uid=m["sprite_uid"], sprite_path=m["sprite_path"],
                        logical="%sx%s" % (m["logical_w"], m["logical_h"]), orientation=m["orientation"], variant=m["variant"],
                        issue_type=iss, orientation_verdict=m["orientation_verdict"],
                        orientation_error_deg=str(m["orientation_error_deg"]), footprint_status=m["footprint_status"],
                        blank_flags=m["blank_flags"], cause=cause, keep_features=keep, redraw_required=redraw,
                        evidence_overlay=m["evidence_overlay"], priority="R11.6.2-A 重点（旧图返修）", next_round="R11.6.2-A"))
    return out


if __name__ == "__main__":
    main()
