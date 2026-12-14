# -*- coding: utf-8 -*-
"""Probe 2: Animagine/Cheyenne + IP-Adapter tight style refs, isolated isometric parcel prompt."""
import sys
import time
from pathlib import Path
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import comfy_client as cc

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "_simshots/r52/style_test"
for n in ("ref_02_houses512.png", "ref_02_beach512.png", "ref_02_farm512.png"):
    cc.upload(OUT / n, "r52_" + n)

POS = ("masterpiece, high score, great score, safe, no humans, scenery, watercolor (medium), traditional media, "
       "painterly, isometric, bird's eye view, from above, wide shot, single building, detached cottage, white stucco walls, "
       "orange terracotta gable roof, wooden shutters, flower box, climbing flowers, stone chimney, wooden door, "
       "small garden plot, cobblestone path, white picket fence, green lawn, flower bed, bright summer sunlight, "
       "cool violet shadows, crisp ink outline, detailed, white background, simple background")
NEG = ("lowres, worst quality, low quality, normal quality, jpeg artifacts, blurry, text, watermark, signature, username, "
       "3d, 3d render, cgi, realistic, photo, photorealistic, plastic, glossy, multiple buildings, city, town, village, "
       "street, landscape, mountain, sky, cloud, ocean, sea, people, character, animal, frame, border, cropped, "
       "close-up, huge flowers, macro, dark, night, overcast, dull, greyscale, monochrome")


def wf(ckpt, seed, ref=None, ip=0.5, width=1024, height=1024):
    w = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": ckpt}, "_meta": {"title": "Load checkpoint"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": POS}, "_meta": {"title": "Positive prompt"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}, "_meta": {"title": "Negative prompt"}},
        "4": {"class_type": "EmptyLatentImage", "inputs": {"width": width, "height": height, "batch_size": 1}, "_meta": {"title": "Latent canvas"}},
        "5": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "seed": seed, "steps": 28, "cfg": 6.0,
                                                   "sampler_name": "euler_ancestral", "scheduler": "karras",
                                                   "positive": ["2", 0], "negative": ["3", 0], "latent_image": ["4", 0],
                                                   "denoise": 1.0}, "_meta": {"title": "Sample"}},
        "6": {"class_type": "VAEDecode", "inputs": {"samples": ["5", 0], "vae": ["1", 2]}, "_meta": {"title": "Decode"}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["6", 0], "filename_prefix": "r52_probe2"}, "_meta": {"title": "Save image"}},
    }
    if ref:
        w["10"] = {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}, "_meta": {"title": "Load IP-Adapter"}}
        w["11"] = {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}, "_meta": {"title": "Load CLIP vision"}}
        w["12"] = {"class_type": "LoadImage", "inputs": {"image": ref}, "_meta": {"title": "Style reference"}}
        w["13"] = {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["10", 0], "image": ["12", 0],
                                                                   "clip_vision": ["11", 0], "weight": ip, "weight_type": "ease in-out",
                                                                   "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.75,
                                                                   "embeds_scaling": "K+V"}, "_meta": {"title": "Apply style reference"}}
        w["5"]["inputs"]["model"] = ["13", 0]
    return w


jobs = [
    ("p2_an_ip_houses_s21", "animagine-xl-3.1.safetensors", 21, "r52_ref_02_houses512.png", 0.50),
    ("p2_an_ip_houses_s22", "animagine-xl-3.1.safetensors", 22, "r52_ref_02_houses512.png", 0.50),
    ("p2_an_base_s23", "animagine-xl-3.1.safetensors", 23, None, 0),
    ("p2_ch_ip_houses_s21", "CHEYENNE_v22_VAE_baked.safetensors", 21, "r52_ref_02_houses512.png", 0.50),
    ("p2_an_ip_center_s24", "animagine-xl-3.1.safetensors", 24, "r52_ref02_center.png", 0.42),
]
for tag, ckpt, seed, ref, ip in jobs:
    t0 = time.time()
    try:
        outs = cc.run_workflow(wf(ckpt, seed, ref, ip), timeout=420)
        im = Image.open(outs[0]).convert("RGB")
        dst = OUT / (tag + ".png")
        im.save(dst)
        im.save(OUT / (tag + ".jpg"), quality=93)
        print(f"{tag}: {im.size} {time.time()-t0:.1f}s", flush=True)
    except Exception as e:
        print(f"{tag}: FAIL {type(e).__name__}: {e}", flush=True)
