"""
把 2:1 建筑的竖向比例统一。

当前方案：所有建筑使用同一个竖向系数 0.821（由 Shop_4 的脚底斜率 0.609
校正到 0.5 得出）。这样所有楼的相对高度保持不变；代价是每栋楼都矮约 18%。

注意：原图是 AI 绘制的，楼与楼之间的脚底斜率本来就有 0.5~0.76 的差异。
统一系数只能统一相机竖向比例，不能让每一栋的脚底都精确落在 2:1；个别偏差
大的楼（例如 Resident_05）需要之后单独量、单独调，或者重画。

源文件从 ArtSource/Backup/iso45_buildings/ 读取，输出覆盖 Assets/Sprites/。
运行后还要在 Unity 里执行：
  游戏工具 (Game Tools) / 刷新 2:1 建筑碰撞盒和气泡
"""

from __future__ import annotations

import shutil
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "ArtSource" / "Backup" / "iso45_buildings"
OUT = ROOT / "Assets" / "Sprites"

FACTOR = 0.821

BUILDINGS = [
    "Shop_1", "Shop_2", "Shop_3", "Shop_4", "Shop_5", "Shop_6",
    "Resident_01_final", "Resident_02_final", "Resident_03_final",
    "Resident_04_final", "Resident_05_final", "Resident_07_final",
]


def main() -> None:
    SRC.mkdir(parents=True, exist_ok=True)
    for name in BUILDINGS:
        src_path = SRC / f"{name}.png"
        if not src_path.exists():
            shutil.copy2(OUT / f"{name}.png", src_path)
        im = Image.open(src_path).convert("RGBA")
        out = im.resize((im.width, max(1, round(im.height * FACTOR))), Image.LANCZOS)
        out.save(OUT / f"{name}.png")
        print(f"{name}: {im.width}x{im.height} -> {out.width}x{out.height}")


if __name__ == "__main__":
    main()
