# -*- coding: utf-8 -*-
"""Fetch Qwen 2509 files over direct WLAN using parallel range requests."""
import hashlib
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
DEST = Path(r"D:/ai-models/qwen2509/split_files")
LOG = ROOT / "ArtSource/R49C/alt/qwen_fetch.log"
CURL = r"C:\Windows\System32\curl.exe"
IFACE = "172.16.36.16"
RESOLVES = [
    "hf-mirror.com:443:104.250.143.22",
    "cas-bridge.xethub.hf.co:443:13.33.183.46",
]
BASE = "https://hf-mirror.com"
CHUNK = 16 * 1024 * 1024
MAX_WORKERS = 8

SPECS = [
    {
        "name": "diffusion",
        "url": BASE + "/Comfy-Org/Qwen-Image-Edit_ComfyUI/resolve/main/split_files/diffusion_models/qwen_image_edit_2509_fp8_e4m3fn.safetensors",
        "dest": DEST / "diffusion_models/qwen_image_edit_2509_fp8_e4m3fn.safetensors",
        "total": 20430698424,
        "sha": "318568f61951ab9da21100c7b896e3c1da67f0d2efad6421545e022cfaa2b2b4",
    },
    {
        "name": "text_encoder",
        "url": BASE + "/Comfy-Org/Qwen-Image_ComfyUI/resolve/main/split_files/text_encoders/qwen_2.5_vl_7b_fp8_scaled.safetensors",
        "dest": DEST / "text_encoders/qwen_2.5_vl_7b_fp8_scaled.safetensors",
        "total": 9384670680,
        "sha": "cb5636d852a0ea6a9075ab1bef496c0db7aef13c02350571e388aea959c5c0b4",
    },
    {
        "name": "lora",
        "url": BASE + "/lightx2v/Qwen-Image-Lightning/resolve/main/Qwen-Image-Edit-2509/Qwen-Image-Edit-2509-Lightning-4steps-V1.0-bf16.safetensors",
        "dest": DEST / "loras/Qwen-Image-Edit-2509-Lightning-4steps-V1.0-bf16.safetensors",
        "total": 849608296,
        "sha": "2a32ce938ec71db2b49a817b4844ae86995569518dea56ee0ddc209cbe8e1377",
    },
    {
        "name": "vae",
        "url": BASE + "/Comfy-Org/Qwen-Image_ComfyUI/resolve/main/split_files/vae/qwen_image_vae.safetensors",
        "dest": DEST / "vae/qwen_image_vae.safetensors",
        "total": 253806246,
        "sha": "a70580f0213e67967ee9c95f05bb400e8fb08307e017a924bf3441223e023d1f",
    },
]


def log(msg):
    line = "[%s] %s" % (time.strftime("%H:%M:%S"), msg)
    print(line, flush=True)
    with LOG.open("a", encoding="utf-8") as f:
        f.write(line + "\n")


def curl_cmd(url, a, b, part):
    args = [CURL, "-L", "--fail", "--noproxy", "*", "--interface", IFACE]
    for r in RESOLVES:
        args += ["--resolve", r]
    args += [
        "--connect-timeout", "30", "--retry", "3", "--retry-all-errors",
        "--retry-delay", "5", "--max-time", "600",
        "-r", "%d-%d" % (a, b), "-o", str(part), url,
    ]
    return args


def verify(path, total, sha):
    if not path.exists() or path.stat().st_size != total:
        log("%s size mismatch" % path.name)
        return False
    h = hashlib.sha256()
    with path.open("rb") as f:
        while True:
            block = f.read(8 * 1024 * 1024)
            if not block:
                break
            h.update(block)
    ok = h.hexdigest() == sha
    log("%s sha %s" % (path.name, "OK" if ok else "FAIL"))
    return ok


def make_jobs(start, total):
    jobs = []
    a = start
    i = 0
    while a < total:
        b = min(total - 1, a + CHUNK - 1)
        jobs.append((i, a, b))
        a = b + 1
        i += 1
    return jobs


def fetch(spec):
    dest = spec["dest"]
    total = spec["total"]
    dest.parent.mkdir(parents=True, exist_ok=True)
    start = dest.stat().st_size if dest.exists() else 0
    if start == total:
        log("%s already complete" % spec["name"])
        return verify(dest, total, spec["sha"])
    if start > total:
        log("%s larger than expected: %d" % (spec["name"], start))
        return False
    if start:
        log("%s resume at %d / %d" % (spec["name"], start, total))

    jobs = make_jobs(start, total)
    pending = list(jobs)
    running = {}
    completed = {}
    failed = set()
    attempts = {}
    while pending or running:
        while pending and len(running) < MAX_WORKERS:
            i, a, b = pending.pop(0)
            part = dest.with_name(dest.name + ".part%05d" % i)
            expected = b - a + 1
            if part.exists() and part.stat().st_size == expected:
                completed[i] = part
                continue
            part.unlink(missing_ok=True)
            p = subprocess.Popen(curl_cmd(spec["url"], a, b, part),
                                 stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            running[i] = (a, b, part, expected, p)
        time.sleep(1)
        for i in list(running):
            a, b, part, expected, p = running[i]
            rc = p.poll()
            if rc is None:
                continue
            size = part.stat().st_size if part.exists() else 0
            del running[i]
            if rc == 0 and size == expected:
                completed[i] = part
                log("%s part%05d ok" % (spec["name"], i))
                continue
            part.unlink(missing_ok=True)
            n = attempts.get(i, 0) + 1
            attempts[i] = n
            if n < 3:
                pending.insert(0, (i, a, b))
                log("%s part%05d retry %d" % (spec["name"], i, n))
            else:
                failed.add(i)
                log("%s part%05d FAILED" % (spec["name"], i))

    if failed or len(completed) != len(jobs):
        log("%s incomplete; parts kept" % spec["name"])
        return False

    ordered = [completed[i] for i in range(len(jobs))]
    with dest.open("ab" if start else "wb") as out:
        for part in ordered:
            with part.open("rb") as f:
                shutil.copyfileobj(f, out, 8 * 1024 * 1024)
    for part in ordered:
        part.unlink(missing_ok=True)
    log("%s assembled" % spec["name"])
    return verify(dest, total, spec["sha"])


def main():
    LOG.parent.mkdir(parents=True, exist_ok=True)
    done = LOG.with_name("qwen_fetch.done")
    failed = LOG.with_name("qwen_fetch.failed")
    done.unlink(missing_ok=True)
    failed.unlink(missing_ok=True)
    LOG.write_text("", encoding="utf-8")
    log("start direct fetch")
    for spec in SPECS:
        log("file %s" % spec["name"])
        if not fetch(spec):
            log("STOP at %s" % spec["name"])
            failed.write_text(spec["name"], encoding="utf-8")
            return 1
    log("ALL DONE")
    done.write_text("ok", encoding="utf-8")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
