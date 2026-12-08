# -*- coding: utf-8 -*-
"""R42 P0：解码比对 R34 岛屿、R37 崖坡补绘与场景实际引用。"""
from __future__ import annotations

import glob
import hashlib
import json
import os
import subprocess

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
R34 = os.path.join(ROOT, "_simshots", "r34_worktree")
OUT = os.path.join(ROOT, "ArtSource", "R42Evidence", "P0-island")
SCENE = os.path.join(ROOT, "Assets", "Scenes", "SampleScene.unity")
REL_ISLAND = "Assets/Resources/IslandR21/island_hand.png"
SCENE_GUID = "bc02cc7d74eac8a442d10a1e68604002"  # m_Sprite -> island_hand.png.meta
UNUSED_GUID = "435e80ad6325c6f4cb2c83b6a2db3721"  # Assets/Sprites/island_draw_1.png
ROI = (427, 744, 540, 760)  # Tools/paint_island_cliff_r37.py
GRID_SCRIPTS = [
    "Assets/Scripts/BuildManager.cs",
    "Assets/Scripts/GridSystem.cs",
    "Assets/Scripts/BuildableArea.cs",
]


def sha(path: str) -> str:
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def load(path: str) -> np.ndarray:
    return np.asarray(Image.open(path).convert("RGBA")).astype(np.int16)


def git_same(*paths: str) -> bool:
    return subprocess.run(["git", "diff", "--quiet", "f98ac32", "--", *paths],
                          cwd=ROOT).returncode == 0


def main() -> None:
    assert os.path.isdir(R34), "缺少 worktree：git worktree add --detach _simshots/r34_worktree f98ac32"
    a, b = load(os.path.join(R34, REL_ISLAND)), load(os.path.join(ROOT, REL_ISLAND))
    assert a.shape == b.shape, f"size changed {a.shape} -> {b.shape}"

    d = np.abs(a - b).max(axis=2)
    changed = d > 0
    x0, y0, rw, rh = ROI
    roi = np.zeros(changed.shape, bool)
    roi[y0:y0 + rh, x0:x0 + rw] = True
    ys, xs = np.nonzero(changed)
    result = {
        "r34_commit": "f98ac32",
        "r37_commit": "1025bfc",
        "scene_sprite_guid": SCENE_GUID,
        "scene_sprite_asset": REL_ISLAND,
        "island_draw_1_referenced_by_scene": UNUSED_GUID in open(SCENE, encoding="utf-8").read(),
        "island_final_final_in_assets": os.path.exists(os.path.join(ROOT, "Assets", "Sprites", "island_final_final.png")),
        "r41_road_commit_reverted": "285edf7",
        "r41_presentation_flag_present": os.path.exists(os.path.join(ROOT, "_simshots", "r41_presentation.flag")),
        "size": list(a.shape[1::-1]),
        "sha256_r34": sha(os.path.join(R34, REL_ISLAND)),
        "sha256_head": sha(os.path.join(ROOT, REL_ISLAND)),
        "alpha_equal": bool(np.array_equal(a[..., 3], b[..., 3])),
        "changed_pixels": int(changed.sum()),
        "changed_bbox_xyxy": [int(xs.min()), int(ys.min()), int(xs.max()), int(ys.max())],
        "r37_roi_xywh": list(ROI),
        "changed_outside_roi": int((changed & ~roi).sum()),
        "changed_inside_roi": int((changed & roi).sum()),
        "max_channel_delta": int(d.max()),
        "scene_identical_to_r34": git_same("Assets/Scenes/SampleScene.unity"),
        "grid_scripts_identical_to_r34": git_same(*GRID_SCRIPTS),
        "unused_sprites_identical": {},
        "roads_identical": {},
    }
    tree = subprocess.run(["git", "ls-tree", "-r", "--name-only", "f98ac32"],
                          cwd=ROOT, capture_output=True, text=True, check=True).stdout.splitlines()
    result["island_final_final_in_r34_assets"] = any(
        p.startswith("Assets/") and p.endswith("island_final_final.png") for p in tree)
    result["island_final_final_backups"] = sorted(p for p in tree if "island_final_final" in p)
    result["island_hand_generator"] = "Tools/gen_island_r21.py -> Tools/process_island_r21.py"
    assert not result["island_final_final_in_r34_assets"]
    assert result["island_final_final_backups"]
    meta = open(os.path.join(ROOT, REL_ISLAND + ".meta"), encoding="utf-8").read()
    assert f"guid: {SCENE_GUID}" in meta
    assert not result["island_draw_1_referenced_by_scene"]
    assert not result["island_final_final_in_assets"]
    assert result["alpha_equal"]
    assert result["changed_outside_roi"] == 0
    assert result["changed_inside_roi"] == result["changed_pixels"] > 0
    assert result["scene_identical_to_r34"]
    assert result["grid_scripts_identical_to_r34"]
    for rel in ("Assets/Sprites/island_draw_1.png", "Assets/Sprites/island_sample_3.png"):
        same = sha(os.path.join(R34, rel)) == sha(os.path.join(ROOT, rel))
        result["unused_sprites_identical"][rel] = same
        assert same

    roads = sorted(glob.glob(os.path.join(ROOT, "Assets/Resources/Ground/Road/road_*.png")))
    for path in roads:
        rel = os.path.relpath(path, ROOT).replace("\\", "/")
        same = np.array_equal(load(os.path.join(R34, rel)), load(path))
        result["roads_identical"][rel] = same
        assert same
    assert len(roads) == 16

    daylighting = open(os.path.join(ROOT, "Assets/Scripts/DayLighting.cs"), encoding="utf-8").read()
    result["daylighting_island_tint_is_r34"] = "0.80f, 0.87f, 1.05f" in daylighting
    assert result["daylighting_island_tint_is_r34"]
    assert not result["r41_presentation_flag_present"]

    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, "island_verify.json"), "w", encoding="utf-8") as f:
        json.dump(result, f, ensure_ascii=False, indent=2)
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
