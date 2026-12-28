# -*- coding: utf-8 -*-
"""R12.1.4 C batch: pottery_shop old (R12.1.3) vs new (C) frame-by-frame + 60Hz original-speed video."""
import csv, hashlib, json, subprocess
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OLD = ROOT / "_r1214/backup_art03_c/Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE"
NEW = ROOT / "Assets/StreamingAssets/Day10R7/Art03/pottery_shop_SE"
MAN = ROOT / "Assets/Resources/Day10R7/collapse_manifest.json"
ART01 = ROOT / "Assets/StreamingAssets/Day10R7/Art01"
ARTMAN = ROOT / "Assets/Resources/Day10R7/art01_manifest.json"
OUT = ROOT / "_r1214/stage/pottery"
FFMPEG = "ffmpeg"


def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()


def rgba(p):
    im = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
    return cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA)


def downscale_pm(path):
    im = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    rgba_ = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba_[:, :, 3:4] / 255.0
    pm = np.concatenate([rgba_[:, :, :3] * a, rgba_[:, :, 3:4]], axis=2)
    w = cv2.resize(pm, (648, 648), interpolation=cv2.INTER_LANCZOS4)
    al = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(al / 255.0, 1e-4)
    return np.rint(np.clip(np.concatenate([rgb, al], axis=2), 0, 255)).astype(np.uint8)


def qa_pair(a, b):
    a32 = a.astype(np.float32); b32 = b.astype(np.float32)
    pa = a32[:, :, :3] * (a32[:, :, 3:4] / 255.0)
    pb = b32[:, :, :3] * (b32[:, :, 3:4] / 255.0)
    scope = (a32[:, :, 3] >= 128) | (b32[:, :, 3] >= 128)
    changed = (np.abs(pa - pb).max(axis=2) > 8) & scope
    union = int(scope.sum())
    return int(changed.sum()), union, round(float(changed.sum()) / max(1, union), 6), round(float(np.abs(pa - pb).mean() / 255.0), 6)


def comp(img, bg=(42, 46, 56)):
    a = img[:, :, 3:4].astype(np.float32) / 255.0
    out = img[:, :, :3].astype(np.float32) * a + np.array(bg, dtype=np.float32) * (1.0 - a)
    return np.clip(out, 0, 255).astype(np.uint8)


def put_label(img, text, x, y, size=18):
    pil = Image.fromarray(cv2.cvtColor(img, cv2.COLOR_BGR2RGB))
    d = ImageDraw.Draw(pil)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", size)
    except Exception:
        font = ImageFont.load_default()
    d.rectangle([x - 4, y - 3, x + int(d.textlength(text, font=font)) + 4, y + size + 4], fill=(20, 22, 28))
    d.text((x, y), text, fill=(235, 238, 245), font=font)
    return cv2.cvtColor(np.asarray(pil), cv2.COLOR_RGB2BGR)


def index_at(frames, t):
    for i in range(len(frames) - 1, 0, -1):
        if t + 1e-9 >= frames[i]["t"]:
            return i
    return 0


def encode(frames_iter, w, h, fps, out_path):
    cmd = [FFMPEG, "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{w}x{h}", "-r", str(fps), "-i", "-",
           "-an", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20", "-preset", "medium", "-movflags", "+faststart", str(out_path)]
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    for f in frames_iter:
        p.stdin.write(f.tobytes())
    p.stdin.close()
    rc = p.wait()
    if rc != 0:
        raise RuntimeError("ffmpeg rc=%d" % rc)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    m = json.load(open(MAN, encoding="utf-8-sig"))
    frames = m["sequences"]["pottery_shop"]["SE"]["frames"]
    names = [Path(f["file"]).name for f in frames]
    rows, prev_old, prev_new = [], None, None
    fields = ["index", "frame", "t", "duration", "old_sha256", "new_sha256", "same_bytes",
              "old_vs_new_changed", "old_vs_new_union", "old_vs_new_ratio", "old_vs_new_weighted_delta",
              "old_step_changed", "old_step_union", "old_step_ratio", "old_step_weighted_delta",
              "new_step_changed", "new_step_union", "new_step_ratio", "new_step_weighted_delta"]
    for i, f in enumerate(frames):
        fn = names[i]
        o = rgba(OLD / fn); n = rgba(NEW / fn)
        ch, un, ratio, wd = qa_pair(o, n)
        row = {"index": i, "frame": f["frame"], "t": round(f["t"], 4), "duration": round(f["duration"], 4),
               "old_sha256": sha(OLD / fn), "new_sha256": sha(NEW / fn), "same_bytes": sha(OLD / fn) == sha(NEW / fn),
               "old_vs_new_changed": ch, "old_vs_new_union": un, "old_vs_new_ratio": ratio, "old_vs_new_weighted_delta": wd}
        row.update({k: "" for k in fields if k not in row})
        if prev_old is not None:
            oc, ou, orat, owd = qa_pair(prev_old, o)
            nc, nu, nrat, nwd = qa_pair(prev_new, n)
            row.update({"old_step_changed": oc, "old_step_union": ou, "old_step_ratio": orat, "old_step_weighted_delta": owd,
                        "new_step_changed": nc, "new_step_union": nu, "new_step_ratio": nrat, "new_step_weighted_delta": nwd})
        rows.append(row)
        prev_old, prev_new = o, n
    with open(OUT / "pottery_old_vs_new_frames.csv", "w", newline="", encoding="utf-8-sig") as f:
        w = csv.DictWriter(f, fieldnames=fields); w.writeheader(); w.writerows(rows)

    art = json.load(open(ARTMAN, encoding="utf-8-sig"))
    states = art["buildings"]["pottery_shop"]["states"]["SE"]
    formal_dmg = np.abs(rgba(NEW / names[0]).astype(np.int16) - downscale_pm(ART01 / states["damaged"]).astype(np.int16))
    new_dmg = np.abs(rgba(NEW / names[0]).astype(np.int16) - rgba(OLD / names[0]).astype(np.int16))
    summary = {
        "schema": "r1214-pottery-c-compare-1",
        "old": "R12.1.3 installed pottery_shop_SE backup",
        "new": "R12.1.4 C batch pottery_shop_SE",
        "all_33_frames": len(frames), "same_byte_frames": [r["index"] for r in rows if r["same_bytes"]],
        "first_frame_old_new_identical": rows[0]["same_bytes"] and rows[0]["old_vs_new_changed"] == 0,
        "t_0_1667_old": {k: rows[1][k] for k in ("old_step_changed", "old_step_union", "old_step_ratio", "old_step_weighted_delta")},
        "t_0_1667_new": {k: rows[1][k] for k in ("new_step_changed", "new_step_union", "new_step_ratio", "new_step_weighted_delta")},
        "t_0_1667_qa_csv_match": rows[1]["old_step_changed"] == 65272 and rows[1]["old_step_union"] == 68437
                                  and rows[1]["new_step_changed"] == 1607 and rows[1]["new_step_union"] == 64351,
        "new_first_vs_formal_damaged_mean_abs": round(float(formal_dmg.mean()), 4),
        "new_last_vs_formal_ruin_exact": bool((rgba(NEW / names[-1]) == downscale_pm(ART01 / states["ruin"])).all()),
        "ruin_hold_indices": m["sequences"]["pottery_shop"]["SE"]["sync"]["last_hold_indices"],
    }
    (OUT / "pottery_old_vs_new_summary.json").write_text(json.dumps(summary, ensure_ascii=False, indent=1), encoding="utf-8")

    # contact sheet: keyframes old top / new bottom
    keys = [0, 1, 2, 3, 4, 5, 8, 14, 20, 27, 28, 32]
    cell = 216
    sheet = np.full((cell * 2 + 26, cell * len(keys), 3), (30, 33, 40), dtype=np.uint8)
    for ci, idx in enumerate(keys):
        fn = names[idx]
        o = cv2.resize(comp(rgba(OLD / fn)), (cell, cell), interpolation=cv2.INTER_AREA)
        n = cv2.resize(comp(rgba(NEW / fn)), (cell, cell), interpolation=cv2.INTER_AREA)
        sheet[26:26 + cell, ci * cell:(ci + 1) * cell] = o
        sheet[26 + cell:26 + 2 * cell, ci * cell:(ci + 1) * cell] = n
        t = frames[idx]["t"]
        sheet = put_label(sheet, "f%d %.3fs" % (frames[idx]["frame"], t), ci * cell + 6, 4, size=15)
    sheet = put_label(sheet, "old R12.1.3", 6, 26 + cell - 28, size=17)
    sheet = put_label(sheet, "new C", 6, 26 + 2 * cell - 28, size=17)
    cv2.imwrite(str(OUT / "pottery_old_vs_new_keyframes.jpg"), sheet, [cv2.IMWRITE_JPEG_QUALITY, 88])

    # 0.167s pair + diff heatmap (premult)
    def diff_row(a_img, b_img, label_a, label_b, prefix, changed, union):
        pa = a_img[:, :, :3].astype(np.float32) * (a_img[:, :, 3:4] / 255.0)
        pb = b_img[:, :, :3].astype(np.float32) * (b_img[:, :, 3:4] / 255.0)
        dmap = np.abs(pa - pb).max(axis=2)
        scope = (a_img[:, :, 3] >= 128) | (b_img[:, :, 3] >= 128)
        heat = np.zeros((648, 648, 3), dtype=np.uint8); heat[:, :] = (28, 30, 36)
        hb = np.clip(dmap * 4.0, 0, 255 * 10) / 10.0
        hm = cv2.applyColorMap(np.clip(hb, 0, 255).astype(np.uint8), cv2.COLORMAP_INFERNO)
        heat[scope] = hm[scope]
        row = np.concatenate([comp(a_img), comp(b_img), heat], axis=1)
        row = put_label(row, label_a, 8, 8, 18)
        row = put_label(row, label_b + " changed=%d/%d" % (changed, union), 656, 8, 18)
        row = put_label(row, "|premult RGB diff| x4", 1304, 8, 18)
        cv2.imwrite(str(OUT / prefix), cv2.cvtColor(row, cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 90])
    o0, n0, o1, n1 = rgba(OLD / names[0]), rgba(NEW / names[0]), rgba(OLD / names[1]), rgba(NEW / names[1])
    diff_row(o0, o1, "old 0001 (t=0.000s)", "old 0011 (t=0.167s)", "pottery_old_0001_to_0011_diff.jpg",
             rows[1]["old_step_changed"], rows[1]["old_step_union"])
    diff_row(n0, n1, "C 0001 (t=0.000s)", "C 0011 (t=0.167s)", "pottery_c_0001_to_0011_diff.jpg",
             rows[1]["new_step_changed"], rows[1]["new_step_union"])
    diff_row(o1, n1, "old 0011 (t=0.167s)", "new C 0011 (t=0.167s)", "pottery_old_vs_new_0011_diff.jpg",
             rows[1]["old_vs_new_changed"], rows[1]["old_vs_new_union"])

    # original-speed 60Hz side-by-side + half-speed + new-only
    W = 648 * 2 + 12; H = 648 + 34
    def pair_frames(speed):
        dur = 2.9 / speed
        nfr = int(round(dur * 60))
        for k in range(nfr):
            t = min(2.9 - 1e-6, k / 60.0 * speed)
            idx = index_at(frames, t)
            fn = names[idx]
            canvas = np.full((H, W, 3), (42, 46, 56), dtype=np.uint8)
            canvas[34:, 0:648] = comp(rgba(OLD / fn))
            canvas[34:, 660:1308] = comp(rgba(NEW / fn))
            canvas = put_label(canvas, "old R12.1.3  frame %d  t=%.3fs" % (frames[idx]["frame"], frames[idx]["t"]), 8, 6, 17)
            canvas = put_label(canvas, "new C  frame %d  t=%.3fs  (%s)" % (frames[idx]["frame"], frames[idx]["t"], "C" if idx >= 1 else "same"), 656, 6, 17)
            yield canvas

    encode(pair_frames(1.0), W, H, 60, OUT / "pottery_old_vs_new_original_speed_60hz.mp4")
    encode(pair_frames(0.5), W, H, 60, OUT / "pottery_old_vs_new_half_speed_60hz.mp4")

    def new_frames():
        nfr = int(round(2.9 * 60))
        for k in range(nfr):
            t = min(2.9 - 1e-6, k / 60.0)
            idx = index_at(frames, t)
            fn = names[idx]
            canvas = np.full((H, 648, 3), (42, 46, 56), dtype=np.uint8)
            canvas[34:, :] = comp(rgba(NEW / fn))
            canvas = put_label(canvas, "R12.1.4 C pottery_shop  frame %d  t=%.3fs" % (frames[idx]["frame"], frames[idx]["t"]), 8, 6, 17)
            yield canvas

    encode(new_frames(), 648, H, 60, OUT / "pottery_c_new_original_speed_60hz.mp4")
    print(json.dumps(summary, ensure_ascii=False, indent=1))
    for p in sorted(OUT.iterdir()):
        print(p.name, p.stat().st_size)


if __name__ == "__main__":
    main()
