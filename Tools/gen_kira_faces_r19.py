"""Inpaint Kira's face on the full portrait so expression variants stay aligned to body and hair."""
import io
import json
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageDraw, ImageFilter

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r19" / "kira_faces"
SRC = ROOT / "Assets" / "Sprites" / "Kira_01_final.png"
FULL = (832, 1216)
NEG = ("different person, different hair, different clothes, open mouth, teeth, tongue, distorted eyes, "
       "asymmetric eyes, extra eyes, multiple faces, photo, 3d render, watermark, text, signature, blurry")


def main(jobs_path):
    jobs = json.loads(Path(jobs_path).read_text(encoding="utf-8"))
    OUT.mkdir(parents=True, exist_ok=True)
    src = Image.open(SRC).convert("RGBA")
    base = composite_on_light(src)
    init = base.resize(FULL, Image.LANCZOS)
    init.save(OUT / "portrait_init.png")
    mask = face_mask(FULL[0], FULL[1])
    mask_rgba = Image.new("RGBA", FULL, (255, 255, 255, 0))
    mask_rgba.putalpha(Image.eval(mask, lambda v: 255 - v))
    mask_rgba.save(OUT / "portrait_mask.png")
    upload(OUT / "portrait_init.png", "r19portrait_init.png")
    upload(OUT / "portrait_mask.png", "r19portrait_mask.png")
    client = str(uuid.uuid4())
    for job in jobs:
        run(job, src, base, mask, client)


def composite_on_light(src):
    bg = Image.new("RGBA", src.size, (236, 228, 214, 255))
    bg.alpha_composite(src)
    return bg.convert("RGB")


def face_mask(w, h):
    img = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(img)
    cx, cy = 0.5008 * w, 0.1704 * h
    rx, ry = 0.150 * w, 0.108 * h
    d.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=255)
    return img.filter(ImageFilter.GaussianBlur(0.010 * w))


def run(job, src, base, mask, client):
    wf = workflow(job)
    pid = post("/prompt", {"prompt": wf, "client_id": client})["prompt_id"]
    print("queued", job["name"], pid, flush=True)
    deadline = time.time() + 900
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", job["name"])
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", job["name"], entry.get("status"))
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    gen = Image.open(io.BytesIO(raw)).convert("RGB").resize(src.size, Image.LANCZOS)
    m = mask.resize(src.size, Image.LANCZOS)
    gen = match_colors(base, gen, m)
    merged = Image.composite(gen, base, m)
    full = src.copy()
    full.paste(merged.convert("RGBA"), (0, 0), m)
    dest = OUT / (job["name"] + ".png")
    full.save(dest)
    print("saved", dest, flush=True)


def match_colors(base, gen, mask):
    import numpy as np
    b = np.asarray(base, dtype=np.float32)
    g = np.asarray(gen, dtype=np.float32)
    m = np.asarray(mask, dtype=np.float32) > 32
    if m.sum() < 100:
        return gen
    for c in range(3):
        bm, bs = b[..., c][m].mean(), b[..., c][m].std() + 1e-3
        gm, gs = g[..., c][m].mean(), g[..., c][m].std() + 1e-3
        g[..., c] = (g[..., c] - gm) * (bs / gs) * 0.5 + bm + (g[..., c] - gm) * 0.5
    return Image.fromarray(np.uint8(np.clip(g, 0, 255)), "RGB")


def workflow(job):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r19face_" + job["name"], "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": "r19portrait_init.png"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": "r19portrait_mask.png"}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": job["prompt"], "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": job.get("negative", NEG), "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": job.get("seed", 1), "steps": 30, "cfg": 6.0,
            "sampler_name": "dpmpp_2m", "scheduler": "karras", "denoise": job.get("denoise", 0.72),
            "model": ["39", 0], "positive": ["10", 0], "negative": ["11", 0], "latent_image": ["37", 0]}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "37": {"class_type": "VAEEncodeForInpaint", "inputs": {
            "pixels": ["8", 0], "vae": ["20", 0], "mask": ["9", 1], "grow_mask_by": 8}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": job.get("weight", 0.42), "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": job.get("ip_end", 0.6), "embeds_scaling": "V only"}},
    }


def upload(path, name):
    with open(path, "rb") as f:
        files = {"image": (name, f, "image/png")}
        data = {"overwrite": "true", "type": "input"}
        requests.post(API + "/upload/image", files=files, data=data, timeout=60)


def post(path, obj):
    data = json.dumps(obj).encode()
    req = urllib.request.Request(API + path, data=data, headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


if __name__ == "__main__":
    import sys
    main(sys.argv[1])
