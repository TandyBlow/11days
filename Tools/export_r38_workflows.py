# -*- coding: utf-8 -*-
"""导出 Round 38 三条 ComfyUI 工作流为可拖入 UI 的 API 格式 JSON。

用法：python Tools/export_r38_workflows.py
输出：ArtSource/R38Workflows/{normal,struct,repair}.json（图片用占位名，先跑 r38_batch 的 stage 函数）
"""
from __future__ import annotations

import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r38_batch  # noqa: E402

OUT = os.path.join(r38_batch.ROOT, "ArtSource", "R38Workflows")

TITLES = {
    "CheckpointLoaderSimple": "Load SDXL checkpoint",
    "CLIPTextEncode": "Text prompt",
    "ControlNetLoader": "Load Union ControlNet",
    "SetUnionControlNetType": "Set ControlNet type",
    "LoadImage": "Load input image",
    "ControlNetApplyAdvanced": "Apply ControlNet",
    "IPAdapterModelLoader": "Load IP-Adapter",
    "CLIPVisionLoader": "Load CLIP Vision",
    "IPAdapterAdvanced": "Apply IP-Adapter",
    "EmptyLatentImage": "Empty latent",
    "KSampler": "Sample",
    "VAEDecode": "Decode to image",
    "VAEEncode": "Encode to latent",
    "SaveImage": "Save image",
}


def titled(wf: dict) -> dict:
    for node in wf.values():
        node["_meta"] = {"title": TITLES.get(node["class_type"], node["class_type"])}
    return wf


def main() -> None:
    os.makedirs(OUT, exist_ok=True)
    prompt, neg, seed = r38_batch.JOBS["Resident_02_final"]
    files = {
        "normal.json": r38_batch.workflow({"depth": "r38p_depth.png", "sil": "r38p_sil.png", "ref": "r38p_ref.png"},
                                          prompt, neg, seed, "Resident_02_final"),
        "struct.json": r38_batch.workflow_struct({"depth": "r38s_depth.png", "sil": "r38s_sil.png",
                                                  "line": "r38s_line.png", "block": "r38s_block.png", "ref": "r38s_ref.png"},
                                                 *r38_batch.STRUCT_PROMPTS["Resident_02_final"], 380201, "Resident_02_final"),
        "repair.json": r38_batch.workflow_repair({"base": "r38rep_base.png", "line": "r38rep_line.png", "ref": "r38rep_ref.png"},
                                                 "hand-painted watercolor repair of the given isometric building, preserve every structural line and proportion, restore natural material edges and brushwork, soft paper grain, muted earthy palette",
                                                 "changed architecture, extra beams, straight hard edges, patchwork, collage, warped perspective, glossy 3d render, text, watermark", 380201),
    }
    for name, wf in files.items():
        path = os.path.join(OUT, name)
        with open(path, "w", encoding="utf-8") as f:
            json.dump(titled(wf), f, ensure_ascii=False, indent=1)
        print("wrote", os.path.relpath(path, r38_batch.ROOT))


if __name__ == "__main__":
    main()
