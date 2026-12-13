# -*- coding: utf-8 -*-
"""R49C: repaint the corrected Resident_02 guide with drift-corrected constraints."""
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import r49b_ai_paint as base

SPEC = {
    "src": base.ROOT / "ArtSource" / "R49C" / "resident02fix",
    "prefix": "resident02fix",
    "ref": base.ROOT / "Assets" / "Sprites" / "Resident_02_final.png",
    "out": base.ROOT / "ArtSource" / "R49C" / "resident02fix" / "ai3",
    "seeds": [490421, 490422, 490423],
    "ip": 0.65, "denoise": 0.55,
    "prompt": (
        "hand-painted gouache storybook asset, stilt hut with one enclosed blue-green plank cabin "
        "on the right, solid walls all sides, one small warm four-pane window on the right wall, one "
        "dark window on the front, open veranda left with railing, long wooden stair, oversized teal "
        "thatch gable roof with ragged layered fringe, four tall stilts, hanging lantern, muted "
        "palette, paper grain, flat light, 2:1 isometric, cream background"
    ),
    "neg": (
        "open pavilion, open-sided cabin, missing wall, exposed interior, shelves, shutters, gazebo, "
        "extra windows, extra doors, glossy 3d render, plastic, photo, text, watermark, low quality, "
        "blurry, smooth gradient, shiny, neon, cartoon, toy, purple, magenta, gold trim, specular highlights"
    ),
}


def workflow(spec, kind):
    k = "r49b_" + kind
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": spec["prompt"]}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": spec["neg"]}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "5": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "6": {"class_type": "LoadImage", "inputs": {"image": k + "_depth.png"}},
        "7": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["5", 0], "image": ["6", 0], "strength": 0.92, "start_percent": 0.0, "end_percent": 1.0}},
        "8": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": k + "_line.png"}},
        "10": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["7", 0], "negative": ["7", 1], "control_net": ["8", 0], "image": ["9", 0], "strength": 0.70, "start_percent": 0.0, "end_percent": 0.85}},
        "11": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "20": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "13": {"class_type": "LoadImage", "inputs": {"image": k + "_ref.png"}},
        "21": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["11", 0], "image": ["13", 0], "clip_vision": ["20", 0], "weight": spec["ip"], "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.70, "embeds_scaling": "K+V"}},
        "15": {"class_type": "LoadImage", "inputs": {"image": k + "_base.png"}},
        "16": {"class_type": "VAEEncode", "inputs": {"pixels": ["15", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["21", 0], "seed": spec["seeds"][0], "steps": 30, "cfg": 6.0, "sampler_name": "euler", "scheduler": "karras", "positive": ["10", 0], "negative": ["10", 1], "latent_image": ["16", 0], "denoise": spec["denoise"]}},
        "18": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["18", 0], "filename_prefix": "r49c_" + spec["prefix"]}},
    }


base.workflow = workflow
base.KINDS["resident02fix2"] = SPEC

if __name__ == "__main__":
    base.run("resident02fix2")
