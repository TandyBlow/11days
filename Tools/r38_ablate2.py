# -*- coding: utf-8 -*-
"""方向 D 插件消融（合规版）：同一底图/种子/步数下对比 无插件 / 仅线稿CN / 仅IP / 组合。

用法：python Tools/r38_ablate2.py
输出：ArtSource/R38Ablation/<cfg>_<seed>.png + ablation_log.json
"""
from __future__ import annotations

import json
import os
import time
import urllib.parse
import urllib.request

from PIL import Image
import numpy as np
from skimage.feature import canny
from skimage.morphology import dilation

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
COMFY = "http://127.0.0.1:8188"
COMFY_INPUT = "C:/ComfyUI/input"
OUT = os.path.join(ROOT, "ArtSource", "R38Ablation")
BASE = os.path.join(COMFY_INPUT, "r38mx_hut_orig.png")
REF = os.path.join(COMFY_INPUT, "r38mx_hut_ref.png")
SEEDS = [380701, 380702, 380703]
CFGS = {
    "none": (False, False),
    "cn": (True, False),
    "ip": (False, True),
    "both": (True, True),
}


def post(path, payload):
    req = urllib.request.Request(COMFY + path, json.dumps(payload).encode(), {"Content-Type": "application/json"})
    return json.loads(urllib.request.urlopen(req, timeout=30).read())


def get(path):
    return json.loads(urllib.request.urlopen(COMFY + path, timeout=30).read())


def stage_line():
    g = np.asarray(Image.open(BASE).convert("L")).astype(np.float32) / 255.0
    e = dilation(canny(g, sigma=1.2, low_threshold=0.08, high_threshold=0.22), np.ones((3, 3), bool))
    line = np.zeros((*e.shape, 3), np.uint8)
    line[e] = 255
    p = os.path.join(COMFY_INPUT, "r38abl_line.png")
    Image.fromarray(line).save(p)
    return "r38abl_line.png"


def workflow(cfg, seed, line_name):
    use_cn, use_ip = CFGS[cfg]
    wf = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": "loose hand-painted watercolour of a stilt hut, teal thatch roof, wooden deck and stairs, paper grain, muted earthy palette, plain cream background"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": "glossy 3d render, text, watermark, people, changed architecture, smooth gradient"}},
        "20": {"class_type": "LoadImage", "inputs": {"image": "r38mx_hut_orig.png"}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["1", 0], "seed": seed, "steps": 28, "cfg": 6.0,
                                                     "sampler_name": "euler_ancestral", "scheduler": "karras",
                                                     "positive": ["2", 0], "negative": ["3", 0],
                                                     "latent_image": ["21", 0], "denoise": 0.42}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r38abl_" + cfg}},
    }
    pos, neg = ["2", 0], ["3", 0]
    if use_cn:
        wf["4"] = {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}}
        wf["18"] = {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}}
        wf["22"] = {"class_type": "LoadImage", "inputs": {"image": line_name}}
        wf["6c"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": pos, "negative": neg,
                                                                         "control_net": ["18", 0], "image": ["22", 0],
                                                                         "strength": 0.55, "start_percent": 0.0, "end_percent": 1.0}}
        pos, neg = ["6c", 0], ["6c", 1]
    if use_ip:
        wf["7"] = {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}}
        wf["8"] = {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}}
        wf["9"] = {"class_type": "LoadImage", "inputs": {"image": "r38mx_hut_ref.png"}}
        wf["10"] = {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0],
                                                                  "clip_vision": ["8", 0], "weight": 0.55, "weight_type": "ease in-out",
                                                                  "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}}
        wf["12"]["inputs"]["model"] = ["10", 0]
    wf["12"]["inputs"]["positive"] = pos
    wf["12"]["inputs"]["negative"] = neg
    return wf


def main():
    os.makedirs(OUT, exist_ok=True)
    line = stage_line()
    log = []
    for cfg in CFGS:
        for seed in SEEDS:
            t0 = time.time()
            wf = workflow(cfg, seed, line)
            pid = post("/prompt", {"prompt": wf})["prompt_id"]
            while True:
                entry = get("/history/" + pid).get(pid)
                if entry and entry.get("outputs"):
                    outs = entry["outputs"].get("14", {}).get("images", [])
                    if outs:
                        fn = outs[0]["filename"]
                        url = COMFY + "/view?filename=" + urllib.parse.quote(fn) + "&type=output"
                        dst = os.path.join(OUT, "%s_%d.png" % (cfg, seed))
                        with urllib.request.urlopen(url, timeout=60) as r, open(dst, "wb") as f:
                            f.write(r.read())
                        log.append({"cfg": cfg, "seed": seed, "file": os.path.relpath(dst, ROOT), "seconds": round(time.time() - t0, 1)})
                        print("done", cfg, seed, round(time.time() - t0, 1), "s", flush=True)
                        break
                time.sleep(3)
    with open(os.path.join(OUT, "ablation_log.json"), "w", encoding="utf-8") as f:
        json.dump(log, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
