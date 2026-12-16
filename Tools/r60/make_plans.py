# -*- coding: utf-8 -*-
"""R60 镜头计划：按不可见道路之外的建筑包围盒取景，输出 verify/visual/seeds/perf 计划。"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C
import layoutlib as L

SHOTS = C.SHOTS


def p(path):
    return str(path).replace("\\", "/")


def fit_cam(path, aspect=16 / 9, margin=1.12, up=2.0, buildings_only=True):
    data = L.load_layout(Path(path))
    items = [it for it in data["buildings"] if not (buildings_only and it["buildingName"] == "Road_01")]
    if not items:
        items = data["buildings"]
    xs, ys = [], []
    for it in items:
        w, h = L.size_of(it["buildingName"])
        x0, y0 = it["gridX"], it["gridY"]
        for gx, gy in ((x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)):
            wx, wy = C.cell_corner_world(gx, gy)
            xs.append(wx); ys.append(wy)
    xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys)
    cx = (xmin + xmax) * 0.5
    ymax_e = ymax + up
    cy = (ymin + ymax_e) * 0.5
    ortho = max((xmax - xmin) * 0.5 / aspect, (ymax_e - ymin) * 0.5) * margin
    return round(cx, 4), round(cy, 4), round(max(ortho, 0.5), 4)


def shot(name, layout, grid=False, dump=False, scheme="C", end="round", decor_off=False,
         stall_pad="keep", ortho=None, cam=None, progress=0.25, delay=0.7, mask=False, ui=False,
         perf=False, up=None, margin=None, buildings_only=True, pick=False, save_rt=False):
    path = p(C.LAYOUTS / layout) if not str(layout).startswith("D:") and not str(layout).startswith("G:") else p(layout)
    cx, cy, o = fit_cam(path, margin=margin or 1.12, up=up if up is not None else 2.0, buildings_only=buildings_only)
    if cam is not None:
        cx, cy, o = cam
    if ortho is not None:
        o = ortho
    s = {"name": name, "layout": path, "camX": cx, "camY": cy, "ortho": o, "scheme": scheme,
         "endStyle": end, "decorOff": decor_off, "progress": progress, "delay": delay,
         "stallPad": stall_pad}
    if grid: s["grid"] = True
    if dump: s["dump"] = True
    if mask: s["maskDump"] = True
    if ui: s["ui"] = True
    if perf: s["perf"] = True
    if pick: s["pickTest"] = True
    if save_rt: s["saveRoundtrip"] = True
    return s


def main():
    verify = {"outDir": p(SHOTS / "verify"), "shots": [
        shot("gallery_16", "gallery_16.json", grid=True, dump=True, pick=True),
        shot("street_straight_r60", "street_straight_r60.json", grid=True, dump=True),
        shot("corner_shop_r60", "corner_shop_r60.json", grid=True),
        shot("workshops_r60", "workshops_r60.json"),
        shot("market_4stalls", "market_4stalls.json", grid=True, dump=True, up=0.9, margin=1.06),
        shot("market_4stalls_np", "market_4stalls.json", grid=False, up=0.9, margin=1.06, stall_pad="np", pick=True),
        shot("stalls_corner", "stalls_corner.json", grid=True),
        shot("stalls_corner_np", "stalls_corner.json", grid=False, stall_pad="np", pick=True),
        shot("stalls_plaza", "stalls_plaza.json", scheme="A", grid=True),
        shot("stalls_plaza_np", "stalls_plaza.json", scheme="A", grid=False, stall_pad="np", pick=True),
        shot("gap_before", "gap_before.json", grid=True),
        shot("gap_after", "gap_after.json", grid=True, pick=True),
        shot("mixed_block", "mixed_block.json", grid=True, dump=True),
        shot("town_60_buildings", "town_60_buildings.json", grid=True, dump=True, mask=True, up=1.2, margin=1.06),
        shot("ref_r58_town60_rev", "ref_r58_town60_rev.json", dump=True, up=1.2, margin=1.06),
        shot("ref_r58_edge_snug", "ref_r58_edge_snug.json", grid=True, dump=True),
        shot("ref_r56_town60_illegal", "ref_r56_town60_illegal.json", dump=True),
        shot("ref_r56_random5602_illegal", "ref_r56_random5602_illegal.json", dump=True),
        shot("ref_r56_random5605", "ref_r56_random5605.json", dump=True),
        shot("ref_r56_plaza_commercial", "ref_r56_plaza_commercial.json", scheme="A"),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_verify.json").write_text(json.dumps(verify, ensure_ascii=False, indent=1), encoding="utf-8")
    print("verify plan shots", len(verify["shots"]))

    visual = {"outDir": p(SHOTS / "visual"), "shots": [
        shot("home_street", "street_straight_r60.json", grid=True, dump=True, stall_pad="np", margin=1.1, up=1.9, save_rt=True),
        shot("home_market", "market_4stalls.json", up=0.9, margin=1.06, stall_pad="np", dump=True, save_rt=True),
        shot("home_town", "town_60_buildings.json", grid=True, dump=True, up=1.2, margin=1.06, stall_pad="np", save_rt=True),
        shot("gallery_16", "gallery_16.json", grid=True, dump=True, stall_pad="np", save_rt=True),
        shot("corner_shop_r60", "corner_shop_r60.json", stall_pad="np"),
        shot("workshops_r60", "workshops_r60.json", stall_pad="np"),
        shot("gap_before", "gap_before.json", stall_pad="np"),
        shot("gap_after", "gap_after.json", stall_pad="np"),
        shot("mixed_block", "mixed_block.json", grid=True, dump=True, stall_pad="np", save_rt=True),
        shot("stalls_corner", "stalls_corner.json", stall_pad="np"),
        shot("stalls_plaza", "stalls_plaza.json", scheme="A", stall_pad="np"),
        shot("ab_grass_keep", "market_4stalls.json", up=0.9, margin=1.06, stall_pad="keep"),
        shot("ab_grass_np", "market_4stalls.json", up=0.9, margin=1.06, stall_pad="np"),
        shot("ab_corner_keep", "stalls_corner.json", stall_pad="keep"),
        shot("ab_corner_np", "stalls_corner.json", stall_pad="np"),
        shot("ab_plaza_keep", "stalls_plaza.json", scheme="A", stall_pad="keep"),
        shot("ab_plaza_np", "stalls_plaza.json", scheme="A", stall_pad="np"),
        shot("ref_r58_town60_rev", "ref_r58_town60_rev.json", dump=True, up=1.2, margin=1.06, stall_pad="np"),
        shot("ref_r56_plaza_commercial", "ref_r56_plaza_commercial.json", scheme="A", stall_pad="np"),
        shot("town_dusk", "town_60_buildings.json", progress=0.62, up=1.2, margin=1.06, stall_pad="np"),
    ], "stopPlayWhenDone": True}
    for key in sorted(C.ASSETS):
        a = C.ASSETS[key]
        visual["shots"].append(shot(f"single_{key}_{a['tag']}", f"single_{key}_{a['tag']}.json",
                                    ortho=1.45, up=1.0, margin=1.0, stall_pad="np", delay=0.5))
    (SHOTS / "plan_visual.json").write_text(json.dumps(visual, ensure_ascii=False, indent=1), encoding="utf-8")
    print("visual plan shots", len(visual["shots"]))

    seeds = {"outDir": p(SHOTS / "seeds"), "shots": [], "stopPlayWhenDone": True}
    for i in range(20):
        seed = 5601 + i
        seeds["shots"].append(shot(f"r60_random_{seed}", f"random_{seed}.json", dump=True, stall_pad="np",
                                   up=1.9, margin=1.08, delay=0.55, save_rt=True, pick=True))
    (SHOTS / "plan_seeds.json").write_text(json.dumps(seeds, ensure_ascii=False, indent=1), encoding="utf-8")
    print("seeds plan shots", len(seeds["shots"]))

    perf = {"outDir": p(SHOTS / "perf"), "shots": [
        shot("perf_town", "town_60_buildings.json", up=1.2, margin=1.06, stall_pad="np", perf=True, delay=0.8),
        shot("perf_street", "street_straight_r60.json", margin=1.1, up=1.9, stall_pad="np", perf=True, delay=0.7),
        shot("perf_mixed", "mixed_block.json", stall_pad="np", perf=True, delay=0.7),
        shot("perf_market", "market_4stalls.json", up=0.9, margin=1.06, stall_pad="np", perf=True, delay=0.7),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_perf.json").write_text(json.dumps(perf, ensure_ascii=False, indent=1), encoding="utf-8")
    print("perf plan shots", len(perf["shots"]))


if __name__ == "__main__":
    main()
