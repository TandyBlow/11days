# -*- coding: utf-8 -*-
"""Round 38 批量重绘：灰模深度/剪影 + 原贴图身份 → SDXL。

直接与本机 ComfyUI (127.0.0.1:8188) 交互；输入复制到 C:/ComfyUI/input。
用法：python Tools/r38_batch.py [只跑这些名字...]
"""
from __future__ import annotations

import json
import os
import shutil
import sys
import time
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GREY = os.path.join(ROOT, "ArtSource", "R38Greybox")
SPRITES = os.path.join(ROOT, "Assets", "Sprites")
OUT = os.path.join(ROOT, "ArtSource", "Props", "gen_r38")
COMFY_INPUT = r"C:/ComfyUI/input"
COMFY = "http://127.0.0.1:8188"

# 生成尺寸：优先读灰模输出的 dims.json（画布=灰模自动适配尺寸）
DIMS = {
    "Resident_01_final": (640, 754), "Resident_02_final": (640, 805),
    "Resident_03_final": (640, 565), "Resident_04_final": (640, 721),
    "Resident_05_final": (640, 528), "Resident_07_final": (640, 565),
    "Shop_1": (640, 602), "Shop_2": (640, 620), "Shop_3": (640, 601),
    "Shop_4": (640, 587), "Shop_5": (640, 539), "Shop_6": (640, 613),
    "Farmland_00_final": (640, 299), "Tower": (640, 792),
}
_dims_path = os.path.join(ROOT, "ArtSource", "R38Greybox", "dims.json")
if os.path.exists(_dims_path):
    with open(_dims_path, encoding="utf-8") as _f:
        DIMS.update({k: tuple(v) for k, v in json.load(_f).items()})

# 四个试点：提示词按原素材逐栋描述（2026-12-06 用户裁定先跑这四栋）
# name: (提示词, 负向补充, 种子)
JOBS = {
    "Resident_01_final": (
        "watercolor storybook game asset, two story log cabin, steep dusty blue-grey wooden shingle roof with a few missing shingles, horizontal round log walls, tall wooden chimney stack with metal pipe, small attic window, two square windows with dark wooden shutters and visible window frames, plank door with iron hinges, horizontal weathered wood boards, muted earthy palette, hand-painted watercolor wash, soft paper grain, single building centered, plain cream background",
        "glossy 3d render, plastic, red roof, stone house, blank featureless wall, glowing paper wall, light rays, lantern, background scenery, workbench, ruler, shelf, props", 380101),
    "Resident_02_final": (
        "watercolor storybook game asset, small hut raised on tall wooden stilts, large teal-green thatched roof with layered straw texture, open wooden deck, wooden ladder stairs up to the door, hanging rope, exposed timber piles underneath, single small window, muted earthy palette, hand-painted watercolor wash, soft paper grain, single building centered, plain cream background",
        "glossy 3d render, plastic, stone, tiled roof", 380102),
    "Resident_04_final": (
        "watercolor storybook game asset, square stone watchtower with crenellated flat battlements, wide square stone base filling the plot, tall arched windows with wooden shutters on the upper floor, dark arched passage at the base, weathered pale limestone block masonry with moss stains, small stone balcony, muted earthy palette, hand-painted watercolor wash, soft paper grain, single isolated tower centered, plain cream background",
        "glossy 3d render, plastic, house roof, pitched roof, trees, foliage, landscape painting, forest, painting on wall, narrow base", 380104),
    "Shop_4": (
        "watercolor storybook game asset, open wooden fish stall, large orange and cream striped cloth awning on timber posts, wooden counter with crates of blue fish on ice, hanging fish sign board, stacked wooden crates and baskets, muted earthy palette, hand-painted watercolor wash, soft paper grain, single stall centered, plain cream background",
        "glossy 3d render, plastic, house, tower, walls, frame, border, picture frame, striped border, shelves, pots, background scenery, props", 380110),
}
# 其余 10 栋的提示词待四栋试点通过后按原素材逐栋重写，避免再次走形。

# 身份特征弱的栋提高 IP-Adapter 权重
IP_WEIGHT = {"Resident_01_final": 0.70, "Resident_04_final": 0.55, "Shop_4": 0.60}
# 用原素材做低强度线稿约束，恢复门窗细节（几何仍由深度/剪影约束主导）
LINEART = {"Resident_01_final", "Resident_04_final"}


def stage_inputs(names):
    os.makedirs(COMFY_INPUT, exist_ok=True)
    staged = {}
    for name in names:
        for suffix, src in (("depth", os.path.join(GREY, name + "_depth.png")),
                            ("sil", os.path.join(GREY, name + "_sil.png")),
                            ("ref", os.path.join(SPRITES, name + ".png"))):
            if not os.path.exists(src):
                print("MISSING", src)
                return None
            dst = os.path.join(COMFY_INPUT, f"r38_{name}_{suffix}.png")
            shutil.copy2(src, dst)
            staged[suffix] = f"r38_{name}_{suffix}.png"
    return staged


def workflow(staged, prompt, neg, seed, name):
    W, H = DIMS.get(name, (640, 640))
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": prompt}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": "photo, 3d render, glossy, text, watermark, people, ground, landscape, multiple buildings, cropped, close-up, abstract, collage, floating planks, " + neg}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "18": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "18b": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "segment"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "5": {"class_type": "LoadImage", "inputs": {"image": staged["depth"]}},
        "17": {"class_type": "LoadImage", "inputs": {"image": staged["sil"]}},
        "6": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["18", 0], "image": ["5", 0], "strength": 0.90, "start_percent": 0.0, "end_percent": 1.0}},
        "6b": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6", 0], "negative": ["6", 1], "control_net": ["18b", 0], "image": ["17", 0], "strength": 0.85, "start_percent": 0.0, "end_percent": 1.0}},
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6b", 0], "negative": ["6b", 1], "control_net": ["19", 0], "image": ["9", 0], "strength": 0.35 if name in LINEART else 0.0, "start_percent": 0.0, "end_percent": 0.8}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": staged["ref"]}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": IP_WEIGHT.get(name, 0.55), "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "11": {"class_type": "EmptyLatentImage", "inputs": {"width": W, "height": H, "batch_size": 1}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": seed, "steps": 32, "cfg": 6.0, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["11", 0], "denoise": 1.0}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r38b_" + str(seed)}},
    }


def post_json(path, payload):
    req = urllib.request.Request(COMFY + path, json.dumps(payload).encode("utf-8"),
                                 {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def get_json(path):
    with urllib.request.urlopen(COMFY + path, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def run_one(name):
    prompt, neg, seed = JOBS[name]
    staged = stage_inputs([name]) if not name.startswith("r38_") else None
    if staged is None:
        return None
    wf = workflow(staged, prompt, neg, seed, name)
    res = post_json("/prompt", {"prompt": wf})
    pid = res["prompt_id"]
    print("queued", name, pid, flush=True)
    while True:
        hist = get_json("/history/" + pid)
        entry = hist.get(pid)
        if entry and entry.get("outputs"):
            outs = entry["outputs"].get("14", {}).get("images", [])
            if outs:
                fn = outs[0]["filename"]
                url = COMFY + "/view?filename=" + urllib.parse.quote(fn) + "&type=output"
                os.makedirs(OUT, exist_ok=True)
                dst = os.path.join(OUT, f"{name}__{seed}.png")
                with urllib.request.urlopen(url, timeout=60) as r, open(dst, "wb") as f:
                    f.write(r.read())
                print("saved", dst, flush=True)
                return dst
        status = get_json("/queue")
        time.sleep(4)


def main():
    targets = sys.argv[1:] or list(JOBS.keys())
    for name in targets:
        if name not in JOBS:
            print("unknown", name)
            continue
        run_one(name)


if __name__ == "__main__":
    main()
