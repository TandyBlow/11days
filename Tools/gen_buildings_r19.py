"""ControlNet-constrained building redraws for Round 19.

Keeps the original silhouette via canny + the original alpha cutout, so the
in-game footprint, pivot and proportions do not change.
"""
import io
import json
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageFilter

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r19"
CKPT = "sd_xl_base_1.0.safetensors"
CN = "controlnet-union-sdxl-1.0.safetensors"
NEG = ("photo, photorealistic, 3d render, harsh shadows, text, watermark, signature, "
       "multiple objects, people, character, busy background, cropped, low quality, blurry, "
       "stone pedestal, base, plinth, ground, grass, sky, frame, border")


def main(jobs_path):
    jobs = json.loads(Path(jobs_path).read_text(encoding="utf-8-sig"))
    OUT.mkdir(parents=True, exist_ok=True)
    client = str(uuid.uuid4())
    for job in jobs:
        run(job, client)


def run(job, client):
    src = Image.open(ROOT / job["source"]).convert("RGBA")
    w, h = src.size
    alpha_bbox = src.getchannel("A").getbbox()
    if alpha_bbox is None:
        print("empty alpha", job["source"])
        return
    margin = int(max(w, h) * 0.08)
    side = max(w, h) + margin * 2
    canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    canvas.alpha_composite(src, ((side - w) // 2, (side - h) // 2))
    control = Image.new("RGB", canvas.size, (255, 255, 255))
    control.paste(canvas, (0, 0), canvas)
    control = control.resize((1024, 1024), Image.LANCZOS)
    ctrl_name = "r19ctrl_" + job["name"] + ".png"
    control.save(OUT / ctrl_name)
    upload(OUT / ctrl_name, ctrl_name)
    init_name = None
    if job.get("denoise", 1.0) < 1.0:
        init_name = "r19init_" + job["name"] + ".png"
        control.save(OUT / init_name)
        upload(OUT / init_name, init_name)

    wf = workflow(ctrl_name, job, init_name)
    pid = post("/prompt", {"prompt": wf, "client_id": client})["prompt_id"]
    print("queued", job["name"], pid, flush=True)
    deadline = time.time() + 600
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(2)
    else:
        print("timeout", job["name"])
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", job["name"], entry.get("status"))
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    gen = Image.open(io.BytesIO(raw)).convert("RGBA")

    mask = resized_mask(canvas.getchannel("A"), 1024)
    gen.putalpha(mask)
    gen_bbox = mask.getbbox()
    if gen_bbox is None:
        print("empty gen", job["name"])
        return
    gen = gen.crop(gen_bbox)
    tw = alpha_bbox[2] - alpha_bbox[0]
    th = alpha_bbox[3] - alpha_bbox[1]
    gen = gen.resize((tw, th), Image.LANCZOS)

    final = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    final.alpha_composite(gen, (alpha_bbox[0], alpha_bbox[1]))
    dest = OUT / (job["name"] + ".png")
    final.save(dest)
    print("saved", dest, final.size, flush=True)
    # side-by-side compare at matched height
    compare(src, final, OUT / (job["name"] + "_compare.png"))


def resized_mask(alpha, side):
    m = alpha.resize((side, side), Image.LANCZOS)
    # keep a hair of the generated rim, then feather
    m = m.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.2))
    return m


def compare(a, b, dest, scale=2):
    h = max(a.height, b.height)
    canvas = Image.new("RGBA", (a.width + b.width + 24, h + 24), (238, 236, 230, 255))
    canvas.alpha_composite(a, (8, 12))
    canvas.alpha_composite(b, (a.width + 16, 12))
    canvas = canvas.resize((canvas.width * scale // 2, canvas.height * scale // 2), Image.LANCZOS)
    canvas.convert("RGB").save(dest, quality=92)


def workflow(ctrl_name, job, init_name=None):
    control_type = job.get("ctrl", "canny")
    node_type = "tile" if control_type == "tile" else "canny/lineart/anime_lineart/mlsd"
    wf = {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r19b_" + job["name"], "images": ["14", 0]}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": job["prompt"], "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": job.get("negative", NEG), "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": job.get("seed", 1), "steps": job.get("steps", 28), "cfg": job.get("cfg", 6.5),
            "sampler_name": "dpmpp_2m", "scheduler": "karras", "denoise": job.get("denoise", 1.0),
            "model": ["15", 0], "positive": ["35", 0], "negative": ["35", 1], "latent_image": ["13", 0]}},
        "13": {"class_type": "EmptyLatentImage", "inputs": {"width": 1024, "height": 1024, "batch_size": 1}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": job.get("ckpt", CKPT)}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "30": {"class_type": "LoadImage", "inputs": {"image": ctrl_name}},
        "33": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CN}},
        "34": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["33", 0], "type": node_type}},
        "35": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["10", 0], "negative": ["11", 0], "control_net": ["34", 0], "image": ["31", 0],
            "strength": job.get("strength", 0.9), "start_percent": job.get("start", 0.0),
            "end_percent": job.get("end", 1.0), "vae": ["20", 0]}},
    }
    if control_type == "tile":
        wf["31"] = {"class_type": "ImageScale", "inputs": {
            "image": ["30", 0], "upscale_method": "lanczos", "width": 1024, "height": 1024, "crop": "disabled"}}
    else:
        wf["31"] = {"class_type": "Canny", "inputs": {"image": ["30", 0],
            "low_threshold": job.get("canny_low", 0.12), "high_threshold": job.get("canny_high", 0.35)}}
    if init_name:
        wf["36"] = {"class_type": "LoadImage", "inputs": {"image": init_name}}
        wf["37"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["36", 0], "vae": ["20", 0]}}
        wf["12"]["inputs"]["latent_image"] = ["37", 0]
    return wf


def upload(path, name):
    with open(path, "rb") as f:
        files = {"image": (name, f, "image/png")}
        data = {"overwrite": "true", "type": "input"}
        r = requests.post(API + "/upload/image", files=files, data=data, timeout=60)
    return r.json()


def post(path, obj):
    data = json.dumps(obj).encode()
    req = urllib.request.Request(API + path, data=data, headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


if __name__ == "__main__":
    import sys
    main(sys.argv[1])
