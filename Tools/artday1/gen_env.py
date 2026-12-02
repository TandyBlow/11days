"""环境素材（树/农田三阶段）的 img2img 工作流。"""
from PIL import Image
import json, os

ROOT = r"D:\others\TapTapGameJam\11days_2"
GEN = os.path.join(ROOT, "ArtSource/Day1/gen")
SPRITES = os.path.join(ROOT, "Assets/Sprites")

STYLE = ("isometric game asset, {desc}, anime cel-shaded painting, 45-degree top-down view, "
         "soft warm afternoon sunlight from upper left, crisp clean silhouette, rich hand-painted detail, "
         "fantasy town game art, plain flat light gray background, no text")
NEG = ("photo, photorealistic, 3d render, perspective distortion, text, watermark, signature, blurry, "
       "low quality, noisy, pixel art, thick black outline, building, house, fence, ground shadow, "
       "multiple objects, cluttered background")

SPEC = [
    ("tree", "single stylized deciduous tree, rounded layered canopy, lush green leaves with small white blossoms, sturdy gnarled trunk, soft grass mound at base", "Decoration_01.png", 0.72),
    ("farm0", "empty tilled farmland plot, dark brown soil furrows, neat raised beds, wooden corner stakes, diamond shaped plot", "Farmland_00_final.png", 0.70),
    ("farm1", "farmland plot with young green sprouts in neat rows, dark soil, wooden corner stakes, diamond shaped plot", "Farmland_02_final.png", 0.70),
    ("farm2", "farmland plot with mature leafy vegetables in neat rows, dark soil, wooden corner stakes, diamond shaped plot", "Farmland_03_final.png", 0.70),
]

def workflow(key, desc, seed, denoise, gray_name, w, h):
    return {
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": "sd_xl_base_1.0.safetensors"}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "2": {"class_type": "LoadImage", "inputs": {"image": gray_name}},
        "3": {"class_type": "ImageScale", "inputs": {"image": ["2", 0], "upscale_method": "lanczos", "width": w, "height": h, "crop": "disabled"}},
        "4": {"class_type": "VAEEncode", "inputs": {"pixels": ["3", 0], "vae": ["20", 0]}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": STYLE.format(desc=desc), "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {"seed": seed, "steps": 25, "cfg": 7, "sampler_name": "dpmpp_2m", "scheduler": "karras", "denoise": denoise, "model": ["15", 0], "positive": ["10", 0], "negative": ["11", 0], "latent_image": ["4", 0]}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "7": {"class_type": "SaveImage", "inputs": {"images": ["14", 0], "filename_prefix": "day1_" + key}},
    }

def main():
    os.makedirs(GEN + "/inits", exist_ok=True)
    for i, (key, desc, sprite, denoise) in enumerate(SPEC):
        im = Image.open(os.path.join(SPRITES, sprite)).convert("RGBA")
        gray = Image.new("RGBA", im.size, (128, 128, 128, 255))
        gray.alpha_composite(im)
        name = key + "_gray.png"
        gray.convert("RGB").save(GEN + "/inits/" + name)
        w = 1024
        h = int(round(1024 * im.height / im.width / 8.0)) * 8
        with open(f"{GEN}/workflows/{key}.json", "w", encoding="utf-8") as f:
            json.dump(workflow(key, desc, 20261220 + i, denoise, name, w, h), f, ensure_ascii=False, indent=1)
        print(key, im.size, "->", w, h)

if __name__ == "__main__":
    main()
