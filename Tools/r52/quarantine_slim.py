# -*- coding: utf-8 -*-
"""Temporarily move untracked large legacy Resources out of Assets for the slim FreeBuild build.
Usage: python quarantine_slim.py hide | restore
"""
import shutil
import sys
from pathlib import Path

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
Q = ROOT / "_simshots/r52/quarantine"
FILES = (
    [f"Assets/Resources/IslandHd/{n}.png" for n in [
        "island_A4_usdu_d15_8192", "island_A2_lanczos_8192", "island_A4_usdu_d15_2x", "island_A2_lanczos_2x_bc7",
        "island_A3_anime6b_2x", "island_A1_trilin_nomip", "island_A1_trilin_mip", "island_A1_bilin_nomip", "island_A1_bilin_mip"]]
    + [f"Assets/Resources/R41Ground/{n}.png" for n in [
        "grass_fine_detail", "grass_fine_detail2", "grass_detail_primary", "grass_detail_soft", "rock_primary", "grass_brush_soft"]]
)


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "hide"
    moved = 0
    for rel in FILES:
        src = ROOT / rel
        dst = Q / rel
        meta_src = src.with_suffix(".png.meta")
        meta_dst = dst.with_suffix(".png.meta")
        if mode == "hide":
            if src.exists():
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(src), str(dst))
                if meta_src.exists():
                    shutil.move(str(meta_src), str(meta_dst))
                moved += 1
        else:
            if dst.exists():
                src.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(dst), str(src))
                if meta_dst.exists():
                    shutil.move(str(meta_dst), str(meta_src))
                moved += 1
    print(mode, "moved", moved)


if __name__ == "__main__":
    main()
