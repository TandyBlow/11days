# -*- coding: utf-8 -*-
"""R49C: masked local inpaint of the R49B Resident_02 draft (base SDXL, full-frame)."""
import io
import json
import os
import shutil
import sys
import time
import urllib.parse
import urllib.request
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import binary_dilation, gaussian_filter

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
C = ROOT / "ArtSource" / "R49C"
INP = Path("C:/ComfyUI/input")
API = "http://127.0.0.1:8188"
OUT = C / "resident02_inpaint"
SEEDS = [int(x) for x in sys.argv[1:]] or [490501, 490502, 490503]

POS = (
    "hand-painted gouache storybook game asset, solid weathered blue horizontal plank wall, "
    "one small dark window with pale frame, same muted palette and brushwork as the surrounding "
    "house, visible brush strokes, paper grain, flat diffuse lighting, clean 2:1 isometric view"
)
NEG = (
    "open interior, open frame, shelves, doors, pavilion, gazebo, extra windows, text, watermark, "
    "glossy 3d render, plastic, photo, smooth gradient, flat shading, shiny, polished, new, bright "
    "saturated, neon, cartoon, toy, purple, magenta, gold trim, specular highlights, glowing edges"
)


def stage():
    INP.mkdir(parents=True, exist_ok=True)
    shutil.copy2(C / "ref" / "mask_open_r02.png", INP / "r49c_r02_mask.png")
    shutil.copy2(ROOT / "ArtSource/R49BTypes/resident02/resident02_line.png", INP / "r49c_r02_line.png")
    shutil.copy2(ROOT / "Assets/Sprites/Resident_02_final.png", INP / "r49c_r02_ref.png")
    im = Image.open(ROOT / "Assets/StrataShowcase/Art/R49B/Resident02_2D.png").convert("RGBA")
    bg = Image.new("RGB", im.size, (245, 238, 225))
    bg.paste(im, (0, 0), im)
    bg.save(INP / "r49c_r02_base.png")


def workflow(seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": POS}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}},
        "4": {"class_type": "LoadImage", "inputs": {"image": "r49c_r02_base.png"}},
        "5": {"class_type": "LoadImageMask", "inputs": {"image": "r49c_r02_mask.png", "channel": "red"}},
        "6": {"class_type": "LoadImage", "inputs": {"image": "r49c_r02_line.png"}},
        "7": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "8": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["7", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "9": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["8", 0], "image": ["6", 0], "strength": 0.35, "start_percent": 0.0, "end_percent": 0.65}},
        "10": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "11": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "12": {"class_type": "LoadImage", "inputs": {"image": "r49c_r02_ref.png"}},
        "13": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["10", 0], "image": ["12", 0], "clip_vision": ["11", 0], "weight": 0.60, "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "14": {"class_type": "DifferentialDiffusion", "inputs": {"model": ["13", 0], "strength": 1.0}},
        "15": {"class_type": "VAEEncodeForInpaint", "inputs": {"pixels": ["4", 0], "vae": ["1", 2], "mask": ["5", 0], "grow_mask_by": 8}},
        "16": {"class_type": "KSampler", "inputs": {"model": ["14", 0], "seed": seed, "steps": 30, "cfg": 5.5, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["9", 0], "negative": ["9", 1], "latent_image": ["15", 0], "denoise": 1.0}},
        "17": {"class_type": "VAEDecode", "inputs": {"samples": ["16", 0], "vae": ["1", 2]}},
        "18": {"class_type": "SaveImage", "inputs": {"images": ["17", 0], "filename_prefix": "r49c_r02_raw"}},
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


def composite(raw, seed):
    draft = Image.open(ROOT / "Assets/StrataShowcase/Art/R49B/Resident02_2D.png").convert("RGBA")
    m = np.asarray(Image.open(C / "ref" / "mask_open_r02.png").convert("L")).astype(np.float32) / 255.0
    m = binary_dilation(m > 0.5, iterations=3).astype(np.float32)
    m = gaussian_filter(m, 2.0)[..., None]
    a = np.asarray(draft).astype(np.float32) / 255.0
    r = np.asarray(raw.resize(draft.size, Image.LANCZOS)).astype(np.float32) / 255.0
    out = a.copy()
    out[..., :3] = a[..., :3] * (1 - m) + r * m
    p = OUT / f"r02_inpaint_{seed}.png"
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(p)
    print("composited", p, flush=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    stage()
    for seed in SEEDS:
        pid = post_json("/prompt", {"prompt": workflow(seed)})["prompt_id"]
        print("queued", seed, pid, flush=True)
        deadline = time.time() + 900
        while time.time() < deadline:
            entry = get_json("/history/" + pid).get(pid)
            if entry and entry.get("outputs"):
                imgs = entry["outputs"].get("18", {}).get("images", [])
                if imgs:
                    img = imgs[0]
                    url = f"{API}/view?filename={urllib.parse.quote(img['filename'])}&type=output"
                    raw_bytes = urllib.request.urlopen(url, timeout=60).read()
                    raw = Image.open(io.BytesIO(raw_bytes)).convert("RGB")
                    raw.save(OUT / f"r02_inpaint_raw_{seed}.png")
                    composite(raw, seed)
                    break
            time.sleep(3)
        else:
            print("timeout", seed, flush=True)


if __name__ == "__main__":
    main()
