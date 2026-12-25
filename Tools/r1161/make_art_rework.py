# -*- coding: utf-8 -*-
"""R11.6.1: merge orientation audit + blank-base decisions into art rework CSV."""
import csv
import json
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(HERE, "out")

BLANK_DECISIONS = {
    "clinic": ("accepted_by_design", "诊所门前留白供排队/担架通行，R11.6.1 人工确认接受"),
    "r59_flower_vine_cabin": ("accepted_by_design", "花藤小屋庭院留白属于设计用途，R11.6.1 人工确认接受"),
    "r60_clock_shop": ("art_rework", "钟表铺底板留白无功能用途，需返修"),
    "r60_instrument_shop": ("art_rework", "乐器铺底板留白无功能用途，需返修"),
    "r60_wine_bar": ("art_rework", "酒馆底板留白无功能用途，需返修"),
}


def manifest_map():
    m = {}
    with open(os.path.join(ROOT, "Tools", "r116", "out", "R116_asset_manifest.csv"), encoding="utf-8-sig") as f:
        for r in csv.DictReader(f):
            key = (r["resource_id"], r["orientation"], r["variant"])
            m[key] = r["sprite_path"]
    return m


def parse_uid(uid):
    body = uid.split("_", 1)[1]
    mt = re.match(r"^(.*?)(?:_(v\d+))?_o([01])$", body)
    return mt.group(1), mt.group(3), mt.group(2) or ""


def main():
    man = manifest_map()
    rows = list(csv.DictReader(open(os.path.join(OUT, "R1161_orientation_audit.csv"), encoding="utf-8-sig")))
    out = []
    for r in rows:
        v = r["texture_verdict"]
        if v not in ("misaligned", "needs_art_review"):
            continue
        rid, orient, var = parse_uid(r["uid"])
        sprite = man.get((rid, orient, var), "")
        edges = []
        for e in ("front", "left", "right"):
            if r[e + "_verdict"] in ("misaligned", "needs_art_review"):
                edges.append("%s=%s(%s)" % (e, r[e + "_verdict"], r[e + "_deg"] or "conflict"))
        status = "art_rework" if v == "misaligned" else "art_review_needed"
        change = ("按等距 2:1 地图轴重绘/校正墙脚线（%s）；人工复核叠加图后确定" % ",".join(edges)) if v == "misaligned" \
            else ("三种测量方法冲突（%s），需人工查看叠加图确认是否返修" % ",".join(edges))
        out.append({"uid": r["uid"], "id": rid, "batch": r["batch"], "orientation": orient, "variant": var,
                    "sprite_path": sprite, "issue_type": "朝向未对齐" if v == "misaligned" else "朝向测量冲突",
                    "texture_verdict": v, "front_deg": r["front_deg"], "left_deg": r["left_deg"],
                    "right_deg": r["right_deg"], "status": status, "status_cn": "美术返修" if status == "art_rework" else "待人工艺术复核",
                    "evidence": r["evidence"], "required_change": change,
                    "rework_dir": "R11.6.1_美术返修输入/" + rid})
    for rid, (st, note) in BLANK_DECISIONS.items():
        out.append({"uid": "", "id": rid, "batch": "", "orientation": "", "variant": "", "sprite_path": "",
                    "issue_type": "空白铺装底板", "texture_verdict": "", "front_deg": "", "left_deg": "", "right_deg": "",
                    "status": st, "status_cn": "已接受（设计用途）" if st == "accepted_by_design" else "美术返修",
                    "evidence": note, "required_change": "无需返修" if st == "accepted_by_design" else "缩小或取消无功能纯铺装底板，使主体/入口占据设计用地",
                    "rework_dir": ""})
    path = os.path.join(OUT, "R1161_art_rework.csv")
    cols = ["uid", "id", "batch", "orientation", "variant", "sprite_path", "issue_type", "texture_verdict",
            "front_deg", "left_deg", "right_deg", "status", "status_cn", "evidence", "required_change", "rework_dir"]
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=cols)
        w.writeheader()
        w.writerows(out)
    print("rows", len(out), "art_rework", sum(1 for x in out if x["status"] == "art_rework"),
          "review", sum(1 for x in out if x["status"] == "art_review_needed"),
          "accepted", sum(1 for x in out if x["status"] == "accepted_by_design"))


if __name__ == "__main__":
    main()
