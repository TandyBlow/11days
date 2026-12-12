# -*- coding: utf-8 -*-
"""R49B AI repaint over the 3D guides. Usage: python r49b_ai_paint.py [kind ...]."""
import io, json, os, shutil, sys, time, urllib.parse, urllib.request
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUTBASE = ROOT / "ArtSource" / "R49BTypes"
INP = Path("C:/ComfyUI/input")
API = "http://127.0.0.1:8188"
SPR = ROOT / "Assets" / "Sprites"

BASE_NEG = ("glossy 3d render, plastic, photo, photorealistic, text, watermark, extra windows, extra doors, "
            "multiple buildings, ground, landscape, people, props, frame, border, cropped, low quality, "
            "blurry, smooth gradient, flat shading, shiny, polished, new, bright saturated, neon, cartoon, toy, "
            "purple, magenta, purple sheen, blue reflection, specular highlights, rim light, glowing edges, "
            "bloom, overexposed, gold trim, gold ridge, white patch, snow, missing shingles, hole in roof, "
            "broken roof, damaged roof")

KINDS = {
    "resident01b": {
        "src": ROOT / "ArtSource" / "R49Resident01", "prefix": "resident01", "ref": SPR / "Resident_01_final.png",
        "out": ROOT / "ArtSource" / "R49Resident01" / "ai", "seeds": [490201, 490202, 490203],
        "ip": 0.62, "denoise": 0.50,
        "prompt": ("hand-painted gouache storybook game asset, two story timber house, steep dusty blue-grey wooden "
                   "shingle hip roof, intact even shingles, two pale irregular fieldstone chimneys with clay pots, "
                   "horizontal weathered log walls, timber corner posts and knee braces, small square windows with "
                   "cream frames and dim warm golden panes, plank door with stone steps, muted desaturated earthy "
                   "palette, aged and weathered, soft brushwork, paper grain, flat diffuse lighting, clean 2:1 "
                   "isometric view, single building centered, plain cream background"),
        "neg": BASE_NEG + ", bright window, glowing window",
    },
    "resident02": {
        "src": OUTBASE / "resident02", "prefix": "resident02", "ref": SPR / "Resident_02_final.png",
        "out": OUTBASE / "resident02" / "ai", "seeds": [490241, 490242, 490243],
        "ip": 0.72, "denoise": 0.60,
        "prompt": ("hand-painted gouache storybook game asset, stilt house with an oversized steep muted teal thatch "
                   "roof, dense layered thatch fringe, rough hand-painted straw, weathered timber posts and stilts, "
                   "open lower deck, wooden ladder, dim warm lantern, plank walls, small warm window, muted earthy "
                   "palette, aged, visible brush strokes, paper grain, flat diffuse lighting, clean 2:1 isometric view, "
                   "single building centered, plain cream background"),
        "neg": BASE_NEG + ", water, reflection, broken, missing roof, extra building, smooth 3d render, airbrushed, clean cg",
    },
    "shop1": {
        "src": OUTBASE / "shop1", "prefix": "shop1", "ref": SPR / "Shop_1.png",
        "out": OUTBASE / "shop1" / "ai", "seeds": [490251, 490252, 490253],
        "ip": 0.72, "denoise": 0.58,
        "prompt": ("hand-painted gouache storybook game asset, small cluttered corner market shop, deep green pyramidal "
                   "shingle roof with deep eaves, warm cream plaster walls, dark teal wood wainscot, red and cream "
                   "striped awning, wooden produce crates with vegetables, small counter, blank signboard, warm lit "
                   "window, muted earthy palette, aged, visible brush strokes, hand-painted wood grain, paper grain, "
                   "flat diffuse lighting, clean 2:1 isometric view, single building centered, plain cream background"),
        "neg": BASE_NEG + ", letters, words, sign text, extra building, smooth 3d render, airbrushed, clean cg",
    },
    "tower": {
        "src": OUTBASE / "tower", "prefix": "tower", "ref": SPR / "Tower.png",
        "out": OUTBASE / "tower" / "ai", "seeds": [490301, 490302, 490303],
        "ip": 0.65, "denoise": 0.65, "depth": 0.80, "line": 0.65, "segment": 0.30,
        "prompt": ("hand-painted gouache storybook game asset, low squat wooden watchtower, four thin legs splayed wide at "
                   "the base, small low platform, faceted blue diamond floating on a short pedestal, small red pennant, "
                   "stone tile base, no roof, no walls, muted earthy palette, aged, loose watercolor brushwork, visible "
                   "paper texture, uneven painted edges, muted gouache, clean 2:1 isometric view, single structure "
                   "centered, plain cream background"),
        "neg": BASE_NEG + ", roof, walls, thick legs, bulky, tall tower, high platform, round orb, sphere, shrine, pagoda, house, sci-fi, neon, multiple towers, ground, people, clean 3d render, smooth plastic, matte, flat shading, 3d blockout, airbrushed, clean cg",
    },
}


def stage(kind, spec):
    INP.mkdir(parents=True, exist_ok=True)
    src = spec["src"]
    color = Image.open(src / (spec["prefix"] + "_color.png")).convert("RGBA")
    bg = Image.new("RGB", color.size, (245, 238, 225))
    bg.paste(color, (0, 0), color)
    bg.save(INP / ("r49b_" + kind + "_base.png"))
    for key in ("depth", "line", "sil"):
        shutil.copy2(src / (spec["prefix"] + "_" + key + ".png"), INP / ("r49b_" + kind + "_" + key + ".png"))
    shutil.copy2(spec["ref"], INP / ("r49b_" + kind + "_ref.png"))
    return color.getchannel("A")


def workflow(spec, kind):
    k = "r49b_" + kind
    p = spec["prompt"]
    n = spec["neg"]
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": p}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": n}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}},
        "18": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}},
        "18b": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "segment"}},
        "19": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}},
        "5": {"class_type": "LoadImage", "inputs": {"image": k + "_depth.png"}},
        "17": {"class_type": "LoadImage", "inputs": {"image": k + "_sil.png"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": k + "_line.png"}},
        "20": {"class_type": "LoadImage", "inputs": {"image": k + "_base.png"}},
        "6": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["18", 0], "image": ["5", 0], "strength": spec.get("depth", 0.85), "start_percent": 0.0, "end_percent": 1.0}},
        "6b": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6", 0], "negative": ["6", 1], "control_net": ["18b", 0], "image": ["17", 0], "strength": spec.get("segment", 0.30), "start_percent": 0.0, "end_percent": 1.0}},
        "6c": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["6b", 0], "negative": ["6b", 1], "control_net": ["19", 0], "image": ["22", 0], "strength": spec.get("line", 0.60), "start_percent": 0.0, "end_percent": 0.85}},
        "7": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}},
        "8": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": k + "_ref.png"}},
        "10": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["7", 0], "image": ["9", 0], "clip_vision": ["8", 0], "weight": spec["ip"], "weight_type": "ease in-out", "combine_embeds": "concat", "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"}},
        "21": {"class_type": "VAEEncode", "inputs": {"pixels": ["20", 0], "vae": ["1", 2]}},
        "12": {"class_type": "KSampler", "inputs": {"model": ["10", 0], "seed": spec["seeds"][0], "steps": 32, "cfg": 6.2, "sampler_name": "euler_ancestral", "scheduler": "karras", "positive": ["6c", 0], "negative": ["6c", 1], "latent_image": ["21", 0], "denoise": spec["denoise"]}},
        "13": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["1", 2]}},
        "14": {"class_type": "SaveImage", "inputs": {"images": ["13", 0], "filename_prefix": "r49b_" + spec["prefix"]}},
    }


def post_json(path, payload):
    req = urllib.request.Request(API + path, json.dumps(payload).encode("utf-8"), {"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            return json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        print("HTTP", e.code, e.read().decode("utf-8", "replace"), flush=True)
        raise


def get_json(path):
    with urllib.request.urlopen(API + path, timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def run(kind):
    spec = KINDS[kind]
    out = spec["out"]
    out.mkdir(parents=True, exist_ok=True)
    alpha = stage(kind, spec)
    mask = alpha.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.0))
    for seed in spec["seeds"]:
        wf = workflow(spec, kind)
        wf["12"]["inputs"]["seed"] = seed
        pid = post_json("/prompt", {"prompt": wf})["prompt_id"]
        print("queued", kind, seed, pid, flush=True)
        deadline = time.time() + 900
        while time.time() < deadline:
            entry = get_json("/history/" + pid).get(pid)
            if entry and entry.get("outputs"):
                imgs = entry["outputs"].get("14", {}).get("images", [])
                if imgs:
                    img = imgs[0]
                    url = f"{API}/view?filename={urllib.parse.quote(img['filename'])}&type=output"
                    raw = urllib.request.urlopen(url, timeout=60).read()
                    gen = Image.open(io.BytesIO(raw)).convert("RGB").resize((640, 800), Image.LANCZOS).convert("RGBA")
                    gen.putalpha(mask)
                    gen.save(out / (kind + "_ai_" + str(seed) + ".png"))
                    print("saved", out / (kind + "_ai_" + str(seed) + ".png"), flush=True)
                    break
            time.sleep(3)
        else:
            print("timeout", kind, seed)


if __name__ == "__main__":
    for k in (sys.argv[1:] or list(KINDS)):
        run(k)
