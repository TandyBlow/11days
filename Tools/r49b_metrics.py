# -*- coding: utf-8 -*-
"""Scene-render quality stats for R49B. Usage: python r49b_metrics.py manifest.json."""
import json, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, laplace


def stats(rgb, mask=None):
    a = rgb.astype(np.float32) / 255.0
    if mask is None:
        mask = np.ones(a.shape[:2], bool)
    px = a[mask]
    L = px[:, 0] * 0.299 + px[:, 1] * 0.587 + px[:, 2] * 0.114
    mx = px.max(1)
    mn = px.min(1)
    S = (mx - mn) / np.maximum(mx, 1e-6)
    full = a.mean(2)
    lap = laplace(full)
    hf = full - gaussian_filter(full, 2.0)
    gx, gy = np.gradient(full)
    edge = np.hypot(gx, gy)
    return {
        "px": int(mask.sum()),
        "sat": round(float(S.mean()), 4),
        "val": round(float(L.mean()), 4),
        "lap_var": round(float(lap[mask].var() * 1e4), 3),
        "hf_std": round(float(hf[mask].std() * 1e4), 3),
        "edge_density": round(float((edge[mask] > 0.08).mean()), 4),
    }


def load_pair(path, mask_path):
    rgb = np.asarray(Image.open(path).convert("RGB"))
    m = np.asarray(Image.open(mask_path).convert("RGBA"))[..., 3]
    return rgb, m > 128


def main(path):
    man = json.load(open(path, encoding="utf-8"))
    out = {}
    for kind, item in man.items():
        if kind in ("concept", "out"):
            continue
        rgb, mask = load_pair(item["color"], item["mask"])
        ys, xs = np.where(mask)
        h = int(ys.max() - ys.min() + 1)
        w = int(xs.max() - xs.min() + 1)
        res = stats(rgb, mask)
        res.update({"bbox": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())], "w": w, "h": h})
        out[kind] = res
        print("STAT", kind, res)
    if "concept" in man:
        rgb = np.asarray(Image.open(man["concept"]["crop"]).convert("RGB"))
        res = stats(rgb)
        h = man["concept"].get("resize_h", 320)
        im = Image.fromarray(rgb).resize((int(rgb.shape[1] * h / rgb.shape[0]), h), Image.LANCZOS)
        res["resized"] = stats(np.asarray(im))
        out["concept"] = res
        print("STAT concept", res)
    with open(man.get("out", "ArtReview_R49/raw/r49b_metrics.json"), "w", encoding="utf-8") as f:
        json.dump(out, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    main(sys.argv[1])
