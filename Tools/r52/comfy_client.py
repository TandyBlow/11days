# -*- coding: utf-8 -*-
"""Minimal local ComfyUI HTTP client for R52 experiments."""
import io
import json
import time
import urllib.parse
import urllib.request
from pathlib import Path

API = "http://127.0.0.1:8188"
INP = Path("C:/ComfyUI/input")
OUTP = Path("C:/ComfyUI/output")


def get_json(path, timeout=30):
    with urllib.request.urlopen(API + path, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8"))


def post_json(path, payload, timeout=60):
    req = urllib.request.Request(API + path, json.dumps(payload).encode("utf-8"),
                                 {"Content-Type": "application/json"})
    with urllib.request.urlopen(req, timeout=timeout) as r:
        return json.loads(r.read().decode("utf-8"))


def upload(image_path, name=None):
    """Upload a local image to ComfyUI/input and return the stored filename."""
    src = Path(image_path)
    name = name or src.name
    boundary = "----r52boundary"
    data = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"image\"; filename=\"{name}\"\r\n"
            f"Content-Type: image/png\r\n\r\n").encode("utf-8") + src.read_bytes() + \
           (f"\r\n--{boundary}\r\nContent-Disposition: form-data; name=\"overwrite\"\r\n\r\ntrue\r\n"
            f"--{boundary}--\r\n").encode("utf-8")
    req = urllib.request.Request(API + "/upload/image", data=data,
                                 headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.loads(r.read().decode("utf-8"))["name"]


def run_workflow(wf, timeout=600, poll=2.0):
    """Queue an API-format workflow and return list of output image paths (local ComfyUI/output)."""
    pid = post_json("/prompt", {"prompt": wf})["prompt_id"]
    deadline = time.time() + timeout
    while time.time() < deadline:
        entry = get_json("/history/" + pid).get(pid)
        if entry:
            if entry.get("status", {}).get("status_str") == "error":
                raise RuntimeError("ComfyUI error: " + json.dumps(entry.get("status"))[:2000])
            outs = []
            for node_id, node_out in (entry.get("outputs") or {}).items():
                for im in node_out.get("images", []):
                    outs.append(OUTP / im.get("subfolder", "") / im["filename"])
            if outs:
                return outs
        time.sleep(poll)
    raise TimeoutError("ComfyUI job timeout " + pid)


def fetch_image(filename, subfolder="", folder_type="output"):
    q = urllib.parse.urlencode({"filename": filename, "subfolder": subfolder, "type": folder_type})
    raw = urllib.request.urlopen(f"{API}/view?{q}", timeout=60).read()
    from PIL import Image
    return Image.open(io.BytesIO(raw))
