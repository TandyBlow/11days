"""Batch-generate all Kira lines with Qwen3-TTS VoiceDesign (clear_soft).

Usage: python gen_full.py [--limit N]
Resumes: existing wavs are skipped.
"""
import json
import os
import sys
from pathlib import Path

import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel

HERE = Path(__file__).resolve().parent
MODEL = str(HERE / "model")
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
    limit = 0
    if "--limit" in sys.argv:
        limit = int(sys.argv[sys.argv.index("--limit") + 1])
    items = json.loads((HERE / "lines.json").read_text(encoding="utf-8"))
    if limit:
        items = items[:limit]
    out = HERE / "samples" / "clear_soft_full"
    out.mkdir(parents=True, exist_ok=True)

    pending = [it for it in items if not (out / (it["id"] + ".wav")).exists()]
    print("pending", len(pending), "of", len(items), flush=True)
    if not pending:
        return

    os.environ.setdefault("HF_HUB_DISABLE_TELEMETRY", "1")
    model = Qwen3TTSModel.from_pretrained(MODEL, device_map="cuda:0", dtype=torch.float16)
    print("loaded", flush=True)

    done = []
    for it in pending:
        instruct = BASE + EMOTION.get(it["emotion"], "")
        wavs, sr = model.generate_voice_design(
            text=it["text"], language="Chinese", instruct=instruct
        )
        path = out / (it["id"] + ".wav")
        sf.write(path, wavs[0], sr)
        done.append({"id": it["id"], "text": it["text"], "emotion": it["emotion"],
                     "sr": sr, "path": str(path)})
        print("wrote", path.name, flush=True)

    meta = out / "meta.json"
    existing = json.loads(meta.read_text(encoding="utf-8")) if meta.exists() else []
    known = {d["id"] for d in done}
    merged = [d for d in existing if d["id"] not in known] + done
    meta.write_text(json.dumps(merged, ensure_ascii=False, indent=2), encoding="utf-8")
    print("done", len(done), flush=True)


if __name__ == "__main__":
    main()
