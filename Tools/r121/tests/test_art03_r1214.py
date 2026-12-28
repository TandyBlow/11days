# -*- coding: utf-8 -*-
"""R12.1.4 Art03 data tests: 16 sequences (9 prior + 7 A/B), schedule, endpoints, holds and counterexamples."""
import copy
import hashlib
import json
import os
import sys

import cv2
import numpy as np
import pytest
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(HERE)))
R1214 = os.path.join(ROOT, "Tools", "r1214")
if R1214 not in sys.path:
    sys.path.insert(0, R1214)

import art03_checks as C  # noqa: E402

MAN = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "collapse_manifest.json")
ART03 = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art03")
ART01 = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "Art01")
ARTMAN = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "art01_manifest.json")


def _man():
    with open(MAN, encoding="utf-8-sig") as f:
        return json.load(f)


def _downscale_pm(path, out=648):
    im = cv2.imread(str(path), cv2.IMREAD_UNCHANGED)
    if im.shape[2] == 3:
        im = cv2.cvtColor(im, cv2.COLOR_BGR2BGRA)
    rgba = cv2.cvtColor(im, cv2.COLOR_BGRA2RGBA).astype(np.float32)
    a = rgba[:, :, 3:4] / 255.0
    pm = np.concatenate([rgba[:, :, :3] * a, rgba[:, :, 3:4]], axis=2)
    w = cv2.resize(pm, (out, out), interpolation=cv2.INTER_LANCZOS4)
    alpha = np.clip(w[:, :, 3:4], 0, 255)
    rgb = w[:, :, :3] / np.maximum(alpha / 255.0, 1e-4)
    return np.rint(np.clip(np.concatenate([rgb, alpha], axis=2), 0, 255)).astype(np.uint8)


def _rgba(path):
    im = Image.open(path)
    return np.asarray(im.convert("RGBA"), dtype=np.uint8)


def _errs(m, **kw):
    return C.validate_manifest(m, ART03, **kw)


def test_manifest_has_20_sequences_with_prior_preserved():
    m = _man()
    keys = sorted(rid + "#" + d for rid, dirs in m["sequences"].items() for d in dirs)
    expect = sorted(rid + "#" + d for rid, dirs in C.EXPECTED_KEYS.items() for d in dirs)
    assert len(keys) == 20
    assert keys == expect
    for rid, dirs in m["sequences"].items():
        for d, seq in dirs.items():
            assert seq["frameCount"] == 33 and len(seq["frames"]) == 33
    assert C.validate_c_mapping(m) == []


def test_all_sequences_frames_hash_size_and_schedule():
    assert _errs(_man()) == []


def test_new_sequences_endpoints_match_formal_static():
    m = _man()
    art = json.load(open(ARTMAN, encoding="utf-8-sig"))
    for rid in C.NEW_RIDS + C.C_NEW_RIDS:
        seq = m["sequences"][rid]["SE"]
        states = art["buildings"][rid]["states"]["SE"]
        dmg = _downscale_pm(os.path.join(ART01, states["damaged"]))
        ruin = _downscale_pm(os.path.join(ART01, states["ruin"]))
        first = _rgba(os.path.join(ART03, seq["frames"][0]["file"]))
        last = _rgba(os.path.join(ART03, seq["frames"][-1]["file"]))
        assert C.check_endpoint_pixels(first, dmg, last, ruin) == [], rid
        assert seq["sync"]["first"].startswith("synced_from:Assets/StreamingAssets/Day10R7/Art01/")
        assert seq["sync"]["last_hold_indices"] == [28, 29, 30, 31, 32]


def test_pottery_c_endpoints_and_qa_change():
    m = _man()
    art = json.load(open(ARTMAN, encoding="utf-8-sig"))
    seq = m["sequences"]["pottery_shop"]["SE"]
    states = art["buildings"]["pottery_shop"]["states"]["SE"]
    dmg = _downscale_pm(os.path.join(ART01, states["damaged"]))
    ruin = _downscale_pm(os.path.join(ART01, states["ruin"]))
    f0 = _rgba(os.path.join(ART03, seq["frames"][0]["file"]))
    f1 = _rgba(os.path.join(ART03, seq["frames"][1]["file"]))
    last = _rgba(os.path.join(ART03, seq["frames"][-1]["file"]))
    d = np.abs(f0.astype(np.int16) - dmg.astype(np.int16))
    assert float(d.mean()) <= 1.2 and int((d.max(axis=2) > 8).sum()) <= 9000
    assert (last == ruin).all()
    assert "equals_r1213_formal_damaged" in seq["sync"]["first"]
    assert seq["sync"]["last_hold_indices"] == [28, 29, 30, 31, 32]
    pa = f0[:, :, :3].astype(np.float32) * (f0[:, :, 3:4] / 255.0)
    pb = f1[:, :, :3].astype(np.float32) * (f1[:, :, 3:4] / 255.0)
    scope = (f0[:, :, 3] >= 128) | (f1[:, :, 3] >= 128)
    changed = (np.abs(pa - pb).max(axis=2) > 8) & scope
    assert int(changed.sum()) == 1607 and int(scope.sum()) == 64351
    assert abs(float(np.abs(pa - pb).mean() / 255.0) - 0.0012876) < 1e-5


def test_c_sequences_ruin_holds_identical_and_second_frame_advances():
    m = _man()
    for rid in C.C_NEW_RIDS + ["pottery_shop"]:
        seq = m["sequences"][rid]["SE"]
        assert C.check_ruin_holds(seq, ART03) == [], rid
        f0 = open(os.path.join(ART03, seq["frames"][0]["file"]), "rb").read()
        f1 = open(os.path.join(ART03, seq["frames"][1]["file"]), "rb").read()
        f27 = open(os.path.join(ART03, seq["frames"][27]["file"]), "rb").read()
        last = open(os.path.join(ART03, seq["frames"][-1]["file"]), "rb").read()
        assert f0 != f1 and f27 != last, rid


def test_counterexample_c_wrong_alias_or_variant_key_is_detected():
    m = copy.deepcopy(_man())
    seq = m["sequences"].pop("r56_fish_shop_v0")
    m["sequences"]["fish_shop_v0"] = seq
    errs = C.validate_c_mapping(m)
    assert any(e.startswith("bad_key:") for e in errs)
    assert any(e.startswith("dirs:r56_fish_shop_v0") for e in errs)
    m2 = copy.deepcopy(_man())
    m2["sequences"]["r56_fish_shop_v0"]["SE"]["r1214_mapping"]["actual_rid"] = "r56_fish_shop_v1"
    assert "mapping:r56_fish_shop_v0" in C.validate_c_mapping(m2)


def test_new_sequences_ruin_holds_identical_and_second_frame_advances():
    m = _man()
    for rid in C.NEW_RIDS:
        seq = m["sequences"][rid]["SE"]
        assert C.check_ruin_holds(seq, ART03) == [], rid
        f0 = open(os.path.join(ART03, seq["frames"][0]["file"]), "rb").read()
        f1 = open(os.path.join(ART03, seq["frames"][1]["file"]), "rb").read()
        f27 = open(os.path.join(ART03, seq["frames"][27]["file"]), "rb").read()
        last = open(os.path.join(ART03, seq["frames"][-1]["file"]), "rb").read()
        assert f0 != f1 and f27 != last, rid


def test_counterexample_tampered_hash_is_detected():
    m = copy.deepcopy(_man())
    m["sequences"]["bakery"]["SE"]["frames"][5]["sha256"] = "0" * 64
    errs = _errs(m)
    assert any(e.startswith("bakery#SE:sha:") for e in errs)


def test_counterexample_schedule_gap_is_detected():
    m = copy.deepcopy(_man())
    m["sequences"]["stall"]["SE"]["frames"][3]["t"] += 0.25
    errs = _errs(m, check_files=False)
    assert any(e.startswith("stall#SE:gap_3") for e in errs)


def test_counterexample_wrong_size_or_missing_file_is_detected(tmp_path):
    m = copy.deepcopy(_man())
    seq = m["sequences"]["row_house"]["SE"]
    bad = tmp_path / seq["frames"][1]["file"]
    bad.parent.mkdir(parents=True, exist_ok=True)
    Image.new("RGBA", (647, 648), (0, 0, 0, 0)).save(bad)
    seq["frames"][1]["file"] = seq["frames"][1]["file"]
    seq["frames"][1]["bytes"] = bad.stat().st_size
    seq["frames"][1]["sha256"] = C.sha256_file(bad)
    errs = C.validate_manifest(m, tmp_path, check_files=True)
    assert any(e.startswith("row_house#SE:png:") for e in errs)
    m2 = copy.deepcopy(_man())
    m2["sequences"]["row_house"]["SE"]["frames"][2]["file"] = "row_house_SE/missing.png"
    assert any(":missing:" in e for e in _errs(m2))


def test_counterexample_endpoint_mismatch_is_detected():
    m = _man()
    art = json.load(open(ARTMAN, encoding="utf-8-sig"))
    seq = m["sequences"]["apartment"]["SE"]
    states = art["buildings"]["apartment"]["states"]["SE"]
    dmg = _downscale_pm(os.path.join(ART01, states["damaged"]))
    ruin = _downscale_pm(os.path.join(ART01, states["ruin"]))
    first = _rgba(os.path.join(ART03, seq["frames"][0]["file"]))
    last = _rgba(os.path.join(ART03, seq["frames"][-1]["file"]))
    shifted = np.roll(first, 7, axis=1)
    assert "first_not_formal_damaged" in C.check_endpoint_pixels(shifted, dmg, last, ruin)
    assert "last_not_formal_ruin" in C.check_endpoint_pixels(first, dmg, first, ruin)


def test_counterexample_broken_ruin_hold_is_detected(tmp_path):
    m = _man()
    seq = copy.deepcopy(m["sequences"]["stone_house"]["SE"])
    root = tmp_path
    for fd in seq["frames"]:
        p = root / fd["file"]
        p.parent.mkdir(parents=True, exist_ok=True)
        src = os.path.join(ART03, fd["file"])
        if fd is seq["frames"][30]:
            data = open(src, "rb").read()
            data = data[:-1] + bytes([data[-1] ^ 0xFF])
            p.write_bytes(data)
        else:
            p.write_bytes(open(src, "rb").read())
    assert any(e.startswith("hold_bytes_30") for e in C.check_ruin_holds(seq, root))
