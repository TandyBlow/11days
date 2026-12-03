"""Install the generated full voice set into Resources and rebuild the manifest.

Usage: python install_full.py
Requires Tools/voice/lines.json and samples/clear_soft_full/line_*.wav
"""
import json
import shutil
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def main():
    lines = json.loads((HERE / "lines.json").read_text(encoding="utf-8"))
    src = HERE / "samples" / "clear_soft_full"
    dst = ROOT / "Assets/Resources/Voice/clear_soft"
    dst.mkdir(parents=True, exist_ok=True)
    for old in dst.glob("*.wav"):
        old.unlink()

    entries = []
    missing = []
    for line in lines:
        wav = src / (line["id"] + ".wav")
        if not wav.exists():
            missing.append(line["id"])
            continue
        shutil.copy(wav, dst / wav.name)
        entries.append({"text": line["text"], "clip": "clear_soft/" + line["id"]})

    manifest = ROOT / "Assets/Resources/Voice/manifest.json"
    manifest.write_text(json.dumps({"entries": entries}, ensure_ascii=False, indent=2),
                        encoding="utf-8")
    print("installed", len(entries), "clips; missing", len(missing),
          missing[:8], "->", manifest)


if __name__ == "__main__":
    main()
