# -*- coding: utf-8 -*-
"""R11.6.1 朝向判定反例集：17 例合成结构，对照旧 judge 与新证据优先流程。"""
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import orient_lib as O  # noqa: E402


def seg_from_uv(p1, p2, family=None):
    x1, y1 = O.uv_to_px(*p1)
    x2, y2 = O.uv_to_px(*p2)
    dx, dy = x2 - x1, y2 - y1
    L = math.hypot(dx, dy)
    ang, fam, gdev = O.map_axes(dx, dy)
    return dict(x1=x1, y1=y1, x2=x2, y2=y2, L=L, dx=dx, dy=dy,
                u1=p1[0], v1=p1[1], u2=p2[0], v2=p2[1],
                um=(p1[0] + p2[0]) / 2.0, vm=(p1[1] + p2[1]) / 2.0,
                family=fam, ground_dev=gdev, map_ang=ang, vertical_dev=O.screen_vertical_dev(dx, dy))


def line_segs(p1, p2, n=6, gap=0.05):
    out = []
    for i in range(n):
        t0 = i / float(n)
        t1 = (i + 1) / float(n) - gap
        a = (p1[0] + (p2[0] - p1[0]) * t0, p1[1] + (p2[1] - p1[1]) * t0)
        b = (p1[0] + (p2[0] - p1[0]) * t1, p1[1] + (p2[1] - p1[1]) * t1)
        out.append(seg_from_uv(a, b))
    return out


def rot_line(p1, p2, deg, fam):
    """Rotate a ground line around its midpoint in the map plane (deg = dv/du or du/dv slope angle)."""
    mx, my = (p1[0] + p2[0]) / 2.0, (p1[1] + p2[1]) / 2.0
    r = math.radians(deg)
    out = []
    for x, y in (p1, p2):
        dx, dy = x - mx, y - my
        if fam == "u":
            out.append((mx + dx, my + dy + math.tan(r) * dx))
        else:
            out.append((mx + dx + math.tan(r) * dy, my + dy))
    return out[0], out[1]


CASES = []


def add(name, expect_new, fn, expect_legacy=None):
    CASES.append(dict(name=name, expect_new=expect_new, fn=fn, expect_legacy=expect_legacy))


add("01 aligned_baseline", "aligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs((1, 1), (5, 1)), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("02 aligned_within_threshold_2deg", "aligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), 2.0, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("03 misaligned_5deg_was_occluded", "misaligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), 5.0, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("04 misaligned_negative_4deg", "misaligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), -4.0, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("05 fully_occluded_with_annotation", "occluded",
    lambda: O.verdict_for_measure(None, 3.0, occ_cover=1.0, occluder_note="awning covers front wall")["verdict"])
add("06 no_evidence_no_occlusion_note", "insufficient_evidence",
    lambda: O.verdict_for_measure(O.measure_ground([], (1, 1), (5, 1), "u"), 3.0)["verdict"])
add("07 low_coverage_short_segment_insufficient", "insufficient_evidence",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs((1, 1), (1.6, 1), n=2), (1, 1), (5, 1), "u", min_total=50, min_coverage=0.1), 3.0)["verdict"])
add("08 threshold_boundary_2p9_aligned", "aligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), 2.9, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("09 threshold_boundary_3p1_misaligned", "misaligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), 3.1, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("10 occluder_line_not_used_as_evidence", "occluded",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs((1, 1), (5, 1)), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1,
                                  occluders=[dict(what="awning", edges=["u", "v"], box_uv=[0.8, 0.5, 5.2, 2.0])]), 3.0,
                                  occ_cover=1.0, occluder_note="awning")["verdict"])
def _vsegs(dev):
    out = []
    for k in range(5):
        x0 = 100 + k * 2
        out.append(dict(L=80, vertical_dev=dev, x1=x0, y1=100, x2=x0 + 80 * math.tan(math.radians(dev)), y2=180,
                        dx=80 * math.tan(math.radians(dev)), dy=80))
    return out


def _vverdict(dev):
    m = O.measure_vertical(_vsegs(dev), (100, 100), (100, 180), min_total=200)
    if not m.get("reliable"):
        return "insufficient_evidence"
    return "aligned" if abs(m["measured_deg"]) <= 2.5 else "misaligned"


add("11 vertical_upright", "aligned", lambda: _vverdict(0.4))
add("12 vertical_tilted", "misaligned", lambda: _vverdict(4.5))
add("13 organic_cylinder_not_applicable", "not_applicable",
    lambda: O.aggregate([{"verdict": "not_applicable"}]))
add("14 legacy_misaligned_is_occluded", "misaligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (5, 1), 5.0, "u")), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1), 3.0)["verdict"])
add("15 legacy_aligned_occluder_is_occluded", "occluded",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs((1, 1), (5, 1)), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1,
                                  occluders=[dict(what="occluder", edges=["u", "v"], box_uv=[0.8, 0.5, 5.2, 2.0])]), 3.0,
                                  occ_cover=1.0, occluder_note="occluder")["verdict"])
add("16 partial_occlusion_reliable_visible_part", "aligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs((1, 1), (3.5, 1)), (1, 1), (5, 1), "u", min_total=40, min_coverage=0.1,
                                  occluders=[dict(what="planter", edges=["front"], box_uv=[3.6, 0.8, 5.0, 1.3])]), 3.0,
                                  occ_cover=0.4, occluder_note="planter covers right part")["verdict"])
add("17 side_edge_v_misaligned", "misaligned",
    lambda: O.verdict_for_measure(O.measure_ground(line_segs(*rot_line((1, 1), (1, 5), -5.0, "v")), (1, 1), (1, 5), "v", min_total=40, min_coverage=0.1), 3.0)["verdict"])


def main():
    rows, fail = [], 0
    for c in CASES:
        try:
            got = c["fn"]()
        except Exception as e:  # noqa: BLE001
            got = "ERROR: " + repr(e)
        ok = got == c["expect_new"]
        if not ok:
            fail += 1
        rows.append(dict(name=c["name"], expected=c["expect_new"], got=got, ok=ok))
    # legacy judge counterexamples (old function kept verbatim for the proof)
    legacy_cases = [
        ("legacy_misaligned_5deg", dict(angle_deg=5.0, n=40), 3.0, "occluded_unclear"),
        ("legacy_occluder_0deg", dict(angle_deg=0.2, n=40), 3.0, "aligned"),
        ("legacy_low_n_0deg", dict(angle_deg=0.1, n=3), 3.0, "aligned"),
        ("legacy_misaligned_neg_4deg", dict(angle_deg=-4.0, n=40), 3.0, "occluded_unclear"),
    ]
    leg = []
    for name, edge, thr, expect in legacy_cases:
        v, a, n = O.legacy_judge(edge, thr)
        leg.append(dict(name=name, legacy_verdict=v, expect=expect, ok=(v == expect), angle=a, n=n))
    out = dict(total=len(rows), passed=len(rows) - fail, failed=fail, cases=rows, legacy_counterexamples=leg)
    Path(HERE / "out").mkdir(exist_ok=True)
    json.dump(out, open(HERE / "out" / "R1161_orientation_counterexamples.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(json.dumps(out, ensure_ascii=False, indent=1))
    return 0 if fail == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
