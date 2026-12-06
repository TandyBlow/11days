# -*- coding: utf-8 -*-
"""diffusers SDXL-inpainting UNet + 本机 SDXL base → ComfyUI 检查点。
用法：python Tools/r38_convert_inpaint.py <base.safetensors> <inpaint_unet_fp16.safetensors> <out.safetensors>
"""
from __future__ import annotations

import sys

from safetensors.torch import load_file, save_file

# diffusers -> LDM，取自 diffusers/scripts/convert_diffusers_to_original_sdxl.py
unet_conversion_map = [
    ("time_embed.0.weight", "time_embedding.linear_1.weight"),
    ("time_embed.0.bias", "time_embedding.linear_1.bias"),
    ("time_embed.2.weight", "time_embedding.linear_2.weight"),
    ("time_embed.2.bias", "time_embedding.linear_2.bias"),
    ("input_blocks.0.0.weight", "conv_in.weight"),
    ("input_blocks.0.0.bias", "conv_in.bias"),
    ("out.0.weight", "conv_norm_out.weight"),
    ("out.0.bias", "conv_norm_out.bias"),
    ("out.2.weight", "conv_out.weight"),
    ("out.2.bias", "conv_out.bias"),
    ("label_emb.0.0.weight", "add_embedding.linear_1.weight"),
    ("label_emb.0.0.bias", "add_embedding.linear_1.bias"),
    ("label_emb.0.2.weight", "add_embedding.linear_2.weight"),
    ("label_emb.0.2.bias", "add_embedding.linear_2.bias"),
]
unet_conversion_map_resnet = [
    ("in_layers.0", "norm1"),
    ("in_layers.2", "conv1"),
    ("out_layers.0", "norm2"),
    ("out_layers.3", "conv2"),
    ("emb_layers.1", "time_emb_proj"),
    ("skip_connection", "conv_shortcut"),
]
unet_conversion_map_layer = []
for i in range(3):
    for j in range(2):
        unet_conversion_map_layer.append((f"input_blocks.{3 * i + j + 1}.0.", f"down_blocks.{i}.resnets.{j}."))
        if i > 0:
            unet_conversion_map_layer.append((f"input_blocks.{3 * i + j + 1}.1.", f"down_blocks.{i}.attentions.{j}."))
    for j in range(4):
        unet_conversion_map_layer.append((f"output_blocks.{3 * i + j}.0.", f"up_blocks.{i}.resnets.{j}."))
        if i < 2:
            unet_conversion_map_layer.append((f"output_blocks.{3 * i + j}.1.", f"up_blocks.{i}.attentions.{j}."))
    if i < 3:
        unet_conversion_map_layer.append((f"input_blocks.{3 * (i + 1)}.0.op.", f"down_blocks.{i}.downsamplers.0.conv."))
        unet_conversion_map_layer.append((f"output_blocks.{3 * i + 2}.{1 if i == 0 else 2}.", f"up_blocks.{i}.upsamplers.0."))
unet_conversion_map_layer.append(("output_blocks.2.2.conv.", "output_blocks.2.1.conv."))
unet_conversion_map_layer.append(("middle_block.1.", "mid_block.attentions.0."))
for j in range(2):
    unet_conversion_map_layer.append((f"middle_block.{2 * j}.", f"mid_block.resnets.{j}."))


def convert_unet_state_dict(unet_state_dict):
    mapping = {k: k for k in unet_state_dict.keys()}
    for sd_name, hf_name in unet_conversion_map:
        mapping[hf_name] = sd_name
    for k, v in mapping.items():
        if "resnets" in k:
            for sd_part, hf_part in unet_conversion_map_resnet:
                v = v.replace(hf_part, sd_part)
            mapping[k] = v
    for k, v in mapping.items():
        for sd_part, hf_part in unet_conversion_map_layer:
            v = v.replace(hf_part, sd_part)
        mapping[k] = v
    return {sd_name: unet_state_dict[hf_name] for hf_name, sd_name in mapping.items()}


def main():
    base_path, unet_path, out_path = sys.argv[1:4]
    base = load_file(base_path)
    unet = convert_unet_state_dict(load_file(unet_path))
    unet = {"model.diffusion_model." + k: v for k, v in unet.items()}
    old = {k for k in base if k.startswith("model.diffusion_model.")}
    missing, extra = old - set(unet), set(unet) - old
    if missing or extra:
        raise SystemExit("unet key mismatch missing=%d extra=%d %s %s" % (
            len(missing), len(extra), sorted(missing)[:5], sorted(extra)[:5]))
    shaped = [k for k in unet if base[k].shape != unet[k].shape]
    print("unet keys", len(unet), "shape-diff", [(k, tuple(base[k].shape), tuple(unet[k].shape)) for k in shaped])
    out = {k: v for k, v in base.items() if not k.startswith("model.diffusion_model.")}
    out.update(unet)
    save_file(out, out_path, metadata={"format": "pt"})
    print("saved", out_path, "tensors", len(out))


if __name__ == "__main__":
    main()
