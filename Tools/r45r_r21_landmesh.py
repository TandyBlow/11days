# -*- coding: utf-8 -*-
"""R2.1：重建陆地-only 网格（剔除海面点与深度断边），供灰模渲染。"""
import os
import struct

import numpy as np
import utils3d

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")
STRIDE = 2
EDGE_RTOL = 0.04


def write_ply_mesh(path, verts, faces, cols):
    nv, nf = len(verts), len(faces)
    lines = ["ply", "format binary_little_endian 1.0", "element vertex %d" % nv,
             "property float x", "property float y", "property float z",
             "property uchar red", "property uchar green", "property uchar blue",
             "element face %d" % nf, "property list uchar int vertex_indices", "end_header"]
    with open(path, "wb") as f:
        f.write(("\n".join(lines) + "\n").encode())
        for i in range(nv):
            f.write(struct.pack("<fff", *verts[i]))
            f.write(struct.pack("<BBB", *cols[i]))
        for i in range(nf):
            f.write(struct.pack("<B3i", 3, *faces[i]))


def main():
    import cv2
    pts = np.load(os.path.join(MOG, "points.npz"))["points"]
    mask = np.load(os.path.join(MOG, "mask.npy")).astype(bool)
    depth = np.load(os.path.join(MOG, "depth.npy"))
    lab = np.load(os.path.join(R21, "labels.npz"))["labels"]
    sea = lab == 0
    edge = utils3d.np.depth_map_edge(depth, rtol=EDGE_RTOL)
    keep = mask & ~edge & ~sea
    h, w = mask.shape
    sub = np.zeros_like(mask)
    sub[::STRIDE, ::STRIDE] = True
    ok = keep & sub
    ys, xs = np.nonzero(ok)
    idx = -np.ones((h, w), np.int64)
    idx[ys, xs] = np.arange(len(ys))
    flip = np.array([1.0, -1.0, -1.0])
    verts = (pts[ys, xs] * flip).astype(np.float32)
    cols = cv2.cvtColor(cv2.imread(os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")),
                        cv2.COLOR_BGR2RGB)[ys, xs]
    faces = []
    for yy in range(0, h - STRIDE, STRIDE):
        for xx in range(0, w - STRIDE, STRIDE):
            q = (idx[yy, xx], idx[yy, xx + STRIDE], idx[yy + STRIDE, xx + STRIDE], idx[yy + STRIDE, xx])
            if min(q) < 0:
                continue
            faces.append((q[0], q[1], q[2]))
            faces.append((q[0], q[2], q[3]))
    faces = np.asarray(faces, np.int64)
    out = os.path.join(R21, "mesh_land_stride2.ply")
    write_ply_mesh(out, verts, faces, cols)
    print("land mesh: %d verts, %d faces -> %s" % (len(verts), len(faces), out))


if __name__ == "__main__":
    main()
