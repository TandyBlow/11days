"""Batch-generate SDXL samples through the local ComfyUI HTTP API.

Usage: python Tools/gen_art_batch.py jobs.json
jobs.json: [{"name": "...", "prompt": "...", "seed": 1, "negative": "...", "width":1024, "height":1024}]
"""
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

API = "http://127.0.0.1:8188"
SRC = Path(r"C:\ComfyUI\user\default\workflows\sdxl_base1_vae_fix.json")
OUT = Path("ArtSource/Props/gen_r18")

def post(path, obj):
    data = json.dumps(obj).encode()
    req = urllib.request.Request(API + path, data=data, headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))

def get(path):
    return json.load(urllib.request.urlopen(API + path))

def main():
    jobs = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    base = json.loads(SRC.read_text(encoding="utf-8"))
    OUT.mkdir(parents=True, exist_ok=True)
    client = str(uuid.uuid4())
    for job in jobs:
        wf = json.loads(json.dumps(base))
        wf["10"]["inputs"]["text"] = job["prompt"]
        wf["11"]["inputs"]["text"] = job.get("negative", "text, watermark, signature, multiple objects, people, character, photorealistic, harsh shadows, busy background, cropped, low quality, blurry")
        wf["12"]["inputs"]["seed"] = job.get("seed", 1)
        wf["13"]["inputs"]["width"] = job.get("width", 1024)
        wf["13"]["inputs"]["height"] = job.get("height", 1024)
        wf["7"]["inputs"]["filename_prefix"] = "r18_" + job["name"]
        pid = post("/prompt", {"prompt": wf, "client_id": client})["prompt_id"]
        print("queued", job["name"], pid, flush=True)
        while True:
            hist = get("/history/" + pid)
            if pid in hist:
                break
            time.sleep(2)
        entry = hist[pid]
        imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
        if not imgs:
            print("no output", job["name"], entry.get("status"), flush=True)
            continue
        img = imgs[0]
        url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
        dest = OUT / (job["name"] + ".png")
        urllib.request.urlretrieve(url, dest)
        print("saved", dest, flush=True)

if __name__ == "__main__":
    main()
