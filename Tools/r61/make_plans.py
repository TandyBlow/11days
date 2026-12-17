# -*- coding: utf-8 -*-
"""R61 镜头计划：前后对比、四组场景、专项场景、拼接测试、32 项图鉴（正常 + F6）与性能。"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Tools/r61"))
sys.path.insert(0, str(ROOT / "Tools/r60"))
import config as C
import gen_layouts_r61 as G

SIM = ROOT / "_simshots/r61"
LAY = SIM / "layouts"
PLANS = SIM / "plans"
PLANS.mkdir(parents=True, exist_ok=True)
W, H = 1920, 1080


def p(x):
    return str(x).replace("\\", "/")


def cam_at(gx, gy, ortho):
    wx, wy = C.cell_corner_world(gx, gy)
    return round(wx, 4), round(wy, 4), round(ortho, 4)


def fit_cam(path, only_r61=True, margin=1.12, up=1.2):
    items = json.load(open(path, encoding="utf-8"))["buildings"]
    if only_r61:
        items = [it for it in items if it["buildingName"].startswith("r61_")]
    xs, ys = [], []
    for it in items:
        w, h = G.size_of(it["buildingName"], it.get("rotation", 0))
        x0, y0 = it["gridX"], it["gridY"]
        for gx, gy in ((x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)):
            wx, wy = C.cell_corner_world(gx, gy)
            xs.append(wx); ys.append(wy)
    xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys) + up
    cx = (xmin + xmax) * 0.5
    cy = (ymin + ymax) * 0.5
    ortho = max((xmax - xmin) * 0.5 / (16 / 9), (ymax - ymin) * 0.5) * margin
    return round(cx, 4), round(cy, 4), round(max(ortho, 0.6), 4)


def shot(name, layout, cam, grid=False, dump=False, mask=False, perf=False, progress=0.25,
         delay=0.7, save_rt=False, width=W, height=H):
    s = {"name": name, "layout": p(LAY / layout) if layout else "", "camX": cam[0], "camY": cam[1],
         "ortho": cam[2], "progress": progress, "delay": delay, "scheme": "C", "endStyle": "round",
         "width": width, "height": height}
    if grid: s["grid"] = True
    if dump: s["dump"] = True
    if mask: s["maskDump"] = True
    if perf: s["perf"] = True
    if save_rt: s["saveRoundtrip"] = True
    return s


def write(name, out, shots):
    d = {"outDir": p(SIM / "shots" / out), "stopPlayWhenDone": True, "shots": shots}
    (PLANS / name).write_text(json.dumps(d, ensure_ascii=False, indent=1), encoding="utf-8")
    print(name, len(shots))


def main():
    c60_full = (3.127, 0.878, 4.113)
    c60_plaza = (2.278, 0.446, 2.079)
    c100_full = (3.198, 1.196, 5.704)
    c60_street = cam_at(34.0, 59.0, 1.55)
    c100_street = cam_at(34.0, 59.0, 1.9)
    c_night = cam_at(31.0, 55.0, 2.5)
    write("plan_towns.json", "towns", [
        shot("town60_base_full", "town60_base.json", c60_full, dump=True, mask=True, save_rt=True, delay=1.0),
        shot("town60_base_plaza", "", c60_plaza, dump=True, delay=0.6),
        shot("town60_decor_full", "town60_decor.json", c60_full, dump=True, mask=True, save_rt=True, delay=1.0),
        shot("town60_decor_plaza", "", c60_plaza, dump=True, delay=0.6),
        shot("town60_decor_plaza_grid", "", c60_plaza, grid=True, delay=0.6),
        shot("town60_decor_street", "", c60_street, delay=0.6),
        shot("town60_decor_night", "", c_night, progress=0.85, delay=0.8),
        shot("town100_base_full", "town100_base.json", c100_full, dump=True, mask=True, save_rt=True, delay=1.0),
        shot("town100_base_plaza", "", c60_plaza, dump=True, delay=0.6),
        shot("town100_decor_full", "town100_decor.json", c100_full, dump=True, mask=True, save_rt=True, delay=1.0),
        shot("town100_decor_plaza", "", c60_plaza, dump=True, delay=0.6),
        shot("town100_decor_street", "", c100_street, delay=0.6),
        shot("town100_decor_night", "", c_night, progress=0.85, delay=0.8),
    ])
    scenes = []
    for g in ("garden", "street", "life", "courtyard"):
        path = LAY / ("group_%s.json" % g)
        c = fit_cam(path, margin=1.18, up=1.6)
        scenes.append(shot("group_%s" % g, "group_%s.json" % g, c, dump=True, delay=0.9))
        wide = cam_at(31.0, 55.0, max(c[2] * 1.5, 2.2))
        scenes.append(shot("group_%s_wide" % g, "", wide, delay=0.6))
        scenes.append(shot("group_%s_grid" % g, "", c, grid=True, delay=0.6))
    for sc in ("private_garden", "courtyard_house", "commercial_street", "park"):
        path = LAY / ("scene_%s.json" % sc)
        c = fit_cam(path, margin=1.18, up=1.8)
        scenes.append(shot("scene_%s" % sc, "scene_%s.json" % sc, c, dump=True, delay=0.9))
        scenes.append(shot("scene_%s_grid" % sc, "", c, grid=True, delay=0.6))
    c_fence = cam_at(32.0, 33.0, 3.0)
    c_wall = cam_at(44.0, 53.0, 3.0)
    scenes += [
        shot("splice_fence", "splice_fence_wall.json", c_fence, delay=1.0),
        shot("splice_fence_grid", "", c_fence, grid=True, delay=0.6),
        shot("splice_wall", "", c_wall, delay=0.6),
        shot("splice_wall_grid", "", c_wall, grid=True, delay=0.6),
    ]
    write("plan_scenes.json", "scenes", scenes)

    summary = json.load(open(SIM / "layouts_gen_summary.json", encoding="utf-8"))
    gal = summary["gallery"]
    g_shots = []
    whole = fit_cam(LAY / "gallery_32.json", margin=1.12, up=1.2)
    g_shots.append(shot("gallery_overview", "gallery_32.json", whole, dump=True, delay=1.0))
    rows = {}
    for tag in G.ALL61:
        it = gal[tag]
        rows.setdefault(it["y"], []).append((tag, it))
    for ry in sorted(rows):
        xs, ys = [], []
        for tag, it in rows[ry]:
            for gx, gy in ((it["x"], it["y"]), (it["x"] + it["w"], it["y"]), (it["x"] + it["w"], it["y"] + it["h"]), (it["x"], it["y"] + it["h"])):
                wx, wy = C.cell_corner_world(gx, gy)
                xs.append(wx); ys.append(wy)
        xmin, xmax, ymin, ymax = min(xs), max(xs), min(ys), max(ys) + 1.2
        c = (round((xmin + xmax) / 2, 4), round((ymin + ymax) / 2, 4),
             round(max((xmax - xmin) * 0.5 / (16 / 9), (ymax - ymin) * 0.5) * 1.12, 4))
        g_shots.append(shot("row_%d" % ry, "", c, delay=0.7))
    for tag in G.ALL61:
        it = gal[tag]
        c = cam_at(it["x"] + it["w"] / 2.0, it["y"] + it["h"] / 2.0, 0.72 + 0.22 * (max(it["w"], it["h"]) - 1))
        g_shots.append(shot("item_%s" % tag, "", c, delay=0.55))
        g_shots.append(shot("item_%s_f6" % tag, "", c, grid=True, delay=0.55))
    write("plan_gallery.json", "gallery", g_shots)

    perf = [
        shot("perf_town60_base", "town60_base.json", c60_full, perf=True, delay=1.2),
        shot("perf_town60_decor", "town60_decor.json", c60_full, perf=True, delay=1.2),
        shot("perf_town60_decor_plaza", "", c60_plaza, perf=True, delay=1.0),
        shot("perf_town100_base", "town100_base.json", c100_full, perf=True, delay=1.2),
        shot("perf_town100_decor", "town100_decor.json", c100_full, perf=True, delay=1.2),
        shot("perf_town100_decor_plaza", "", c60_plaza, perf=True, delay=1.0),
    ]
    write("plan_perf.json", "perf", perf)


if __name__ == "__main__":
    main()
