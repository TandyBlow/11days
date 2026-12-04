"""Round 20 good ending: refine the original adult Kira into the market street."""
from __future__ import annotations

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
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "endings"
ENV = ROOT / "ArtSource" / "Props" / "gen_r19" / "cg"
W, H = 1344, 768
PROMPT = (
    "masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
    "adult woman, tall, slender, very long light blue hair, blue eyes, pale blue layered dress, barefoot, "
    "standing on a dirt street in a small coastal market town, one hand on her chest, gentle smile, "
    "warm sunrise, wooden shops, cloth awnings, crates, warm lanterns, soft painterly, textured brushstrokes, "
    "cinematic lighting, matching environment, cast shadow, detailed background, from side"
)
NEG = ("portrait, close-up, upper body, bust, plain background, studio, multiple girls, crowd, extra people, "
       "text, watermark, signature, frame, border, ui, lowres, blurry, bad anatomy, deformed hands, extra limbs, "
       "chibi, child, kid, loli, short legs, oversized head, big head, floating, cutout, pasted, hard edge, "
       "white outline, halo, glow, photo, 3d render")


def upload(img, name):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    r = requests.post(API + "/upload/image", files={"image": (name, buf, "image/png")},
                      data={"overwrite": "true", "type": "input"}, timeout=60)
    r.raise_for_status()
    return r.json()


def workflow(init, mask, seed):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r20good_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": "r20good_face.png"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": init}},
        "10": {"class_type": "LoadImage", "inputs": {"image": mask}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": PROMPT, "clip": ["15", 1]}},
        "16": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 30, "cfg": 6.4, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 0.48, "model": ["39", 0], "positive": ["11", 0], "negative": ["16", 0],
            "latent_image": ["41", 0]}},
        "13": {"class_type": "ImageToMask", "inputs": {"image": ["10", 0], "channel": "red"}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": 0.42, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.70, "embeds_scaling": "V only"}},
        "41": {"class_type": "VAEEncodeForInpaint", "inputs": {
            "pixels": ["9", 0], "vae": ["20", 0], "mask": ["13", 0], "grow_mask_by": 8}},
    }


def post(path, obj):
    req = urllib.request.Request(API + path, data=json.dumps(obj).encode(),
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


def make(seed):
    env = Image.open(ENV / "env_good2_r20.png").convert("RGBA")
    kira = Image.open(ROOT / "Assets" / "Sprites" / "Kira_01_final.png").convert("RGBA")
    scale = 560.0 / kira.height
    kira = kira.resize((int(kira.width * scale), 560), Image.LANCZOS)
    # shrink the baked white rim a hair, then place on the street
    a = kira.getchannel("A").filter(ImageFilter.MinFilter(3))
    kira.putalpha(a)
    x = 650 - kira.width // 2
    y = 718 - kira.height
    init = env.copy()
    init.alpha_composite(kira, (x, y))
    init.convert("RGB").save(OUT / "good_portrait_init.png")
    m = Image.new("L", (W, H), 0)
    m.paste(a.filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.GaussianBlur(2)), (x, y))
    m.convert("RGB").save(OUT / "good_portrait_mask.png")
    face = Image.open(ROOT / "Assets" / "Resources" / "Ending" / "reversal_face.png").convert("RGB")
    fw, fh = face.size
    face = face.crop((int(fw * 0.10), 0, int(fw * 0.90), int(fh * 0.62))).resize((512, 512), Image.LANCZOS)
    upload(face, "r20good_face.png")
    upload(init.convert("RGB"), "r20good_init.png")
    upload(m.convert("RGB"), "r20good_mask.png")
    pid = post("/prompt", {"prompt": workflow("r20good_init.png", "r20good_mask.png", seed),
                           "client_id": str(uuid.uuid4())})["prompt_id"]
    print("queued", pid, flush=True)
    deadline = time.time() + 600
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", flush=True)
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", entry.get("status"), flush=True)
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    (OUT / "good_portrait_v1.png").write_bytes(raw)
    print("saved", OUT / "good_portrait_v1.png", flush=True)


if __name__ == "__main__":
    make(8801)
