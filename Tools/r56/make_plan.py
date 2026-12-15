# -*- coding: utf-8 -*-
"""Build the R56 evidence shot plan (layouts, weather, distances, paving A/B, singles)."""
import glob, json, math, os, re
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
LAY = ROOT / "_simshots/r56/layouts"
OUT = ROOT / "_simshots/r56/final"
PLAN = ROOT / "_simshots/r56/plan_final.json"

EX = (0.1414, 0.0707)
EY = (-0.1414, 0.0707)
ORIGIN = (-0.1966, -0.3967)  # world corner of grid (17,60)
BB = {
    "r56_flower_shop": [262, 430, 976, 1152],
    "r56_cafe": [311, 449, 883, 1153],
    "r56_fish_shop": [317, 480, 900, 1152],
    "r56_fruit_shop": [314, 548, 886, 1153],
    "r56_grocery": [309, 461, 881, 1152],
    "r56_bookstore": [314, 332, 886, 1153],
}


def load_sizes():
    m = {}
    for pat in ["Assets/Resources/*/Buildings/*.asset", "Assets/Data/*.asset", "Assets/Data/Buildings/*.asset"]:
        for f in glob.glob(str(ROOT / pat)):
            txt = open(f, encoding="utf-8", errors="ignore").read()
            w = re.search(r"width:\s*(\d+)", txt)
            h = re.search(r"height:\s*(\d+)", txt)
            if w and h:
                m[Path(f).stem] = (int(w.group(1)), int(h.group(1)))
    return m


SIZES = load_sizes()


def world(gx, gy):
    dx, dy = gx - 17.0, gy - 60.0
    return (ORIGIN[0] + dx * EX[0] + dy * EY[0], ORIGIN[1] + dx * EX[1] + dy * EY[1])


def layout_bbox(path):
    d = json.loads(Path(path).read_text(encoding="utf-8"))
    xs, ys = [], []
    for b in d["buildings"]:
        name = b["buildingName"]
        w, h = SIZES.get(name, (2, 2))
        x, y = b["gridX"], b["gridY"]
        for cx, cy in ((x, y), (x + w, y), (x, y + h), (x + w, y + h)):
            wx, wy = world(cx, cy)
            xs.append(wx); ys.append(wy)
    return min(xs), max(xs), min(ys), max(ys)


def fit_cam(path, min_ortho=1.1, margin=1.10, extra_top=1.25):
    x0, x1, y0, y1 = layout_bbox(path)
    x0 -= 0.45; x1 += 0.45; y0 -= 0.25; y1 += extra_top
    w, h = x1 - x0, y1 - y0
    ortho = max(min_ortho, w / (2 * 16 / 9), h / 2) * margin
    return (x0 + x1) / 2, (y0 + y1) / 2, ortho


def shot(name, layout, camX, camY, ortho, progress=0.25, **kw):
    s = {"name": name, "layout": str(Path(layout).resolve()), "ortho": round(ortho, 3),
         "camX": round(camX, 4), "camY": round(camY, 4), "progress": progress,
         "paving": 1, "delay": 0.55}
    s.update(kw)
    return s


def main():
    shots = []
    lay = lambda n: LAY / f"{n}.json"

    # --- hero street: day/dusk/night x close/normal/island ---
    sx, sy, so = fit_cam(lay("street_straight"))
    print("street_straight fit:", round(sx, 3), round(sy, 3), round(so, 3))
    times = [("day", 0.25), ("dusk", 0.68), ("night", 0.86)]
    for tname, prog in times:
        shots.append(shot(f"street_close_{tname}", lay("street_straight"), 3.69, 0.88, 1.35, prog))
        shots.append(shot(f"street_normal_{tname}", lay("street_straight"), sx, sy, so, prog, dump=(tname == "day")))
        shots.append(shot(f"street_island_{tname}", lay("street_straight"), 3.87, 0.61, 6.8, prog))
    shots.append(shot("street_normal_day_ui", lay("street_straight"), sx, sy, so, 0.25, ui=True))
    shots.append(shot("street_normal_day_grid", lay("street_straight"), sx, sy, so, 0.25, grid=True))

    # --- R54/R56 unified scale reference ---
    scx, scy, sco = fit_cam(lay("scale_reference"))
    print("scale_reference fit:", round(scx, 3), round(scy, 3), round(sco, 3))
    shots.append(shot("scale_reference", lay("scale_reference"), scx, scy, sco, 0.25, dump=True))
    shots.append(shot("scale_reference_close", lay("scale_reference"), *world(42, 50), 1.85, 0.25, grid=True))

    # --- paving A/B ---
    shots.append(shot("paving_A_normal", lay("street_straight"), sx, sy, so, 0.25, paving=0))
    shots.append(shot("paving_B_normal", lay("street_straight"), sx, sy, so, 0.25, paving=1))
    shots.append(shot("paving_A_close", lay("street_straight"), 3.69, 0.88, 1.35, 0.25, paving=0))
    shots.append(shot("paving_B_close", lay("street_straight"), 3.69, 0.88, 1.35, 0.25, paving=1))

    # --- other required layouts ---
    for n in ["street_two_rows", "street_crossroads", "mixed_block", "repeat_row", "town30_mixed", "town60_mixed",
              "gallery_orientations", "gallery_variants", "occlusion_r56"]:
        cx, cy, o = fit_cam(lay(n))
        print(n, "fit:", round(cx, 2), round(cy, 2), round(o, 2))
        shots.append(shot(f"layout_{n}", lay(n), cx, cy, o, 0.25, dump=True))

    # plaza commercial centre day/dusk/night
    cx, cy, o = fit_cam(lay("plaza_commercial"))
    print("plaza_commercial fit:", round(cx, 2), round(cy, 2), round(o, 2))
    for tname, prog in times:
        shots.append(shot(f"plaza_commercial_{tname}", lay("plaza_commercial"), cx, cy, o, prog, dump=(tname == "day")))
    shots.append(shot("plaza_commercial_day_ui", lay("plaza_commercial"), cx, cy, o, 0.25, ui=True))

    # --- 20 random layouts (unfiltered) ---
    for i in range(5601, 5621):
        n = f"random_{i}"
        cx, cy, o = fit_cam(lay(n))
        shots.append(shot(f"layout_{n}", lay(n), cx, cy, o, 0.25, dump=True))

    # --- singles: day + F6 grid + zoom ---
    for tag, bbox in BB.items():
        lname = f"single_{tag}"
        cx, cy, o = fit_cam(lay(lname), min_ortho=1.05)
        shots.append(shot(f"single_{tag}", lay(lname), cx, cy, o, 0.25, grid=True, dump=True))
        d = json.loads(lay(lname).read_text(encoding="utf-8"))
        b = [x for x in d["buildings"] if x["buildingName"].startswith("r56_")][0]
        rx, ry = world(b["gridX"], b["gridY"])
        x0, y0, x1, y1 = bbox
        ox = ((x0 + x1) / 2 - 600) / 500.0
        oy = ((1200 - (y0 + y1) / 2) - 50) / 500.0
        shots.append(shot(f"single_{tag}_zoom", lay(lname), rx + ox, ry + oy, 0.62, 0.25))

    plan = {"outDir": str(OUT.resolve()), "shots": shots, "stopPlayWhenDone": True}
    PLAN.write_text(json.dumps(plan, ensure_ascii=False, indent=1), encoding="utf-8")
    print("shots", len(shots), "->", PLAN)


if __name__ == "__main__":
    main()
