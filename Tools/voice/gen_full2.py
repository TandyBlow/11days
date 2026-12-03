"""Batched Kira TTS: same voice, per-emotion instruct, 4 lines per forward pass.

Usage: python gen_full2.py [--batches N]   (N batches only, for timing)
Resumes: existing wavs are skipped.
"""
import json
import os
import sys
import time
from pathlib import Path

import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel

HERE = Path(__file__).resolve().parent
MODEL = str(HERE / "model")
BATCH = 4
BASE = "清澈、轻柔、自然的少女声音，语速稍慢，尾音轻，像在耳边说话，不要甜腻。"
EMOTION = {
    "soft": "语气自然平静。",
    "warm": "带一点温柔的笑意，声音更软。",
    "worried": "带一点担忧和迟疑，句尾放轻。",
    "grieving": "压抑着难过，声音发轻，像怕吵醒什么。",
    "cold": "情绪收着，句尾下沉，像在保持距离。",
    "hollow": "平淡空洞，像在说别人的事。",
    "tearful": "带一点哽咽，仍然温柔。",
    "concealing": "语气轻快温和，却像在掩饰什么。",
}


def main():
    max_batches = 0
    if "--batches" in sys.argv:
        max_batches = int(sys.argv[sys.argv.index("--batches") + 1])

    items = json.loads((HERE / "lines.json").read_text(encoding="utf-8"))
    out = HERE / "samples" / "clear_soft_full"
    out.mkdir(parents=True, exist_ok=True)
    pending = [it for it in items if not (out / (it["id"] + ".wav")).exists()]
    print("pending", len(pending), "of", len(items), flush=True)
    if not pending:
        return

    os.environ.setdefault("HF_HUB_DISABLE_TELEMETRY", "1")
    model = Qwen3TTSModel.from_pretrained(MODEL, device_map="cuda:0", dtype=torch.float16)
    print("loaded", flush=True)

    groups = {}
    for it in pending:
        groups.setdefault(it["emotion"], []).append(it)

    batches = 0
    for emotion, group in groups.items():
        instruct = BASE + EMOTION.get(emotion, "")
        for start in range(0, len(group), BATCH):
            if max_batches and batches >= max_batches:
                print("stop after", batches, "batches", flush=True)
                return
            chunk = group[start:start + BATCH]
            t0 = time.time()
            wavs, sr = model.generate_voice_design(
                text=[c["text"] for c in chunk],
                instruct=[instruct] * len(chunk),
                language=["Chinese"] * len(chunk),
            )
            for item, wav in zip(chunk, wavs):
                sf.write(out / (item["id"] + ".wav"), wav, sr)
            batches += 1
            print("batch", batches, emotion, len(chunk),
                  "took %.1fs" % (time.time() - t0), flush=True)


if __name__ == "__main__":
    main()
