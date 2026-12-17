# -*- coding: utf-8 -*-
"""独立校验器：读取 layout.json，按 R58 分区 + 道路/门向/喷泉内圈规则逐项复核。

用法: python validate_town.py <layout.json> [--zone fountain_zone.json] [--project <工程根>] [--out report.json]
"""
import argparse
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("layout")
    ap.add_argument("--zone", default=os.path.join(HERE, "fountain_zone.json"))
    ap.add_argument("--project", default=os.environ.get("R6_PROJECT_ROOT", r"D:\others\TapTapGameJam\11days_2"))
    ap.add_argument("--out", default="")
    a = ap.parse_args()
    os.environ["R6_PROJECT_ROOT"] = a.project
    os.environ["R6_FOUNTAIN_ZONE"] = a.zone
    import town_common as T
    zone = T.load_zone()
    meta = T.load_buildings()
    items = json.load(open(a.layout, encoding="utf-8"))["buildings"]
    res = T.validate(items, zone, meta, verbose=False)
    out = {
        "layout": os.path.basename(a.layout),
        "ok": res["ok"],
        "errors": res["errors"],
        "counts": res["counts"],
        "styles": res["styles"],
        "kinds": res["kinds"],
        "road": res["road"],
        "fountain": res["fountain"],
        "buildings": [{k: b[k] for k in ("name", "x", "y", "state", "w", "h", "side", "door_cell",
                                         "door_road_cell", "door_road_ok", "full_frontage",
                                         "formal_accessible", "door_reachable")} for b in res["buildings"]],
    }
    text = json.dumps(out, ensure_ascii=False, indent=1)
    if a.out:
        open(a.out, "w", encoding="utf-8").write(text)
    print(text)
    sys.exit(0 if res["ok"] else 1)


if __name__ == "__main__":
    main()
