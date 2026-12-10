# -*- coding: utf-8 -*-
"""R2.1：按 R0/v2 标注把 MoGe 点云分层，导出各类点云、统计与标注叠加图。"""
import json
import os

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
V2 = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "v2")
V3 = os.path.join(ROOT, "ArtSource", "R45Evidence", "R0", "v3")
ANNO = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "structures_20261210.json")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
os.makedirs(R21, exist_ok=True)
os.makedirs(EVID, exist_ok=True)

CLASSES = ["sea", "beach", "ground", "cliff", "vegetation", "buildings", "trees", "fields", "shore_rock"]
IDS = {k: i for i, k in enumerate(CLASSES)}
COLORS = {  # RGB
    "sea": (63, 169, 245), "beach": (245, 215, 110), "ground": (122, 193, 67),
    "cliff": (176, 122, 90), "vegetation": (46, 125, 50), "buildings": (231, 76, 60),
    "trees": (27, 94, 32), "fields": (212, 160, 23), "shore_rock": (150, 90, 60),
}


def poly_mask(shape, pts):
    m = np.zeros(shape, np.uint8)
    cv2.fillPoly(m, [np.asarray(pts, np.int32)], 1)
    return m.astype(bool)


def write_ply(path, pts, cols):
    rec = np.empty(len(pts), dtype=[("x", "<f4"), ("y", "<f4"), ("z", "<f4"),
                                    ("red", "u1"), ("green", "u1"), ("blue", "u1")])
    rec["x"], rec["y"], rec["z"] = pts[:, 0], pts[:, 1], pts[:, 2]
    rec["red"], rec["green"], rec["blue"] = cols[:, 0], cols[:, 1], cols[:, 2]
    header = ("ply\nformat binary_little_endian 1.0\nelement vertex %d\n"
              "property float x\nproperty float y\nproperty float z\n"
              "property uchar red\nproperty uchar green\nproperty uchar blue\nend_header\n" % len(pts))
    with open(path, "wb") as f:
        f.write(header.encode())
        rec.tofile(f)


def main():
    pts = np.load(os.path.join(MOG, "points.npz"))["points"].astype(np.float64)
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    img = cv2.cvtColor(cv2.imread(SRC), cv2.COLOR_BGR2RGB)
    h, w = mask.shape
    assert pts.shape[:2] == (h, w)

    with open(os.path.join(EVID, "..", "R2", "r2_meta.json"), encoding="utf-8") as f:
        meta = json.load(f)
    n = np.asarray(meta["plane_camera_coords"]["n"])
    d = float(meta["plane_camera_coords"]["d"])

    island = cv2.imread(os.path.join(V2, "mask_island_final.png"), 0) > 127
    beach = cv2.imread(os.path.join(V2, "mask_beach_final.png"), 0) > 127
    rock = cv2.imread(os.path.join(V3, "mask_rock.png"), 0) > 127
    veg = cv2.imread(os.path.join(V3, "mask_veg.png"), 0) > 127
    buildable = cv2.imread(os.path.join(V3, "mask_buildable.png"), 0) > 127

    with open(os.path.join(V3, "regions_v3.json"), encoding="utf-8") as f:
        v3 = json.load(f)
    with open(ANNO, encoding="utf-8") as f:
        anno = json.load(f)

    shore = np.zeros((h, w), bool)
    for r in v3["rock_faces"]:
        if r["id"].startswith("shore_rock"):
            shore |= poly_mask((h, w), r["points"])
    cliff = rock & ~shore

    buildings = np.zeros((h, w), bool)
    for b in anno["buildings"]:
        buildings |= poly_mask((h, w), b["points"])
    fields = np.zeros((h, w), bool)
    for fd in anno["fields"]:
        fields |= poly_mask((h, w), fd["points"])
    trees = np.zeros((h, w), bool)
    yy, xx = np.mgrid[0:h, 0:w]
    for t in anno["trees"]:
        trees |= ((xx - t["cx"]) ** 2 + (yy - t["cy"]) ** 2) <= t["r"] ** 2

    lab = np.full((h, w), 255, np.uint8)

    def assign(sel, cid):
        lab[sel & (lab == 255)] = cid

    land = mask & island
    assign(mask & ~island, IDS["sea"])
    assign(land & cliff, IDS["cliff"])
    assign(land & shore, IDS["shore_rock"])
    assign(land & veg, IDS["vegetation"])
    assign(land & buildings, IDS["buildings"])
    assign(land & trees, IDS["trees"])
    assign(land & fields, IDS["fields"])
    assign(land & beach, IDS["beach"])
    assign(land, IDS["ground"])

    Z = pts @ n + d
    sub = np.zeros((h, w), bool)
    sub[::2, ::2] = True

    stats = {"plane": {"n": n.tolist(), "d": d}, "classes": {}}
    for name in CLASSES:
        cid = IDS[name]
        sel = (lab == cid) & sub
        npts = int(((lab == cid) & mask).sum())
        zz = Z[sel]
        stats["classes"][name] = {
            "points": npts,
            "pixels_stride2": int(sel.sum()),
            "z_p01": round(float(np.percentile(zz, 1)), 4) if len(zz) else None,
            "z_p50": round(float(np.percentile(zz, 50)), 4) if len(zz) else None,
            "z_p99": round(float(np.percentile(zz, 99)), 4) if len(zz) else None,
        }
        if len(zz) == 0:
            continue
        flip = np.array([1.0, -1.0, -1.0])
        ys, xs = np.nonzero(sel)
        write_ply(os.path.join(R21, "pc_%s.ply" % name),
                  pts[ys, xs] * flip, img[ys, xs])

    # buildable areas info
    bsel = land & buildable & ~(rock | veg | buildings | trees | fields)
    stats["buildable"] = {
        "points": int((bsel & mask).sum()),
        "z_p50": round(float(np.percentile(Z[bsel & mask], 50)), 4) if (bsel & mask).any() else None,
    }
    stats["unlabeled_valid"] = int(((lab == 255) & mask).sum())

    np.savez_compressed(os.path.join(R21, "labels.npz"), labels=lab)

    overlay = (img.astype(np.float64) * 0.35)
    for name in CLASSES:
        cid = IDS[name]
        c = np.asarray(COLORS[name], np.float64)
        m = lab == cid
        overlay[m] = overlay[m] + c * 0.65
    overlay = np.clip(overlay, 0, 255).astype(np.uint8)
    canvas = np.full((h + 46, w, 3), 250, np.uint8)
    canvas[46:, :] = cv2.cvtColor(overlay, cv2.COLOR_RGB2BGR)
    x0 = 12
    for name in CLASSES:
        c = np.asarray(COLORS[name], np.int32)[::-1]
        cv2.rectangle(canvas, (x0, 14), (x0 + 18, 32), tuple(int(v) for v in c), -1)
        cv2.putText(canvas, name, (x0 + 24, 29), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (0, 0, 0), 1, cv2.LINE_AA)
        x0 += 100
    cv2.imwrite(os.path.join(EVID, "labels_overlay.png"), canvas)

    with open(os.path.join(R21, "labels_stats.json"), "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=1)

    for name in CLASSES:
        s = stats["classes"][name]
        print("%-11s pts=%7d  z p1/p50/p99 = %s / %s / %s" % (name, s["points"], s["z_p01"], s["z_p50"], s["z_p99"]))
    print("buildable", stats["buildable"], "unlabeled_valid", stats["unlabeled_valid"])
    print("wrote", R21, "and", EVID)


if __name__ == "__main__":
    main()
