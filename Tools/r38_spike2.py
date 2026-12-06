# -*- coding: utf-8 -*-
"""R38 spike2：Cheyenne A/B 同图对比 + 纯甲板掩码 SDXL Inpainting。
用法：python Tools/r38_spike2.py [ab|inpaint|all]
"""
from __future__ import annotations

import json
import os
import sys
import time

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r38_spike_hut as hut
from r38_ablate import wait_idle

SPIKE2 = os.path.join(hut.ROOT, "ArtSource", "R38Plane", "spike2")
hut.SPIKE = SPIKE2  # run_wf/stage 输出重定向到 spike2
CKPT_INPAINT = "sd_xl_inpainting_0.1.safetensors"
CKPT_CHEYENNE = os.environ.get("R38_CHEYENNE_CKPT", "CHEYENNE_v22_VAE_baked.safetensors")
# 纯甲板木板带：只覆盖两条长木板，避开门/墙/楼梯/底部 60px
DECK2_POLY = [(93, 628), (212, 726), (212, 729), (93, 665)]
PROMPT2 = "wooden deck planks of a stilt house, hand-painted watercolor, seamless with the surrounding wood"
LOG = {}


def stats():
    s = hut.get_json("/system_stats")
    dev = s.get("devices", [{}])[0]
    return {"vram_free": dev.get("vram_free"), "vram_total": dev.get("vram_total"),
            "ram_free": s.get("system", {}).get("ram_free")}


def stage_deck2_mask():
    os.makedirs(hut.COMFY_INPUT, exist_ok=True)
    mk = Image.new("L", (640, 1000), 0)
    ImageDraw.Draw(mk).polygon(DECK2_POLY, fill=255)
    mk = mk.filter(ImageFilter.GaussianBlur(2.0))  # feather 2px
    mk.save(os.path.join(hut.COMFY_INPUT, "r38deck2_mask.png"))
    mk.save(os.path.join(SPIKE2, "deck2_mask.png"))
    return "r38deck2_mask.png"


def wf_inpaint2(st, mask_name):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT_INPAINT}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": PROMPT2}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": hut.NEG}},
        "20": {"class_type": "LoadImage", "inputs": {"image": st["base"]}},
        "23": {"class_type": "LoadImageMask", "inputs": {"image": mask_name, "channel": "red"}},
        "25": {"class_type": "InpaintModelConditioning", "inputs": {
            "positive": ["2", 0], "negative": ["3", 0], "vae": ["1", 2],
            "pixels": ["20", 0], "mask": ["23", 0], "noise_mask": True}},
        "12": {"class_type": "KSampler", "inputs": {
            "model": ["1", 0], "seed": hut.SEED, "steps": 28, "cfg": 6.0,
            "sampler_name": "euler_ancestral", "scheduler": "karras",
            "positive": ["25", 0], "negative": ["25", 1], "latent_image": ["25", 2], "denoise": 0.55}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        # 解码结果按同一 mask 贴回底图，mask 外保持原始像素
        "26": {"class_type": "ImageCompositeMasked", "inputs": {
            "destination": ["20", 0], "source": ["13", 0], "x": 0, "y": 0,
            "resize_source": False, "mask": ["23", 0]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["26", 0], "filename_prefix": "r38deck2"}},
    }


def timed(name, wf):
    wait_idle()
    t0 = time.time()
    path = hut.run_wf(wf, name)
    wall = round(time.time() - t0, 1)
    print("WALL", name, wall, flush=True)
    return path, wall


def test_ab(st):
    LOG["ab"] = {"params": "lineart CN 0.55, IP 0.55, denoise 0.42, 28 steps, seed %d" % hut.SEED,
                 "stats_before": stats()}
    _, w_a = timed("ab_A", hut.build("A", st))
    LOG["ab"]["wall_A"] = w_a
    LOG["ab"]["stats_mid"] = stats()
    wf = hut.build("A", st)
    wf["1"]["inputs"]["ckpt_name"] = CKPT_CHEYENNE
    _, w_b = timed("ab_B", wf)
    LOG["ab"]["wall_B"] = w_b
    LOG["ab"]["stats_after"] = stats()


def test_inpaint(st):
    mask_name = stage_deck2_mask()
    LOG["inpaint"] = {"poly": DECK2_POLY, "feather": 2, "denoise": 0.55, "steps": 28,
                      "stats_before": stats()}
    _, w = timed("inpaint_deck2", wf_inpaint2(st, mask_name))
    LOG["inpaint"]["wall"] = w
    LOG["inpaint"]["stats_after"] = stats()


def measure():
    import check_diamond
    import calibrate_r38
    rows = {}
    for name in ("ab_A", "ab_B", "inpaint_deck2"):
        p = os.path.join(SPIKE2, "hut_%s_measure.png" % name)
        if os.path.exists(p):
            rows[name] = {"check_diamond": check_diamond.check(p), "calibrate": calibrate_r38.calibrate(p)}
    LOG["measure"] = rows


def main():
    modes = sys.argv[1:] or ["all"]
    os.makedirs(SPIKE2, exist_ok=True)
    hut.check_nodes()
    st = hut.stage()
    if "ab" in modes or "all" in modes:
        test_ab(st)
    if "inpaint" in modes or "all" in modes:
        test_inpaint(st)
    measure()
    with open(os.path.join(SPIKE2, "spike2_log.json"), "w", encoding="utf-8") as f:
        json.dump(LOG, f, ensure_ascii=False, indent=1)
    print(json.dumps(LOG, ensure_ascii=False, indent=1), flush=True)


if __name__ == "__main__":
    main()
