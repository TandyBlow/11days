"""R43 A4: emit Ultimate SD Upscale (No Upscale) workflows with the SDXL union ControlNet in tile mode."""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "R43Workflows"

POS = ("hand-painted watercolor isometric island terrain, lush green meadow, mossy layered cliffs, "
       "tiny wildflowers and small bushes, sandy beach, soft textured brushstrokes, natural pigment "
       "variation, warm morning light, high detail, no buildings, no roads, no characters")
NEG = ("buildings, houses, roads, paths, text, watermark, people, characters, 3d render, photo, "
       "oversaturated, plastic, blurry, lowres, repeating pattern, tiling seams")


def workflow(image: str, denoise: float, seed: int, prefix: str, tile: int = 768, padding: int = 64):
    return {
        "1": {"class_type": "CheckpointLoaderSimple",
              "inputs": {"ckpt_name": "animagine-xl-3.1.safetensors"},
              "_meta": {"title": "Load SDXL island checkpoint"}},
        "2": {"class_type": "VAELoader",
              "inputs": {"vae_name": "sdxl_vae.safetensors"},
              "_meta": {"title": "Load SDXL VAE"}},
        "3": {"class_type": "LoadImage",
              "inputs": {"image": image},
              "_meta": {"title": "Load upscaled island RGB"}},
        "4": {"class_type": "CLIPTextEncode",
              "inputs": {"clip": ["1", 1], "text": POS},
              "_meta": {"title": "Positive prompt"}},
        "5": {"class_type": "CLIPTextEncode",
              "inputs": {"clip": ["1", 1], "text": NEG},
              "_meta": {"title": "Negative prompt"}},
        "6": {"class_type": "Canny",
              "inputs": {"image": ["3", 0], "low_threshold": 0.08, "high_threshold": 0.24},
              "_meta": {"title": "Canny structure hint"}},
        "7": {"class_type": "ControlNetLoader",
              "inputs": {"control_net_name": "controlnet-union-sdxl-1.0.safetensors"},
              "_meta": {"title": "Load SDXL union ControlNet"}},
        "8": {"class_type": "SetUnionControlNetType",
              "inputs": {"control_net": ["7", 0], "type": "canny/lineart/anime_lineart/mlsd"},
              "_meta": {"title": "Union ControlNet canny mode"}},
        "9": {"class_type": "ControlNetApplyAdvanced",
              "inputs": {"positive": ["4", 0], "negative": ["5", 0], "control_net": ["8", 0],
                         "image": ["6", 0], "strength": 0.55, "start_percent": 0.0,
                         "end_percent": 1.0, "vae": ["2", 0]},
              "_meta": {"title": "Canny hint conditioning"}},
        "10": {"class_type": "UltimateSDUpscaleNoUpscale",
              "inputs": {"upscaled_image": ["3", 0], "model": ["1", 0], "positive": ["9", 0],
                         "negative": ["9", 1], "vae": ["2", 0], "seed": seed, "steps": 20,
                         "cfg": 5.0, "sampler_name": "dpmpp_2m", "scheduler": "karras",
                         "denoise": denoise, "mode_type": "Linear", "tile_width": tile,
                         "tile_height": tile, "mask_blur": 16, "tile_padding": padding,
                         "seam_fix_mode": "None", "seam_fix_denoise": 1.0, "seam_fix_width": 64,
                         "seam_fix_mask_blur": 8, "seam_fix_padding": 16,
                         "force_uniform_tiles": True, "tiled_decode": False, "batch_size": 1},
              "_meta": {"title": "Ultimate SD Upscale (No Upscale) tile redraw"}},
        "11": {"class_type": "SaveImage",
               "inputs": {"images": ["10", 0], "filename_prefix": prefix},
               "_meta": {"title": "Save candidate"}},
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--image", required=True)
    ap.add_argument("--denoise", type=float, required=True)
    ap.add_argument("--seed", type=int, default=4301)
    ap.add_argument("--prefix", required=True)
    ap.add_argument("--tile", type=int, default=768)
    ap.add_argument("--padding", type=int, default=64)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / a.out
    path.write_text(json.dumps(workflow(a.image, a.denoise, a.seed, a.prefix, a.tile, a.padding), indent=1),
                    encoding="utf-8")
    print(path)


if __name__ == "__main__":
    main()
