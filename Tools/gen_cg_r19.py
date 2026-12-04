"""IP-Adapter scene CGs for Round 19 using the existing Kira portrait as identity reference."""
import io
import json
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r19" / "cg"
W, H = 1344, 768
NEG = ("photo, photorealistic, 3d render, lowres, blurry, bad anatomy, deformed face, extra limbs, "
       "worst quality, watermark, text, signature, multiple girls, crowd, frame, border")


def main(jobs_path):
    jobs = json.loads(Path(jobs_path).read_text(encoding="utf-8"))
    OUT.mkdir(parents=True, exist_ok=True)
    ref = prepare_ref(jobs[0].get("ref", "Assets/Sprites/Kira_01_final.png"))
    upload_bytes(ref, "r19_kira_ref.png")
    client = str(uuid.uuid4())
    for job in jobs:
        run(job, client)


def prepare_ref(path):
    img = Image.open(ROOT / path).convert("RGBA")
    bg = Image.new("RGBA", img.size, (232, 222, 208, 255))
    bg.alpha_composite(img)
    # waist-up crop keeps the face and dress silhouette
    w, h = bg.size
    crop = bg.crop((0, 0, w, int(h * 0.78))).convert("RGB")
    crop.thumbnail((1024, 1024), Image.LANCZOS)
    return crop


def run(job, client):
    wf = workflow(job)
    pid = post("/prompt", {"prompt": wf, "client_id": client})["prompt_id"]
    print("queued", job["name"], pid, flush=True)
    deadline = time.time() + 900
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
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
    dest = OUT / (job["name"] + ".png")
    dest.write_bytes(raw)
    print("saved", dest, flush=True)


def workflow(job):
    wf = {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r19cg_" + job["name"], "images": ["14", 0]}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": job["prompt"], "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": job.get("negative", NEG), "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": job.get("seed", 1), "steps": job.get("steps", 30), "cfg": job.get("cfg", 6.0),
            "sampler_name": "dpmpp_2m", "scheduler": "karras", "denoise": 1.0,
            "model": ["15", 0], "positive": ["10", 0], "negative": ["11", 0], "latent_image": ["13", 0]}},
        "13": {"class_type": "EmptyLatentImage", "inputs": {"width": job.get("width", W), "height": job.get("height", H), "batch_size": 1}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": job.get("ckpt", "animagine-xl-3.1.safetensors")}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
    }
    if job.get("noref"):
        return wf
    wf["8"] = {"class_type": "LoadImage", "inputs": {"image": "r19_kira_ref.png"}}
    wf["38"] = {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}}
    wf["39"] = {"class_type": "IPAdapterAdvanced", "inputs": {
        "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
        "weight": job.get("weight", 0.62), "weight_type": "linear", "combine_embeds": "concat",
        "start_at": 0.0, "end_at": job.get("ip_end", 0.85), "embeds_scaling": "V only"}}
    wf["12"]["inputs"]["model"] = ["39", 0]
    return wf


def upload_bytes(img, name):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    files = {"image": (name, buf, "image/png")}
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
