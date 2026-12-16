# -*- coding: utf-8 -*-
"""R59 镜头计划：同机位 60 栋前后、100 栋、住宅场景、图鉴、随机种子、性能与模拟手机横屏。"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import config as C
import layoutlib as L

SHOTS = C.SHOTS


def p(path):
    return str(path).replace("\\", "/")


def layout_bounds(paths):
    xs, ys = [], []
    for path in paths:
        data = L.load_layout(Path(path))
        items = data["buildings"]
        for it in items:
            w, h = L.size_of(it["buildingName"], it.get("rotation", 0))
            x0, y0 = it["gridX"], it["gridY"]
            for gx, gy in ((x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h)):
                wx, wy = C.cell_corner_world(gx, gy)
                xs.append(wx); ys.append(wy)
    return min(xs), max(xs), min(ys), max(ys)


def fit_cam_union(paths, aspect=16 / 9, margin=1.08, up=2.0, fixed=None):
    xmin, xmax, ymin, ymax = layout_bounds(paths)
    cx = (xmin + xmax) * 0.5
    ymax_e = ymax + up
    cy = (ymin + ymax_e) * 0.5
    ortho = max((xmax - xmin) * 0.5 / aspect, (ymax_e - ymin) * 0.5) * margin
    if fixed:
        return (cx, cy, fixed)
    return (round(cx, 4), round(cy, 4), round(max(ortho, 0.5), 4))


def fit_cam(path, aspect=16 / 9, margin=1.12, up=2.0):
    return fit_cam_union([path], aspect=aspect, margin=margin, up=up)


def shot(name, layout, grid=False, dump=False, scheme="C", end="round", decor_off=False,
         stall_pad="np", ortho=None, cam=None, progress=0.25, delay=0.7, mask=False, ui=False,
         perf=False, up=2.0, margin=1.12, pick=False, save_rt=False, width=0, height=0, aspect=16 / 9):
    path = p(C.LAYOUTS / layout)
    if cam is not None:
        cx, cy, o = cam
    else:
        cx, cy, o = fit_cam(path, aspect=aspect, margin=margin, up=up)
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
    if width: s["width"] = width
    if height: s["height"] = height
    return s


def main():
    before = C.LAYOUTS / "town_60_before.json"
    after = C.LAYOUTS / "town_60_after.json"
    town_cam = fit_cam_union([before, after], margin=1.06, up=1.2)
    core = {"outDir": p(SHOTS / "core"), "shots": [
        shot("town_60_before", "town_60_before.json", cam=town_cam, grid=True, dump=True, delay=0.8),
        shot("town_60_after", "town_60_after.json", cam=town_cam, grid=True, dump=True, delay=0.8),
        shot("town_60_after_dusk", "town_60_after.json", cam=town_cam, progress=0.62, delay=0.8),
        shot("town_60_after_night", "town_60_after.json", cam=town_cam, progress=0.88, delay=0.8),
        shot("town_100", "town_100.json", grid=True, dump=True, up=1.4, margin=1.06, delay=0.8),
        shot("gallery_16_o0", "gallery_16_o0.json", grid=True, dump=True, up=1.2, margin=1.06),
        shot("gallery_16_o1", "gallery_16_o1.json", grid=True, dump=True, up=1.2, margin=1.06),
        shot("residential_district", "residential_district.json", grid=True, dump=True, up=1.5, margin=1.06),
        shot("street_side", "street_side.json", grid=True, dump=True, up=1.3, margin=1.06),
        shot("dense_residential", "dense_residential.json", grid=True, dump=True, up=1.2, margin=1.06),
        shot("garden_district", "garden_district.json", grid=True, dump=True, up=1.3, margin=1.06),
        shot("mixed_commercial", "mixed_commercial.json", grid=True, dump=True, up=1.5, margin=1.06),
        shot("edge_east_valid", "edge_east_valid.json", grid=True, dump=True, up=1.2, margin=1.1),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_core.json").write_text(json.dumps(core, ensure_ascii=False, indent=1), encoding="utf-8")
    print("core", len(core["shots"]))

    verify = {"outDir": p(SHOTS / "verify"), "shots": [
        shot("gallery_16_o0", "gallery_16_o0.json", grid=True, dump=True, pick=True, up=1.2, margin=1.06),
        shot("gallery_16_o1", "gallery_16_o1.json", grid=True, dump=True, pick=True, up=1.2, margin=1.06),
        shot("town_60_before", "town_60_before.json", cam=town_cam, dump=True, save_rt=True, delay=0.8),
        shot("town_60_after", "town_60_after.json", cam=town_cam, grid=True, dump=True, mask=True, save_rt=True, pick=True, delay=0.8),
        shot("town_100", "town_100.json", grid=True, dump=True, save_rt=True, pick=True, up=1.4, margin=1.06),
        shot("residential_district", "residential_district.json", dump=True, save_rt=True, up=1.5, margin=1.06),
        shot("street_side", "street_side.json", dump=True, save_rt=True, up=1.3, margin=1.06),
        shot("dense_residential", "dense_residential.json", dump=True, save_rt=True, up=1.2, margin=1.06),
        shot("garden_district", "garden_district.json", dump=True, save_rt=True, up=1.3, margin=1.06),
        shot("mixed_commercial", "mixed_commercial.json", dump=True, save_rt=True, up=1.5, margin=1.06),
        shot("edge_east_valid", "edge_east_valid.json", grid=True, dump=True, up=1.2, margin=1.1),
        shot("ref_r58_town60_rev", "ref_r58_town60_rev.json", dump=True, up=1.2, margin=1.06),
        shot("ref_r58_edge_snug", "ref_r58_edge_snug.json", grid=True, dump=True),
        shot("ref_r56_town60_illegal", "ref_r56_town60_illegal.json", dump=True),
        shot("ref_r56_random5602_illegal", "ref_r56_random5602_illegal.json", dump=True),
        shot("ref_r56_random5605", "ref_r56_random5605.json", dump=True),
    ], "stopPlayWhenDone": True}
    extra = {"outDir": p(SHOTS / "verify"), "shots": [
        shot("edge_east_illegal", "edge_east_illegal.json", grid=True, dump=True, up=1.2, margin=1.1),
        shot("swap_10_corner_valid", "swap_10_corner_valid.json", grid=True, dump=True, up=1.4, margin=1.08),
        shot("swap_10_overlap_illegal", "swap_10_overlap_illegal.json", grid=True, dump=True, up=1.4, margin=1.08),
        shot("tree_occlusion", "tree_occlusion.json", grid=True, dump=True, pick=True, up=1.2, margin=1.08),
        shot("town_60_before_pick", "town_60_before.json", cam=town_cam, pick=True, delay=0.8),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_extra.json").write_text(json.dumps(extra, ensure_ascii=False, indent=1), encoding="utf-8")
    (SHOTS / "plan_verify.json").write_text(json.dumps(verify, ensure_ascii=False, indent=1), encoding="utf-8")
    print("verify", len(verify["shots"]))

    seeds = {"outDir": p(SHOTS / "seeds"), "shots": [], "stopPlayWhenDone": True}
    for i in range(20):
        seed = 5601 + i
        seeds["shots"].append(shot(f"r59_random_{seed}", f"random_{seed}.json", dump=True, up=2.0, margin=1.08,
                                   delay=0.55, save_rt=True, pick=True))
    (SHOTS / "plan_seeds.json").write_text(json.dumps(seeds, ensure_ascii=False, indent=1), encoding="utf-8")
    print("seeds", len(seeds["shots"]))

    perf = {"outDir": p(SHOTS / "perf"), "shots": [
        shot("perf_town60_before", "town_60_before.json", cam=town_cam, perf=True, delay=0.8),
        shot("perf_town60_after", "town_60_after.json", cam=town_cam, perf=True, delay=0.8),
        shot("perf_town100", "town_100.json", up=1.4, margin=1.06, perf=True, delay=0.8),
        shot("perf_gallery16", "gallery_16_o0.json", up=1.2, margin=1.06, perf=True, delay=0.7),
        shot("perf_residential", "residential_district.json", up=1.5, margin=1.06, perf=True, delay=0.7),
        shot("perf_dense", "dense_residential.json", up=1.2, margin=1.06, perf=True, delay=0.7),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_perf.json").write_text(json.dumps(perf, ensure_ascii=False, indent=1), encoding="utf-8")
    print("perf", len(perf["shots"]))

    singles = {"outDir": p(SHOTS / "single"), "shots": [], "stopPlayWhenDone": True}
    for key in sorted(C.ASSETS):
        a = C.ASSETS[key]
        for st in (0, 1):
            singles["shots"].append(shot(f"single_{key}_o{st}_{a['tag']}", f"single_{key}_o{st}.json",
                                         ortho=1.45, up=1.0, margin=1.0, delay=0.5))
    (SHOTS / "plan_single.json").write_text(json.dumps(singles, ensure_ascii=False, indent=1), encoding="utf-8")
    print("single", len(singles["shots"]))

    # 模拟手机横屏 2340×1080：与桌面同世界缩放，仅加宽取景；非真实设备
    mw, mh = 2340, 1080
    mas = mw / mh
    m_gallery = fit_cam(p(C.LAYOUTS / "gallery_16_o0.json"), aspect=mas, margin=1.06, up=1.2)
    m_town = fit_cam_union([before, after], aspect=mas, margin=1.06, up=1.2)
    m_100 = fit_cam(p(C.LAYOUTS / "town_100.json"), aspect=mas, margin=1.06, up=1.4)
    mobile = {"outDir": p(SHOTS / "mobile"), "shots": [
        shot("mobile_sim_gallery16", "gallery_16_o0.json", cam=m_gallery, width=mw, height=mh, delay=0.7),
        shot("mobile_sim_town60_after", "town_60_after.json", cam=m_town, width=mw, height=mh, delay=0.8),
        shot("mobile_sim_town100", "town_100.json", cam=m_100, width=mw, height=mh, delay=0.8),
        shot("mobile_sim_residential", "residential_district.json", width=mw, height=mh, aspect=mas, up=1.5, margin=1.06, delay=0.7),
    ], "stopPlayWhenDone": True}
    (SHOTS / "plan_mobile.json").write_text(json.dumps(mobile, ensure_ascii=False, indent=1), encoding="utf-8")
    print("mobile", len(mobile["shots"]))


if __name__ == "__main__":
    main()
