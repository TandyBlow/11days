"""Round 21: paint Kira into the existing environment plates as one illustration (img2img)."""
from __future__ import annotations

import io
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
ENV = ROOT / "ArtSource" / "Props" / "gen_r19" / "cg"
OUT = ROOT / "ArtSource" / "Props" / "gen_r21" / "endings"
W, H = 1344, 768

JOBS = {
    "good": {
        "env": ENV / "env_good2_r20.png",
        "seed": 9301,
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic medium shot from waist up, 1girl, solo, Kira, "
                   "adult woman, long light blue hair, blue eyes, pale blue layered dress with white apron, "
                   "standing in a small Japanese market street, one hand on her chest, gentle smile, warm sunrise, "
                   "wooden shops, cloth awnings, barrels, lanterns, soft painterly, textured brushstrokes, "
                   "character integrated into the scene, complete story illustration, cast shadow, detailed background"),
        "neg": ("portrait, plain background, studio, white outline, glowing outline, cutout, pasted, floating, "
                "chibi, child, loli, multiple girls, extra people, text, watermark, frame, border, "
                "flat colors, vector, poster, lowres, blurry, bad anatomy, deformed hands"),
    },
    "true": {
        "env": ENV / "env_true_r20.png",
        "seed": 9311,
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic medium shot from waist up, 1girl, solo, Kira, "
                   "adult woman, long light blue hair, blue eyes, pale blue layered dress with white apron, "
                   "standing ankle-deep in calm sea, arms slightly open, tears, relieved smile, sunrise, "
                   "pink and gold sky, cherry petals on water, soft painterly, textured brushstrokes, "
                   "character integrated into the scene, complete story illustration, water reflection, detailed background"),
        "neg": ("portrait, plain background, studio, white outline, glowing outline, cutout, pasted, floating, "
                "chibi, child, loli, multiple girls, extra people, text, watermark, frame, border, "
                "flat colors, vector, poster, lowres, blurry, bad anatomy, deformed hands"),
    },
}


def upload(img, name):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    r = requests.post(API + "/upload/image", files={"image": (name, buf, "image/png")},
                      data={"overwrite": "true", "type": "input"}, timeout=60)
    r.raise_for_status()
    return r.json()


def workflow(init, seed, prompt, neg):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r21end_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": "r21end_face.png"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": init}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": neg, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 32, "cfg": 6.5, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 0.56, "model": ["39", 0], "positive": ["10", 0], "negative": ["11", 0],
            "latent_image": ["41", 0]}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": 0.48, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.70, "embeds_scaling": "V only"}},
        "41": {"class_type": "VAEEncode", "inputs": {"pixels": ["9", 0], "vae": ["20", 0]}},
    }


def run(kind, seed):
    job = JOBS[kind]
    env = Image.open(job["env"]).convert("RGB")
    init = env.resize((W, H), Image.LANCZOS)
    init.save(OUT / f"init_{kind}.png")
    face = Image.open(ROOT / "Assets" / "Resources" / "Ending" / "reversal_face.png").convert("RGB")
    fw, fh = face.size
    face = face.crop((int(fw * 0.10), 0, int(fw * 0.90), int(fh * 0.62))).resize((512, 512), Image.LANCZOS)
    face.save(OUT / "face.png")
    upload(face, "r21end_face.png")
    upload(init, f"r21end_init_{kind}.png")
    wf = workflow(f"r21end_init_{kind}.png", seed, job["prompt"], job["neg"])
    pid = post("/prompt", {"prompt": wf, "client_id": str(uuid.uuid4())})["prompt_id"]
    print("queued", kind, seed, pid, flush=True)
    deadline = time.time() + 900
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", kind, flush=True)
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", kind, entry.get("status"), flush=True)
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    dest = OUT / f"{kind}_{seed}.png"
    dest.write_bytes(raw)
    print("saved", dest, flush=True)


def post(path, obj):
    req = urllib.request.Request(API + path, data=json.dumps(obj).encode(),
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    which = sys.argv[1:] or ["good", "true"]
    for k in which:
        run(k, JOBS[k]["seed"])
