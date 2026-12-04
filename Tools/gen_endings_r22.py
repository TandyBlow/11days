"""Round 22: nudge the good/true ending illustrations toward the original Kira design.

Uses the current endings as img2img init, the installed Animagine XL 3.1 +
IP-Adapter Plus with an ExprFull portrait as identity reference. This is a
targeted redraw, not a fresh composition.
"""
from __future__ import annotations

import io
import json
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageOps

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
ENDING = ROOT / "Assets" / "Resources" / "Ending"
REF = ROOT / "Assets" / "Resources" / "Kira"
OUT = ROOT / "ArtSource" / "Props" / "gen_r22" / "endings"
W, H = 1344, 768

GOOD_PROMPT = (
    "masterpiece, best quality, very aesthetic, anime key visual, 1girl, solo, Kira, adult woman, "
    "long light blue hair, blue eyes, pale blue layered sundress with white apron, modest neckline, "
    "one hand on her chest, gentle relieved smile, warm lantern-lit coastal market street, wooden shops, "
    "red lanterns, crates, soft painterly, cinematic warm light, character integrated into the scene, "
    "cast shadow, medium close-up, detailed background"
)
GOOD_NEG = (
    "qipao, cheongsam, keyhole, cleavage, bare shoulders, sleeveless, modern dress, white outline, cutout, "
    "pasted, plain background, multiple girls, extra hands, extra fingers, deformed hands, chibi, child, "
    "oversized eyes, 3d render, photorealistic, text, watermark, border, frame, lowres, blurry"
)
TRUE_PROMPT = (
    "masterpiece, best quality, very aesthetic, anime key visual, 1girl, solo, Kira, adult woman, "
    "very long light blue hair flowing, blue eyes, tears, gentle smile, pale blue layered sundress with white apron, "
    "standing on a calm sea at sunrise, pink and gold sky, cherry blossom petals on the water, soft painterly, "
    "cinematic rim light, character integrated into the scene, medium shot, detailed background"
)
TRUE_NEG = (
    "qipao, cheongsam, keyhole, cleavage, bare shoulders, sleeveless, white outline, cutout, pasted, floating, "
    "halo, plain background, multiple girls, extra hands, extra fingers, deformed hands, chibi, child, oversized eyes, "
    "3d render, photorealistic, text, watermark, border, frame, lowres, blurry"
)


def upload(img: Image.Image, name: str):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    r = requests.post(API + "/upload/image", files={"image": (name, buf, "image/png")},
                      data={"overwrite": "true", "type": "input"}, timeout=120)
    r.raise_for_status()
    return r.json()


def workflow(init_name: str, ref_name: str, prompt: str, neg: str, seed: int, denoise: float, weight: float):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r22end_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": ref_name}},
        "9": {"class_type": "LoadImage", "inputs": {"image": init_name}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "16": {"class_type": "CLIPTextEncode", "inputs": {"text": neg, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 30, "cfg": 6.4, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": denoise, "model": ["39", 0], "positive": ["11", 0], "negative": ["16", 0],
            "latent_image": ["41", 0]}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": weight, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.8, "embeds_scaling": "V only"}},
        "41": {"class_type": "VAEEncode", "inputs": {"pixels": ["9", 0], "vae": ["20", 0]}},
    }


def post(path, obj):
    req = urllib.request.Request(API + path, data=json.dumps(obj).encode(),
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(path))


def run(name: str, init_img: Image.Image, ref_img: Image.Image, prompt: str, neg: str,
        seed: int, denoise: float, weight: float):
    init = ImageOps.fit(init_img.convert("RGB"), (W, H), Image.LANCZOS)
    ref_name = f"r22ref_{name}.png"
    init_name = f"r22init_{name}.png"
    upload(init, init_name)
    upload(ref_img.convert("RGB"), ref_name)
    pid = post("/prompt", {"prompt": workflow(init_name, ref_name, prompt, neg, seed, denoise, weight),
                           "client_id": str(uuid.uuid4())})["prompt_id"]
    print("queued", name, seed, pid, flush=True)
    deadline = time.time() + 600
    while time.time() < deadline:
        hist = get(API + "/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", name, seed, flush=True)
        return
    entry = get(API + "/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", name, seed, entry.get("status"), flush=True)
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    dest = OUT / f"{name}_s{seed}.png"
    dest.write_bytes(raw)
    Image.open(dest).convert("RGB").resize((1920, 1080), Image.LANCZOS).save(dest.with_name(f"{name}_s{seed}_1080.png"))
    print("saved", dest, flush=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    good = Image.open(ENDING / "ending_good_full.png")
    true = Image.open(ENDING / "ending_true_full.png")
    ref_happy = Image.open(REF / "ExprFull_happy.png")
    ref_relieved = Image.open(REF / "ExprFull_relieved.png")
    for seed in (2201, 2202):
        run("good", good, ref_happy, GOOD_PROMPT, GOOD_NEG, seed, 0.45, 0.45)
    for seed in (2301, 2302):
        run("true", true, ref_relieved, TRUE_PROMPT, TRUE_NEG, seed, 0.30, 0.35)


if __name__ == "__main__":
    main()
