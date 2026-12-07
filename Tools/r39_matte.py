# -*- coding: utf-8 -*-
"""Build an alpha matte for an opaque flattened assembly by warping the original sprite's alpha through the same plan."""
from __future__ import annotations

import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, ROOT)
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import vertex_assembler as VA  # noqa: E402


def build(sprite: str, plan: str, out: str) -> str:
    a = np.array(Image.open(os.path.join(ROOT, sprite)).convert("RGBA"))[:, :, 3]
    rgb = np.dstack([a, a, a])
    tmp = out + ".alpha.png"
    Image.fromarray(np.dstack([rgb, a]), "RGBA").save(tmp)
    argv = sys.argv
    sys.argv = ["vertex_assembler", os.path.join(ROOT, tmp), os.path.join(ROOT, plan), os.path.join(ROOT, out)]
    try:
        VA.main()
    finally:
        sys.argv = argv
    os.remove(tmp)
    return out


if __name__ == "__main__":
    print(build(sys.argv[1], sys.argv[2], sys.argv[3]))
