"""Install one generated voice into Unity Resources + manifest.

Usage: python Tools/voice/install_voice.py [voice]   (default clear_soft)
"""
import json
import shutil
import sys
from pathlib import Path

TEXTS = {
    "greet": "你醒了。今天，我们从这里开始。",
    "joy": "看，岛已经开始像样了。",
    "daily": "住得舒服，人才会留下来。",
    "mislead": "先在路边盖个商店吧，农田里的东西能卖成钱。",
    "hesitate": "如果……我是说如果，你会站在我这边吗？",
    "cold": "你没有听我的。……也好。",
    "relief": "你记起来了。火焰散尽，她终于得到解脱。",
}

def main():
    voice = sys.argv[1] if len(sys.argv) > 1 else "clear_soft"
    src = Path("Tools/voice/samples") / voice
    if not src.exists():
        raise SystemExit(f"missing samples: {src}")
    dst = Path("Assets/Resources/Voice") / voice
    dst.mkdir(parents=True, exist_ok=True)
    entries = []
    for line, text in TEXTS.items():
        wav = src / f"{line}.wav"
        if not wav.exists():
            print("skip missing", wav)
            continue
        shutil.copy(wav, dst / wav.name)
        entries.append({"text": text, "clip": f"{voice}/{line}"})
    manifest = Path("Assets/Resources/Voice/manifest.json")
    manifest.write_text(json.dumps({"entries": entries}, ensure_ascii=False, indent=2),
                        encoding="utf-8")
    print("installed", voice, len(entries), "lines ->", manifest)

if __name__ == "__main__":
    main()
