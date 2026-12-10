# -*- coding: utf-8 -*-
"""R2.1：Depth Anything V2 Small 对照推理（概念图），与 MoGe-2 深度并排。"""
import json
import os
import time

import cv2
import numpy as np
import torch
from PIL import Image
from transformers import AutoImageProcessor, AutoModelForDepthEstimation

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
OUT = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "da2")
MOG = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "moge")
EVID = os.path.join(ROOT, "ArtSource", "R45Evidence", "R21")
os.makedirs(OUT, exist_ok=True)
MODEL_ID = "depth-anything/Depth-Anything-V2-Small-hf"


def colorize(depth):
    lo, hi = np.percentile(depth, 2), np.percentile(depth, 98)
    d = np.clip((depth - lo) / max(hi - lo, 1e-6), 0, 1)
    return cv2.applyColorMap((255 * (1 - d)).astype(np.uint8), cv2.COLORMAP_TURBO)


def main():
    t0 = time.time()
    proc = AutoImageProcessor.from_pretrained(MODEL_ID)
    model = AutoModelForDepthEstimation.from_pretrained(MODEL_ID).to("cuda").eval()
    img = Image.open(SRC).convert("RGB")
    inputs = proc(images=img, return_tensors="pt").to("cuda")
    with torch.no_grad():
        outputs = model(**inputs)
    depth = torch.nn.functional.interpolate(
        outputs.predicted_depth.unsqueeze(1), size=img.size[::-1], mode="bicubic", align_corners=False
    ).squeeze().cpu().numpy()
    np.save(os.path.join(OUT, "da2_depth.npy"), depth.astype(np.float32))
    vis = colorize(depth)
    cv2.imwrite(os.path.join(OUT, "depth_vis.png"), vis)

    mog = cv2.imread(os.path.join(MOG, "depth_vis.png"))
    hh = min(mog.shape[0], vis.shape[0])
    a = cv2.resize(mog, (int(mog.shape[1] * hh / mog.shape[0]), hh))
    b = cv2.resize(vis, (int(vis.shape[1] * hh / vis.shape[0]), hh))
    canvas = np.full((hh + 40, a.shape[1] + b.shape[1] + 10, 3), 250, np.uint8)
    canvas[40:, :a.shape[1]] = a
    canvas[40:, a.shape[1] + 10:] = b
    cv2.putText(canvas, "MoGe-2 ViT-L depth", (10, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.putText(canvas, "Depth Anything V2 Small (relative inverse depth)", (a.shape[1] + 20, 26),
                cv2.FONT_HERSHEY_SIMPLEX, 0.6, (0, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(os.path.join(EVID, "da2_vs_moge.png"), canvas)

    meta = {
        "model": MODEL_ID,
        "license": "Apache-2.0 (Depth Anything V2 Small; Large is CC-BY-NC-4.0 and not used)",
        "transformers": __import__("transformers").__version__,
        "torch": torch.__version__,
        "seconds": round(time.time() - t0, 1),
        "input": "ArtSource/R45R/00_source/concept.png",
        "output_semantics": "relative inverse depth (larger = closer); no metric scale",
        "note": "对照用：结构一致性参考，不参与几何拟合。",
    }
    with open(os.path.join(OUT, "da2_meta.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
    print(json.dumps(meta, ensure_ascii=False))


if __name__ == "__main__":
    main()
