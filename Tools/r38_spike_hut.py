# -*- coding: utf-8 -*-
"""R38 spike：高脚屋四种修复策略，seed 380301。用法：python Tools/r38_spike_hut.py [A B C D]"""
from __future__ import annotations

import json
import os
import shutil
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

import numpy as np
from PIL import Image
from scipy import ndimage
from skimage.feature import canny
from skimage.morphology import dilation

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(TOOLS)
sys.path.insert(0, TOOLS)
from r38_batch import post_json, get_json  # 复用 HTTP helper

COMFY = "http://127.0.0.1:8188"
COMFY_INPUT = r"C:/ComfyUI/input"
SPIKE = os.path.join(ROOT, "ArtSource", "R38Plane", "spike")
BASE = os.path.join(ROOT, "ArtSource", "R38Plane", "r02_v4_raw.png")
REF = os.path.join(ROOT, "Assets", "Sprites", "Resident_02_final.png")
PAPER = (245, 238, 225)
SEED = 380301
PROMPT = ("hand-painted watercolor repair of the given isometric building, preserve every structural line "
          "and proportion, restore natural material edges and brushwork, soft paper grain, muted earthy palette")
NEG = ("changed architecture, extra beams, straight hard edges, patchwork, collage, warped perspective, "
       "glossy 3d render, text, watermark")

REQUIRED = {
    "CheckpointLoaderSimple": ["ckpt_name"],
    "CLIPTextEncode": ["clip", "text"],
    "ControlNetLoader": ["control_net_name"],
    "SetUnionControlNetType": ["control_net", "type"],
    "ControlNetApplyAdvanced": ["positive", "negative", "control_net", "image", "strength", "start_percent", "end_percent"],
    "IPAdapterModelLoader": ["ipadapter_file"],
    "IPAdapterAdvanced": ["model", "ipadapter", "image", "clip_vision", "weight", "weight_type", "combine_embeds", "start_at", "end_at", "embeds_scaling"],
    "CLIPVisionLoader": ["clip_name"],
    "LoadImage": ["image"],
    "LoadImageMask": ["image", "channel"],
    "SetLatentNoiseMask": ["samples", "mask"],
    "KSampler": ["model", "seed", "steps", "cfg", "sampler_name", "scheduler", "positive", "negative", "latent_image", "denoise"],
    "VAEEncode": ["pixels", "vae"],
    "VAEDecode": ["samples", "vae"],
    "ImageCompositeMasked": ["destination", "source", "x", "y", "resize_source"],
    "SaveImage": ["images", "filename_prefix"],
}


def check_nodes():
    """提交前实时确认节点与输入名；文件缺失即停。"""
    for cls, keys in REQUIRED.items():
        info = get_json("/object_info/" + cls)
        if cls not in info:
            raise SystemExit("missing node " + cls)
        inp = dict(info[cls]["input"].get("required", {}))
        inp.update(info[cls]["input"].get("optional", {}))
        miss = [k for k in keys if k not in inp]
        if miss:
            raise SystemExit(f"node {cls} missing inputs {miss}")
    info = get_json("/object_info/IPAdapterAdvanced")["IPAdapterAdvanced"]
    assert "style transfer precise" in info["input"]["required"]["weight_type"][0]
    assert "sd_xl_base_1.0.safetensors" in get_json("/object_info/CheckpointLoaderSimple")["CheckpointLoaderSimple"]["input"]["required"]["ckpt_name"][0]
    assert "controlnet-union-sdxl-1.0.safetensors" in get_json("/object_info/ControlNetLoader")["ControlNetLoader"]["input"]["required"]["control_net_name"][0]
    assert "ip-adapter-plus_sdxl_vit-h.safetensors" in get_json("/object_info/IPAdapterModelLoader")["IPAdapterModelLoader"]["input"]["required"]["ipadapter_file"][0]
    assert "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors" in get_json("/object_info/CLIPVisionLoader")["CLIPVisionLoader"]["input"]["required"]["clip_name"][0]
    print("object_info OK", flush=True)


def stage():
    os.makedirs(SPIKE, exist_ok=True)
    os.makedirs(COMFY_INPUT, exist_ok=True)
    im = Image.open(BASE).convert("RGBA")
    flat = Image.new("RGB", im.size, PAPER)
    flat.paste(im, (0, 0), im)
    flat.save(os.path.join(COMFY_INPUT, "r38hut_base.png"))
    flat.save(os.path.join(SPIKE, "stage_base.png"))

    g = np.asarray(flat.convert("L")).astype(np.float32) / 255.0
    e = dilation(canny(g, sigma=1.2, low_threshold=0.08, high_threshold=0.22), np.ones((3, 3), bool))
    line = np.zeros((*e.shape, 3), np.uint8)
    line[e] = 255
    Image.fromarray(line).save(os.path.join(COMFY_INPUT, "r38hut_line.png"))
    Image.fromarray(line).save(os.path.join(SPIKE, "stage_line.png"))

    a = np.asarray(im)[..., 3]
    m = a >= 128
    ys, xs = np.nonzero(m)
    y0, y1, x0, x1 = int(ys.min()), int(ys.max()), int(xs.min()), int(xs.max())
    h, w = y1 - y0, x1 - x0
    Y, X = np.mgrid[0:m.shape[0], 0:m.shape[1]]

    # 深度近似：模糊剪影 × 纵向近远渐变（底亮=近）
    soft = ndimage.gaussian_filter(m.astype(np.float32), 6.0)
    ramp = np.clip((Y - y0) / max(1.0, float(h)), 0.0, 1.0)
    depth8 = ((0.15 + 0.85 * ramp) * soft * 255).clip(0, 255).astype(np.uint8)
    Image.fromarray(depth8).save(os.path.join(COMFY_INPUT, "r38hut_depth.png"))
    Image.fromarray(depth8).save(os.path.join(SPIKE, "stage_depth.png"))

    # 局部重绘 mask：建筑下半 + 门廊区，膨胀 8px
    ink = m & (Y >= y0 + 0.5 * h)
    ink |= m & (X <= x0 + 0.55 * w) & (Y >= y0 + 0.42 * h)
    ink = ndimage.binary_dilation(ink, iterations=8)
    mk = np.zeros((*m.shape, 3), np.uint8)
    mk[ink] = 255
    Image.fromarray(mk).save(os.path.join(COMFY_INPUT, "r38hut_mask.png"))
    Image.fromarray(mk).save(os.path.join(SPIKE, "stage_mask.png"))

    shutil.copy2(REF, os.path.join(COMFY_INPUT, "r38hut_ref.png"))
    return {"base": "r38hut_base.png", "line": "r38hut_line.png",
            "depth": "r38hut_depth.png", "mask": "r38hut_mask.png", "ref": "r38hut_ref.png"}


def ksampler(model, latent, pos, neg, denoise):
    return {"class_type": "KSampler", "inputs": {
        "model": model, "seed": SEED, "steps": 28, "cfg": 6.0,
        "sampler_name": "euler_ancestral", "scheduler": "karras",
        "positive": pos, "negative": neg, "latent_image": latent, "denoise": denoise}}


def ipadapter(weight, weight_type):
    return {"class_type": "IPAdapterAdvanced", "inputs": {
        "model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0],
        "weight": weight, "weight_type": weight_type, "combine_embeds": "concat",
        "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}}


def build(tag, st):
    ip_type = "style transfer precise" if tag == "D" else "ease in-out"
    line_strength = 0.55 if tag == "A" else 0.75
    wf = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": PROMPT}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": st["line"]}},
        "20": {"class_type": "LoadImage", "inputs": {"image": st["base"]}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": st["ref"]}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
    }
    pos, neg = ["2", 0], ["3", 0]
    if tag != "A":
        wf["18"] = {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}}
        wf["5"] = {"class_type": "LoadImage", "inputs": {"image": st["depth"]}}
        wf["6d"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": pos, "negative": neg, "control_net": ["18", 0], "image": ["5", 0],
            "strength": 0.60, "start_percent": 0.0, "end_percent": 1.0}}
        pos, neg = ["6d", 0], ["6d", 1]
    wf["6c"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {
        "positive": pos, "negative": neg, "control_net": ["19", 0], "image": ["22", 0],
        "strength": line_strength, "start_percent": 0.0, "end_percent": 0.85}}
    pos, neg = ["6c", 0], ["6c", 1]
    wf["10"] = ipadapter(0.55, ip_type)

    if tag in ("C", "D"):
        wf["23"] = {"class_type": "LoadImageMask", "inputs": {"image": st["mask"], "channel": "red"}}
        wf["24"] = {"class_type": "SetLatentNoiseMask", "inputs": {"samples": ["21", 0], "mask": ["23", 0]}}
        wf["12a"] = ksampler(["10", 0], ["24", 0], pos, neg, 0.75)
        wf["13a"] = {"class_type": "VAEDecode", "inputs": {"samples": ["12a", 0], "vae": ["1", 2]}}
        wf["12b"] = ksampler(["10", 0], ["21", 0], pos, neg, 0.45)
        wf["13b"] = {"class_type": "VAEDecode", "inputs": {"samples": ["12b", 0], "vae": ["1", 2]}}
        wf["25"] = {"class_type": "ImageCompositeMasked", "inputs": {
            "destination": ["13b", 0], "source": ["13a", 0], "x": 0, "y": 0,
            "resize_source": False, "mask": ["23", 0]}}
        img = ["25", 0]
    else:
        wf["12"] = ksampler(["10", 0], ["21", 0], pos, neg, 0.42)
        wf["13"] = {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}}
        img = ["13", 0]

    if tag == "D":
        wf["26"] = {"class_type": "VAEEncode", "inputs": {"pixels": img, "vae": ["1", 2]}}
        wf["27"] = ipadapter(0.75, ip_type)
        wf["28"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["2", 0], "negative": ["3", 0], "control_net": ["19", 0], "image": ["22", 0],
            "strength": 0.65, "start_percent": 0.0, "end_percent": 0.85}}
        wf["29"] = ksampler(["27", 0], ["26", 0], ["28", 0], ["28", 1], 0.18)
        wf["30"] = {"class_type": "VAEDecode", "inputs": {"samples": ["29", 0], "vae": ["1", 2]}}
        img = ["30", 0]

    wf["14"] = {"class_type": "SaveImage", "inputs": {"images": img, "filename_prefix": "r38hut_" + tag}}
    return wf


def flatten_file(src, dst):
    im = Image.open(src).convert("RGBA")
    bg = Image.new("RGB", im.size, PAPER)
    bg.paste(im, (0, 0), im)
    bg.save(dst)
    return dst


def make_measure(flat_path, dst):
    """纸色泛洪出 alpha，供 verify_iso / calibrate_r38 使用。"""
    rgb = np.asarray(Image.open(flat_path).convert("RGB")).astype(np.int32)
    corners = np.concatenate([rgb[:10, :10].reshape(-1, 3), rgb[:10, -10:].reshape(-1, 3),
                              rgb[-10:, :10].reshape(-1, 3), rgb[-10:, -10:].reshape(-1, 3)])
    paper = corners.mean(axis=0)
    lab, _ = ndimage.label(np.abs(rgb - paper).sum(axis=2) < 60)
    border = set(lab[0, :].tolist()) | set(lab[-1, :].tolist()) | set(lab[:, 0].tolist()) | set(lab[:, -1].tolist())
    border.discard(0)
    bg = np.isin(lab, list(border))
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    Image.fromarray(np.dstack([rgb.astype(np.uint8), alpha]), "RGBA").save(dst)
    return dst


def run(tag, st, out_name=None):
    return run_wf(build(tag, st), out_name or tag)


def run_wf(wf, name):
    try:
        res = post_json("/prompt", {"prompt": wf})
    except urllib.error.HTTPError as e:
        print("PROMPT_ERROR", name, e.code, e.read().decode("utf-8", "replace")[:3000], flush=True)
        return None
    pid = res["prompt_id"]
    print("queued", name, pid, flush=True)
    t0 = time.time()
    while time.time() - t0 < 1800:
        entry = get_json("/history/" + pid).get(pid)
        if entry:
            status = entry.get("status") or {}
            if status.get("status_str") == "error":
                print("RUN_ERROR", name, json.dumps(status)[:3000], flush=True)
                return None
            outs = (entry.get("outputs") or {}).get("14", {}).get("images", [])
            if outs:
                o = outs[0]
                url = COMFY + "/view?filename=" + urllib.parse.quote(o["filename"]) + "&type=output"
                raw = os.path.join(SPIKE, "hut_" + name + ".png")
                with urllib.request.urlopen(url, timeout=120) as r, open(raw, "wb") as f:
                    f.write(r.read())
                flat = flatten_file(raw, os.path.join(SPIKE, "hut_" + name + "_flat.png"))
                make_measure(flat, os.path.join(SPIKE, "hut_" + name + "_measure.png"))
                print("saved", raw, "%.0fs" % (time.time() - t0), flush=True)
                return raw
            if status.get("completed"):
                print("NO_OUTPUT", tag, flush=True)
                return None
        time.sleep(3)
    print("TIMEOUT", tag, flush=True)
    return None


def main():
    tags = [t.upper() for t in sys.argv[1:]] or list("ABCD")
    check_nodes()
    st = stage()
    for tag in tags:
        run(tag, st)
    print("DONE", flush=True)


if __name__ == "__main__":
    main()
