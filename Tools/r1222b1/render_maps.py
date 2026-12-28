# -*- coding: utf-8 -*-
"""Render 2D occupancy maps from r1222b1 snapshots (roads/buildings + target road region)."""
import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import b1_lib as L  # noqa: E402

COLORS = {
    "road": (107, 107, 107), "residence": (242, 193, 78), "commerce": (228, 87, 46),
    "production": (118, 176, 65), "public": (63, 136, 197), "scenery": (164, 74, 63),
}


def cat_of(bid):
    d = L.C.config_spec("B1")[2]["by_id"].get(bid)
    return d["cat"] if d else "public"


def render(snap, out_path, scale=8, title=None):
    from PIL import Image, ImageDraw
    W, H = snap["occupancy"]["grid_w"], snap["occupancy"]["grid_h"]
    cells = snap["occupancy"]["cells"]
    cat_by_uid = {b["uid"]: cat_of(b["bid"]) for b in snap["buildings"]}
    legal = L.C.legal_cells()[2]
    m = L.baseline.load_map()
    plaza = set(L.baseline.PLAZA_CELLS)
    terrain = {0: (232, 226, 208), 1: (92, 160, 196), 2: (32, 82, 128), 3: (138, 138, 138)}
    img = Image.new("RGB", (W * scale, H * scale), (32, 82, 128))
    px = img.load()
    for y in range(H):
        for x in range(W):
            i = y * W + x
            if i not in legal:
                col = (217, 201, 163) if (x, y) in plaza else terrain.get(m.cells[i], (32, 82, 128))
            else:
                uid = cells[i]
                if uid >= 0:
                    col = COLORS.get(cat_by_uid.get(uid, "public"), (200, 200, 200))
                else:
                    col = (232, 226, 208)
            for dy in range(scale):
                for dx in range(scale):
                    px[x * scale + dx, y * scale + dy] = col
    d = ImageDraw.Draw(img)
    for x in L.TARGET_ROAD_X:
        d.rectangle([x * scale, 44 * scale, (x + 1) * scale - 1, 45 * scale - 1], outline=(255, 0, 255))
    d.rectangle([27 * scale, 52 * scale, 34 * scale + scale - 1, 59 * scale + scale - 1], outline=(0, 255, 255))
    label = "%s day=%s t=%s funds=%.2f pop=%s" % (
        title or os.path.basename(out_path), snap["day"], snap["t"], snap["money"], snap["population"])
    d.text((6, 4), label, fill=(255, 255, 255))
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    img.save(out_path)
    return out_path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=os.path.join(L.DOCS, "screens"))
    ap.add_argument("--samples", default="B_plan_01,B_plan_02,C_plan_01,C_plan_02")
    a = ap.parse_args()
    made = []
    for n in [s for s in a.samples.split(",") if s]:
        od = os.path.join(L.RAW, "real", n, "out", "r1222b1")
        if not os.path.isdir(od):
            continue
        for tag in ("day01_end", "day05_end", "final_pre_battle"):
            p = os.path.join(od, "snapshot_%s.json" % tag)
            if not os.path.exists(p):
                continue
            out = os.path.join(a.out, "map_%s_%s.png" % (n, tag))
            render(L.load_json(p), out, title="%s %s" % (n, tag))
            made.append(out)
    print("maps:", len(made))


if __name__ == "__main__":
    main()
