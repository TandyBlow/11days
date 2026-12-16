# -*- coding: utf-8 -*-
"""Export review data tables (UTF-8 CSV/JSON) from eval outputs."""
import csv
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from config import EVAL, REVIEW_DIR, SIM

DATA = REVIEW_DIR / "data"
DATA.mkdir(parents=True, exist_ok=True)


def load(name, default=None):
    p = EVAL / name
    if not p.exists():
        return default
    return json.load(open(p, encoding="utf-8"))


def wcsv(name, header, rows):
    with open(DATA / name, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(header)
        w.writerows(rows)


def main():
    zd = load("zoning_diff.json", {})
    oa = load("old_layout_audit.json", {})
    ra = load("revised_adjustments.json", {})
    gs = load("r58_gen_summary.json", {})
    rc = load("runtime_check.json", {})
    cal = load("calibration_points.json", {})
    ts = load("tree_sprites.json", [])
    rsh = load("real_save_hash.json", {})

    for f in ["zoning_diff.json", "old_layout_audit.json", "revised_adjustments.json", "r58_gen_summary.json",
              "runtime_check.json", "calibration_points.json", "tree_sprites.json", "real_save_hash.json"]:
        p = EVAL / f
        if p.exists():
            shutil.copy2(p, DATA / f)
    for f in ["zoning_diff.jpg", "old_layout_diff.jpg"]:
        pass

    rows = []
    for size in ["1", "2", "4", "6", "8"]:
        p = zd.get("placements", {}).get(size, {})
        rows.append([f"{size}x{size}", p.get("old", ""), p.get("new", ""), (p.get("new", 0) - p.get("old", 0)) if p else ""])
    wcsv("placement_counts.csv", ["建筑占地", "旧中心点判定可放数", "R58完整逐格可放数", "差值"], rows)

    vrows = []
    for layout, info in oa.items():
        for v in info.get("violations", []):
            rc_txt = ";".join(f"{k}:{n}" for k, n in v.get("reasonCells", {}).items())
            vrows.append([layout, v["index"], v["name"], v.get("effectiveName", v["name"]), v["gridX"], v["gridY"],
                          f'{v["size"][0]}x{v["size"][1]}', v["reason"], len(v.get("badCells", [])), rc_txt])
    wcsv("old_layout_violations.csv",
         ["布局", "序号", "建筑ID", "R58生效ID", "格X", "格Y", "占地", "主原因", "越界格数", "逐格原因"], vrows)

    arows = []
    for layout, info in ra.items():
        for a in info.get("adjustments", []):
            frm = a.get("from") or [a.get("fromGridX"), a.get("fromGridY")]
            to = a.get("to")
            act = "移动" if to else "移除(无合法替代)"
            arows.append([layout, a.get("index"), a.get("name"), act, frm[0], frm[1], (to[0] if to else ""), (to[1] if to else ""),
                          a.get("worldShift", ""), a.get("reason", ""), a.get("badCells", ""), a.get("reasonDetail", "")])
    wcsv("revised_adjustments.csv",
         ["布局", "序号", "建筑ID", "处理", "原X", "原Y", "新X", "新Y", "世界位移", "越界原因", "越界格数", "说明"], arows)

    diags = rc.get("diags", {})
    srows = []
    for layout, info in oa.items():
        rev_key = layout + "_rev"
        rv = ra.get(rev_key, {})
        seed_diag = diags.get("seeds/_diag_r58_" + layout, {}) if layout.startswith("random_") else diags.get("visual/_diag_home_r58_town60_rev", {})
        fresh = gs.get(layout, {})
        bad = sum(len(v.get("badCells", [])) for v in info.get("violations", []))
        srows.append([
            layout, info.get("total", ""), len(info.get("violations", [])), bad,
            rv.get("revisedEntries", ""), len([a for a in rv.get("adjustments", []) if a.get("to")]),
            len(rv.get("unplaced", [])), rv.get("recheckViolations", ""),
            seed_diag.get("rejected", ""), seed_diag.get("placed", ""),
            fresh.get("total", ""), fresh.get("r58Trees", ""), fresh.get("oldPine", ""), fresh.get("violations", ""),
        ])
    wcsv("layout_summary.csv",
         ["布局", "原条目数", "旧越界条目", "旧越界格", "修正后条目", "移动条目", "无法安置条目", "修正副本复测违规",
          "R58实机读入拒绝", "R58实机落位", "R58新随机条目", "新随机新树数", "新随机旧松数", "新随机违规"],
         srows)

    frows = []
    for k, g in gs.items():
        sp = ";".join(f"{a}:{b}" for a, b in sorted(g.get("species", {}).items()))
        frows.append([k, g.get("seed"), g.get("total"), g.get("r58Trees"), g.get("oldPine"), g.get("violations"), g.get("badCells"), sp])
    wcsv("fresh_random_summary.csv", ["布局", "种子", "总条目", "R58新树", "旧松树", "违规条目", "违规格", "新树种类"], frows)

    crows = []
    for p in cal.get("points", []):
        crows.append([p["id"], p["name"], p["kind"], p["grid"][0], p["grid"][1], p["world"][0], p["world"][1],
                      p["labelZone"], p["inFlat"], p["buildable"], p["note"]])
    wcsv("calibration_points.csv", ["编号", "检查点", "类别", "格X", "格Y", "世界X", "世界Y", "标注区", "菱形完整在flat_grass", "R58可建", "说明"], crows)

    trows = []
    for t in ts:
        trows.append([t["tag"], t["display"], t["size"][0], t["size"][1], t["source"], t["targetWorldHeight"], t["worldHeight"],
                      t["worldWidth"], t["scale"], t["contact"][0], t["contact"][1], t["residuePixelsRemoved"], t["clipped"]])
    wcsv("tree_sprites.csv", ["ID", "名称", "占地W", "占地H", "原画", "目标世界高", "实际世界高", "实际世界宽",
                              "缩放", "树干触点X", "树干触点Y", "清除残色像素", "画布裁切(透明边)"], trows)

    summary = {
        "zoning": {k: zd.get(k) for k in ["old_polygon_vertices", "old_polygon_fullcell_equivalent", "new_polygon_vertices",
                                          "old_buildable_center", "new_buildable_fullcell", "added", "removed",
                                          "added_reasons", "removed_reasons", "placements",
                                          "area_old_polygon_world2", "area_new_polygon_world2"]},
        "runtimeMask": rc.get("mask"),
        "reject": rc.get("reject"),
        "compat": {k: rc.get("compat", {}).get(k) for k in ["oldPineInjected", "oldPinePlaced", "roundCount", "allPineCoordsMappedToRound",
                                                            "placed", "entries", "lastRejected", "treesTotal", "treesWithVisual",
                                                            "treesWithShadow", "species"]},
        "calibration": {k: cal.get(k) for k in ["total", "negative", "positiveEdge", "positiveException", "allConsistent"]},
        "realSave": rsh,
    }
    json.dump(summary, open(DATA / "summary.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("tables written to", DATA, "files", len(list(DATA.iterdir())))


if __name__ == "__main__":
    main()
