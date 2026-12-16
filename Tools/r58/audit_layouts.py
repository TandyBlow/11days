# -*- coding: utf-8 -*-
"""逐组审计旧布局（town60 + 随机 5601-5620）：列出越界条目、坐标、坏格与原因。"""
import json

from config import INPUT, EVAL, GRID_W, GRID_H
from sizes import SIZES, size_of, effective_name
from zoning import get_zoning, cell_in_poly, cell_quad, point_in_poly, seg_intersect
from audit_zoning import cell_hits_poly
from config import cell_corner_world

ZONE_REASON = {
    "沙滩预留": "沙滩",
    "东侧崖岩": "东侧崖岩",
    "南侧礁石": "南侧礁石",
    "独立岩柱": "独立岩柱",
    "北侧崖脚复核": "北侧崖脚/岩面",
}


def load_layout(path):
    return json.loads(path.read_text(encoding="utf-8"))


def cell_reason(z, x, y):
    if x < 0 or y < 0 or x >= GRID_W or y >= GRID_H:
        return "超出网格"
    if z.cell_ok(x, y):
        return "可建"
    ex = z.exceptions.get((x, y))
    if ex is False:
        return "逐格例外禁止"
    if cell_hits_poly(x, y, z.flat):
        return "边缘格（完整占地跨出平地边界）"
    cs = cell_quad(x, y)
    wx = sum(c[0] for c in cs) / 4.0
    wy = sum(c[1] for c in cs) / 4.0
    for dz in z.zones:
        if dz.get("kind") == "label" and dz["name"] != "draft_flat_candidate" and point_in_poly(wx, wy, dz["points"]):
            return ZONE_REASON.get(dz["display"], dz["display"])
    return "岩礁/海水（标注区外）"


def audit_layout(z, name, data):
    items = data["buildings"]
    seen = {}
    violations = []
    for idx, it in enumerate(items):
        nm = it["buildingName"]
        try:
            w, h = size_of(nm)
        except KeyError:
            violations.append({"index": idx, "name": nm, "gridX": it["gridX"], "gridY": it["gridY"],
                               "reason": "未知条目", "badCells": []})
            continue
        x0, y0 = it["gridX"], it["gridY"]
        bad = []
        for dx in range(w):
            for dy in range(h):
                x, y = x0 + dx, y0 + dy
                r = cell_reason(z, x, y)
                if r != "可建":
                    bad.append({"x": x, "y": y, "reason": r})
                elif (x, y) in seen:
                    bad.append({"x": x, "y": y, "reason": "与 " + seen[(x, y)] + " 重叠"})
                else:
                    seen[(x, y)] = f"{nm}@{x0},{y0}"
        if bad:
            hist = {}
            for b in bad:
                hist[b["reason"]] = hist.get(b["reason"], 0) + 1
            primary = sorted(hist.items(), key=lambda kv: -kv[1])[0][0]
            violations.append({
                "index": idx, "name": nm, "effectiveName": effective_name(nm),
                "gridX": x0, "gridY": y0, "size": [w, h],
                "reason": primary, "reasonCells": hist,
                "badCells": bad,
            })
    hist = {}
    for v in violations:
        hist[v["reason"]] = hist.get(v["reason"], 0) + 1
    return {
        "name": name, "total": len(items), "violations": violations,
        "violationCount": len(violations), "violationReasons": hist,
        "badCellCount": sum(len(v["badCells"]) for v in violations),
    }


def main():
    z = get_zoning()
    files = ["r56_town60_mixed.json"] + [f"random_{s}.json" for s in range(5601, 5621)]
    out = {}
    for f in files:
        p = INPUT / f
        name = p.stem.replace("r56_", "")
        r = audit_layout(z, name, load_layout(p))
        out[name] = r
        print(f"{name:14s} total={r['total']:3d} violations={r['violationCount']:2d} badCells={r['badCellCount']:3d} reasons={r['violationReasons']}")
    (EVAL / "old_layout_audit.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    # 旧布局越界条目明细（扁平表）
    rows = []
    for name, r in out.items():
        for v in r["violations"]:
            rows.append((name, v["index"], v["name"], v["gridX"], v["gridY"], v["size"], v["reason"], len(v["badCells"])))
    (EVAL / "old_layout_violations.tsv").write_text(
        "layout\tindex\tbuilding\tgridX\tgridY\tw\th\treason\tbadCells\n" +
        "\n".join("\t".join(str(c) for c in row) for row in rows) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
