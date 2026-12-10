# -*- coding: utf-8 -*-
"""R4.1 r2: ComfyUI SDXL inpaint completion of vegetation-covered rock.

Adapted from Tools/r45r_r21_repaint.py (same HTTP workflow, same model/sampler).
"""
import argparse
import json
import os
import time
import urllib.parse
import urllib.request
import uuid

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BASE = os.path.join(ROOT, "ArtSource", "R45Evidence", "R4.1")
OUT = os.path.join(BASE, "r2_inputs")
COMFY = "http://127.0.0.1:8188"

POS = ("continuation of the same hand-painted watercolor rock surface, match the concept art style, "
       "keep fracture faces and bedding direction consistent, seamless edges, muted stone colors, soft brush strokes")
NEG = ("vegetation, leaves, flowers, grass, plant, bush, tree, soil, sky, sea, text, watermark, photo, 3d render, hard edges")


def post(path, payload):
    req = urllib.request.Request(COMFY + path, json.dumps(payload).encode(), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode())


def get(path):
    with urllib.request.urlopen(COMFY + path, timeout=60) as r:
        return json.loads(r.read().decode())


def upload(path, name):
    boundary = "----r41r2" + uuid.uuid4().hex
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


def run(name, seed, base_path=None, mask_path=None, dst=None):
    if base_path is None:
        base_path = os.path.join(ROOT, json.load(open(os.path.join(OUT, name + "_polygon.json"),
                                                      encoding="utf-8"))["crop"])
    mask_path = mask_path or os.path.join(OUT, name + "_repaint_mask.png")
    dst = dst or os.path.join(OUT, name + "_repaint.png")
    base = Image.open(base_path)
    w, h = base.size
    bname = upload(base_path, "r41r2_" + name + "_base.png")
    mname = upload(mask_path, "r41r2_" + name + "_mask.png")
    wf = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_inpainting_0.1.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": POS}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}},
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
        "10": {"class_type": "SaveImage", "inputs": {"images": ["9", 0], "filename_prefix": "r41r2_" + name}},
    }
    t0 = time.time()
    pid = post("/prompt", {"prompt": wf})["prompt_id"]
    while True:
        entry = get("/history/" + pid).get(pid)
        if entry and entry.get("outputs"):
            imgs = entry["outputs"].get("10", {}).get("images", [])
            if imgs:
                url = COMFY + "/view?filename=" + urllib.parse.quote(imgs[0]["filename"]) + "&type=output"
                with urllib.request.urlopen(url, timeout=120) as r, open(dst, "wb") as f:
                    f.write(r.read())
                break
        if time.time() - t0 > 900:
            raise SystemExit("timeout waiting for comfy")
        time.sleep(2)
    out = Image.open(dst).convert("RGB")
    if out.size != (w, h):
        out = out.resize((w, h), Image.LANCZOS)
        out.save(dst)
    print("repaint %s done %.1fs -> %s (%dx%d)" % (name, time.time() - t0, dst, w, h))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("name", choices=["rockA", "rockB"])
    ap.add_argument("--seed", type=int, default=412)
    ap.add_argument("--base")
    ap.add_argument("--mask")
    ap.add_argument("--out")
    a = ap.parse_args()
    run(a.name, a.seed, a.base, a.mask, a.out)
