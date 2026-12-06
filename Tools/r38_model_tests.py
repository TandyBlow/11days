# -*- coding: utf-8 -*-
"""R38 模型对比：SDXL Inpainting 甲板局部重绘 / Cheyenne v2.2 跑 A 修复图。
用法：python Tools/r38_model_tests.py inpaint_deck | cheyenne
"""
from __future__ import annotations

import os
import sys
import time

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r38_spike_hut as hut
from r38_ablate import wait_idle

COMFY_INPUT = hut.COMFY_INPUT
CKPT_INPAINT = "sd_xl_inpainting_0.1.safetensors"
CKPT_CHEYENNE = os.environ.get("R38_CHEYENNE_CKPT", "CHEYENNE_v22_VAE_baked.safetensors")
DECK_POLY = [(60, 585), (250, 635), (262, 712), (100, 668)]
INPAINT_PROMPT = ("hand-painted watercolor repair of the given isometric building, rebuild the open wooden deck "
                  "floor with plank boards and vertical railing posts along its front edge, weathered timber, "
                  "soft paper grain, muted earthy palette, preserve every structural line and proportion")


def require_ckpt(name):
    info = hut.get_json("/object_info/CheckpointLoaderSimple")
    names = info["CheckpointLoaderSimple"]["input"]["required"]["ckpt_name"][0]
    if name not in names:
        raise SystemExit("checkpoint not listed: %s (have %s)" % (name, names))
    print("ckpt OK", name, flush=True)


def stage_deck_mask():
    mk = Image.new("L", (640, 1000), 0)
    ImageDraw.Draw(mk).polygon(DECK_POLY, fill=255)
    mk = mk.filter(ImageFilter.GaussianBlur(1.5))
    mk.save(os.path.join(COMFY_INPUT, "r38deck_mask.png"))
    mk.save(os.path.join(hut.SPIKE, "deck_mask.png"))
    return "r38deck_mask.png"


def wf_inpaint(st, mask_name):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT_INPAINT}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": INPAINT_PROMPT}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": hut.NEG}},
        "20": {"class_type": "LoadImage", "inputs": {"image": st["base"]}},
        "23": {"class_type": "LoadImageMask", "inputs": {"image": mask_name, "channel": "red"}},
        "25": {"class_type": "InpaintModelConditioning", "inputs": {
            "positive": ["2", 0], "negative": ["3", 0], "vae": ["1", 2],
            "pixels": ["20", 0], "mask": ["23", 0], "noise_mask": True}},
        "12": hut.ksampler(["1", 0], ["25", 2], ["25", 0], ["25", 1], 0.50),
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r38deck"}},
    }


def run_inpaint():
    require_ckpt(CKPT_INPAINT)
    st = hut.stage()
    mask_name = stage_deck_mask()
    wait_idle()
    t0 = time.time()
    hut.run_wf(wf_inpaint(st, mask_name), "inpaint_deck")
    print("WALL inpaint_deck", round(time.time() - t0, 1), flush=True)


def run_cheyenne():
    require_ckpt(CKPT_CHEYENNE)
    st = hut.stage()
    wf = hut.build("A", st)
    wf["1"]["inputs"]["ckpt_name"] = CKPT_CHEYENNE
    wait_idle()
    t0 = time.time()
    hut.run_wf(wf, "cheyenne")
    print("WALL cheyenne", round(time.time() - t0, 1), flush=True)


def main():
    mode = sys.argv[1]
    if mode == "inpaint_deck":
        run_inpaint()
    elif mode == "cheyenne":
        run_cheyenne()
    else:
        raise SystemExit("unknown mode " + mode)


if __name__ == "__main__":
    main()
