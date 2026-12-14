# -*- coding: utf-8 -*-
"""R52 building generation: guide (depth+lineart+img2img) + Animagine XL + IP-Adapter ref.
Usage:
  python gen_r52.py gen [key[:seed] ...]     default: all keys, seed 101
  python gen_r52.py cut [key ...]            rembg cutout + 1024->1200 fixed fit -> gen/sprites
"""
import sys
import time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
TOOLS = ROOT / "_simshots/r52/tools"
GUIDES = ROOT / "_simshots/r52/guides"
GEN = ROOT / "_simshots/r52/gen"
RAW = GEN / "raw"
SPR = GEN / "sprites"
STYLE = ROOT / "_simshots/r52/style_test"
sys.path.insert(0, str(TOOLS))
import comfy_client as cc

REFS = {
    "houses": STYLE / "ref_02_houses512.png",
    "center": STYLE / "ref_02_center512.png",
    "beach": STYLE / "ref_02_beach512.png",
    "farm": STYLE / "ref_02_farm512.png",
}

# key: (guide_prefix, ref, subject, sprite_stem)
JOBS = {
    "res01": ("res01", "houses", "single building, cottage, white stucco walls, orange terracotta gable roof, green wooden shutters, flower boxes, pink flowers, stone chimney, wooden front door, small garden, green lawn, white picket fence, stone path, flower bed", "Sprite_Resident_01_01"),
    "res02": ("res02", "houses", "single building, two-storey house, cream stucco walls, blue slate gable roof, green wooden shutters, flower boxes, stone chimney, wooden front door, small front garden, white picket fence, stone path, flower bed", "Sprite_Resident_02_01"),
    "res03": ("res03", "houses", "single building, small cottage with walled garden courtyard, cream stucco walls, warm ochre gable roof, green shutters, flower boxes, stone courtyard wall, wooden gate, small pink blossom tree, stone path, flower beds", "Sprite_Resident_03_01"),
    "res04": ("res04", "center", "single building, town hall with tall clock tower, cream stucco walls, verdigris teal hip roof, clock face, arched wooden door, green shutters, stone steps, small plaza, flower beds", "Sprite_Resident_04_01"),
    "res05": ("res05", "houses", "single building, connected house compound with two wings, cream stucco walls, blue slate roof, orange terracotta roof, green shutters, flower boxes, courtyard with stone basin and pink tree, wooden gate, white picket fence", "Sprite_Resident_05_01"),
    "res06": ("res06", "houses", "single building, grand two-storey villa, cream stucco walls, verdigris teal roof with central gable, wooden balcony, arched wooden door, green shutters, terrace, small fountain, pergola garden, white picket fence, flower beds", "Sprite_Resident_06_01"),
    "com01": ("com01", "center", "market stall with red and white striped awning, wooden counter, crates of oranges and vegetables, wooden barrels, small parasol stall, hanging sign, paved stone plaza, small tree, flower beds", "Sprite_Commercial_01_01"),
    "com02": ("com02", "center", "single building, small bakery shop, cream stucco walls, orange terracotta gable roof, yellow and cream striped awning, shop window, outdoor tables with parasols, paved stone terrace, flower beds, white picket fence", "Sprite_Commercial_02_01"),
    "com03": ("com03", "center", "single building, two-storey cafe, cream stucco walls, blue slate gable roof, red and white striped awning, shop windows, outdoor terrace with three striped parasols and tables, flower planters, fence", "Sprite_Commercial_03_01"),
    "com04": ("com04", "center", "single building, fish shop, cream stucco walls, blue slate gable roof, blue and white striped awning, fish sign, crates of fish on ice, wooden barrels, paved stone terrace, flower beds, white picket fence", "Sprite_Commercial_04_01"),
    "com05": ("com05", "center", "single building, pottery shop with round brick kiln tower and glowing fire opening, cream stucco walls, orange terracotta gable roof, yellow and cream striped awning, ceramic pots and jars on display, paved courtyard, flowers, fence", "Sprite_Commercial_05_01"),
    "com06": ("com06", "center", "single building, large two-storey general store, cream stucco walls, verdigris teal gable roof, wide red and white striped awning, big sign, shop windows, outdoor stall with crates and barrels, stone terrace, flower beds, fence", "Sprite_Commercial_06_01"),
    "deco01": ("deco01", "beach", "large blossoming tree in a round flower bed with white picket fence, pink flowers, green lawn, small wooden bench, garden", "Sprite_Decoration_01_01"),
    "deco02": ("deco02", "center", "fountain plaza, large round tiered stone fountain with water spray, light stone paving with circular pattern, benches, lampposts, flower beds, small trees, paved plaza", "Sprite_Decoration_02_01"),
    "deco03": ("deco03", "center", "grand domed conservatory pavilion, verdigris teal dome, white stucco columns and arched windows, golden finial, grand steps, formal flower gardens, rose arches, trees, stone terrace", "Sprite_Decoration_03_01"),
    "deco04": ("deco04", "beach", "tall round stone watchtower, wooden railing gallery, verdigris teal conical roof with red flag, windows, arched wooden door, bushes and flowers, signpost", "Sprite_Decoration_04_01"),
    "farm01": ("farm01", "farm", "small farm plot with golden wheat field rows, wooden fence, small windmill with four sails, orange pumpkins, scarecrow, sunny summer", "Sprite_FarmLand_01_01"),
    "farm_p2": ("farm_p2", "farm", "small farm plot with plowed brown soil rows and tiny green sprouts, wooden fence, small windmill with four sails, bushes", "Sprite_FarmLand_01_02"),
    "farm_p3": ("farm_p3", "farm", "small farm plot with green vegetable crop rows, wooden fence, small windmill with four sails, bushes", "Sprite_FarmLand_01_03"),
}

ORDER = ["res01", "res02", "res03", "com04", "com05", "com02", "farm01", "deco02", "res04", "deco01",
         "com01", "com03", "com06", "deco03", "deco04", "res05", "res06", "farm_p2", "farm_p3"]

POS = ("masterpiece, high score, great score, safe, no humans, scenery, watercolor (medium), traditional media, "
       "painterly, isometric, {subject}, bright summer sunlight, cool violet shadows, crisp ink outline, detailed, white background")
NEG = ("lowres, worst quality, low quality, normal quality, jpeg artifacts, blurry, text, watermark, signature, "
       "3d, 3d render, cgi, realistic, photo, photorealistic, plastic, glossy, multiple buildings, city, town, "
       "village, street, landscape, mountain, sky, cloud, ocean, people, character, animal, frame, border, "
       "cropped, close-up, dark, night, overcast, dull")


def wf(key, seed, ref_name, ref_file):
    guide, _, subject, _ = JOBS[key]
    pos = POS.format(subject=subject)
    w = {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"}, "_meta": {"title": "Load Animagine"}},
        "2": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": pos}, "_meta": {"title": "Positive prompt"}},
        "3": {"class_type": "CLIPTextEncode", "inputs": {"clip": ["1", 1], "text": NEG}, "_meta": {"title": "Negative prompt"}},
        "4": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"}, "_meta": {"title": "Load ControlNet Union"}},
        "5": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "depth"}, "_meta": {"title": "Depth type"}},
        "6": {"class_type": "LoadImage", "inputs": {"image": f"r52_{guide}_depth.png"}, "_meta": {"title": "Depth guide"}},
        "7": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["2", 0], "negative": ["3", 0], "control_net": ["5", 0],
                                                                   "image": ["6", 0], "strength": 0.75, "start_percent": 0.0, "end_percent": 1.0},
              "_meta": {"title": "Apply depth"}},
        "8": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["4", 0], "type": "canny/lineart/anime_lineart/mlsd"}, "_meta": {"title": "Lineart type"}},
        "9": {"class_type": "LoadImage", "inputs": {"image": f"r52_{guide}_line.png"}, "_meta": {"title": "Line guide"}},
        "10": {"class_type": "ControlNetApplyAdvanced", "inputs": {"positive": ["7", 0], "negative": ["7", 1], "control_net": ["8", 0],
                                                                    "image": ["9", 0], "strength": 0.65, "start_percent": 0.0, "end_percent": 0.9},
               "_meta": {"title": "Apply lineart"}},
        "11": {"class_type": "IPAdapterModelLoader", "inputs": {"ipadapter_file": "ip-adapter-plus_sdxl_vit-h.safetensors"}, "_meta": {"title": "Load IP-Adapter"}},
        "12": {"class_type": "CLIPVisionLoader", "inputs": {"clip_name": "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"}, "_meta": {"title": "Load CLIP vision"}},
        "13": {"class_type": "LoadImage", "inputs": {"image": f"r52_{ref_name}512.png"}, "_meta": {"title": "Style reference"}},
        "14": {"class_type": "IPAdapterAdvanced", "inputs": {"model": ["1", 0], "ipadapter": ["11", 0], "image": ["13", 0], "clip_vision": ["12", 0],
                                                              "weight": 0.45, "weight_type": "ease in-out", "combine_embeds": "concat",
                                                              "start_at": 0.0, "end_at": 0.85, "embeds_scaling": "K+V"},
               "_meta": {"title": "Apply IP-Adapter"}},
        "15": {"class_type": "LoadImage", "inputs": {"image": f"r52_{guide}_color.png"}, "_meta": {"title": "Color guide"}},
        "16": {"class_type": "VAEEncode", "inputs": {"pixels": ["15", 0], "vae": ["1", 2]}, "_meta": {"title": "Encode guide"}},
        "20": {"class_type": "KSampler", "inputs": {"model": ["14", 0], "seed": seed, "steps": 30, "cfg": 6.0,
                                                    "sampler_name": "euler_ancestral", "scheduler": "karras",
                                                    "positive": ["10", 0], "negative": ["10", 1], "latent_image": ["16", 0],
                                                    "denoise": 0.85}, "_meta": {"title": "Sample"}},
        "30": {"class_type": "VAEDecode", "inputs": {"samples": ["20", 0], "vae": ["1", 2]}, "_meta": {"title": "Decode"}},
        "31": {"class_type": "SaveImage", "inputs": {"images": ["30", 0], "filename_prefix": f"r52_{key}"}, "_meta": {"title": "Save image"}},
    }
    return w


def main():
    RAW.mkdir(parents=True, exist_ok=True)
    SPR.mkdir(parents=True, exist_ok=True)
    mode = sys.argv[1] if len(sys.argv) > 1 else "gen"
    if mode == "gen":
        items = sys.argv[2:] or [f"{k}:101" for k in ORDER]
        uploaded = set()
        for n in REFS:
            cc.upload(REFS[n], f"r52_{n}512.png"); uploaded.add(n)
        for it in items:
            key, _, sd = it.partition(":")
            seed = int(sd or 101)
            if key not in JOBS:
                print("unknown", key, flush=True); continue
            guide, ref_name, _, _ = JOBS[key]
            for suffix in ("color", "line", "depth"):
                uname = f"r52_{guide}_{suffix}.png"
                if uname not in uploaded:
                    cc.upload(GUIDES / f"{guide}_{suffix}.png", uname)
                    uploaded.add(uname)
            out = RAW / f"{key}_s{seed}.png"
            if out.exists():
                print(f"skip existing {out.name}", flush=True); continue
            t0 = time.time()
            try:
                outs = cc.run_workflow(wf(key, seed, ref_name, REFS[ref_name]), timeout=600)
                import shutil
                shutil.copyfile(outs[0], out)
                print(f"{key} s{seed}: {time.time()-t0:.1f}s -> {out.name}", flush=True)
            except Exception as e:
                print(f"{key} s{seed}: FAIL {type(e).__name__}: {e}", flush=True)
    elif mode == "cut":
        from PIL import Image
        from rembg import new_session, remove
        session = new_session("isnet-general-use")
        keys = sys.argv[2:] or ORDER
        for key in keys:
            guide, _, _, stem = JOBS[key]
            cands = sorted(RAW.glob(f"{key}_s*.png"))
            if not cands:
                print("missing raw", key, flush=True); continue
            src = cands[-1]
            im = Image.open(src).convert("RGB")
            cut = remove(im, session=session, post_process_mask=True)
            rgba = cut.convert("RGBA")
            # fixed canvas fit: guide 1024 -> sprite 1200 (anchor 512,981.3 -> 600,1150)
            spr = rgba.resize((1200, 1200), Image.LANCZOS)
            out = SPR / (stem + ".png")
            spr.save(out)
            prev = Image.new("RGB", (1200, 1200), (150, 198, 102))
            prev.paste(spr, (0, 0), spr)
            prev.save(SPR / (stem + "_preview.jpg"), quality=88)
            print("cut", key, "->", out.name, flush=True)


if __name__ == "__main__":
    main()
