# -*- coding: utf-8 -*-
"""Whole-building FLUX.2 Klein paint of a Blender guide render (C route input)."""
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

WF = os.path.join(ROOT, "ArtSource", "R38Blender", "flux2_multiref_api.json")
OUT = os.path.join(ROOT, "ArtSource", "R40Blender", "paint")

DEFAULT_PROMPT = (
    "First image is the exact geometry target. Second image is a style reference only. "
    "Paint the first 3D rendering as a beautiful hand-painted watercolor building sprite for a cozy "
    "fantasy coastal town game. Retain the exact orthographic camera, silhouette, every visible "
    "occlusion, architectural proportions and object counts. Do not move, crop or scale the building; "
    "do not add or remove objects. Rich watercolor layering, uneven dry-brush wood grain, delicate "
    "linework, subtle paper granulation, warm light, cool shaded planes, readable at game scale. "
    "Plain flat paper background outside the building, no ground shadow, no scene, no border, no text."
)


def run(guide_path, style_path, tag, prompt, seed=4001, mp=0.5):
    os.makedirs(OUT, exist_ok=True)
    guide = Image.open(guide_path).convert("RGBA")
    style_rgba = Image.open(style_path).convert("RGBA")
    style = Image.new("RGB", style_rgba.size, (245, 238, 225))
    style.paste(style_rgba.convert("RGB"), (0, 0), style_rgba.getchannel("A"))
    gname = R.upload(guide_path, tag + "_guide.png")
    style_upload = os.path.join(OUT, tag + "_style.png")
    style.save(style_upload)
    sname = R.upload(style_upload, tag + "_style.png")
    wf = json.load(open(WF, encoding="utf-8"))
    wf["a"]["inputs"]["image"] = gname
    wf["b"]["inputs"]["image"] = sname
    wf["109"]["inputs"]["text"] = prompt
    wf["106"]["inputs"]["noise_seed"] = seed
    wf["111"]["inputs"]["megapixels"] = mp
    wf["85"]["inputs"]["megapixels"] = mp
    wf["9"]["inputs"]["filename_prefix"] = tag
    t0 = time.time()
    pid = R.post("/prompt", {"prompt": wf})["prompt_id"]
    dst = os.path.join(OUT, tag + "_raw.png")
    while True:
        entry = R.get("/history/" + pid).get(pid)
        if entry and entry.get("outputs"):
            imgs = entry["outputs"].get("9", {}).get("images", [])
            if imgs:
                url = R.COMFY + "/view?filename=" + urllib.parse.quote(imgs[0]["filename"]) + "&type=output"
                with urllib.request.urlopen(url, timeout=120) as r, open(dst, "wb") as f:
                    f.write(r.read())
                break
        time.sleep(2)
    dt = time.time() - t0
    raw = Image.open(dst).convert("RGB").resize(guide.size, Image.LANCZOS)
    alpha = guide.getchannel("A").filter(ImageFilter.MaxFilter(5))
    out = raw.convert("RGBA")
    out.putalpha(alpha)
    out.save(os.path.join(OUT, tag + ".png"))
    log = {"tag": tag, "guide": os.path.relpath(guide_path, ROOT), "style": os.path.relpath(style_path, ROOT),
           "seed": seed, "mp": mp, "seconds": round(dt, 1), "size": guide.size}
    with open(os.path.join(OUT, "runs.jsonl"), "a", encoding="utf-8") as f:
        f.write(json.dumps(log, ensure_ascii=False) + "\n")
    print(json.dumps(log, ensure_ascii=False))
    return os.path.join(OUT, tag + ".png")


if __name__ == "__main__":
    guide, style, tag = sys.argv[1], sys.argv[2], sys.argv[3]
    seed = int(sys.argv[4]) if len(sys.argv) > 4 else 4001
    prompt = sys.argv[5] if len(sys.argv) > 5 else DEFAULT_PROMPT
    run(guide, style, tag, prompt, seed)
