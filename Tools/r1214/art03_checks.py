# -*- coding: utf-8 -*-
"""R12.1.4 Art03 manifest/frame validation helpers (pure Python; used by pytest counterexamples)."""
import hashlib
import struct
from pathlib import Path

EXPECTED_KEYS = {
    "r60_clock_shop": ["SE", "SW"], "r60_tailor": ["SE", "SW"],
    "r53_courtyard_house": ["SE", "SW", "SE_B", "SW_B"], "pottery_shop": ["SE"],
    "bakery": ["SE"], "garden_cabin": ["SE"], "stall": ["SE"], "apartment": ["SE"],
    "stone_house": ["SE"], "stilt_house": ["SE"], "row_house": ["SE"],
    "r56_fish_shop_v0": ["SE"], "r56_cafe_v0": ["SE"], "r56_flower_shop_v0": ["SE"], "coastal_restaurant": ["SE"],
}
EXPECTED_FRAME_NUMBERS = [1, 11, 14, 17, 20, 23, 26, 29, 32, 35, 38, 41, 44, 47, 50, 53, 56, 59, 62, 65, 69, 73, 77, 81, 85, 89, 95, 101, 109, 119, 133, 149, 174]
NEW_RIDS = ["bakery", "garden_cabin", "stall", "apartment", "stone_house", "stilt_house", "row_house"]
C_NEW_RIDS = ["r56_fish_shop_v0", "r56_cafe_v0", "r56_flower_shop_v0", "coastal_restaurant"]
STRICT_RIDS = NEW_RIDS + C_NEW_RIDS + ["pottery_shop"]


def sha256_bytes(data):
    return hashlib.sha256(data).hexdigest()


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for b in iter(lambda: f.read(1 << 20), b""):
            h.update(b)
    return h.hexdigest()


def png_header(path):
    with open(path, "rb") as f:
        head = f.read(33)
    if len(head) < 33 or head[:8] != b"\x89PNG\r\n\x1a\n" or head[12:16] != b"IHDR":
        return None
    w, h = struct.unpack(">II", head[16:24])
    return {"w": w, "h": h, "bit_depth": head[24], "color_type": head[25], "interlace": head[28]}


def check_schedule(seq, strict_params=False):
    errs = []
    frames = seq.get("frames") or []
    if seq.get("frameCount") != 33 or len(frames) != 33:
        errs.append("frame_count")
    if abs(float(seq.get("durationSeconds", 0)) - 2.9) > 1e-9:
        errs.append("duration")
    if strict_params:
        if abs(float(seq.get("ppu", 0)) - 270) > 1e-6:
            errs.append("ppu")
        piv = seq.get("pivot") or []
        if len(piv) != 2 or abs(piv[0] - 0.5) > 1e-6 or abs(piv[1] - 0.041666666666666664) > 1e-6:
            errs.append("pivot")
    if [f.get("frame") for f in frames] != EXPECTED_FRAME_NUMBERS:
        errs.append("frame_numbers")
    if frames:
        if abs(frames[0].get("t", -1)) > 1e-9:
            errs.append("first_t")
        for i in range(1, len(frames)):
            prev, cur = frames[i - 1], frames[i]
            if not (cur.get("frame", 0) > prev.get("frame", 0)):
                errs.append("order_%d" % i)
            expect_t = prev.get("t", 0) + prev.get("duration", 0)
            if abs(cur.get("t", 0) - expect_t) > 2e-3:
                errs.append("gap_%d" % i)
            if cur.get("duration", 0) <= 0:
                errs.append("duration_nonpositive_%d" % i)
        end = frames[-1].get("t", 0) + frames[-1].get("duration", 0)
        if abs(end - 2.9) > 5e-3:
            errs.append("end_time")
    return errs


def check_ruin_holds(seq, root):
    """Any frame repeating the last frame hash (after the first frame) must have identical bytes to the last frame."""
    errs = []
    frames = seq.get("frames") or []
    if not frames:
        return ["no_frames"]
    last_data = (Path(root) / frames[-1]["file"]).read_bytes()
    for i in range(1, len(frames)):
        fd = frames[i]
        if fd.get("sha256") != frames[-1].get("sha256"):
            continue
        data = (Path(root) / fd["file"]).read_bytes()
        if data != last_data:
            errs.append("hold_bytes_%d" % i)
    return errs


def validate_manifest(manifest, art03_root, check_files=True, check_png=True):
    errs = []
    seqs = manifest.get("sequences") or {}
    for rid, dirs in EXPECTED_KEYS.items():
        for d in dirs:
            if d not in (seqs.get(rid) or {}):
                errs.append("missing_seq:%s#%s" % (rid, d))
    if manifest.get("canvas") != [648, 648]:
        errs.append("canvas")
    root = Path(art03_root)
    for rid, dirs in seqs.items():
        for d, seq in dirs.items():
            tag = "%s#%s" % (rid, d)
            for e in check_schedule(seq, strict_params=rid in STRICT_RIDS):
                errs.append(tag + ":" + e)
            files = [f["file"] for f in seq.get("frames") or []]
            if len(set(files)) != len(files):
                errs.append(tag + ":duplicate_frame_file")
            if not check_files:
                continue
            for fd in seq.get("frames") or []:
                p = root / fd["file"]
                if not p.exists():
                    errs.append(tag + ":missing:" + fd["file"])
                    continue
                if p.stat().st_size != fd.get("bytes"):
                    errs.append(tag + ":bytes:" + fd["file"])
                if sha256_file(p) != fd.get("sha256"):
                    errs.append(tag + ":sha:" + fd["file"])
                if check_png:
                    hd = png_header(p)
                    if hd is None or hd["w"] != 648 or hd["h"] != 648 or hd["bit_depth"] != 8 or hd["color_type"] != 6 or hd["interlace"] != 0:
                        errs.append(tag + ":png:" + fd["file"])
    return errs


def validate_c_mapping(manifest):
    errs = []
    seqs = manifest.get("sequences") or {}
    for bad in ("fish_shop_v0", "cafe_v0", "flower_shop_v0", "r56_fish_shop_v0_SW", "r56_cafe_v0_SW",
                "r56_flower_shop_v0_SW", "r56_fish_shop_v1", "r56_cafe_v1", "r56_flower_shop_v1",
                "r56_fish_shop_v2", "r56_cafe_v2", "r56_flower_shop_v2"):
        if bad in seqs:
            errs.append("bad_key:" + bad)
    for rid in C_NEW_RIDS + ["pottery_shop"]:
        dirs = seqs.get(rid) or {}
        if list(dirs.keys()) != ["SE"]:
            errs.append("dirs:" + rid)
            continue
        seq = dirs["SE"]
        if seq.get("r1214_batch") != "C" or not seq.get("r1214_merged"):
            errs.append("batch_meta:" + rid)
        mp = seq.get("r1214_mapping") or {}
        if mp.get("actual_rid") != rid or mp.get("dir") != "SE" or mp.get("variant") != "o0":
            errs.append("mapping:" + rid)
        if rid not in str(mp.get("normal_and_ngplus", "")):
            errs.append("ngplus_note:" + rid)
        prefix = rid + "_SE/"
        for fd in seq.get("frames") or []:
            if not str(fd.get("file", "")).startswith(prefix):
                errs.append("path:" + rid + ":" + str(fd.get("file")))
                break
    return errs


def check_endpoint_pixels(first_rgba, expected_damaged_rgba, last_rgba, expected_ruin_rgba):
    """Counterexample-friendly endpoint alignment check on numpy RGBA arrays."""
    errs = []
    if first_rgba.shape != expected_damaged_rgba.shape or not (first_rgba == expected_damaged_rgba).all():
        errs.append("first_not_formal_damaged")
    if last_rgba.shape != expected_ruin_rgba.shape or not (last_rgba == expected_ruin_rgba).all():
        errs.append("last_not_formal_ruin")
    return errs
