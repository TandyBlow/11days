# -*- coding: utf-8 -*-
"""R2：MoGe-2 单图深度/法线/点云推理，保存原始输出与预览点云。"""
import hashlib
import json
import os
import struct
import sys
import time

import cv2
import numpy as np
import torch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
os.makedirs(OUT, exist_ok=True)

MODEL_ID = "Ruicheng/moge-2-vitl-normal"
STRIDE_PREVIEW = 3
STRIDE_MESH = 2
EDGE_RTOL = 0.04


def write_ply_points(path, pts, cols, normals=None):
    n = len(pts)
    lines = ["ply", "format binary_little_endian 1.0", "element vertex %d" % n,
             "property float x", "property float y", "property float z",
             "property uchar red", "property uchar green", "property uchar blue"]
    if normals is not None:
        lines += ["property float nx", "property float ny", "property float nz"]
    lines.append("end_header")
    with open(path, "wb") as f:
        f.write(("\n".join(lines) + "\n").encode())
        for i in range(n):
            f.write(struct.pack("<fff", *pts[i]))
            f.write(struct.pack("<BBB", *cols[i]))
            if normals is not None:
                f.write(struct.pack("<fff", *normals[i]))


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
    from moge.model import import_model_class_by_version
    from moge.utils.vis import colorize_depth, colorize_normal
    import utils3d

    device = torch.device("cuda")
    torch.manual_seed(0)
    t0 = time.time()
    model = import_model_class_by_version("v2").from_pretrained(MODEL_ID).to(device).eval()
    model.half()
    print("model loaded %.1fs" % (time.time() - t0), flush=True)

    img_bgr = cv2.imread(SRC)
    img = cv2.cvtColor(img_bgr, cv2.COLOR_BGR2RGB)
    h, w = img.shape[:2]
    t = torch.tensor(img / 255.0, dtype=torch.float32, device=device).permute(2, 0, 1)
    t1 = time.time()
    with torch.inference_mode():
        out = model.infer(t, fov_x=None, resolution_level=9, num_tokens=None, use_fp16=True)
    print("inference %.1fs" % (time.time() - t1), flush=True)

    points = out["points"].float().cpu().numpy()
    depth = out["depth"].float().cpu().numpy()
    mask = out["mask"].cpu().numpy().astype(bool)
    normal = out["normal"].float().cpu().numpy() if "normal" in out else None
    K = out["intrinsics"].cpu().numpy()
    fov_x, fov_y = utils3d.np.intrinsics_to_fov(K)

    np.save(os.path.join(OUT, "depth.npy"), depth.astype(np.float32))
    np.savez_compressed(os.path.join(OUT, "points.npz"), points=points.astype(np.float32))
    np.save(os.path.join(OUT, "mask.npy"), mask.astype(np.uint8))
    if normal is not None:
        np.save(os.path.join(OUT, "normal.npy"), normal.astype(np.float32))
    cv2.imwrite(os.path.join(OUT, "mask.png"), (mask * 255).astype(np.uint8))
    cv2.imwrite(os.path.join(OUT, "depth_vis.png"), cv2.cvtColor(colorize_depth(depth), cv2.COLOR_RGB2BGR))
    if normal is not None:
        cv2.imwrite(os.path.join(OUT, "normal_vis.png"), cv2.cvtColor(colorize_normal(normal), cv2.COLOR_RGB2BGR))
    with open(os.path.join(OUT, "fov.json"), "w", encoding="utf-8") as f:
        json.dump({"fov_x": round(float(np.rad2deg(fov_x)), 3),
                   "fov_y": round(float(np.rad2deg(fov_y)), 3),
                   "intrinsics": K.tolist(),
                   "note": "MoGe 估计的针孔相机；概念图为近正交画法"}, f, ensure_ascii=False, indent=1)

    flip = np.array([1.0, -1.0, -1.0])
    pts_gl = points * flip
    cols = img.reshape(-1, 3)
    nrm_gl = normal * flip if normal is not None else None

    m = mask.reshape(-1)
    write_ply_points(os.path.join(OUT, "pointcloud.ply"),
                     pts_gl.reshape(-1, 3)[m], cols[m],
                     nrm_gl.reshape(-1, 3)[m] if nrm_gl is not None else None)
    sub = np.zeros_like(mask)
    sub[::STRIDE_PREVIEW, ::STRIDE_PREVIEW] = True
    ms = (mask & sub).reshape(-1)
    write_ply_points(os.path.join(OUT, "pointcloud_preview.ply"),
                     pts_gl.reshape(-1, 3)[ms], cols[ms],
                     nrm_gl.reshape(-1, 3)[ms] if nrm_gl is not None else None)

    edge = utils3d.np.depth_map_edge(depth, rtol=EDGE_RTOL)
    ok = mask & ~edge
    sub2 = np.zeros_like(mask)
    sub2[::STRIDE_MESH, ::STRIDE_MESH] = True
    ok2 = ok & sub2
    ys, xs = np.nonzero(ok2)
    idx = -np.ones((h, w), np.int64)
    idx[ys, xs] = np.arange(len(ys))
    verts = pts_gl[ys, xs]
    vcols = img[ys, xs]
    faces = []
    for yy in range(0, h - STRIDE_MESH, STRIDE_MESH):
        for xx in range(0, w - STRIDE_MESH, STRIDE_MESH):
            q = (idx[yy, xx], idx[yy, xx + STRIDE_MESH], idx[yy + STRIDE_MESH, xx + STRIDE_MESH],
                 idx[yy + STRIDE_MESH, xx])
            if min(q) < 0:
                continue
            faces.append((q[0], q[1], q[2]))
            faces.append((q[0], q[2], q[3]))
    faces = np.asarray(faces, np.int64)
    write_ply_mesh(os.path.join(OUT, "mesh_stride2.ply"), verts, faces, vcols)

    files = {}
    for name in ("depth.npy", "points.npz", "normal.npy", "mask.npy", "mask.png", "depth_vis.png",
                 "normal_vis.png", "fov.json", "pointcloud.ply", "pointcloud_preview.ply", "mesh_stride2.ply"):
        p = os.path.join(OUT, name)
        if os.path.exists(p):
            files[name] = {"bytes": os.path.getsize(p)}
    with open(os.path.join(OUT, "run_meta.json"), "w", encoding="utf-8") as f:
        json.dump({
            "model": MODEL_ID, "resolution_level": 9, "use_fp16": True, "fov_x_deg": float(np.rad2deg(fov_x)),
            "edge_rtol": EDGE_RTOL, "stride_preview": STRIDE_PREVIEW, "stride_mesh": STRIDE_MESH,
            "image": {"path": "ArtSource/R45R/00_source/concept.png", "w": w, "h": h,
                      "sha256": hashlib.sha256(open(SRC, "rb").read()).hexdigest()},
            "point_count_full": int(mask.sum()), "point_count_preview": int(ms.sum()),
            "mesh_vertices": int(len(verts)), "mesh_faces": int(len(faces)),
            "torch": torch.__version__, "gpu": torch.cuda.get_device_name(0),
            "elapsed_s": round(time.time() - t0, 1), "files": files,
            "coords": "PLY: OpenGL convention x right, y up, z backward (raw arrays: camera x right, y down, z forward)",
        }, f, ensure_ascii=False, indent=1)
    print("done, files:", list(files), flush=True)


if __name__ == "__main__":
    main()
