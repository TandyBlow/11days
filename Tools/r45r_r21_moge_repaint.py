# -*- coding: utf-8 -*-
"""R2.1：对重绘对照图跑 MoGe-2，保存深度/点云（对照用，不替换原始结果）。"""
import json
import os
import time

import cv2
import numpy as np
import torch

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21", "concept_repaint2.png")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge_repaint")
os.makedirs(OUT, exist_ok=True)
MODEL_ID = "Ruicheng/moge-2-vitl-normal"


def main():
    from moge.model import import_model_class_by_version
    from moge.utils.vis import colorize_depth
    import utils3d

    device = torch.device("cuda")
    torch.manual_seed(0)
    t0 = time.time()
    model = import_model_class_by_version("v2").from_pretrained(MODEL_ID).to(device).eval()
    model.half()
    print("model loaded %.1fs" % (time.time() - t0), flush=True)
    img = cv2.cvtColor(cv2.imread(SRC), cv2.COLOR_BGR2RGB)
    t = torch.tensor(img / 255.0, dtype=torch.float32, device=device).permute(2, 0, 1)
    t1 = time.time()
    with torch.inference_mode():
        out = model.infer(t, fov_x=None, resolution_level=9, num_tokens=None, use_fp16=True)
    print("inference %.1fs" % (time.time() - t1), flush=True)
    points = out["points"].float().cpu().numpy()
    depth = out["depth"].float().cpu().numpy()
    mask = out["mask"].cpu().numpy().astype(bool)
    K = out["intrinsics"].cpu().numpy()
    fov_x, fov_y = utils3d.np.intrinsics_to_fov(K)
    np.save(os.path.join(OUT, "depth.npy"), depth.astype(np.float32))
    np.savez_compressed(os.path.join(OUT, "points.npz"), points=points.astype(np.float32))
    np.save(os.path.join(OUT, "mask.npy"), mask.astype(np.uint8))
    cv2.imwrite(os.path.join(OUT, "depth_vis.png"), cv2.cvtColor(colorize_depth(depth), cv2.COLOR_RGB2BGR))
    with open(os.path.join(OUT, "fov.json"), "w", encoding="utf-8") as f:
        json.dump({"fov_x": round(float(np.rad2deg(fov_x)), 3), "fov_y": round(float(np.rad2deg(fov_y)), 3)},
                  f, ensure_ascii=False, indent=1)
    print("done, total %.1fs" % (time.time() - t0))


if __name__ == "__main__":
    main()
