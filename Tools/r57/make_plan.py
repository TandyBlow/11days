# -*- coding: utf-8 -*-
"""Generate R57 shot plans (same cameras as R56 for side-by-side comparisons)."""
import sys, json, argparse
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r54"))
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "r56"))
from gen_smoke import ROOT, corner_world, SIZES

OUT = ROOT / "_simshots/r57"
L56 = ROOT / "_simshots/r56/layouts"
L57 = OUT / "layouts"
OUT.mkdir(parents=True, exist_ok=True)


def fit_cam(path, min_ortho=1.1, margin=1.10, extra_top=1.25):
    d = json.loads(Path(path).read_text(encoding="utf-8"))
    xs, ys = [], []
    for b in d["buildings"]:
        w, h = SIZES.get(b["buildingName"], (2, 2))
        x, y = b["gridX"], b["gridY"]
        for cx, cy in ((x, y), (x + w, y), (x, y + h), (x + w, y + h)):
            wx, wy = corner_world(cx, cy)
            xs.append(wx); ys.append(wy)
    x0, x1, y0, y1 = min(xs) - 0.45, max(xs) + 0.45, min(ys) - 0.25, max(ys) + extra_top
    w, h = x1 - x0, y1 - y0
    ortho = max(min_ortho, w / (2 * 16 / 9), h / 2) * margin
    return round((x0 + x1) / 2, 4), round((y0 + y1) / 2, 4), round(ortho, 3)


def r56_cams():
    p = json.loads((ROOT / "_simshots/r56/plan_final.json").read_text(encoding="utf-8"))
    cams = {}
    for s in p["shots"]:
        lay = Path(s.get("layout", "")).stem
        if not lay:
            continue
        key = s["name"]
        cams.setdefault(lay, {})[key] = (s.get("camX", 0), s.get("camY", 0), s.get("ortho", 4.4))
    return cams


def shot(name, layout, cam, ortho, scheme="C", end="round", progress=0.25, grid=False, ui=False, dump=False, perf=False, decor_off=False, delay=0.6):
    return {"name": name, "layout": Path(layout).as_posix(), "camX": cam[0], "camY": cam[1], "ortho": ortho,
            "scheme": scheme, "endStyle": end, "progress": progress, "grid": grid, "ui": ui, "dump": dump,
            "perf": perf, "decorOff": decor_off, "delay": delay}


def build_visual():
    rc = r56_cams()
    S = str(L56 / "street_straight.json")
    shots = []
    # concept-frame triple compare + schemes + end styles
    shots.append(shot("street_normal_day", S, (4.7524, 1.2345), 2.458, dump=True))
    shots.append(shot("street_scheme_B", S, (4.7524, 1.2345), 2.458, scheme="B"))
    shots.append(shot("street_scheme_A", S, (4.7524, 1.2345), 2.458, scheme="A", dump=True))
    shots.append(shot("street_end_chamfer", S, (4.7524, 1.2345), 2.458, end="chamfer"))
    shots.append(shot("street_close_day", S, (3.69, 0.88), 1.35))
    shots.append(shot("street_island_day", S, (3.87, 0.61), 6.8))
    shots.append(shot("street_normal_day_grid", S, (4.7524, 1.2345), 2.458, grid=True))
    shots.append(shot("street_normal_dusk", S, (4.7524, 1.2345), 2.458, progress=0.62))
    shots.append(shot("street_normal_night", S, (4.7524, 1.2345), 2.458, progress=0.85))
    # R57 new layouts
    for nm, tag in [("street_straight_decorated", "decorated"), ("single_row_shop", "single_row"), ("wide3_street", "wide3"),
                    ("double_row_shared", "double_row"), ("residential_lane", "residential"), ("street_L", "L"),
                    ("street_T", "T"), ("street_U", "U"), ("mixed_block_decor", "mixed_decor")]:
        p = L57 / (nm + ".json")
        camx, camy, ortho = fit_cam(p)
        shots.append(shot(f"{tag}_normal", p, (camx, camy), ortho, dump=True))
    shots.append(shot("decorated_close", L57 / "street_straight_decorated.json", (3.69, 0.88), 1.35))
    shots.append(shot("decorated_island", L57 / "street_straight_decorated.json", (3.87, 0.61), 6.8))
    shots.append(shot("decorated_night", L57 / "street_straight_decorated.json", (4.7524, 1.2345), 2.458, progress=0.85))
    dc = fit_cam(L57 / "double_row_shared.json", margin=0.62)
    shots.append(shot("double_row_close", L57 / "double_row_shared.json", (dc[0], dc[1]), dc[2]))
    uc = fit_cam(L57 / "street_U.json", margin=0.65)
    shots.append(shot("U_close", L57 / "street_U.json", (uc[0], uc[1]), uc[2]))
    # reuse R56 layouts with same cameras
    reuse = [("street_two_rows", "layout_street_two_rows"), ("street_crossroads", "layout_street_crossroads"),
             ("mixed_block", "layout_mixed_block"), ("repeat_row", "layout_repeat_row"),
             ("town30_mixed", "layout_town30_mixed"), ("town60_mixed", "layout_town60_mixed")]
    for lay, key in reuse:
        if key in rc.get(lay, {}):
            cx, cy, o = rc[lay][key]
            shots.append(shot(f"r56_{key.replace('layout_', '')}", L56 / (lay + ".json"), (cx, cy), o, dump=True))
    # plaza
    pc = rc.get("plaza_commercial", {}).get("plaza_commercial_day")
    if pc:
        for tag, prog in (("day", 0.25), ("dusk", 0.62), ("night", 0.85)):
            shots.append(shot(f"plaza_{tag}", L56 / "plaza_commercial.json", (pc[0], pc[1]), pc[2], progress=prog, dump=(tag == "day")))
    return shots


def build_random():
    rc = r56_cams()
    shots = []
    for i in range(20):
        seed = 5601 + i
        lay = f"random_{seed}"
        key = f"layout_random_{seed}"
        cx, cy, o = rc[lay][key]
        shots.append(shot(f"random_{seed}", L56 / (lay + ".json"), (cx, cy), o, dump=True, delay=0.45))
    return shots


def build_routes():
    shots = []
    for tag, lay in [("route1", L57 / "route1_street.json"), ("route2", L57 / "route2_street.json")]:
        if not lay.exists():
            continue
        camx, camy, ortho = fit_cam(lay)
        shots.append(shot(f"{tag}_normal", lay, (camx, camy), ortho, dump=True))
        camx, camy, ortho = fit_cam(lay, margin=0.62)
        shots.append(shot(f"{tag}_close", lay, (camx, camy), ortho))
    return shots


def build_perf():
    rc = r56_cams()
    S = L56 / "street_straight.json"
    D = L57 / "street_straight_decorated.json"
    shots = [
        shot("perf_street_A", S, (4.7524, 1.2345), 2.458, scheme="A", perf=True, delay=0.4),
        shot("perf_street_B", S, (4.7524, 1.2345), 2.458, scheme="B", perf=True, delay=0.4),
        shot("perf_street_C", S, (4.7524, 1.2345), 2.458, scheme="C", perf=True, delay=0.4),
        shot("perf_street_C_nodecor", S, (4.7524, 1.2345), 2.458, scheme="C", decor_off=True, perf=True, delay=0.4),
        shot("perf_decorated_C", D, (4.7524, 1.2345), 2.458, scheme="C", perf=True, delay=0.4),
    ]
    for tag, lay, key in [("town60", "town60_mixed", "layout_town60_mixed"), ("street_two_rows", "street_two_rows", "layout_street_two_rows")]:
        if key in rc.get(lay, {}):
            cx, cy, o = rc[lay][key]
            for sch in ("A", "C"):
                shots.append(shot(f"perf_{tag}_{sch}", L56 / (lay + ".json"), (cx, cy), o, scheme=sch, perf=True, delay=0.4))
    return shots


def build_ui():
    rc = r56_cams()
    S = L56 / "street_straight.json"
    D = L57 / "street_straight_decorated.json"

    def u(name, layout, cam, ortho, prog=0.25):
        s = shot(name, layout, cam, ortho, progress=prog, delay=0.8)
        s["ui"] = True
        return s

    shots = [
        u("ui_street_normal", S, (4.7524, 1.2345), 2.458),
        u("ui_street_close", S, (3.69, 0.88), 1.35),
    ]
    cx, cy, o = fit_cam(D)
    shots.append(u("ui_street_decorated", D, (cx, cy), o))
    cx, cy, o = fit_cam(L57 / "route2_street.json")
    shots.append(u("ui_route2", L57 / "route2_street.json", (cx, cy), o))
    key = "layout_random_5601"
    if "random_5601" in rc and key in rc["random_5601"]:
        cx, cy, o = rc["random_5601"][key]
        shots.append(u("ui_random_5601", L56 / "random_5601.json", (cx, cy), o))
    pc = rc.get("plaza_commercial", {}).get("plaza_commercial_day")
    if pc:
        shots.append(u("ui_plaza", L56 / "plaza_commercial.json", (pc[0], pc[1]), pc[2]))
    return shots


def build_validation():
    shots = []
    G = L57 / "r57_mask_gallery.json"
    if G.exists():
        cx, cy, o = fit_cam(G, margin=1.06)
        shots.append(shot("val_mask_gallery", G, (cx, cy), o, dump=True, delay=0.5))
    F = L57 / "r57_road_field.json"
    if F.exists():
        cx, cy, o = fit_cam(F, margin=1.06)
        shots.append(shot("val_road_field", F, (cx, cy), o, dump=True, delay=0.5))
        shots.append(shot("val_road_field_close", F, (cx, cy), max(1.0, o * 0.42), delay=0.5))
    return shots


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out-dir", default=str(OUT / "final"))
    ap.add_argument("--which", default="visual,random,routes")
    ap.add_argument("--name", default="plan_visual.json")
    args = ap.parse_args()
    which = args.which.split(",")
    shots = []
    if "visual" in which:
        shots += build_visual()
    if "random" in which:
        shots += build_random()
    if "routes" in which:
        shots += build_routes()
    if "perf" in which:
        shots += build_perf()
    if "ui" in which:
        shots += build_ui()
    if "validation" in which:
        shots += build_validation()
    plan = {"outDir": Path(args.out_dir).as_posix(), "shots": shots, "stopPlayWhenDone": True}
    p = OUT / args.name
    p.write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("plan", p, "shots=", len(shots))


if __name__ == "__main__":
    main()
