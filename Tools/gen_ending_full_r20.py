"""Round 20: full ending illustrations with Kira fused into the environment."""
from __future__ import annotations

import io
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageDraw

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "endings"
W, H = 1344, 768
CKPT = "animagine-xl-3.1.safetensors"
CN = "controlnet-union-sdxl-1.0.safetensors"
NEG = ("portrait, close-up, upper body, bust, plain background, studio, multiple girls, crowd, "
       "text, watermark, signature, frame, border, ui, lowres, blurry, bad anatomy, deformed hands, "
       "extra limbs, cropped feet, out of frame, photo, 3d render, realistic, chibi, child, kid, loli, toddler, short legs, oversized head, big head, "
       "stick figure, faceless, missing face, missing limbs, deformed body, long neck, thin arms")
NEGS = {
    "bad": NEG + ", abstract background, blue waves, ocean, water, standing, flat colors, vector art, poster, neon, cyan, magenta, oversaturated, stiff pose, blank face",
    "good": NEG + ", abstract background, blue waves, ocean, standing in water, flat colors, vector art, poster, neon, cyan, magenta, oversaturated, stiff pose, blank face",
    "true": NEG + ", abstract background, indoors, standing on land, flat colors, vector art, poster, neon, cyan, magenta, oversaturated, stiff pose, blank face",
}

POSES = {
    "good": {
        "nose": (430, 250), "neck": (430, 312),
        "rsh": (395, 342), "lsh": (465, 342),
        "relb": (370, 450), "lelb": (490, 440),
        "rwri": (445, 382), "lwri": (480, 520),
        "rhip": (412, 480), "lhip": (448, 480),
        "rkne": (407, 600), "lkne": (453, 600),
        "rank": (402, 702), "lank": (458, 702),
        "reye": (420, 244), "leye": (441, 244),
        "rear": (409, 256), "lear": (452, 256),
    },
    "bad": {
        "nose": (480, 320), "neck": (480, 380),
        "rsh": (445, 410), "lsh": (515, 410),
        "relb": (400, 520), "lelb": (560, 520),
        "rwri": (350, 680), "lwri": (610, 680),
        "rhip": (463, 540), "lhip": (497, 540),
        "rkne": (400, 700), "lkne": (560, 700),
        "rank": (490, 700), "lank": (650, 700),
        "reye": (470, 314), "leye": (490, 314),
        "rear": (459, 326), "lear": (501, 326),
    },
    "true": {
        "nose": (560, 250), "neck": (560, 312),
        "rsh": (520, 342), "lsh": (600, 342),
        "relb": (480, 360), "lelb": (640, 360),
        "rwri": (440, 380), "lwri": (720, 380),
        "rhip": (538, 480), "lhip": (582, 480),
        "rkne": (533, 600), "lkne": (587, 600),
        "rank": (528, 702), "lank": (592, 702),
        "reye": (550, 244), "leye": (571, 244),
        "rear": (539, 256), "lear": (582, 256),
    },
}

PROMPTS = {
    "good": (
        "masterpiece, best quality, very aesthetic, cinematic medium shot from waist up, 1girl, solo, Kira, "
        "adult woman, tall, slender, mature face, very long light blue hair, blue eyes, pale blue layered dress with white apron, "
        "standing in a small Japanese market street, facing viewer, one hand on her chest, gentle smile, "
        "warm sunrise, wooden shops, cloth awnings, barrels, warm lanterns, soft painterly, textured brushstrokes, "
        "character integrated into the scene, complete story illustration, cast shadow, detailed background"
    ),
    "bad": (
        "masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
        "adult woman, tall, slender, mature face, very long light blue hair, blue eyes, pale blue torn dress, barefoot, sitting on the burnt ground with knees drawn up, "
        "arms wrapped around her knees, head bowed, face visible, empty expression, ashes, charred wooden houses, "
        "grey smoke, embers, cold dawn, muted earthy colors, (soft painterly:1.2), (textured brushstrokes:1.2), "
        "(detailed background:1.2), tragic, detailed ruins, cinematic key visual, three-quarter view"
    ),
    "true": (
        "masterpiece, best quality, very aesthetic, cinematic medium shot from waist up, 1girl, solo, Kira, "
        "adult woman, tall, slender, mature face, very long light blue hair, blue eyes, pale blue layered dress with white apron, "
        "standing ankle-deep in calm sea, facing viewer, arms slightly open, tears, relieved smile, sunrise, "
        "pink and gold sky, cherry blossom petals on water, distant island silhouette, soft painterly, textured brushstrokes, "
        "character integrated into the scene, complete story illustration, water reflection, detailed background"
    ),
}


def draw_pose(points):
    img = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(img)
    # neck, shoulders, elbows, wrists
    limbs = [
        ("neck", "rsh", (255, 80, 80)), ("neck", "lsh", (80, 200, 80)),
        ("rsh", "relb", (255, 80, 80)), ("relb", "rwri", (255, 80, 80)),
        ("lsh", "lelb", (80, 200, 80)), ("lelb", "lwri", (80, 200, 80)),
        ("neck", "rhip", (240, 210, 60)), ("neck", "lhip", (240, 210, 60)),
        ("rhip", "rkne", (80, 140, 255)), ("rkne", "rank", (80, 140, 255)),
        ("lhip", "lkne", (160, 80, 255)), ("lkne", "lank", (160, 80, 255)),
        ("nose", "neck", (240, 240, 240)),
        ("reye", "nose", (240, 240, 240)), ("leye", "nose", (240, 240, 240)),
    ]
    for a, b, col in limbs:
        d.line([points[a], points[b]], fill=col, width=13, joint="curve")
    for name, p in points.items():
        col = (255, 255, 255) if name in ("nose", "neck") else (255, 220, 80)
        r = 9
        d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=col)
    # head contour hint
    d.ellipse([points["nose"][0] - 34, points["nose"][1] - 42,
               points["nose"][0] + 34, points["nose"][1] + 46], outline=(240, 240, 240), width=3)
    return img


def make_face_ref():
    src = Image.open(ROOT / "Assets" / "Resources" / "Ending" / "reversal_face.png").convert("RGB")
    w, h = src.size
    # tight head crop; removes the chin/hand and most of the portrait composition
    crop = src.crop((int(w * 0.10), 0, int(w * 0.90), int(h * 0.62)))
    crop = crop.resize((512, 512), Image.LANCZOS)
    crop.save(OUT / "kira_face_ref.png")
    return crop


def upload(img: Image.Image, name: str):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    files = {"image": (name, buf, "image/png")}
    r = requests.post(API + "/upload/image", files=files, data={"overwrite": "true", "type": "input"}, timeout=60)
    r.raise_for_status()
    return r.json()


def workflow(pos_name: str, face_name: str, prompt: str, negative: str, seed: int, weight: float, cn_strength: float):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r20end_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": face_name}},
        "9": {"class_type": "LoadImage", "inputs": {"image": pos_name}},
        "10": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": negative, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 30, "cfg": 7.0, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 1.0, "model": ["39", 0], "positive": ["35", 0], "negative": ["35", 1],
            "latent_image": ["13", 0]}},
        "13": {"class_type": "EmptyLatentImage", "inputs": {"width": W, "height": H, "batch_size": 1}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "33": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CN}},
        "34": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["33", 0], "type": "openpose"}},
        "35": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["10", 0], "negative": ["11", 0], "control_net": ["34", 0], "image": ["9", 0],
            "strength": cn_strength, "start_percent": 0.0, "end_percent": 1.0, "vae": ["20", 0]}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": weight, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.60, "embeds_scaling": "V only"}},
    }


def run(name: str, kind: str, seed: int, weight: float, face_name: str):
    wf = workflow("r20pose_" + kind + ".png", face_name, PROMPTS[kind], NEGS[kind], seed, weight,
                  0.0)
    pid = post("/prompt", {"prompt": wf, "client_id": str(uuid.uuid4())})["prompt_id"]
    print("queued", name, pid, flush=True)
    deadline = time.time() + 900
    while time.time() < deadline:
        hist = get("/history/" + pid)
        if pid in hist:
            break
        time.sleep(3)
    else:
        print("timeout", name, flush=True)
        return
    entry = get("/history/" + pid)[pid]
    imgs = entry.get("outputs", {}).get("7", {}).get("images", [])
    if not imgs:
        print("no output", name, entry.get("status"), flush=True)
        return
    img = imgs[0]
    url = f"{API}/view?filename={img['filename']}&subfolder={img.get('subfolder','')}&type={img.get('type','output')}"
    raw = urllib.request.urlopen(url).read()
    dest = OUT / (name + ".png")
    dest.write_bytes(raw)
    print("saved", dest, flush=True)


def post(path, obj):
    req = urllib.request.Request(API + path, data=json.dumps(obj).encode(),
                                 headers={"Content-Type": "application/json"})
    return json.load(urllib.request.urlopen(req))


def get(path):
    return json.load(urllib.request.urlopen(API + path))


def main(only=None):
    OUT.mkdir(parents=True, exist_ok=True)
    for kind, pts in POSES.items():
        draw_pose(pts).save(OUT / f"r20pose_{kind}.png")
    face = make_face_ref()
    upload(face, "r20kira_face.png")
    for kind in POSES:
        upload(Image.open(OUT / f"r20pose_{kind}.png").convert("RGB"), f"r20pose_{kind}.png")
    jobs = []
    for kind in ("bad", "good", "true"):
        for i, seed in enumerate((8411, 8412, 8413)):
            jobs.append((f"ending_{kind}_v{i+1}", kind, seed, 0.48))
    if only:
        jobs = [j for j in jobs if only in j[0]]
    for name, kind, seed, weight in jobs:
        run(name, kind, seed, weight, "r20kira_face.png")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
