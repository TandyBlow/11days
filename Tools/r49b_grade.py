# -*- coding: utf-8 -*-
"""Grade chosen R49B AI sprites to each original's exposure; usage: python r49b_grade.py choices.json."""
import json, os, sys
import numpy as np
from PIL import Image

ROOT = r"D:/others/TapTapGameJam/11days_2"
OUT = os.path.join(ROOT, "Assets/StrataShowcase/Art/R49B")
NAMES = {"resident02": "Resident02_2D", "shop1": "Shop1_2D", "tower": "Tower_2D"}
SAT = 1.28
GAMMA = 0.95


def mean_of(path):
    im = np.asarray(Image.open(path).convert("RGBA")).astype(np.float32)
    m = im[..., 3] > 127
    return im[m][:, :3].mean(0)


def grade(im, gain):
    a = np.asarray(im).astype(np.float32) / 255.0
    a[..., :3] = np.clip(a[..., :3] * gain, 0, 1) ** GAMMA
    lum = a[..., :3].mean(2, keepdims=True)
    a[..., :3] = np.clip(lum + (a[..., :3] - lum) * SAT, 0, 1)
    a[..., 3] = np.asarray(im)[..., 3] / 255.0
    return Image.fromarray((a * 255).astype(np.uint8))


def main(path):
    choices = json.load(open(path, encoding="utf-8"))
    os.makedirs(OUT, exist_ok=True)
    report = {}
    for kind, item in choices.items():
        raw = mean_of(item["src"])
        ref = mean_of(item["ref"])
        gain = np.clip(ref / np.maximum(raw, 1e-3), 0.75, 1.45)
        im = Image.open(item["src"]).convert("RGBA")
        g = grade(im, gain)
        out = os.path.join(OUT, NAMES[kind] + ".png")
        g.save(out)
        b = np.asarray(g).astype(np.float32)
        m = b[..., 3] > 127
        report[kind] = {"src": item["src"], "out": out, "gain": [round(float(v), 3) for v in gain],
                        "raw_mean": [round(float(v), 1) for v in raw],
                        "ref_mean": [round(float(v), 1) for v in ref],
                        "graded_mean": [round(float(v), 1) for v in b[m][:, :3].mean(0)]}
        print("GRADE", kind, report[kind])
    with open(os.path.join(OUT, "grade_report.json"), "w", encoding="utf-8") as f:
        json.dump(report, f, ensure_ascii=False, indent=2)


if __name__ == "__main__":
    main(sys.argv[1])
