"""把 ComfyUI 原始建筑图批处理成游戏 Sprite（先输出到 gen/cut 供检查）。"""
import os, sys
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from postcomfy import cutout, add_shadow, fit

ROOT = r"D:\others\TapTapGameJam\11days_2"
RAW = ROOT + "/ArtSource/Day1/gen/raw"
OUT = ROOT + "/ArtSource/Day1/gen/cut"

BATCH = {
    "resident01": ("ea0d81a8_000.png", 566),
    "resident02": ("519d86ee_000.png", 566),
    "resident03": ("f9f26897_000.png", 566),
    "resident04": ("49047be4_000.png", 566),
    "resident05": ("12e8a464_000.png", 565),
    "resident06": ("f7598fc2_000.png", 568),
    "shop01": ("9a2a1e8c_000.png", 590),
    "shop02": ("4b8e30d1_000.png", 567),
    "shop03": ("2da2dbf4_000.png", 564),
    "shop04": ("5fc74e6d_000.png", 561),
    "shop05": ("4a8189c6_000.png", 569),
    "shop06": ("256479a4_000.png", 568),
}

def main(keys):
    os.makedirs(OUT, exist_ok=True)
    for key in keys:
        raw, width = BATCH[key]
        src = os.path.join(RAW, raw)
        if not os.path.exists(src):
            print("missing", src); continue
        im = cutout(Image.open(src))
        im = add_shadow(im)
        im = fit(im, width)
        im.save(os.path.join(OUT, key + ".png"))
        print(key, im.size)

if __name__ == "__main__":
    main(sys.argv[1:] or list(BATCH))
