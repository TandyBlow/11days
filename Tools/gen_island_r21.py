"""Round 21: repaint the whole island with ControlNet structure, three style candidates."""
from __future__ import annotations

import io
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageFilter

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "Assets" / "Sprites" / "island_final_final.png"
OUT = ROOT / "ArtSource" / "Props" / "gen_r21"
W, H = 1344, 1164
NEG = ("buildings, houses, characters, people, text, watermark, signature, frame, border, ui, map, "
       "rectangular border, purple background, flat empty, lowres, blurry, photo, 3d render, "
       "oversaturated, neon, multiple islands")

STYLES = {
    "cel": {
        "ckpt": "animagine-xl-3.1.safetensors",
        "seed": 9101,
        "prompt": ("masterpiece, best quality, 3D anime JRPG environment, cel shaded, clean flat color blocks, "
                   "crisp dark outlines, stylized anime cliffs, isometric island, vivid green grass plateau, "
                   "mossy grey rocks, sandy beach, turquoise ocean extending seamlessly to all edges, "
                   "soft ambient occlusion, empty buildable grass plateau, no buildings, no characters, "
                   "anime JRPG game environment, clean flat colors, high detail"),
    },
    "hand": {
        "ckpt": "animagine-xl-3.1.safetensors",
        "seed": 9111,
        "prompt": ("masterpiece, best quality, very aesthetic, hand-painted Japanese fantasy background, "
                   "isometric island, lush meadow, mossy layered cliffs, wildflowers and small bushes, "
                   "warm morning sunlight, soft textured brushstrokes, Studio Ghibli inspired, "
                   "sandy beach, deep turquoise ocean extending seamlessly to all edges, empty grass plateau, "
                   "no buildings, no characters, detailed landscape painting"),
    },
    "book": {
        "ckpt": "sd_xl_base_1.0.safetensors",
        "seed": 9121,
        "prompt": ("masterpiece, best quality, children's picture book illustration, gouache and colored pencil, "
                   "paper texture, soft pastel colors, simple rounded shapes, isometric island, gentle meadow, "
                   "soft cliffs, little flowers, sandy beach, calm teal sea extending seamlessly to all edges, "
                   "empty grass plateau, no buildings, no characters, storybook landscape"),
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


def workflow(init_name, seed, ckpt, prompt):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r21island_", "images": ["14", 0]}},
        "9": {"class_type": "LoadImage", "inputs": {"image": init_name}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 32, "cfg": 6.5, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 0.66, "model": ["15", 0], "positive": ["35", 0], "negative": ["35", 1],
            "latent_image": ["41", 0]}},
        "13": {"class_type": "Canny", "inputs": {"image": ["9", 0], "low_threshold": 0.10, "high_threshold": 0.32}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": ckpt}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "33": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "34": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["33", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "35": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["10", 0], "negative": ["11", 0], "control_net": ["34", 0], "image": ["13", 0],
            "strength": 0.85, "start_percent": 0.0, "end_percent": 1.0, "vae": ["20", 0]}},
        "41": {"class_type": "VAEEncode", "inputs": {"pixels": ["9", 0], "vae": ["20", 0]}},
    }


def edge_fade(img):
    rgba = img.convert("RGBA")
    w, h = rgba.size
    alpha = Image.new("L", (w, h), 255)
    # fade only the outer 4.5% so the backdrop can continue the sea
    f = 0.045
    px = alpha.load()
    for y in range(h):
        for x in range(w):
            d = min(x / (w * f), (w - 1 - x) / (w * f), y / (h * f), (h - 1 - y) / (h * f))
            if d < 1:
                px[x, y] = int(255 * max(0.0, d))
    rgba.putalpha(alpha)
    return rgba


def run(style):
    OUT.mkdir(parents=True, exist_ok=True)
    src = Image.open(SRC).convert("RGB")
    init = src.resize((W, H), Image.LANCZOS)
    init.save(OUT / f"init_{style}.png")
    upload(init, f"r21init.png")
    job = STYLES[style]
    wf = workflow("r21init.png", job["seed"], job["ckpt"], job["prompt"])
    pid = post("/prompt", {"prompt": wf, "client_id": str(uuid.uuid4())})["prompt_id"]
    print("queued", style, pid, flush=True)
    deadline = time.time() + 900
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", style, flush=True)
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", style, entry.get("status"), flush=True)
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    gen = Image.open(io.BytesIO(raw)).convert("RGBA")
    big = gen.resize((2738, 2370), Image.LANCZOS)
    big = edge_fade(big)
    big.save(OUT / f"island_{style}.png")
    big.resize((1095, 948), Image.LANCZOS).save(OUT / f"island_{style}_preview.png")
    print("saved", OUT / f"island_{style}.png", flush=True)


def post(path, obj):
    req = urllib.request.Request(API + path, data=json.dumps(obj).encode(),
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


if __name__ == "__main__":
    for s in (sys.argv[1:] or ["cel", "hand", "book"]):
        run(s)
