# -*- coding: utf-8 -*-
"""Install candidate C for pottery collapse (new first frame + Optional/0011 second), preserve timing/hash."""
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EXT = ROOT / "_r1213" / "ext_day10"
BACKUP = ROOT / "_r1213" / "backup_day10_r1213"
AR = ROOT / "Assets/StreamingAssets/Day10R7/Art03"
CM = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
OUT = ROOT / "_r1213" / "out"


def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def backup(rel):
    src = ROOT / rel
    if not src.exists():
        return
    dst = BACKUP / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    if not dst.exists():
        shutil.copy2(src, dst)


def main():
    cm = json.loads(CM.read_text(encoding="utf-8-sig"))
    sd = cm["sequences"]["pottery_shop"]["SE"]
    frames = sd["frames"]
    assert len(frames) == 33 and abs(sd["durationSeconds"] - 2.9) < 1e-9
    timing0 = [(f["frame"], f["t"], f["duration"]) for f in frames]
    backup("Assets/Resources/Day10R7/collapse_manifest.json")
    sources = [(0, EXT / "animation/0001.png"), (1, EXT / "Optional/0011.png")]
    for idx, src in sources:
        fn = frames[idx]["file"]
        dst = AR / fn
        backup(str(dst.relative_to(ROOT)))
        shutil.copy2(src, dst)
        frames[idx]["bytes"] = dst.stat().st_size
        frames[idx]["sha256"] = sha(dst)
        frames[idx]["r1213_source"] = str(src.relative_to(ROOT)).replace("\\", "/")
    assert [(f["frame"], f["t"], f["duration"]) for f in frames] == timing0
    h = hashlib.sha256()
    for f in frames:
        h.update(f"{f['file']}:{f['t']}:{f['duration']}:{f['sha256']}\n".encode())
    seq_hash = h.hexdigest()
    sync = sd.setdefault("sync", {})
    sync["first"] = "synced_from:Assets\\StreamingAssets\\Day10R7\\Art01\\assets_destruction\\destroy\\d10_destroy_pottery_shop_damaged_SE_000.png"
    sync["second"] = "r1213_optional_0011:Assets\\StreamingAssets\\Day10R7\\Art03\\pottery_shop_SE\\0011.png"
    sync["sequence_sha256_r1213"] = seq_hash
    sd["r1213_merged"] = True
    sd["firstFrameNote"] = "R12.1.3 first frame synced to reworked formal damaged (exact); second frame uses external Optional/0011 (candidate C) to keep roof damage continuous; residual outline/style transition at 0.167 s recorded for full 33-frame remake."
    cm["note"] = (cm.get("note", "") + " | R12.1.3: pottery_shop SE frames 1/2 updated to candidate C; timing/pivot/ppu/other 31 frames unchanged.").strip()
    CM.write_text(json.dumps(cm, ensure_ascii=False, indent=1), encoding="utf-8")
    info = {
        "choice": "C", "frames": len(frames), "durationSeconds": sd["durationSeconds"],
        "frame0_sha256": frames[0]["sha256"], "frame1_sha256": frames[1]["sha256"],
        "frame32_sha256": frames[32]["sha256"], "sequence_sha256_r1213": seq_hash,
        "unchanged_frame_count": 31, "timing_preserved": True,
    }
    (OUT / "R1213_pottery_install.json").write_text(json.dumps(info, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps(info, ensure_ascii=False))


if __name__ == "__main__":
    main()
