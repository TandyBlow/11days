# -*- coding: utf-8 -*-
"""Workflow D: FLUX.2 Klein 4B two-reference local edit, then mask composite into the sprite."""
from __future__ import annotations

import json
import os
import sys
import time
import urllib.parse
import urllib.request

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import r39_inpaint as R  # noqa: E402

OUT = os.path.join(ROOT, "ArtSource", "R39Inpaint")
BASE_WF = os.path.join(ROOT, "ArtSource", "R38Blender", "flux2_multiref_api.json")


def run(name, mask_name, seed, prompt, context=1.7, mp=0.35, feather=6, tag=None):
    tag = tag or ("r39_%s_%s_D_s%d" % (name, mask_name, seed))
    base = Image.open(os.path.join(ROOT, "ArtSource", "R39Out", name + ".png")).convert("RGBA")
    alpha = base.getchannel("A")
    flat = Image.new("RGB", base.size, R.PAPER)
    flat.paste(base.convert("RGB"), (0, 0), alpha)
    mask = np.array(Image.open(os.path.join(ROOT, "ArtSource", "R39Masks", "%s__%s.png" % (name, mask_name))).convert("L"))
    ys, xs = np.nonzero(mask > 0)
    x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, h = (x1 - x0) * context, (y1 - y0) * context
    x0 = max(0, int(cx - w / 2)); y0 = max(0, int(cy - h / 2))
    x1 = min(flat.width, int(cx + w / 2)); y1 = min(flat.height, int(cy + h / 2))
    crop = flat.crop((x0, y0, x1, y1))
    # match the reference crop aspect to the base crop
    ref = Image.open(os.path.join(ROOT, "Assets", "Sprites", name + ".png")).convert("RGBA")
    refbg = Image.new("RGB", ref.size, R.PAPER)
    refbg.paste(ref.convert("RGB"), (0, 0), ref.getchannel("A"))
    target_px = int((crop.width * crop.height) ** 0.5)
    crop_s = crop.resize((target_px, target_px), Image.LANCZOS)
    ref_s = refbg.resize((target_px, target_px), Image.LANCZOS)
    tmp = os.path.join(OUT, "_stage_" + tag)
    os.makedirs(tmp, exist_ok=True)
    crop_s.save(os.path.join(tmp, "crop.png"))
    ref_s.save(os.path.join(tmp, "ref.png"))
    base_name = R.upload(os.path.join(tmp, "crop.png"), tag + "_crop.png")
    ref_name = R.upload(os.path.join(tmp, "ref.png"), tag + "_ref.png")

    wf = json.load(open(BASE_WF, encoding="utf-8"))
    wf["a"]["inputs"]["image"] = base_name
    wf["b"]["inputs"]["image"] = ref_name
    wf["109"]["inputs"]["text"] = prompt
    wf["106"]["inputs"]["noise_seed"] = seed
    wf["111"]["inputs"]["megapixels"] = mp
    wf["85"]["inputs"]["megapixels"] = mp
    wf["9"]["inputs"]["filename_prefix"] = tag
    os.makedirs(os.path.join(ROOT, "ArtSource", "R39Workflows"), exist_ok=True)
    json.dump(wf, open(os.path.join(ROOT, "ArtSource", "R39Workflows", tag + ".json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    t0 = time.time()
    pid = R.post("/prompt", {"prompt": wf})["prompt_id"]
    while True:
        entry = R.get("/history/" + pid).get(pid)
        if entry and entry.get("outputs"):
            imgs = entry["outputs"].get("9", {}).get("images", [])
            if imgs:
                url = R.COMFY + "/view?filename=" + urllib.parse.quote(imgs[0]["filename"]) + "&type=output"
                dst = os.path.join(OUT, tag + ".png")
                with urllib.request.urlopen(url, timeout=120) as r, open(dst, "wb") as f:
                    f.write(r.read())
                break
        time.sleep(2)
    dt = time.time() - t0
    gen = Image.open(dst).convert("RGB").resize(crop.size, Image.LANCZOS)
    m = Image.fromarray(mask).filter(ImageFilter.GaussianBlur(feather))
    out_flat = flat.copy()
    out_flat.paste(gen, (x0, y0), m.crop((x0, y0, x1, y1)))
    rgba = out_flat.convert("RGBA")
    rgba.putalpha(alpha)
    rgba.save(dst)
    log = {"tag": tag, "name": name, "mask": mask_name, "variant": "D", "seed": seed,
           "prompt": prompt, "seconds": round(dt, 1), "crop": [x0, y0, x1, y1], "feather": feather, "mp": mp}
    with open(os.path.join(OUT, "runs.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(log, ensure_ascii=False) + "\n")
    print(json.dumps(log, ensure_ascii=False))
    return dst, log


if __name__ == "__main__":
    name, mask_name = sys.argv[1], sys.argv[2]
    seed = int(sys.argv[3])
    prompt = sys.argv[4] if len(sys.argv) > 4 else (
        "Repaint only the damaged part of image1 with the hand-painted watercolour material of image2. "
        "Keep image1 geometry, silhouette, camera and every structural line unchanged. Restore natural material "
        "edges and brushwork, soft paper grain, muted earthy palette.")
    run(name, mask_name, seed, prompt)
