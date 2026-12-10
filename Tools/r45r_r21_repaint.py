# -*- coding: utf-8 -*-
"""R2.1 对照：ComfyUI SDXL inpaint 去除概念图中的建筑与树木（结果仅作对照）。"""
import json
import os
import time
import urllib.parse
import urllib.request
import uuid

import cv2
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
COMFY = "http://127.0.0.1:8188"
SRC = os.path.join(ROOT, "ArtSource", "R45R", "00_source", "concept.png")
ANNO = os.path.join(ROOT, "ArtSource", "R45R", "01_analysis", "structures_20261210.json")
R21 = os.path.join(ROOT, "ArtSource", "R45R", "03_depth", "r21")

POS = ("hand-painted watercolor terrain, empty grass terraces and dirt paths, natural low vegetation, "
       "soft brush strokes, even daylight, no man-made objects")
NEG = ("building, house, cottage, windmill, fence, tree, bush, people, text, watermark, photo, 3d render, hard edges")


def post(path, payload):
    req = urllib.request.Request(COMFY + path, json.dumps(payload).encode(), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode())


def get(path):
    with urllib.request.urlopen(COMFY + path, timeout=60) as r:
        return json.loads(r.read().decode())


def upload(path, name):
    boundary = "----r21" + uuid.uuid4().hex
    data = open(path, "rb").read()
    body = b""
    body += ("--%s\r\nContent-Disposition: form-data; name=\"image\"; filename=\"%s\"\r\n"
             "Content-Type: image/png\r\n\r\n" % (boundary, name)).encode()
    body += data + b"\r\n"
    body += ("--%s\r\nContent-Disposition: form-data; name=\"overwrite\";\r\n\r\ntrue\r\n"
             "--%s--\r\n" % (boundary, boundary)).encode()
    req = urllib.request.Request(COMFY + "/upload/image", body,
                                 {"Content-Type": "multipart/form-data; boundary=" + boundary})
    return json.loads(urllib.request.urlopen(req, timeout=120).read().decode())["name"]


def main(base_path=None, trees_big=False, out_path=None, seed=421, pos=None, neg=None):
    base_path = base_path or SRC
    out_path = out_path or os.path.join(R21, "concept_repaint.png")
    pos = pos or POS
    neg = neg or NEG
    base = cv2.imread(base_path)
    h, w = base.shape[:2]
    with open(ANNO, encoding="utf-8") as f:
        anno = json.load(f)
    mask = np.zeros((h, w), np.uint8)
    if not trees_big:
        for b in anno["buildings"]:
            cv2.fillPoly(mask, [np.asarray(b["points"], np.int32)], 255)
    yy, xx = np.mgrid[0:h, 0:w]
    for t in anno["trees"]:
        rr = (t["r"] + 30) if trees_big else (t["r"] + 4)
        mask[(xx - t["cx"]) ** 2 + (yy - t["cy"]) ** 2 <= rr ** 2] = 255
    mask = cv2.dilate(mask, np.ones((9, 9), np.uint8), iterations=1)
    base_path_out = os.path.join(R21, "repaint_base.png")
    mask_path = os.path.join(R21, "repaint_mask.png")
    cv2.imwrite(base_path_out, base)
    cv2.imwrite(mask_path, mask)

    bname = upload(base_path_out, "r21_base.png")
    mname = upload(mask_path, "r21_mask.png")
    wf = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_inpainting_0.1.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": pos}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": neg}},
        "4": {"class_type": "LoadImage", "inputs": {"image": bname}},
        "5": {"class_type": "LoadImage", "inputs": {"image": mname}},
        "6": {"class_type": "ImageToMask", "inputs": {"image": ["5", 0], "channel": "red"}},
        "7": {"class_type": "InpaintModelConditioning", "inputs": {
            "positive": ["2", 0], "negative": ["3", 0], "vae": ["1", 2],
            "pixels": ["4", 0], "mask": ["6", 0], "noise_mask": True}},
        "8": {"class_type": "KSampler", "inputs": {
            "model": ["1", 0], "seed": seed, "steps": 26, "cfg": 6.5,
            "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "positive": ["7", 0], "negative": ["7", 1], "latent_image": ["7", 2], "denoise": 1.0}},
        "9": {"class_type": "VAEDecode", "inputs": {"samples": ["8", 0], "vae": ["1", 2]}},
        "10": {"class_type": "SaveImage", "inputs": {"images": ["9", 0], "filename_prefix": "r21_repaint"}},
    }
    t0 = time.time()
    pid = post("/prompt", {"prompt": wf})["prompt_id"]
    dst = out_path
    while True:
        entry = get("/history/" + pid).get(pid)
        if entry and entry.get("outputs"):
            imgs = entry["outputs"].get("10", {}).get("images", [])
            if imgs:
                url = COMFY + "/view?filename=" + urllib.parse.quote(imgs[0]["filename"]) + "&type=output"
                with urllib.request.urlopen(url, timeout=120) as r, open(dst, "wb") as f:
                    f.write(r.read())
                break
        if time.time() - t0 > 420:
            raise SystemExit("timeout waiting for comfy")
        time.sleep(2)
    out = cv2.imread(dst)
    if out.shape[:2] != (h, w):
        out = cv2.resize(out, (w, h), interpolation=cv2.INTER_LANCZOS4)
        cv2.imwrite(dst, out)
    print("repaint done %.1fs -> %s (%dx%d)" % (time.time() - t0, dst, w, h))


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=None)
    ap.add_argument("--out", default=None)
    ap.add_argument("--trees-only-big", action="store_true")
    ap.add_argument("--seed", type=int, default=421)
    a = ap.parse_args()
    pos2 = ("hand-painted watercolor grass meadow, flat low ground cover with dirt patches, "
            "soft brush strokes, even daylight, no objects")
    neg2 = ("tree, shrub, bush, canopy, foliage clump, plant, building, fence, text, watermark")
    if a.trees_only_big:
        main(a.base, True, a.out, a.seed, pos2, neg2)
    else:
        main(a.base, False, a.out, a.seed)
