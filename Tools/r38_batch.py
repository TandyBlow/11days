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
        "watercolor storybook game asset, two story log cabin, steep dusty blue-grey wooden shingle roof with a few missing shingles, horizontal round log walls, tall wooden chimney stack with metal pipe, small attic window, two square windows with dark wooden shutters on the front wall, plank door with iron hinges and small steps, horizontal weathered wood boards, muted earthy palette, hand-painted watercolor wash, soft paper grain, single building centered, plain cream background",
        "glossy 3d render, plastic, red roof, stone house, blank featureless wall, glowing paper wall, light rays, lantern, background scenery, workbench, ruler, shelf, props", 380101),
    "Resident_02_final": (
        "watercolor storybook game asset, small hut raised on tall wooden stilts, large teal-green thatched roof with layered straw texture, plain weathered wooden plank walls, open wooden deck, wooden ladder stairs up to the door, hanging rope, exposed timber piles underneath, single small window, muted earthy palette, hand-painted watercolor wash, soft paper grain, single building centered, plain cream background",
        "glossy 3d render, plastic, stone, tiled roof, blue stripes, striped walls", 380102),
    "Resident_04_final": (
        "watercolor storybook game asset, square stone watchtower with crenellated flat battlements, wide square stone base filling the plot, two tall arched windows with dark stone reveals on the front wall, a dark arched passage at the base, weathered pale limestone block masonry with moss stains, small stone balcony, muted earthy palette, hand-painted watercolor wash, soft paper grain, single isolated tower centered, plain cream background",
        "glossy 3d render, plastic, house roof, pitched roof, trees, foliage, landscape painting, forest, painting on wall, narrow base, blank featureless wall, plain stone wall", 380104),
    "Shop_4": (
        "watercolor storybook game asset, open fish market stall, large orange and cream striped fabric awning stretched tight on four wooden posts with a scalloped hem, wooden counter with crates of blue fish on ice, hanging fish sign, wooden counter under the awning with blue fish crates at the front, stacked baskets, muted earthy palette, hand-painted watercolor wash, soft paper grain, single stall centered, plain cream background",
        "glossy 3d render, plastic, house, tower, walls, frame, border, picture frame, striped border, shelves, pots, background scenery, props, wooden roof, planks, tiles, solid roof", 380110),
    # 以下 10 栋提示词于 2026-12-06 按原素材逐栋重写（含各自屋顶/结构特征）
    "Resident_03_final": (
        "watercolor storybook game asset, small stone cottage, steep damaged purple-grey scalloped shingle roof with a ragged hole showing rafters, rubble stone walls with plaster patches, two stone chimneys, timber framed gable above an arched wooden door, small lattice windows, stone steps, muted earthy palette, hand-painted watercolor wash, soft paper grain, single cottage centered, plain cream background",
        "glossy 3d render, plastic, red roof, tower, snow", 380103),
    "Resident_05_final": (
        "watercolor storybook game asset, square courtyard house with a central open courtyard, hipped red clay tile roof with a square courtyard opening, cream stucco walls, green wooden shutters and doors, potted plants and a small table inside the courtyard, tiled steps, muted earthy palette, hand-painted watercolor wash, soft paper grain, single building centered, plain cream background",
        "glossy 3d render, plastic, tower, thatched roof", 380105),
    "Resident_07_final": (
        "watercolor storybook game asset, grand two story manor of weathered red brick and pale stone, large terracotta tiled hipped roof, tall arched windows with dark frames, stone quoins at the corners, columned entrance porch with steps, muted earthy palette, hand-painted watercolor wash, soft paper grain, single manor centered, plain cream background",
        "glossy 3d render, plastic, thatch, modern", 380106),
    "Shop_1": (
        "watercolor storybook game asset, small roadside stall, teal blue cloth awning stretched on two wooden posts, wooden table with bottles and jars, a white cloth, stacked crates, muted earthy palette, hand-painted watercolor wash, soft paper grain, single stall centered, plain cream background",
        "glossy 3d render, plastic, house, tower, walls", 380107),
    "Shop_2": (
        "watercolor storybook game asset, cozy little shop stall with a small thatched roof on two timber posts, wooden counter with trays of produce, a barrel and a basket, a cloth hanging on one post, stone rubble base, muted earthy palette, hand-painted watercolor wash, soft paper grain, single stall centered, plain cream background",
        "glossy 3d render, plastic, modern, house", 380108),
    "Shop_3": (
        "watercolor storybook game asset, mid size open market stall with a broad thatched roof, stone slab base, timber counters with trays of produce, a barrel and stacked crates, a wooden signboard on the right post, muted earthy palette, hand-painted watercolor wash, soft paper grain, single stall centered, plain cream background",
        "glossy 3d render, plastic, modern, house", 380109),
    "Shop_5": (
        "watercolor storybook game asset, pottery shop with an open lean-to shelter, orange clay tile roof on wooden posts, rows of clay pots and jars on a stone base, a potter's wheel, muted earthy palette, hand-painted watercolor wash, soft paper grain, single shop centered, plain cream background",
        "glossy 3d render, plastic, modern, house, tower", 380111),
    "Shop_6": (
        "watercolor storybook game asset, two story shop with a large thatched roof, blue painted wooden window frames and counter, open ground floor counter with goods, hanging sign, wooden beams, muted earthy palette, hand-painted watercolor wash, soft paper grain, single shop centered, plain cream background",
        "glossy 3d render, plastic, tower, modern", 380112),
    "Farmland_00_final": (
        "watercolor storybook game asset, flat farm plot with a low wooden border, dark tilled soil rows with young green vegetable sprouts in neat rows, muted earthy palette, hand-painted watercolor wash, soft paper grain, single plot centered, plain cream background",
        "glossy 3d render, plastic, buildings, trees, flowers", 380113),
    "Tower": (
        "watercolor storybook game asset, wooden watchtower on four splayed timber legs, octagonal wooden platform with railing and a central pole, small flag on a pole, teal crystal floating above the platform, fenced base on the ground, muted earthy palette, hand-painted watercolor wash, soft paper grain, single tower centered, plain cream background",
        "glossy 3d render, plastic, stone, house", 380114),
}

# 身份特征弱的栋提高 IP-Adapter 权重
IP_WEIGHT = {"Resident_01_final": 0.70, "Resident_04_final": 0.65, "Shop_4": 0.60}
# 用原素材做低强度线稿约束，恢复门窗细节（几何仍由深度/剪影约束主导）
LINEART = {"Resident_01_final", "Resident_03_final", "Resident_04_final", "Resident_05_final", "Resident_07_final"}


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
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6b", 0], "negative": ["6b", 1], "control_net": ["19", 0], "image": ["9", 0], "strength": 0.60 if name in LINEART else 0.0, "start_percent": 0.0, "end_percent": 0.8}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": staged["ref"]}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": IP_WEIGHT.get(name, 0.55), "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "11": {"class_type": "EmptyLatentImage", "inputs": {"width": W, "height": H, "batch_size": 1}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": seed, "steps": int(os.environ.get("R38_STEPS", "32")), "cfg": 6.0, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["11", 0], "denoise": 1.0}},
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




# ---- 结构模式（R38_MODE=struct）：色块 img2img + 深度/线稿/剪影，AI 只补材质 ----
STRUCT_DIR = os.path.join(ROOT, "ArtSource", "R38Struct")
STRUCT_MODE = os.environ.get("R38_MODE") == "struct"
STRUCT_PROMPTS = {
    "Resident_01_final": ("loose hand-painted watercolor over the given structure, visible brush strokes, wet pigment blooms, uneven washes, paper grain, deep shaded dark brown log walls on both visible faces, dusty blue wooden shingles, deep dark window openings, aged timber with grey weathering, dark wooden gable ends, dim warm interior glow, stone door step, soft paper grain, muted earthy palette, plain cream background",
                           "glossy 3d render, plastic, text, watermark, people, extra windows, extra doors, changed architecture, new roof, smooth gradient, flat shading, vector illustration, pastel 3d, airbrushed, bright orange walls, overexposed"),
    "Resident_02_final": ("loose hand-painted watercolor over the given structure, visible brush strokes, wet pigment blooms, uneven washes, paper grain, weathered wooden planks, teal-green straw thatch roof, dark wooden stilts and ladder, soft paper grain, muted earthy palette, plain cream background",
                           "glossy 3d render, plastic, text, watermark, people, extra windows, extra doors, changed architecture, new roof, smooth gradient, flat shading, vector illustration, pastel 3d, airbrushed, glossy highlight, glass reflection, specular"),
    "Resident_04_final": ("loose hand-painted watercolor over the given structure, visible brush strokes, wet pigment blooms, uneven washes, paper grain, weathered pale limestone blocks with moss stains, dark stone window reveals, soft paper grain, muted earthy palette, plain cream background",
                           "glossy 3d render, plastic, text, watermark, people, extra windows, extra doors, changed architecture, new roof, smooth gradient, flat shading, vector illustration, pastel 3d, airbrushed, glossy highlight, glass reflection, specular"),
    "Shop_4": ("loose hand-painted watercolor over the given structure, visible brush strokes, wet pigment blooms, uneven washes, paper grain, orange and cream striped fabric awning, weathered wooden posts and counter, crates of blue fish, soft paper grain, muted earthy palette, plain cream background",
                "glossy 3d render, plastic, text, watermark, people, extra windows, extra doors, changed architecture, new roof, smooth gradient, flat shading, vector illustration, pastel 3d, airbrushed, glossy highlight, glass reflection, specular"),
}


def stage_struct(name):
    import shutil
    import numpy as _np
    from PIL import Image as _Img
    os.makedirs(COMFY_INPUT, exist_ok=True)
    staged = {}
    for suffix, fn in (("depth", "_depth.png"), ("sil", "_sil.png"), ("line", "_line.png"), ("block", "_block.png")):
        src = os.path.join(STRUCT_DIR, name + fn)
        if not os.path.exists(src):
            print("MISSING", src)
            return None
        dst = os.path.join(COMFY_INPUT, f"r38s_{name}_{suffix}.png")
        if suffix == "block":
            # 色块铺到纸色底（img2img 底图不能是黑色背景）
            block = _Img.open(src).convert("RGB")
            sil = _np.asarray(_Img.open(os.path.join(STRUCT_DIR, name + "_sil.png")).convert("L")) > 128
            bg = _Img.new("RGB", block.size, (245, 238, 225))
            mask = _Img.fromarray((sil * 255).astype(_np.uint8), "L")
            bg.paste(block, (0, 0), mask)
            bg.convert("RGBA").save(dst)
        else:
            shutil.copy2(src, dst)
        staged[suffix] = f"r38s_{name}_{suffix}.png"
    ref = os.path.join(SPRITES, name + ".png")
    dst = os.path.join(COMFY_INPUT, f"r38s_{name}_ref.png")
    shutil.copy2(ref, dst)
    staged["ref"] = f"r38s_{name}_ref.png"
    return staged


def workflow_struct(staged, prompt, neg, seed, name):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": prompt}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": "photo, 3d render, glossy, text, watermark, people, " + neg}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "18": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "18b": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "segment"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "5": {"class_type": "LoadImage", "inputs": {"image": staged["depth"]}},
        "17": {"class_type": "LoadImage", "inputs": {"image": staged["sil"]}},
        "22": {"class_type": "LoadImage", "inputs": {"image": staged["line"]}},
        "20": {"class_type": "LoadImage", "inputs": {"image": staged["block"]}},
        "6": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["18", 0], "image": ["5", 0], "strength": 0.85, "start_percent": 0.0, "end_percent": 1.0}},
        "6b": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6", 0], "negative": ["6", 1], "control_net": ["18b", 0], "image": ["17", 0], "strength": 0.35, "start_percent": 0.0, "end_percent": 1.0}},
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6b", 0], "negative": ["6b", 1], "control_net": ["19", 0], "image": ["22", 0], "strength": 0.75, "start_percent": 0.0, "end_percent": 0.9}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": staged["ref"]}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": 0.40, "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": seed, "steps": 30, "cfg": 6.5, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["21", 0], "denoise": float(os.environ.get("R38_DENOISE", "0.75"))}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r38s_" + str(seed)}},
    }


def run_struct(name):
    prompt, neg = STRUCT_PROMPTS[name]
    seed = JOBS[name][2]
    staged = stage_struct(name)
    if staged is None:
        return None
    wf = workflow_struct(staged, prompt, neg, seed, name)
    res = post_json("/prompt", {"prompt": wf})
    pid = res["prompt_id"]
    print("queued struct", name, pid, flush=True)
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
        time.sleep(4)




# ---- 修复模式（R38_MODE=repair）：以拼合稿为结构底图，低强度重绘修复接缝与质感 ----
REPAIR_MODE = os.environ.get("R38_MODE") == "repair"
REPAIR_DIR = os.path.join(ROOT, "ArtSource", "R38Plane")


def stage_repair(name):
    import shutil
    import numpy as _np
    from PIL import Image as _Img
    from skimage.feature import canny
    from skimage.morphology import dilation
    src = os.environ.get("R38_REPAIR_SRC", os.path.join(REPAIR_DIR, "r02_v4_raw.png"))
    if not os.path.exists(src):
        print("MISSING", src)
        return None
    os.makedirs(COMFY_INPUT, exist_ok=True)
    im = _Img.open(src).convert("RGBA")
    bg = _Img.new("RGB", im.size, (245, 238, 225)); bg.paste(im, (0, 0), im)
    base = os.path.join(COMFY_INPUT, "r38rep_base.png"); bg.save(base)
    g = _np.asarray(bg.convert("L")).astype(_np.float32) / 255.0
    e = dilation(canny(g, sigma=1.2, low_threshold=0.08, high_threshold=0.22), _np.ones((3, 3), bool))
    line = _np.zeros((*e.shape, 3), _np.uint8); line[e] = (255, 255, 255)
    line_path = os.path.join(COMFY_INPUT, "r38rep_line.png"); _Img.fromarray(line).save(line_path)
    ref = os.environ.get("R38_REPAIR_REF", os.path.join(SPRITES, "Resident_02_final.png"))
    ref_dst = os.path.join(COMFY_INPUT, "r38rep_ref.png"); shutil.copy2(ref, ref_dst)
    return {"base": "r38rep_base.png", "line": "r38rep_line.png", "ref": "r38rep_ref.png"}


def workflow_repair(staged, prompt, neg, seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": prompt}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": neg}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": staged["line"]}},
        "20": {"class_type": "LoadImage", "inputs": {"image": staged["base"]}},
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["19", 0], "image": ["22", 0], "strength": 0.55, "start_percent": 0.0, "end_percent": 0.85}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": staged["ref"]}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": 0.55, "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": seed, "steps": 28, "cfg": 6.0, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["21", 0], "denoise": float(os.environ.get("R38_DENOISE", "0.45"))}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r38rep"}},
    }


def run_repair():
    prompt = ("hand-painted watercolor repair of the given isometric building, preserve every structural line and proportion, restore natural material edges and brushwork, soft paper grain, muted earthy palette")
    neg = "changed architecture, extra beams, straight hard edges, patchwork, collage, warped perspective, glossy 3d render, text, watermark"
    staged = stage_repair("Resident_02_final")
    if staged is None:
        return
    seed = 380201
    wf = workflow_repair(staged, prompt, neg, seed)
    res = post_json("/prompt", {"prompt": wf})
    pid = res["prompt_id"]
    print("queued repair", pid, flush=True)
    while True:
        hist = get_json("/history/" + pid)
        entry = hist.get(pid)
        if entry and entry.get("outputs"):
            outs = entry["outputs"].get("14", {}).get("images", [])
            if outs:
                fn = outs[0]["filename"]
                url = COMFY + "/view?filename=" + urllib.parse.quote(fn) + "&type=output"
                dst = os.environ.get("R38_REPAIR_OUT", os.path.join(REPAIR_DIR, "r02_v4_repaired.png"))
                with urllib.request.urlopen(url, timeout=60) as r, open(dst, "wb") as f:
                    f.write(r.read())
                print("saved", dst, flush=True)
                return dst
        time.sleep(4)


def main():
    targets = sys.argv[1:] or list(JOBS.keys())
    for name in targets:
        if name not in JOBS:
            print("unknown", name)
            continue
        if REPAIR_MODE:
            run_repair()
            continue
        if STRUCT_MODE:
            if name not in STRUCT_PROMPTS:
                print("no struct spec", name)
                continue
            run_struct(name)
        else:
            run_one(name)


if __name__ == "__main__":
    main()
