"""Technical check for generated voice clips: duration, integrated loudness, true peak."""
import csv
import re
import subprocess
from pathlib import Path

ROOT = Path("Tools/voice/samples")

def probe(path):
    out = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", str(path),
         "-af", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True, encoding="utf-8", errors="ignore")
    text = out.stderr
    dur = re.search(r"Duration: (\d+):(\d+):(\d+\.\d+)", text)
    seconds = 0.0
    if dur:
        h, m, s = dur.groups()
        seconds = int(h) * 3600 + int(m) * 60 + float(s)
    lufs = re.findall(r"I:\s+(-?\d+\.\d+) LUFS", text)
    peak = re.findall(r"Peak:\s+(-?\d+\.\d+) dBFS", text)
    return seconds, (lufs[-1] if lufs else ""), (peak[-1] if peak else "")

rows = []
for wav in sorted(ROOT.glob("*/*.wav")):
    sec, lufs, peak = probe(wav)
    rows.append({"voice": wav.parent.name, "line": wav.stem,
                 "seconds": round(sec, 2), "lufs": lufs, "true_peak_dbfs": peak})
out = Path("Tools/voice/audio_check.csv")
with out.open("w", newline="", encoding="utf-8") as f:
    w = csv.DictWriter(f, fieldnames=["voice", "line", "seconds", "lufs", "true_peak_dbfs"])
    w.writeheader()
    w.writerows(rows)
print("wrote", out, len(rows))
