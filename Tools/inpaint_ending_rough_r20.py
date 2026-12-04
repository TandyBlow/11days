"""Round 20: rough Kira block-in + inpaint, preserving a painted environment plate."""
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
       "deformed hands, extra limbs, cropped feet, floating, cutout, pasted, hard edge, photo, 3d render, "
       "chibi, child, kid, loli, toddler, short legs, oversized head, big head, "
       "cloak, poncho, long sleeves, covered arms, hair over face, face covered")

POSES = {
    "good": {
        "nose": (430, 250), "neck": (430, 312), "rsh": (395, 342), "lsh": (465, 342),
        "relb": (370, 450), "lelb": (490, 440), "rwri": (445, 382), "lwri": (480, 520),
        "rhip": (412, 480), "lhip": (448, 480), "rkne": (407, 600), "lkne": (453, 600),
        "rank": (402, 702), "lank": (458, 702),
    },
    "bad": {
        "nose": (330, 320), "neck": (330, 380), "rsh": (295, 410), "lsh": (365, 410),
        "relb": (250, 520), "lelb": (410, 520), "rwri": (200, 680), "lwri": (460, 680),
        "rhip": (313, 540), "lhip": (347, 540), "rkne": (250, 700), "lkne": (410, 700),
        "rank": (340, 700), "lank": (500, 700),
    },
    "true": {
        "nose": (760, 250), "neck": (760, 312), "rsh": (720, 342), "lsh": (800, 342),
        "relb": (680, 360), "lelb": (840, 360), "rwri": (640, 380), "lwri": (920, 380),
        "rhip": (738, 480), "lhip": (782, 480), "rkne": (733, 600), "lkne": (787, 600),
        "rank": (728, 702), "lank": (792, 702),
    },
}

JOBS = {
    "good": {
        "env": ENV / "env_good2_r20.png",
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "adult woman, tall, slender, mature face, long legs, "
                   "very long light blue hair, blue eyes, pale blue layered dress, barefoot, standing in a grassy field, "
                   "one hand on her chest, gentle smile, looking toward the sunrise, small coastal market street, "
                   "wooden shops, awnings, crates, warm lanterns, bare arms, short sleeves, white apron, hands visible, "
                   "face visible, soft painterly, textured brushstrokes, cinematic lighting, matching environment, "
                   "cast shadow, from side"),
    },
    "bad": {
        "env": OUT / "env_bad_color2_r20.png",
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "adult woman, tall, slender, mature face, long legs, "
                   "very long light blue hair, blue eyes, torn pale blue dress, barefoot, kneeling on the ash-covered ground, "
                   "both palms pressed to the ground, leaning forward, head bowed, empty expression, cold dawn, embers, "
                   "bare arms, torn short sleeves, face visible, soft painterly, textured brushstrokes, cinematic lighting, "
                   "matching ruins, cast shadow"),
    },
    "true": {
        "env": ENV / "env_true_r20.png",
        "prompt": ("masterpiece, best quality, very aesthetic, cinematic wide shot, full body, 1girl, solo, Kira, "
                   "adult woman, tall, slender, mature face, long legs, "
                   "very long light blue hair, blue eyes, pale blue layered dress, barefoot, standing ankle-deep in calm sea, "
                   "arms slightly open, tears, relieved smile, sunrise, pink and gold sky, cherry petals on water, "
                   "bare arms, short sleeves, white apron, hands visible, face visible, soft painterly, textured brushstrokes, "
                   "cinematic lighting, matching water reflections"),
    },
}


def draw_rough(points, kind):
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    if kind == "bad":
        hair, hair2 = (170, 205, 228, 255), (118, 158, 190, 255)
        skin = (225, 190, 180, 255)
        dress, dress2 = (125, 155, 180, 255), (92, 120, 148, 255)
    else:
        hair, hair2 = (176, 224, 248, 255), (132, 196, 232, 255)
        skin = (250, 214, 196, 255)
        dress, dress2 = (190, 226, 246, 255), (150, 197, 231, 255)
    head = points["nose"]

    # hair mass behind body
    d.polygon([(head[0] - 62, head[1] - 22), (head[0] + 62, head[1] - 22),
               (head[0] + 92, head[1] + 205), (head[0] - 92, head[1] + 205)], fill=hair2)
    # torso + skirt
    sh_l, sh_r = points["lsh"], points["rsh"]
    hip_l, hip_r = points["lhip"], points["rhip"]
    ank_l, ank_r = points["lank"], points["rank"]
    if kind == "bad":
        d.polygon([(sh_l[0] - 4, sh_l[1]), (sh_r[0] + 4, sh_r[1]),
                   (hip_r[0] + 28, hip_r[1] + 10), (ank_r[0] + 88, ank_r[1] + 16),
                   (ank_l[0] - 88, ank_l[1] + 16), (hip_l[0] - 28, hip_l[1] + 10)], fill=dress)
    else:
        d.polygon([(sh_l[0], sh_l[1]), (sh_r[0], sh_r[1]), (hip_r[0] + 20, hip_r[1]),
                   (ank_r[0] + 44, ank_r[1] + 8), (ank_l[0] - 44, ank_l[1] + 8), (hip_l[0] - 20, hip_l[1])], fill=dress)
    d.line([points["neck"], points["rhip"]], fill=dress2, width=54)
    d.line([points["neck"], points["lhip"]], fill=dress2, width=54)
    if kind != "bad":
        # white apron panel, a key part of Kira's outfit
        d.polygon([(head[0] - 30, points["neck"][1] + 24), (head[0] + 30, points["neck"][1] + 24),
                   (head[0] + 44, ank_l[1] - 6), (head[0] - 44, ank_l[1] - 6)], fill=(246, 239, 222, 255))
    for a, b in (("rsh", "relb"), ("relb", "rwri"), ("lsh", "lelb"), ("lelb", "lwri")):
        d.line([points[a], points[b]], fill=skin, width=25)
    for a, b in (("rhip", "rkne"), ("rkne", "rank"), ("lhip", "lkne"), ("lkne", "lank")):
        d.line([points[a], points[b]], fill=skin, width=25)
    # head and hairline; keep the face clear
    d.ellipse([head[0] - 32, head[1] - 38, head[0] + 32, head[1] + 38], fill=skin)
    d.polygon([(head[0] - 38, head[1] - 22), (head[0] - 14, head[1] - 44),
               (head[0] + 14, head[1] - 44), (head[0] + 38, head[1] - 22),
               (head[0] + 34, head[1] - 12), (head[0] - 34, head[1] - 12)], fill=hair)
    d.ellipse([head[0] - 21, head[1] - 8, head[0] - 6, head[1] + 5], fill=(49, 104, 160, 255))
    d.ellipse([head[0] + 6, head[1] - 8, head[0] + 21, head[1] + 5], fill=(49, 104, 160, 255))
    d.arc([head[0] - 9, head[1] + 11, head[0] + 9, head[1] + 24], 20, 160, fill=(150, 80, 80, 255), width=2)
    for p in (points["rwri"], points["lwri"], points["rank"], points["lank"]):
        d.ellipse([p[0] - 18, p[1] - 12, p[0] + 18, p[1] + 12], fill=skin)
    d.line([points["neck"], points["rsh"]], fill=skin, width=26)
    d.line([points["neck"], points["lsh"]], fill=skin, width=26)
    return layer


def make_mask(layer):
    a = layer.getchannel("A").filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.GaussianBlur(2))
    return a


def make_face():
    src = Image.open(ROOT / "Assets" / "Resources" / "Ending" / "reversal_face.png").convert("RGB")
    w, h = src.size
    crop = src.crop((int(w * 0.10), 0, int(w * 0.90), int(h * 0.62))).resize((512, 512), Image.LANCZOS)
    crop.save(OUT / "kira_face_ref.png")
    return crop


def upload(img, name):
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    buf.seek(0)
    r = requests.post(API + "/upload/image", files={"image": (name, buf, "image/png")},
                      data={"overwrite": "true", "type": "input"}, timeout=60)
    r.raise_for_status()
    return r.json()


def workflow(face, init, mask, pose, prompt, seed):
    return {
        "7": {"class_type": "SaveImage", "inputs": {"filename_prefix": "r20rough_", "images": ["14", 0]}},
        "8": {"class_type": "LoadImage", "inputs": {"image": face}},
        "9": {"class_type": "LoadImage", "inputs": {"image": init}},
        "10": {"class_type": "LoadImage", "inputs": {"image": mask}},
        "11": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["15", 1]}},
        "16": {"class_type": "CLIPTextEncode", "inputs": {"text": NEG, "clip": ["15", 1]}},
        "12": {"class_type": "KSampler", "inputs": {
            "seed": seed, "steps": 30, "cfg": 6.8, "sampler_name": "dpmpp_2m", "scheduler": "karras",
            "denoise": 0.80, "model": ["39", 0], "positive": ["35", 0], "negative": ["35", 1],
            "latent_image": ["41", 0]}},
        "13": {"class_type": "ImageToMask", "inputs": {"image": ["10", 0], "channel": "red"}},
        "14": {"class_type": "VAEDecode", "inputs": {"samples": ["12", 0], "vae": ["20", 0]}},
        "15": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": CKPT}},
        "20": {"class_type": "VAELoader", "inputs": {"vae_name": "sdxl_vae.safetensors"}},
        "22": {"class_type": "LoadImage", "inputs": {"image": pose}},
        "33": {"class_type": "ControlNetLoader", "inputs": {"control_net_name": CN}},
        "34": {"class_type": "SetUnionControlNetType", "inputs": {"control_net": ["33", 0], "type": "openpose"}},
        "35": {"class_type": "ControlNetApplyAdvanced", "inputs": {
            "positive": ["11", 0], "negative": ["16", 0], "control_net": ["34", 0], "image": ["22", 0],
            "strength": 0.75, "start_percent": 0.0, "end_percent": 0.9, "vae": ["20", 0]}},
        "38": {"class_type": "IPAdapterUnifiedLoader", "inputs": {"model": ["15", 0], "preset": "PLUS (high strength)"}},
        "39": {"class_type": "IPAdapterAdvanced", "inputs": {
            "model": ["38", 0], "ipadapter": ["38", 1], "image": ["8", 0],
            "weight": 0.62, "weight_type": "linear", "combine_embeds": "concat",
            "start_at": 0.0, "end_at": 0.80, "embeds_scaling": "V only"}},
        "41": {"class_type": "VAEEncodeForInpaint", "inputs": {
            "pixels": ["9", 0], "vae": ["20", 0], "mask": ["13", 0], "grow_mask_by": 10}},
    }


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
    ]
    for a, b, col in limbs:
        d.line([points[a], points[b]], fill=col, width=13, joint="curve")
    for p in points.values():
        r = 8
        d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=(255, 240, 180))
    return img


def run(name, kind, seed):
    job = JOBS[kind]
    off = (220, 0) if kind == "good" else (0, 0)
    pts = {k: (v[0] + off[0], v[1] + off[1]) for k, v in POSES[kind].items()}
    env = Image.open(job["env"]).convert("RGBA")
    layer = draw_rough(pts, kind)
    composite = Image.alpha_composite(env, layer)
    mask = make_mask(layer)
    pose = pose_image(pts)
    composite.convert("RGB").save(OUT / f"rough_{kind}.png")
    mask.convert("RGB").save(OUT / f"roughmask_{kind}.png")
    pose.save(OUT / f"roughpose_{kind}.png")
    face = make_face()
    upload(face, "r20rough_face.png")
    upload(composite.convert("RGB"), f"r20rough_init_{kind}.png")
    upload(mask.convert("RGB"), f"r20rough_mask_{kind}.png")
    upload(pose, f"r20rough_pose_{kind}.png")
    wf = workflow("r20rough_face.png", f"r20rough_init_{kind}.png", f"r20rough_mask_{kind}.png",
                  f"r20rough_pose_{kind}.png", job["prompt"], seed)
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
    jobs = [("rough_bad_v1", "bad", 8701), ("rough_bad_v2", "bad", 8702),
            ("rough_good_v1", "good", 8711), ("rough_good_v2", "good", 8712),
            ("rough_true_v1", "true", 8721), ("rough_true_v2", "true", 8722)]
    if only:
        jobs = [j for j in jobs if only in j[0]]
    for name, kind, seed in jobs:
        run(name, kind, seed)
