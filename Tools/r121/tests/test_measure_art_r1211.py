# -*- coding: utf-8 -*-
"""R12.1.1 counterexamples: insufficient evidence / needs_review / misaligned must never auto-pass."""
import json
import os
import sys

import pytest

HERE = os.path.dirname(os.path.abspath(__file__))
R121 = os.path.dirname(HERE)
if R121 not in sys.path:
    sys.path.insert(0, R121)

import measure_art as MA  # noqa: E402


def _lsd(u=0.20, v=-0.30, un=3, vn=3):
    return {
        "u_strong_wmed_deg": u, "v_strong_wmed_deg": v,
        "u_strong_n": un, "v_strong_n": vn,
    }


@pytest.mark.parametrize("lsd,base_l,base_r,expect", [
    (_lsd(), 0.4, 0.6, "aligned"),
    (_lsd(u=None, un=0), 0.4, 0.6, "insufficient_evidence"),
    (_lsd(v=None, vn=0), 0.4, 0.6, "insufficient_evidence"),
    (_lsd(un=0), 0.4, 0.6, "insufficient_evidence"),
    (_lsd(vn=0), 0.4, 0.6, "insufficient_evidence"),
    (_lsd(u=3.20, v=-1.00), 0.4, 0.6, "needs_review"),
    (_lsd(u=0.20, v=-4.10), 0.4, 0.6, "needs_review"),
    (_lsd(), 3.50, 0.6, "needs_review"),
    (_lsd(u=5.20, v=-1.00), 0.4, 0.6, "misaligned"),
    (_lsd(), 0.4, 5.50, "misaligned"),
])
def test_classify_orientation_never_promotes_weak_evidence(lsd, base_l, base_r, expect):
    got, _ = MA.classify_orientation(base_l, base_r, lsd)
    assert got == expect


def _rec(**kw):
    r = {
        "post_passes": True, "fit_status": "fixed_and_passed", "orientation": "aligned",
        "post_werr_pct": 0.1, "post_derr_pct": 0.1, "post_overflow": 0.0,
    }
    r.update(kw)
    return r


@pytest.mark.parametrize("kw,expect", [
    ({}, True),
    ({"orientation": "insufficient_evidence"}, False),
    ({"orientation": "needs_review"}, False),
    ({"orientation": "misaligned"}, False),
    ({"orientation": "unknown"}, False),
    ({"post_passes": False}, False),
    ({"fit_status": "failed"}, False),
])
def test_accept_record_requires_strict_aligned_and_fit(kw, expect):
    assert MA.accept_record(_rec(**kw)) is expect


def test_part_regions_cover_eaves_wall_foot_plinth_order():
    reg = MA.part_regions((0, 100, 100, 999))
    assert set(reg) == {"eaves", "wall_foot", "plinth"}
    assert reg["eaves"][0] == 100
    assert reg["eaves"][1] <= reg["wall_foot"][0]
    assert reg["wall_foot"][1] <= reg["plinth"][0]
    assert reg["plinth"][1] == 1000


def test_measured_24_non_aligned_rows_are_not_accepted():
    p = os.path.join(R121, "out", "R1211_art_measurement.json")
    if not os.path.exists(p):
        pytest.skip("run measure_art.py first")
    rows = json.load(open(p, encoding="utf-8"))["rows"]
    assert len(rows) == 24
    for r in rows:
        if r["orientation"] in ("insufficient_evidence", "needs_review", "misaligned"):
            assert not MA.accept_record(r), r["sprite"]
        assert r.get("eaves_status") in ("ok", "insufficient_evidence")
        assert r.get("wall_foot_status") in ("ok", "insufficient_evidence")
        assert r.get("plinth_status") in ("ok", "insufficient_evidence")
