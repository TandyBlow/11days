# -*- coding: utf-8 -*-
"""R49 method-A pilot: AI repaint over the 3D guide (depth + line + silhouette + img2img)."""
import io, json, os, shutil, time, urllib.parse, urllib.request
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "R49Resident01"
AI = OUT / "ai"
INP = Path("C:/ComfyUI/input")
API = "http://127.0.0.1:8188"
SEEDS = [490104, 490105, 490106]

PROMPT = ("hand-painted gouache storybook game asset, two story timber house, steep dusty blue-grey wooden "
          "shingle hip roof with a few missing shingles and pale weathered patches on the left slope, two pale "
          "irregular fieldstone chimneys with clay pots, horizontal weathered log walls, timber corner posts "
          "and knee braces, small square windows with cream frames and dim warm golden panes, plank door with "
          "stone steps, muted desaturated earthy palette, aged and weathered, soft brushwork, paper grain, "
          "clean 2:1 isometric view, single building centered, plain cream background")
NEG = ("glossy 3d render, plastic, brick, regular brick courses, photo, photorealistic, text, watermark, "
       "extra windows, extra doors, changed architecture, new roof, multiple buildings, ground, landscape, "
       "people, props, frame, border, cropped, low quality, blurry, smooth gradient, flat shading, gold trim, "
       "gold ridge, shiny, polished, new, bright saturated, neon, cartoon, toy, brick courses, regular bricks")


def stage():
    INP.mkdir(parents=True, exist_ok=True)
    color = Image.open(OUT / "resident01_color.png").convert("RGBA")
    bg = Image.new("RGB", color.size, (245, 238, 225))
    bg.paste(color, (0, 0), color)
    bg.save(INP / "r49_base.png")
    for src, dst in (("resident01_depth.png", "r49_depth.png"), ("resident01_line.png", "r49_line.png"),
                     ("resident01_sil.png", "r49_sil.png")):
        shutil.copy2(OUT / src, INP / dst)
    shutil.copy2(ROOT / "Assets" / "Sprites" / "Resident_01_final.png", INP / "r49_ref.png")
    return color.getchannel("A")


def workflow(seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": PROMPT}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "18": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "18b": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "segment"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "5": {"class_type": "LoadImage", "inputs": {"image": "r49_depth.png"}},
        "17": {"class_type": "LoadImage", "inputs": {"image": "r49_sil.png"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": "r49_line.png"}},
        "20": {"class_type": "LoadImage", "inputs": {"image": "r49_base.png"}},
        "6": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["18", 0], "image": ["5", 0], "strength": 0.85, "start_percent": 0.0, "end_percent": 1.0}},
        "6b": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6", 0], "negative": ["6", 1], "control_net": ["18b", 0], "image": ["17", 0], "strength": 0.30, "start_percent": 0.0, "end_percent": 1.0}},
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6b", 0], "negative": ["6b", 1], "control_net": ["19", 0], "image": ["22", 0], "strength": 0.60, "start_percent": 0.0, "end_percent": 0.85}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": "r49_ref.png"}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": 0.62, "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": seed, "steps": 32, "cfg": 6.2, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["21", 0], "denoise": 0.55}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r49ai_" + str(seed)}},
    }


def post_json(path, payload):
    req = urllib.request.Request(API + path, json.dumps(payload).encode("utf-8"), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def get_json(path):
    with urllib.request.urlopen(API + path, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def main():
    AI.mkdir(parents=True, exist_ok=True)
    alpha = stage()
    mask = alpha.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.0))
    for seed in SEEDS:
        pid = post_json("/prompt", {"prompt": workflow(seed)})["prompt_id"]
        print("queued", seed, pid, flush=True)
        deadline = time.time() + 900
        while time.time() < deadline:
            entry = get_json("/history/" + pid).get(pid)
            if entry and entry.get("outputs"):
                imgs = entry["outputs"].get("14", {}).get("images", [])
                if imgs:
                    img = imgs[0]
                    url = f"{API}/view?filename={urllib.parse.quote(img['filename'])}&type=output"
                    raw = urllib.request.urlopen(url, timeout=60).read()
                    gen = Image.open(io.BytesIO(raw)).convert("RGB").resize((640, 800), Image.LANCZOS)
                    gen = gen.convert("RGBA")
                    gen.putalpha(mask)
                    gen.save(AI / f"r49_ai_{seed}.png")
                    print("saved", AI / f"r49_ai_{seed}.png", flush=True)
                    break
            time.sleep(3)
        else:
            print("timeout", seed)


if __name__ == "__main__":
    main()
