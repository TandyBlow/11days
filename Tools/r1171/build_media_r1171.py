# -*- coding: utf-8 -*-
"""R11.7.1: build review media (WebP + MP4) into _r1171/media/."""
import subprocess
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RUNS = ROOT / "_r1171/runs"
VIEW = ROOT / "_r1171/view"
MEDIA = ROOT / "_r1171/media"
FFMPEG = r"D:/others/2024-2025.3/ffmpeg-7.1.1-essentials_build/ffmpeg-7.1.1-essentials_build/bin/ffmpeg.exe"


def webp(src, dst, maxw=1920, q=86):
    dst.parent.mkdir(parents=True, exist_ok=True)
    im = Image.open(src).convert("RGB")
    if im.width > maxw:
        im = im.resize((maxw, round(im.height * maxw / im.width)), Image.LANCZOS)
    im.save(dst, "WEBP", quality=q, method=5)


def main():
    if MEDIA.exists():
        import shutil
        shutil.rmtree(MEDIA)
    # 02 pairs
    for n in ["sc_zoom_ba", "sc_garden_ba", "sc_stilt_ba", "sc_wine_old_ba", "sc_wine_new_ba", "sc_ice_old_ba", "sc_ice_new_ba",
              "sc_clinic_old_ba", "sc_clinic_new_ba", "sc_lemonade_ba", "hd_mix_ba", "hd_garden_row_ba", "hd_stilt1_ba",
              "hd_stilt2_ba", "org_stilt_ba", "org_garden1_ba", "org_garden2_ba", "hd_overview_ba", "org_overview_ba"]:
        webp(VIEW / "pairs" / (n + ".png"), MEDIA / "02_新旧对比截图" / (n + ".webp"))
    for n in ["sheet_ba_showcase", "sheet_ba_hd_org"]:
        webp(VIEW / "pairs" / (n + ".png"), MEDIA / "02_新旧对比截图" / (n + ".webp"), 2400)
    # 03 high density / lighting / ng
    for f in ["hd_overview", "hd_plaza", "hd_garden_row", "hd_stilt1", "hd_stilt2", "hd_mix"]:
        webp(RUNS / "shots_highdensity" / (f + ".png"), MEDIA / "03_高密度与光照" / (f + ".webp"))
    for f in ["hd_day", "hd_dusk", "hd_night"]:
        webp(RUNS / "shots_highdensity_lit" / (f + ".png"), MEDIA / "03_高密度与光照" / (f + ".webp"))
    for f in ["sc_day", "sc_dusk", "sc_night", "sc_overview"]:
        webp(RUNS / "shots_showcase_lit" / (f + ".png") if (RUNS / "shots_showcase_lit" / (f + ".png")).exists() else RUNS / "shots_showcase" / (f + ".png"), MEDIA / "03_高密度与光照" / (f + ".webp"))
    for f in ["ng_overview", "ng_garden", "ng_stilt", "ng_wine_new", "ng_ice_new", "ng_clinic_new", "ng_lemonade"]:
        webp(RUNS / "shots_ng" / (f + ".png"), MEDIA / "03_高密度与光照/NG+" / (f + ".webp"))
    for f in ["sc_garden", "sc_stilt", "sc_wine_new", "sc_ice_new", "sc_clinic_new", "sc_lemonade"]:
        webp(RUNS / "shots_showcase" / (f + ".png"), MEDIA / "03_高密度与光照/NG+" / ("normal_" + f + ".webp"))
    for n in ["sheet_lit", "sheet_ng"]:
        webp(VIEW / (n + ".png"), MEDIA / "03_高密度与光照" / (n + ".webp"))
    # 04 real input
    for f in ["d07_tab_res", "d08_card_selected", "d09_preview", "d10_rotated", "d11_placed", "d12_dense_click", "d13_move_mode",
              "d15_carry_target", "d16_move_cancel", "d17_reselect", "d18_demolish_modal", "d19_demolish_cancel", "d20_demolished",
              "d21_road_drag", "d22_road_confirmed", "d24_road_cancel"]:
        webp(ROOT / "_r1171/tierd_final" / (f + ".png"), MEDIA / "04_真实输入验证" / (f + ".webp"), 1280)
    for tag, name in [("tierd_final", "R1171_新构建_真实鼠标键盘_59s.mp4"), ("tierd_baseline", "R1177基线_真实鼠标键盘_30s.mp4")]:
        frames = ROOT / "_r1171" / tag / "rec/frames"
        out = MEDIA / "04_真实输入验证" / name
        out.parent.mkdir(parents=True, exist_ok=True)
        cmd = [FFMPEG, "-y", "-loglevel", "error", "-framerate", "10", "-i", str(frames / "f_%05d.jpg"),
               "-c:v", "libx264", "-preset", "medium", "-crf", "27", "-pix_fmt", "yuv420p", "-vf", "scale=1280:720", "-movflags", "+faststart", str(out)]
        r = subprocess.run(cmd, capture_output=True, text=True)
        print(name, r.returncode, out.stat().st_size if out.exists() else r.stderr[-200:])
    # 01 annotated overlays
    for f in ["clinic_o0.jpg", "cafe_v2_o0.jpg", "cafe_v2_o1.jpg", "coastal_restaurant_o0.jpg"]:
        src = ROOT / "_r1171/annot" / f
        if src.exists():
            webp(src, MEDIA / "01_测量与接入" / f.replace(".jpg", ".webp"), 1400)
    tot = sum(p.stat().st_size for p in MEDIA.rglob("*") if p.is_file())
    print("media files", sum(1 for p in MEDIA.rglob("*") if p.is_file()), "bytes", tot, "MiB", round(tot / 1048576, 2))


if __name__ == "__main__":
    main()
