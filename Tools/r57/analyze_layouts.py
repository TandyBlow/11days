# -*- coding: utf-8 -*-
"""Layout metrics for R57 validation: frontage, no-road buildings, isolated roads, dead-ends, crossings."""
import sys, json
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r56"))
from gen_smoke import ROOT, SIZES, validate
import gen_layouts as _g56
SIZES.update({
    "r57_hedge_x_4x1": (4, 1), "r57_hedge_y_1x4": (1, 4),
    "r57_hedge_corner_2x2": (2, 2), "r57_planter_1x1": (1, 1),
    "r57r2_flower_shop": (5, 5), "r57r2_fish_shop": (4, 4),
    "r57r2_cafe": (4, 4), "r57r2_blue_house_6x6": (6, 6),
})

L57 = ROOT / "_simshots/r57/layouts"
L56 = ROOT / "_simshots/r56/layouts"


def analyze(path):
    d = json.loads(Path(path).read_text(encoding="utf-8"))
    items = d["buildings"]
    roads = [(b["gridX"], b["gridY"]) for b in items if b["buildingName"] == "Road_01"]
    road_cells = set()
    for x, y in roads:
        for dx in (0, 1):
            for dy in (0, 1):
                road_cells.add((x + dx, y + dy))
    nonroad = [b for b in items if b["buildingName"] != "Road_01"]
    no_road = []
    no_road_sr = []
    for b in nonroad:
        w, h = SIZES.get(b["buildingName"], (2, 2))
        x, y = b["gridX"], b["gridY"]
        adj = False
        for cy in range(y, y + h):
            for cx in range(x, x + w):
                for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                    if (nx, ny) in road_cells:
                        adj = True
        if not adj:
            no_road.append(b["buildingName"])
            nm = b["buildingName"]
            if nm.startswith("r56_") or nm.startswith("r57r2_") or nm.startswith("r54_") or nm.startswith("r53_"):
                no_road_sr.append(nm)
    rset = set(roads)
    def neigh(p):
        x, y = p
        out = []
        for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)):
            q = (x + dx, y + dy)
            if q in rset:
                out.append(q)
        return out
    seen = set(); comps = []
    for p in roads:
        if p in seen:
            continue
        st = [p]; seen.add(p); comp = []
        while st:
            u = st.pop(); comp.append(u)
            for v in neigh(u):
                if v not in seen:
                    seen.add(v); st.append(v)
        comps.append(comp)
    dead = sum(1 for p in roads if len(neigh(p)) == 1)
    cross = sum(1 for p in roads if len(neigh(p)) >= 3)
    iso = sum(1 for p in roads if len(neigh(p)) == 0)
    shops = sum(1 for b in nonroad if b["buildingName"].startswith("r56_") or b["buildingName"].startswith("r57r2_"))
    houses = sum(1 for b in nonroad if b["buildingName"].startswith("r54_") or b["buildingName"].startswith("r53_"))
    props = sum(1 for b in nonroad if b["buildingName"].startswith("r57_") or b["buildingName"].startswith("r55_"))
    errs = validate(Path(path).stem, items)
    return {
        "objects": len(items), "roadTiles": len(roads), "roadCells": len(road_cells),
        "components": len(comps), "sizes": sorted([len(c) for c in comps], reverse=True),
        "deadEnds": dead, "crossings": cross, "isolated": iso,
        "nonRoad": len(nonroad), "shops": shops, "houses": houses, "props": props,
        "noRoadBuildings": len(no_road), "noRoadNeedRoad": len(no_road_sr), "noRoadExamples": no_road_sr[:6] or no_road[:6], "invalid": len(errs),
    }


def main():
    out = {}
    names57 = sorted(p.stem for p in L57.glob("*.json"))
    for n in names57:
        out["r57:" + n] = analyze(L57 / f"{n}.json")
    names56 = ["street_straight", "street_two_rows", "street_crossroads", "mixed_block", "repeat_row",
               "town30_mixed", "town60_mixed", "plaza_commercial"] + [f"random_{s}" for s in range(5601, 5621)]
    for n in names56:
        p = L56 / f"{n}.json"
        if p.exists():
            out["r56:" + n] = analyze(p)
    (ROOT / "_simshots/r57/layout_metrics.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    for k, v in out.items():
        print(f"{k:34s} tiles={v['roadTiles']:3d} comps={v['components']} dead={v['deadEnds']:2d} cross={v['crossings']:2d} iso={v['isolated']} noRoadSR={v['noRoadNeedRoad']:2d} noRoadAll={v['noRoadBuildings']:2d} invalid={v['invalid']} shops={v['shops']} houses={v['houses']} props={v['props']}")


if __name__ == "__main__":
    main()
