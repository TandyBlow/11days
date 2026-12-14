# -*- coding: utf-8 -*-
"""Probe 3: guide + ControlNet Union + Animagine + IP-Adapter (style transfer) variants."""
import sys
import time
from pathlib import Path
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import comfy_client as cc

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "_simshots/r52/pipeline_test"
OUT.mkdir(parents=True, exist_ok=True)
G = ROOT / "_simshots/r52/guides"

for n in ("res01_color.png", "res01_line.png", "res01_depth.png"):
    cc.upload(G / n, "r52_" + n)
cc.upload(ROOT / "_simshots/r52/style_test/ref_02_houses512.png", "r52_ref_02_houses512.png")

POS = ("masterpiece, high score, great score, safe, no humans, scenery, watercolor (medium), traditional media, "
       "painterly, isometric, single building, cottage, white stucco walls, orange terracotta gable roof, "
       "blue wooden shutters, flower boxes, pink flowers, stone chimney, wooden front door, small garden, "
       "green lawn, white picket fence, stone path, flower bed, bright summer sunlight, cool violet shadows, "
       "crisp ink outline, detailed, white background")
NEG = ("lowres, worst quality, low quality, normal quality, jpeg artifacts, blurry, text, watermark, signature, "
       "3d, 3d render, cgi, realistic, photo, photorealistic, plastic, glossy, multiple buildings, city, town, "
       "village, street, landscape, mountain, sky, cloud, ocean, people, character, animal, frame, border, "
       "cropped, close-up, dark, night, overcast, dull")


def wf(seed, ip_mode=None, ip_weight=0.85, denoise=0.82, use_img2img=True, cn_depth=0.75, cn_line=0.65):
    w = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}, "_meta": {"title": "Load Animagine"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": POS}, "_meta": {"title": "Positive prompt"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}, "_meta": {"title": "Negative prompt"}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}, "_meta": {"title": "Load ControlNet Union"}},
        "5": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}, "_meta": {"title": "Depth type"}},
        "6": {"class_type": "LoadImage", "inputs": {"image": "r52_res01_depth.png"}, "_meta": {"title": "Depth guide"}},
        "7": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["5", 0],
                                                                   "image": ["6", 0], "strength": cn_depth, "start_percent": 0.0, "end_percent": 1.0},
              "_meta": {"title": "Apply depth"}},
        "8": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}, "_meta": {"title": "Lineart type"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": "r52_res01_line.png"}, "_meta": {"title": "Line guide"}},
        "10": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["7", 0], "negative": ["7", 1], "control_net": ["8", 0],
                                                                    "image": ["9", 0], "strength": cn_line, "start_percent": 0.0, "end_percent": 0.9},
               "_meta": {"title": "Apply lineart"}},
        "30": {"class_type": "VAEDecode", "inputs": {"samples": ["20", 0], "vae": ["1", 2]}, "_meta": {"title": "Decode"}},
        "31": {"class_type": "SaveImage", "inputs": {"images": ["30", 0], "filename_prefix": "r52_pipe"}, "_meta": {"title": "Save image"}},
    }
    model_src = ["1", 0]
    if ip_mode:
        w["11"] = {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}, "_meta": {"title": "Load IP-Adapter"}}
        w["12"] = {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}, "_meta": {"title": "Load CLIP vision"}}
        w["13"] = {"class_type": "LoadImage", "inputs": {"image": "r52_ref_02_houses512.png"}, "_meta": {"title": "Style reference"}}
        w["14"] = {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["11", 0], "image": ["13", 0], "clip_vision": ["12", 0],
                                                                  "weight": ip_weight, "weight_type": ip_mode, "combine_embeds": "concat",
                                                                  "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"},
               "_meta": {"title": "Apply IP-Adapter"}}
        model_src = ["14", 0]
    if use_img2img:
        w["15"] = {"class_type": "LoadImage", "inputs": {"image": "r52_res01_color.png"}, "_meta": {"title": "Color guide"}}
        w["16"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["15", 0], "vae": ["1", 2]}, "_meta": {"title": "Encode guide"}}
        latent = ["16", 0]
    else:
        w["17"] = {"class_type": "EmptyLatentImage", "inputs": {"width": 1024, "height": 1024, "batch_size": 1}, "_meta": {"title": "Latent"}}
        latent = ["17", 0]
    w["20"] = {"class_type": "KSampler", "inputs": {"model": model_src, "seed": seed, "steps": 30, "cfg": 6.0,
                                                    "sampler_name": "euler_ancestral", "scheduler": "karras",
                                                    "positive": ["10", 0], "negative": ["10", 1], "latent_image": latent,
                                                    "denoise": denoise if use_img2img else 1.0}, "_meta": {"title": "Sample"}}
    return w


jobs = [
    ("p3_img2img_cn_ipstyle", dict(seed=31, ip_mode="style transfer", ip_weight=0.85, denoise=0.82)),
    ("p3_t2i_cn_nop", dict(seed=31, ip_mode=None, denoise=1.0, use_img2img=False)),
    ("p3_img2img_cn_ipstyleprecise", dict(seed=32, ip_mode="style transfer precise", ip_weight=1.0, denoise=0.85)),
    ("p3_img2img_cn_ipcompose", dict(seed=32, ip_mode="ease in-out", ip_weight=0.45, denoise=0.85)),
]
for tag, kw in jobs:
    t0 = time.time()
    try:
        outs = cc.run_workflow(wf(**kw), timeout=480)
        im = Image.open(outs[0]).convert("RGB")
        im.save(OUT / (tag + ".png"))
        print(f"{tag}: {time.time()-t0:.1f}s", flush=True)
    except Exception as e:
        print(f"{tag}: FAIL {type(e).__name__}: {e}", flush=True)
