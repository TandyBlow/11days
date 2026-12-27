# -*- coding: utf-8 -*-
"""Encode R12.1.2 Phase L clips from captured Release Player frames."""
import subprocess, sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
CAP = ROOT / "_r1212/captures"
VID = ROOT / "_r1212/videos"
NAMES = [
    ("r60_clock_shop_SE", "钟表店_SE"),
    ("r60_clock_shop_SW", "钟表店_SW"),
    ("pottery_shop_SE", "陶器店_SE"),
    ("r53_courtyard_house_SE", "庭院住宅A_SE"),
    ("r53_courtyard_house_SW", "庭院住宅A_SW"),
    ("r53_courtyard_house_SE_B", "庭院住宅B_SE"),
    ("r53_courtyard_house_SW_B", "庭院住宅B_SW"),
]


def enc(frames, pattern, out, fps, crf=24, preset="medium"):
    out.parent.mkdir(parents=True, exist_ok=True)
    cmd = ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-framerate", str(fps),
           "-i", str(frames / pattern), "-c:v", "libx264", "-preset", preset, "-crf", str(crf),
           "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(out)]
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if p.returncode != 0:
        print("FFMPEG FAIL", out, p.stderr[-500:]); raise SystemExit(1)
    print(out.relative_to(ROOT), round(out.stat().st_size / 1048576.0, 2), "MiB")


def main():
    a = VID / "A_七组建筑倒塌"
    for key, cn in NAMES:
        enc(CAP / "ui" / f"ui_{key}_1x", "f_%05d.jpg", a / f"{cn}_正常速度_有UI.mp4", 30, 24)
        enc(CAP / "ui" / f"ui_{key}_0.5x", "f_%05d.jpg", a / f"{cn}_半速_有UI.mp4", 30, 24)
        enc(CAP / "clean" / f"clean_{key}_1x", "f_%05d.jpg", a / f"{cn}_正常速度_无调试UI.mp4", 30, 24)
    # B courtyard A/B x SE/SW 2x2 comparison video (clean, sync 30fps)
    bdir = VID / "B_庭院住宅变体对比"
    tmp = CAP / "_grid_courtyard"
    tmp.mkdir(parents=True, exist_ok=True)
    for f in tmp.glob("f_*.jpg"):
        f.unlink()
    order = ["r53_courtyard_house_SE", "r53_courtyard_house_SW", "r53_courtyard_house_SE_B", "r53_courtyard_house_SW_B"]
    for i in range(139):
        sheet = Image.new("RGB", (1920, 1080))
        for k, key in enumerate(order):
            im = Image.open(CAP / "clean" / f"clean_{key}_1x" / f"f_{i:05d}.jpg").resize((960, 540))
            sheet.paste(im, ((k % 2) * 960, (k // 2) * 540))
        sheet.save(tmp / f"f_{i:05d}.jpg", quality=90)
    enc(tmp, "f_%05d.jpg", bdir / "庭院住宅_A与B_SE与SW_四变体同帧对比.mp4", 30, 23)
    enc(CAP / "opening_rec2" / "frames", "f_%05d.jpg", VID / "C_住宅开门演出" / "第十日住宅开门演出_完整连续_有UI.mp4", 25, 26)
    enc(CAP / "dense_rec" / "frames", "f_%05d.jpg", VID / "D_密集战斗" / "密集住宅战斗_完整_有UI.mp4", 22, 27, "veryfast")
    enc(CAP / "full_rec" / "frames", "f_%05d.jpg", VID / "F_完整自然流程" / "第九日结算到第十日战斗结局_完整连续_有UI.mp4", 23, 28, "veryfast")


if __name__ == "__main__":
    main()
