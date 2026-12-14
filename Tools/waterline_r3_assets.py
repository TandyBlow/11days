"""Install R3 waterline assets (menu SFX + droplet handle) from the local R3 input dir."""
from pathlib import Path
import hashlib
import shutil
import sys

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "_simshots" / "waterline_r3" / "input"
SFX_DST = ROOT / "Assets" / "Resources" / "Audio" / "Sfx"
WL_DST = ROOT / "Assets" / "Waterline" / "Resources" / "Waterline"
CLIPS = ["wl_hover_1", "wl_hover_2", "wl_hover_3", "wl_pop_1", "wl_pop_2",
         "wl_release", "wl_slider", "wl_open", "wl_close", "wl_dive"]


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def install(src: Path, dst: Path) -> None:
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(src, dst)
    assert sha(src) == sha(dst), f"copy mismatch {dst}"
    print(f"ok {dst.relative_to(ROOT).as_posix()} {dst.stat().st_size} {sha(dst)[:12]}")


def main() -> int:
    for name in CLIPS:
        install(SRC / "Audio" / f"{name}.wav", SFX_DST / f"{name}.wav")
    install(SRC / "Art" / "10_Droplet.png", WL_DST / "droplet.png")
    install(SRC / "synth.py", ROOT / "Tools" / "waterline_r3_synth.py")
    return 0


if __name__ == "__main__":
    sys.exit(main())
