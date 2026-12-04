"""Install aligned full-portrait expression renders as Unity sprites for the ending cutscenes."""
import hashlib
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
GEN = ROOT / "ArtSource" / "Props" / "gen_r19" / "kira_faces"
OUT = ROOT / "Assets" / "Resources" / "Kira"
META = ROOT / "Assets" / "Sprites" / "Kira_01_final.png.meta"

MAP = {
    "happy": "p_happy.png",
    "relieved": "p_relieved.png",
    "cold": "p_cold.png",
    "worried": "p_worried.png",
    "hesitant": "p_hesitant.png",
}

for name, file in MAP.items():
    src = GEN / file
    if not src.exists():
        print("skip", file)
        continue
    OUT.mkdir(parents=True, exist_ok=True)
    dst = OUT / ("ExprFull_" + name + ".png")
    im = Image.open(src).convert("RGBA")
    im.save(dst)
    guid = hashlib.md5(str(dst).encode()).hexdigest()
    lines = META.read_text(encoding="utf-8").splitlines()
    out = []
    for line in lines:
        if line.startswith("guid:"):
            out.append("guid: " + guid)
        elif line.startswith("  spriteBorder:"):
            out.append("  spriteBorder: {x: 0, y: 0, z: 0, w: 0}")
        elif line.startswith("  alphaIsTransparency:"):
            out.append("  alphaIsTransparency: 1")
        elif line.startswith("    textureCompression:"):
            out.append("    textureCompression: 0")
        else:
            out.append(line)
    dst.with_suffix(dst.suffix + ".meta").write_text("\n".join(out) + "\n", encoding="utf-8")
    print("installed", dst.name, im.size)
