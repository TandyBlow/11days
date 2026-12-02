"""生成本轮建筑 img2img 工作流与灰色底图。"""
from PIL import Image
import json, os

ROOT = r"D:\others\TapTapGameJam\11days_2"
GEN = os.path.join(ROOT, "ArtSource/Day1/gen")
SPRITES = os.path.join(ROOT, "Assets/Sprites")
BACKUP = os.path.join(ROOT, "ArtSource/Backup/Day1_pre_comfy")

STYLE = ("isometric game asset, {desc}, anime cel-shaded painting, 45-degree top-down view, "
         "soft warm afternoon sunlight from upper left, crisp clean silhouette, rich hand-painted detail, "
         "fantasy town game art, plain flat light gray background, no text")
NEG = ("photo, photorealistic, 3d render, perspective distortion, text, watermark, signature, blurry, "
       "low quality, noisy, pixel art, thick black outline, garden, fence, lawn, ground shadow, "
       "multiple buildings, cluttered background")

SPEC = [
    ("resident01", "simple single-story cottage, wooden plank walls, dark gray shingle roof, glowing windows", BACKUP + "/Resident_01_final.png"),
    ("resident02", "small stilt house on wooden posts, teal thatch roof, wooden walls, ladder", SPRITES + "/Resident_02_final.png"),
    ("resident03", "small stone cottage, dark slate roof, arched wooden door, warm windows", SPRITES + "/Resident_03_final.png"),
    ("resident04", "white stone tower house, pale blue tiles, arched windows, flat battlement roof", SPRITES + "/Resident_04_final.png"),
    ("resident05", "courtyard house, terracotta roof, green shutters, inner garden courtyard", SPRITES + "/Resident_05_final.png"),
    ("resident06", "large stone mansion, terracotta roof, arched entrance, tall windows", SPRITES + "/Resident_07_final.png"),
    ("shop01", "cozy grocery shop, teal tiled roof, striped awning, produce crates by the door", BACKUP + "/Shop_1.png"),
    ("shop02", "small thatched market stall, wooden counter, produce baskets, open front", SPRITES + "/Shop_2.png"),
    ("shop03", "thatched wooden shop hut, barrels and jars outside, warm windows", SPRITES + "/Shop_3.png"),
    ("shop04", "fish shop stall, hanging fish, wooden crates, striped awning", SPRITES + "/Shop_4.png"),
    ("shop05", "pottery shop, stacked clay pots and jars, small kiln, wooden shelves", SPRITES + "/Shop_5.png"),
    ("shop06", "two-story thatched shop, wooden balcony, hanging signboard, warm windows", SPRITES + "/Shop_6.png"),
]

def workflow(key, desc, seed, denoise, gray_name, w, h):
    pos = STYLE.format(desc=desc)
    return {
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}, "_meta": {"title": "Load checkpoint"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}, "_meta": {"title": "Load VAE"}},
        "2": {"class_type": "LoadImage", "inputs": {"image": gray_name}, "_meta": {"title": "Load init image"}},
        "3": {"class_type": "ImageScale", "inputs": {"image": ["2", 0], "upscale_method": "lanczos", "width": w, "height": h, "crop": "disabled"}, "_meta": {"title": "Scale to SDXL size"}},
        "4": {"class_type": "VAEEncode", "inputs": {"pixels": ["3", 0], "vae": ["20", 0]}, "_meta": {"title": "Encode init"}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": pos, "clip": ["15", 1]}, "_meta": {"title": "Positive prompt"}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}, "_meta": {"title": "Negative prompt"}},
        "12": {"class_type": "KSampler", "inputs": {"seed": seed, "steps": 25, "cfg": 7, "sampler_name": "dpmpp_2m", "scheduler": "karras", "denoise": denoise, "model": ["15", 0], "positive": ["10", 0], "negative": ["11", 0], "latent_image": ["4", 0]}, "_meta": {"title": "Sample"}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}, "_meta": {"title": "Decode"}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["14", 0], "filename_prefix": "day1_" + key}, "_meta": {"title": "Save"}},
    }

def main():
    os.makedirs(GEN + "/inits", exist_ok=True)
    os.makedirs(GEN + "/workflows", exist_ok=True)
    for i, (key, desc, src) in enumerate(SPEC):
        im = Image.open(src).convert("RGBA")
        gray = Image.new("RGBA", im.size, (128, 128, 128, 255))
        gray.alpha_composite(im)
        name = key + "_gray.png"
        gray.convert("RGB").save(GEN + "/inits/" + name)
        w = 1024
        h = int(round(1024 * im.height / im.width / 8.0)) * 8
        wf = workflow(key, desc, 20261202 + i, 0.75, name, w, h)
        with open(f"{GEN}/workflows/{key}.json", "w", encoding="utf-8") as f:
            json.dump(wf, f, ensure_ascii=False, indent=1)
        print(key, im.size, "->", w, h)

if __name__ == "__main__":
    main()
