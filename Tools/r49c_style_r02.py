# -*- coding: utf-8 -*-
"""R49C: painterly style pass on the corrected Resident_02 structural draft."""
import io
import json
import shutil
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
C = ROOT / "ArtSource" / "R49C"
INP = Path("C:/ComfyUI/input")
API = "http://127.0.0.1:8188"
OUT = C / "resident02_style2"
SRC = C / "resident02fix" / "ai3" / "resident02fix2_ai_490423.png"
DEPTH = C / "resident02fix" / "resident02fix_depth.png"
REF = ROOT / "Assets" / "Sprites" / "Resident_02_final.png"
SEEDS = [490441, 490442, 490443]

POS = (
    "loose watercolor and gouache brushwork, hand-painted storybook game asset, visible paper "
    "texture, uneven painted edges, matte pigment, muted earthy palette, stilt hut with solid blue "
    "plank cabin, teal thatch roof, wooden veranda and stair, warm window, 2:1 isometric view, "
    "cream background"
)
NEG = (
    "3d render, cg, glossy, plastic, clean edges, smooth gradient, flat shading, airbrushed, photo, "
    "text, watermark, neon, cartoon, toy, specular highlights, smooth plastic, vector art"
)


def stage():
    INP.mkdir(parents=True, exist_ok=True)
    im = Image.open(SRC).convert("RGBA")
    bg = Image.new("RGB", im.size, (245, 238, 225))
    bg.paste(im, (0, 0), im)
    bg.save(INP / "r49c_style_base.png")
    shutil.copy2(DEPTH, INP / "r49c_style_depth.png")
    shutil.copy2(REF, INP / "r49c_style_ref.png")


def workflow(seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": POS}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "5": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "6": {"class_type": "LoadImage", "inputs": {"image": "r49c_style_depth.png"}},
        "7": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["5", 0], "image": ["6", 0], "strength": 0.55, "start_percent": 0.0, "end_percent": 0.80}},
        "8": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "9": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "10": {"class_type": "LoadImage", "inputs": {"image": "r49c_style_ref.png"}},
        "11": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["8", 0], "image": ["10", 0], "clip_vision": ["9", 0], "weight": 0.70, "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.75, "embeds_scaling": "K+V"}},
        "12": {"class_type": "LoadImage", "inputs": {"image": "r49c_style_base.png"}},
        "13": {"class_type": "VAEEncode", "inputs": {"pixels": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "KSampler", "inputs": {"model": ["11", 0], "seed": seed, "steps": 30, "cfg": 6.0, "sampler_name": "euler", "scheduler": "karras", "positive": ["7", 0], "negative": ["7", 1], "latent_image": ["13", 0], "denoise": 0.60}},
        "15": {"class_type": "VAEDecode", "inputs": {"samples": ["14", 0], "vae": ["1", 2]}},
        "16": {"class_type": "SaveImage", "inputs": {"images": ["15", 0], "filename_prefix": "r49c_style"}},
    }


def post_json(path, payload):
    req = urllib.request.Request(API + path, json.dumps(payload).encode("utf-8"), {"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            return json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        print("HTTP", e.code, e.read().decode("utf-8", "replace"), flush=True)
        raise


def get_json(path):
    with urllib.request.urlopen(API + path, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    stage()
    alpha = Image.open(SRC).getchannel("A")
    for seed in SEEDS:
        pid = post_json("/prompt", {"prompt": workflow(seed)})["prompt_id"]
        print("queued", seed, pid, flush=True)
        deadline = time.time() + 900
        while time.time() < deadline:
            entry = get_json("/history/" + pid).get(pid)
            if entry and entry.get("outputs"):
                imgs = entry["outputs"].get("16", {}).get("images", [])
                if imgs:
                    img = imgs[0]
                    url = f"{API}/view?filename={urllib.parse.quote(img['filename'])}&type=output"
                    raw = urllib.request.urlopen(url, timeout=60).read()
                    gen = Image.open(io.BytesIO(raw)).convert("RGB").resize((640, 800), Image.LANCZOS).convert("RGBA")
                    gen.putalpha(alpha)
                    gen.save(OUT / f"r02_style_{seed}.png")
                    print("saved", seed, flush=True)
                    break
            time.sleep(3)
        else:
            print("timeout", seed, flush=True)


if __name__ == "__main__":
    main()
