# -*- coding: utf-8 -*-
"""Round 39 local inpaint driver: ComfyUI-Inpaint-CropAndStitch for SDXL runs.

Workflow variants (all SDXL base unless overridden):
  whole  A: full-image VAEEncode img2img, no noise mask (R38 repair parity)
  local  B: crop around the mask, SetLatentNoiseMask, stitch back
  struct C: local + lineart ControlNet from a correct structure drawing
"""
from __future__ import annotations

import json
import os
import sys
import time
import urllib.parse
import urllib.request
import uuid

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
COMFY = "http://127.0.0.1:8188"
OUT = os.path.join(ROOT, "ArtSource", "R39Inpaint")
PAPER = (245, 238, 225)

POS = ("hand-painted watercolor repair of the given isometric building part, preserve every structural line, "
       "proportion and silhouette, restore natural material edges and brushwork, soft paper grain, muted earthy palette")
NEG = ("changed architecture, extra beams, straight hard edges, patchwork, collage, warped perspective, "
       "glossy 3d render, plastic, blurry texture, hard rectangular seams, text, watermark")


def post(path, payload):
    req = urllib.request.Request(COMFY + path, json.dumps(payload).encode(), {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode())


def get(path):
    with urllib.request.urlopen(COMFY + path, timeout=60) as r:
        return json.loads(r.read().decode())


def upload(path: str, name: str) -> str:
    boundary = "----r39" + uuid.uuid4().hex
    data = open(path, "rb").read()
    body = b""
    body += ("--%s\r\nContent-Disposition: form-data; name=\"image\"; filename=\"%s\"\r\n"
             "Content-Type: image/png\r\n\r\n" % (boundary, name)).encode()
    body += data + b"\r\n"
    body += ("--%s\r\nContent-Disposition: form-data; name=\"overwrite\";\r\n\r\ntrue\r\n"
             "--%s--\r\n" % (boundary, boundary)).encode()
    req = urllib.request.Request(COMFY + "/upload/image", body,
                                 {"Content-Type": "multipart/form-data; boundary=" + boundary})
    with urllib.request.urlopen(req, timeout=120) as r:
        res = json.loads(r.read().decode())
    return res["name"]


def lineart(img: Image.Image) -> Image.Image:
    import cv2
    g = cv2.cvtColor(np.array(img.convert("RGB")), cv2.COLOR_RGB2GRAY)
    e = cv2.Canny(g, 30, 90)
    e = cv2.dilate(e, np.ones((2, 2), np.uint8), iterations=1)
    return Image.fromarray(255 - e, "L").convert("RGB")


def crop_cfg(expand=8, blend=8, context=1.7, size=1024):
    return {
        "downscale_algorithm": "bilinear", "upscale_algorithm": "bicubic",
        "preresize": False, "preresize_mode": "ensure minimum resolution",
        "preresize_min_width": 1024, "preresize_min_height": 1024,
        "preresize_max_width": 16384, "preresize_max_height": 16384,
        "mask_fill_holes": True, "mask_expand_pixels": expand, "mask_invert": False,
        "mask_blend_pixels": blend, "mask_hipass_filter": 0.1,
        "extend_for_outpainting": False,
        "extend_up_factor": 1.0, "extend_down_factor": 1.0,
        "extend_left_factor": 1.0, "extend_right_factor": 1.0,
        "context_from_mask_extend_factor": context,
        "output_resize_to_target_size": True,
        "output_target_width": size, "output_target_height": size,
        "output_padding": "32", "device_mode": "cpu (compatible)",
    }


def workflow(variant, staged, prompt, neg, seed, params):
    wf = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": params["ckpt"]}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": prompt}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": neg}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": staged["ref"]}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0],
            "weight": params["ip"], "weight_type": "ease in-out", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "11": {"class_type": "LoadImage", "inputs": {"image": staged["base"]}},
        "12": {"class_type": "LoadImage", "inputs": {"image": staged["mask"]}},
        "13": {"class_type": "ImageToMask", "inputs": {"image": ["12", 0], "channel": "red"}},
        "14": {"class_type": "InpaintCropImproved", "inputs": dict(crop_cfg(params["expand"], params["blend"], params["context"], params["size"]),
                                                                   image=["11", 0], mask=["13", 0])},
        "5": {"class_type": "LoadImage", "inputs": {"image": staged["line"]}},
        "14b": {"class_type": "InpaintCropImproved", "inputs": dict(crop_cfg(params["expand"], params["blend"], params["context"], params["size"]),
                                                                    image=["5", 0], mask=["13", 0])},
        "6": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["2", 0], "negative": ["3", 0], "control_net": ["19", 0],
            "image": ["14b", 1], "strength": params["cn"], "start_percent": 0.0, "end_percent": 0.85}},
        "15": {"class_type": "VAEEncode", "inputs": {"pixels": ["14", 1], "vae": ["1", 2]}},
        "16": {"class_type": "SetLatentNoiseMask", "inputs": {"samples": ["15", 0], "mask": ["14", 2]}},
        "17": {"class_type": "KSampler", "inputs": {
            "model": ["10", 0], "seed": seed, "steps": params["steps"], "cfg": params["cfg"],
            "sampler_name": "euler_ancestral", "scheduler": "karras",
            "positive": ["6", 0], "negative": ["6", 1], "latent_image": ["16", 0], "denoise": params["denoise"]}},
        "18": {"class_type": "VAEDecode", "inputs": {"samples": ["17", 0], "vae": ["1", 2]}},
        "20": {"class_type": "InpaintStitchImproved", "inputs": {"stitcher": ["14", 0], "inpainted_image": ["18", 0]}},
        "21": {"class_type": "SaveImage", "inputs": {"images": ["20", 0], "filename_prefix": "r39_" + params["tag"]}},
    }
    if variant == "whole":
        wf["15"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["11", 0], "vae": ["1", 2]}}
        wf["17"]["inputs"]["latent_image"] = ["15", 0]
        wf["6"]["inputs"]["image"] = ["5", 0]
        wf["20"] = {"class_type": "SaveImage", "inputs": {"images": ["18", 0], "filename_prefix": wf["21"]["inputs"]["filename_prefix"]}}
        wf.pop("21")
        for k in ("14", "14b", "16"):
            wf.pop(k, None)
    if variant == "inpaint":
        wf["15"] = {"class_type": "InpaintModelConditioning", "inputs": {
            "positive": ["6", 0], "negative": ["6", 1], "vae": ["1", 2],
            "pixels": ["14", 1], "mask": ["14", 2], "noise_mask": True}}
        wf.pop("16")
        wf["17"]["inputs"]["positive"] = ["15", 0]
        wf["17"]["inputs"]["negative"] = ["15", 1]
        wf["17"]["inputs"]["latent_image"] = ["15", 2]
    if variant == "struct":
        assert staged.get("struct"), "struct variant needs a structure reference"
        wf["22"] = {"class_type": "LoadImage", "inputs": {"image": staged["struct"]}}
        wf["23"] = {"class_type": "InpaintCropImproved", "inputs": dict(crop_cfg(params["expand"], params["blend"], params["context"], params["size"]),
                                                                       image=["22", 0], mask=["13", 0])}
        wf["24"] = {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["6", 0], "negative": ["6", 1], "control_net": ["19", 0],
            "image": ["23", 1], "strength": params["struct_cn"], "start_percent": 0.0, "end_percent": 0.9}}
        wf["17"]["inputs"]["positive"] = ["24", 0]
        wf["17"]["inputs"]["negative"] = ["24", 1]
    return wf


def run(name, mask_name, variant, seed, prompt=POS, neg=NEG, params=None, tag=None, keep_workflow=True):
    p = {"ckpt": "sd_xl_inpainting_0.1.safetensors" if variant == "inpaint" else "sd_xl_base_1.0.safetensors",
         "denoise": 0.45, "steps": 28, "cfg": 6.0,
         "cn": 0.55, "ip": 0.55, "struct_cn": 0.6, "expand": 8, "blend": 8,
         "context": 1.7, "size": 1024, "tag": tag or ("%s_%s_%d" % (name, variant, seed))}
    p.update(params or {})
    base_path = os.path.join(ROOT, "ArtSource", "R39Out", name + ".png")
    mask_path = os.path.join(ROOT, "ArtSource", "R39Masks", "%s__%s.png" % (name, mask_name))
    base = Image.open(base_path).convert("RGBA")
    alpha = base.getchannel("A")
    flat = Image.new("RGB", base.size, PAPER)
    flat.paste(base.convert("RGB"), (0, 0), alpha)
    tmp = os.path.join(OUT, "_stage_" + p["tag"])
    os.makedirs(tmp, exist_ok=True)
    flat.save(os.path.join(tmp, "base.png"))
    Image.open(mask_path).convert("L").save(os.path.join(tmp, "mask.png"))
    lineart(flat).save(os.path.join(tmp, "line.png"))
    ref = os.path.join(ROOT, "Assets", "Sprites", name + ".png")
    staged = {
        "base": upload(os.path.join(tmp, "base.png"), p["tag"] + "_base.png"),
        "mask": upload(os.path.join(tmp, "mask.png"), p["tag"] + "_mask.png"),
        "line": upload(os.path.join(tmp, "line.png"), p["tag"] + "_line.png"),
        "ref": upload(ref, p["tag"] + "_ref.png"),
    }
    if variant == "struct":
        sp = os.path.join(ROOT, "ArtSource", "R39Struct", name + "_%s.png" % mask_name)
        flat_s = Image.new("RGB", base.size, PAPER)
        st = Image.open(sp).convert("RGBA")
        flat_s.paste(st.convert("RGB"), (0, 0), st.getchannel("A"))
        flat_s.save(os.path.join(tmp, "struct.png"))
        staged["struct"] = upload(os.path.join(tmp, "struct.png"), p["tag"] + "_struct.png")

    wf = workflow(variant, staged, prompt, neg, seed, p)
    if keep_workflow:
        os.makedirs(os.path.join(ROOT, "ArtSource", "R39Workflows"), exist_ok=True)
        json.dump(wf, open(os.path.join(ROOT, "ArtSource", "R39Workflows", p["tag"] + ".json"), "w", encoding="utf-8"),
                  indent=1, ensure_ascii=False)
    t0 = time.time()
    res = post("/prompt", {"prompt": wf})
    pid = res["prompt_id"]
    while True:
        entry = get("/history/" + pid).get(pid)
        if entry and entry.get("outputs"):
            out_node = "21" if "21" in wf else "20"
            imgs = entry["outputs"].get(out_node, {}).get("images", [])
            if imgs:
                url = COMFY + "/view?filename=" + urllib.parse.quote(imgs[0]["filename"]) + "&type=output"
                dst = os.path.join(OUT, p["tag"] + ".png")
                with urllib.request.urlopen(url, timeout=120) as r, open(dst, "wb") as f:
                    f.write(r.read())
                break
        time.sleep(2)
    dt = time.time() - t0
    out = Image.open(dst).convert("RGB")
    if out.size != base.size:
        raise SystemExit("stitched size %s != base %s (%s)" % (out.size, base.size, p["tag"]))
    mask_img = Image.open(mask_path).convert("L")
    if mask_img.size != base.size:
        raise SystemExit("mask size %s != base %s (%s)" % (mask_img.size, base.size, p["tag"]))
    if variant == "whole":
        rgba = out.convert("RGBA")
        rgba.putalpha(alpha)
    else:
        from PIL import ImageFilter
        from scipy import ndimage
        fm = mask_img.filter(ImageFilter.GaussianBlur(max(2, p["blend"])))
        rgb = base.convert("RGB").copy()
        rgb.paste(out, (0, 0), fm)
        rgba = rgb.convert("RGBA")
        rgba.putalpha(alpha)
        rgba = bleed_rgb(rgba)
    # out-of-mask change check（保存前）
    from scipy import ndimage as _nd
    m = np.array(mask_img) > 0
    m = _nd.binary_dilation(m, iterations=max(4, p["blend"] + p["expand"] + 8))
    a = np.array(base)
    b = np.array(rgba)
    keep = (a[:, :, 3] == 255) & (~m) if variant != "whole" else (a[:, :, 3] == 255)
    diff = np.abs(a[:, :, :3].astype(int) - b[:, :, :3].astype(int)).max(axis=2)
    chg = diff[keep]
    log = {"tag": p["tag"], "name": name, "mask": mask_name, "variant": variant, "seed": seed,
           "params": p, "seconds": round(dt, 1), "size": base.size,
           "out_of_mask_mean": round(float(chg.mean()), 4) if chg.size else 0.0,
           "out_of_mask_max": int(chg.max()) if chg.size else 0,
           "out_of_mask_changed_px": int((chg > 0).sum()) if chg.size else 0}
    rgba.save(dst)
    with open(os.path.join(OUT, "runs.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(log, ensure_ascii=False) + "\n")
    print(json.dumps(log, ensure_ascii=False))
    return dst, log


if __name__ == "__main__":
    import argparse
    ap = argparse.ArgumentParser()
    ap.add_argument("name")
    ap.add_argument("mask")
    ap.add_argument("variant", choices=["whole", "local", "struct"])
    ap.add_argument("seed", type=int)
    ap.add_argument("--denoise", type=float, default=None)
    ap.add_argument("--tag", default=None)
    a = ap.parse_args()
    params = {} if a.denoise is None else {"denoise": a.denoise}
    run(a.name, a.mask, a.variant, a.seed, params=params, tag=a.tag)
