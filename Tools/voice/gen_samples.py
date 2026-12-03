"""Generate Kira voice-design candidates with Qwen3-TTS VoiceDesign.

Usage:
  python gen_samples.py --test          one voice, one line (download + VRAM check)
  python gen_samples.py                 all voices, all lines
"""
import argparse
import json
import os
from pathlib import Path

import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel

MODEL = os.environ.get("TTS_MODEL") or (
    "Tools/voice/model"
    if Path("Tools/voice/model/model.safetensors").exists()
    else "Qwen/Qwen3-TTS-12Hz-1.7B-VoiceDesign"
)

VOICES = {
    "clear_soft": "清澈、轻柔、自然的少女声音，语速稍慢，尾音轻，像在耳边说话，不要甜腻。",
    "bright_playful": "清澈明亮的少女音，略带俏皮的上扬，自然口语，不要尖锐或过分甜腻。",
    "gentle_whisper": "温柔的低语，气声稍多，语速慢，像在安慰人，吐字仍然清楚。",
    "crisp_youth": "明快干净的少女音，吐字清楚，节奏略快，有精神但不过分活泼。",
    "cold_guarded": "清冷、克制的少女音，情绪收着，句尾下沉，像在掩饰或保持距离。",
}

LINES = {
    "greet": "你醒了。今天，我们从这里开始。",
    "joy": "看，岛已经开始像样了。",
    "daily": "住得舒服，人才会留下来。",
    "mislead": "先在路边盖个商店吧，农田里的东西能卖成钱。",
    "hesitate": "如果……我是说如果，你会站在我这边吗？",
    "cold": "你没有听我的。……也好。",
    "relief": "你记起来了。火焰散尽，她终于得到解脱。",
}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--test", action="store_true")
    ap.add_argument("--out", default="Tools/voice/samples")
    args = ap.parse_args()

    os.environ.setdefault("HF_HUB_DISABLE_TELEMETRY", "1")
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)

    print("loading", MODEL, flush=True)
    model = Qwen3TTSModel.from_pretrained(
        MODEL, device_map="cuda:0", dtype=torch.float16
    )
    print("loaded", flush=True)

    voices = list(VOICES.items())[:1] if args.test else list(VOICES.items())
    lines = list(LINES.items())[:1] if args.test else list(LINES.items())
    manifest = []
    for voice, instruct in voices:
        vdir = out / voice
        vdir.mkdir(parents=True, exist_ok=True)
        for key, text in lines:
            wavs, sr = model.generate_voice_design(
                text=text, language="Chinese", instruct=instruct
            )
            path = vdir / f"{key}.wav"
            sf.write(path, wavs[0], sr)
            manifest.append({"voice": voice, "line": key, "text": text,
                             "instruct": instruct, "path": str(path), "sr": sr})
            print("wrote", path, flush=True)
    (out / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    print("done", len(manifest), flush=True)


if __name__ == "__main__":
    main()
