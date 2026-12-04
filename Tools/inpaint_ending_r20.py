"""Round 20: inpaint Kira into a full environment plate so character and scene share light."""
from __future__ import annotations

import io
import json
import sys
import time
import urllib.request
import uuid
from pathlib import Path

import requests
from PIL import Image, ImageDraw, ImageFilter

API = "http://127.0.0.1:8188"
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "ArtSource" / "Props" / "gen_r20" / "endings"
ENV = ROOT / "ArtSource" / "Props" / "gen_r19" / "cg"
W, H = 1344, 768
CKPT = "animagine-xl-3.1.safetensors"
CN = "controlnet-union-sdxl-1.0.safetensors"
NEG = ("portrait, close-up, upper body, bust, plain background, studio, multiple girls, crowd, "
       "extra people, text, watermark, signature, frame, border, ui, lowres, blurry, bad anatomy, "
       "deformed hands, extra limbs, cropped feet, floating, cutout, pasted, hard edge, photo, 3d render")

BASE_POSE = {
    "good": {
        "nose": (430, 250), "neck": (430, 312), "rsh": (395, 342), "lsh": (465, 342),
        "relb": (370, 450), "lelb": (490, 440), "rwri": (445, 382), "lwri": (480, 520),
        "rhip": (412, 480), "lhip": (448, 480), "rkne": (407, 600), "lkne": (453, 600),
        "rank": (402, 702), "lank": (458, 702),
        "reye": (420, 244), "leye": (441, 244), "rear": (409, 256), "lear": (452, 256),
    },
    "bad": {
        "nose": (480, 320), "neck": (480, 380), "rsh": (445, 410), "lsh": (515, 410),
        "relb": (400, 520), "lelb": (560, 520), "rwri": (350, 680), "lwri": (610, 680),
        "rhip": (463, 540), "lhip": (497, 540), "rkne": (400, 700), "lkne": (560, 700),
        "rank": (490, 700), "lank": (650, 700),
        "reye": (470, 314), "leye": (490, 314), "rear": (459, 326), "lear": (501, 326),
    },
    "true": {
        "nose": (560, 250), "neck": (560, 312), "rsh": (520, 342), "lsh": (600, 342),
        "relb": (480, 360), "lelb": (640, 360), "rwri": (440, 380), "lwri": (720, 380),
        "rhip": (538, 480), "lhip": (582, 480), "rkne": (533, 600), "lkne": (587, 600),
        "rank": (528, 702), "lank": (592, 702),
        "reye": (550, 244), "leye": (571, 244), "rear": (539, 256), "lear": (582, 256),
    },
}

JOBS = {
    "good": {
        "env": ENV / "env_good_r20.png",
        "offset": (0, 0),
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "very long light blue hair, blue eyes, pale blue layered dress, barefoot, standing in a grassy field, "
                   "one hand on her chest, gentle smile, looking toward a rebuilt seaside village, warm sunrise, "
                   "soft painterly, textured brushstrokes, cinematic lighting, matching environment, cast shadow, "
                   "detailed landscape, from side"),
    },
    "bad": {
        "env": ENV / "env_bad_r20.png",
        "offset": (-150, 0),
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "very long light blue hair, blue eyes, torn pale blue dress, barefoot, kneeling on the ash-covered ground, "
                   "both palms pressed to the ground, leaning forward, head bowed, empty expression, cold dawn, embers, "
                   "soft painterly, textured brushstrokes, cinematic lighting, matching ruins, cast shadow, detailed ruins"),
    },
    "true": {
        "env": ENV / "env_true_r20.png",
        "offset": (200, 0),
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "very long light blue hair, blue eyes, pale blue layered dress, barefoot, standing ankle-deep in calm sea, "
                   "arms slightly open, tears, relieved smile, sunrise, pink and gold sky, cherry blossom petals on water, "
                   "soft painterly, textured brushstrokes, cinematic lighting, matching water reflections, detailed water"),
    },
}


def shifted(points, offset):
    return {k: (v[0] + offset[0], v[1] + offset[1]) for k, v in points.items()}


def pose_image(points):
    img = Image.new("RGB", (W, H), (0, 0, 0))
    d = ImageDraw.Draw(img)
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
    d.ellipse([points["nose"][0] - 34, points["nose"][1] - 42,
               points["nose"][0] + 34, points["nose"][1] + 46], outline=(240, 240, 240), width=3)
    return img


def mask_image(points, kind):
    img = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(img)
    def L(a, b, w):
        d.line([points[a], points[b]], fill=255, width=w)
    # torso, head, hair, skirt, limbs: a generous silhouette for the model to paint
    head = points["nose"]
    d.ellipse([head[0] - 52, head[1] - 66, head[0] + 52, head[1] + 58], fill=255)
    d.line([points["neck"], points["rhip"]], fill=255, width=78)
    d.line([points["neck"], points["lhip"]], fill=255, width=78)
    d.line([points["neck"], points["rsh"]], fill=255, width=58)
    d.line([points["neck"], points["lsh"]], fill=255, width=58)
    for a, b in (("rsh", "relb"), ("relb", "rwri"), ("lsh", "lelb"), ("lelb", "lwri"),
                 ("rhip", "rkne"), ("rkne", "rank"), ("lhip", "lkne"), ("lkne", "lank")):
        L(a, b, 52)
    # skirt / dress body
    hip_l, hip_r = points["lhip"], points["rhip"]
    ankle_l, ankle_r = points["lank"], points["rank"]
    if kind == "bad":
        d.polygon([(hip_l[0] - 40, hip_l[1] - 20), (hip_r[0] + 40, hip_r[1] - 20),
                   (ankle_r[0] + 100, ankle_r[1] + 20), (ankle_l[0] - 100, ankle_l[1] + 20)], fill=255)
    else:
        d.polygon([(hip_l[0] - 40, hip_l[1]), (hip_r[0] + 40, hip_r[1]),
                   (ankle_r[0] + 52, ankle_r[1] + 12), (ankle_l[0] - 52, ankle_l[1] + 12)], fill=255)
    # long hair
    d.polygon([(head[0] - 56, head[1] - 20), (head[0] + 56, head[1] - 20),
               (head[0] + 92, head[1] + 210), (head[0] - 92, head[1] + 210)], fill=255)
    # hands / feet contact
    for p in (points["rwri"], points["lwri"], points["rank"], points["lank"]):
        d.ellipse([p[0] - 34, p[1] - 32, p[0] + 34, p[1] + 32], fill=255)
    img = img.filter(ImageFilter.GaussianBlur(3))
    return img


def make_face():
    src = Image.open(ROOT / "Assets" / "Resources" / "Ending" / "reversal_face.png").convert("RGB")
    w, h = src.size
    crop = src.crop((int(w * 0.10), 0, int(w * 0.90), int(h * 0.62))).resize((512, 512), Image.LANCZOS)
    crop.save(OUT / "kira_face_ref.png")
    return crop


def upload(img: Image.Image, name: str):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    r = requests.post(API + "/upload/image", files={"image": (name, buf, "image/png")},
                      data={"overwrite": "true", "type": "input"}, timeout=60)
    r.raise_for_status()
    return r.json()


def workflow(face, env_img, mask_img, pose_img, prompt, seed):
    wf = {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r20inp_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": face}},
        "9": {"class_type": "LoadImage", "inputs": {"image": env_img}},
        "10": {"class_type": "LoadImage", "inputs": {"image": mask_img}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "16": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 30, "cfg": 6.8, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 0.94, "model": ["39", 0], "positive": ["35", 0], "negative": ["35", 1],
            "latent_image": ["41", 0]}},
        "13": {"class_type": "ImageToMask", "inputs": {"image": ["10", 0], "channel": "red"}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": pose_img}},
        "33": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CN}},
        "34": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["33", 0], "type": "openpose"}},
        "35": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["11", 0], "negative": ["16", 0], "control_net": ["34", 0], "image": ["22", 0],
            "strength": 0.78, "start_percent": 0.0, "end_percent": 0.9, "vae": ["20", 0]}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": 0.55, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.80, "embeds_scaling": "V only"}},
        "41": {"class_type": "VAEEncodeForInpaint", "inputs": {
            "pixels": ["9", 0], "vae": ["20", 0], "mask": ["13", 0], "grow_mask_by": 12}},
    }
    return wf


def run(name, kind, seed):
    job = JOBS[kind]
    pts = shifted(BASE_POSE[kind], job["offset"])
    pose = pose_image(pts)
    mask = mask_image(pts, kind)
    pose.save(OUT / f"inp_pose_{kind}.png")
    mask.save(OUT / f"inp_mask_{kind}.png")
    face = make_face()
    upload(face, "r20inp_face.png")
    upload(Image.open(job["env"]).convert("RGB"), f"r20inp_env_{kind}.png")
    upload(pose, f"r20inp_pose_{kind}.png")
    upload(mask.convert("RGB"), f"r20inp_mask_{kind}.png")
    wf = workflow("r20inp_face.png", f"r20inp_env_{kind}.png", f"r20inp_mask_{kind}.png",
                  f"r20inp_pose_{kind}.png", job["prompt"], seed)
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


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    only = sys.argv[1] if len(sys.argv) > 1 else None
    jobs = [("inp_bad_v1", "bad", 8601), ("inp_bad_v2", "bad", 8602),
            ("inp_good_v1", "good", 8611), ("inp_good_v2", "good", 8612),
            ("inp_true_v1", "true", 8621), ("inp_true_v2", "true", 8622)]
    if only:
        jobs = [j for j in jobs if only in j[0]]
    for name, kind, seed in jobs:
        run(name, kind, seed)
