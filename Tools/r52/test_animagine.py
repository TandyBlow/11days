# -*- coding: utf-8 -*-
"""First style probe: Animagine XL 3.1 vs CHEYENNE vs SDXL base, plain prompt and IP-Adapter style ref."""
import sys
import time
from pathlib import Path
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import comfy_client as cc

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "_simshots/r52/style_test"
OUT.mkdir(parents=True, exist_ok=True)
REFS = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215")

# style reference: center crop of concept 02 (town + buildings + plaza)
ref = Image.open(REFS / "02_繁花小镇.png").convert("RGB")
ref_crop = ref.crop((int(1347 * 0.26), int(1167 * 0.18), int(1347 * 0.74), int(1167 * 0.66)))
ref_crop.save(OUT / "ref_02_center512.png")
cc.upload(OUT / "ref_02_center512.png", "r52_ref02_center.png")

POS = ("masterpiece, high score, great score, safe, no humans, scenery, watercolor (medium), traditional media, "
       "painterly, anime style background art, isometric, single building, cozy two-story house, white stucco walls, "
       "orange terracotta gable roof, wooden shutters, flower boxes with pink flowers, climbing vines, stone chimney, "
       "wooden door, small stone path and flower garden, bright summer sunlight, cool violet shadows, soft brush strokes, "
       "visible paper texture, crisp ink outline, detailed, white background, simple background")
NEG = ("lowres, bad quality, worst quality, low quality, normal quality, jpeg artifacts, blurry, text, watermark, "
       "signature, 3d, 3d render, realistic, photo, photorealistic, cgi, plastic, glossy, multiple buildings, city, "
       "people, character, frame, border, cropped, dark, night, overcast, dull")


def wf_basic(ckpt, positive, negative, seed, width=1024, height=1024, steps=28, cfg=6.0):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": ckpt}, "_meta": {"title": "Load checkpoint"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": positive}, "_meta": {"title": "Positive prompt"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": negative}, "_meta": {"title": "Negative prompt"}},
        "4": {"class_type": "EmptyLatentImage", "inputs": {"width": width, "height": height, "batch_size": 1}, "_meta": {"title": "Latent canvas"}},
        "5": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "seed": seed, "steps": steps, "cfg": cfg,
                                                   "sampler_name": "euler_ancestral", "scheduler": "karras",
                                                   "positive": ["2", 0], "negative": ["3", 0], "latent_image": ["4", 0],
                                                   "denoise": 1.0}, "_meta": {"title": "Sample"}},
        "6": {"class_type": "VAEDecode", "inputs": {"samples": ["5", 0], "vae": ["1", 2]}, "_meta": {"title": "Decode"}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["6", 0], "filename_prefix": "r52_probe"}, "_meta": {"title": "Save image"}},
    }


def wf_ip(ckpt, positive, negative, seed):
    w = wf_basic(ckpt, positive, negative, seed)
    w["10"] = {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}, "_meta": {"title": "Load IP-Adapter"}}
    w["11"] = {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}, "_meta": {"title": "Load CLIP vision"}}
    w["12"] = {"class_type": "LoadImage", "inputs": {"image": "r52_ref02_center.png"}, "_meta": {"title": "Style reference"}}
    w["13"] = {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["10", 0], "image": ["12", 0],
                                                               "clip_vision": ["11", 0], "weight": 0.62, "weight_type": "ease in-out",
                                                               "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.75,
                                                               "embeds_scaling": "K+V"}, "_meta": {"title": "Apply style reference"}}
    w["5"]["inputs"]["model"] = ["13", 0]
    return w


jobs = [
    ("animagine_base_s11", "animagine-xl-3.1.safetensors", 11, False),
    ("animagine_ip_s11", "animagine-xl-3.1.safetensors", 11, True),
    ("cheyenne_base_s11", "CHEYENNE_v22_VAE_baked.safetensors", 11, False),
    ("sdxl_base_s11", "sd_xl_base_1.0.safetensors", 11, False),
]
for tag, ckpt, seed, use_ip in jobs:
    t0 = time.time()
    wf = wf_ip(ckpt, POS, NEG, seed) if use_ip else wf_basic(ckpt, POS, NEG, seed)
    try:
        outs = cc.run_workflow(wf, timeout=420)
        im = Image.open(outs[0]).convert("RGB")
        dst = OUT / (tag + ".png")
        im.save(dst)
        print(f"{tag}: {im.size} {time.time()-t0:.1f}s -> {dst}", flush=True)
    except Exception as e:
        print(f"{tag}: FAIL {type(e).__name__}: {e}", flush=True)
