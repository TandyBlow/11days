# -*- coding: utf-8 -*-
"""R61 贴图/显存审计：导入设置清单、理论内存、压缩/降尺寸候选、透明边缘与细线质量检查。只读，不改源资产。"""
import glob
import json
import os
import re
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SPR = ROOT / "Assets/Resources/R61/Sprites"
ICONS = ROOT / "Assets/Resources/TownIcons"
OUT = ROOT / "_r6verify/r61_texture"
OUT.mkdir(parents=True, exist_ok=True)

SAMPLE = [
    "r61_fence_white_m0", "r61_stone_wall_m0", "r61_rose_arch_o0",
    "r61_lavender_field_o0", "r61_birdbath_o0", "r61_hydrangea_bush_o0", "r61_windmill_o0",
]


def parse_meta(path):
    txt = Path(path).read_text(encoding="utf-8", errors="ignore")
    def one(pat, default=None):
        m = re.search(pat, txt, re.M)
        return m.group(1) if m else default
    out = {
        "enableMipMap": int(one(r"enableMipMap:\s*(\d+)", "0")),
        "isReadable": int(one(r"isReadable:\s*(\d+)", "0")),
        "maxTextureSize": int(one(r"maxTextureSize:\s*(\d+)", "0")),
        "spritePixelsToUnits": int(one(r"spritePixelsToUnits:\s*(\d+)", "0")),
        "nPOTScale": int(one(r"nPOTScale:\s*(\d+)", "0")),
        "alphaIsTransparency": int(one(r"alphaIsTransparency:\s*(\d+)", "0")),
        "textureType": int(one(r"textureType:\s*(\d+)", "0")),
        "filterMode": int(one(r"filterMode:\s*(\d+)", "0")),
        "platforms": {},
    }
    for plat in ("DefaultTexturePlatform", "Standalone", "Android"):
        m = re.search(r"buildTarget:\s*" + plat + r"\n((?:\s+.*\n){1,14})", txt)
        if not m:
            continue
        blk = m.group(1)
        def b1(pat, d=None):
            mm = re.search(pat, blk)
            return mm.group(1) if mm else d
        out["platforms"][plat] = {
            "maxTextureSize": int(b1(r"maxTextureSize:\s*(\d+)", "0")),
            "textureFormat": int(b1(r"textureFormat:\s*(-?\d+)", "-1")),
            "textureCompression": int(b1(r"textureCompression:\s*(\d+)", "0")),
            "compressionQuality": int(b1(r"compressionQuality:\s*(\d+)", "0")),
            "overridden": int(b1(r"overridden:\s*(\d+)", "0")),
        }
    return out


def png_info(path):
    im = Image.open(path)
    w, h = im.size
    alpha = None
    if im.mode in ("RGBA", "LA") or "transparency" in im.info:
        a = np.asarray(im.convert("RGBA"))[:, :, 3]
        alpha = {"min": int(a.min()), "max": int(a.max()), "transparent_pct": round(float((a < 8).mean() * 100), 2),
                 "semi_pct": round(float(((a >= 8) & (a < 248)).mean() * 100), 2)}
    return {"width": w, "height": h, "mode": im.mode, "bytes": os.path.getsize(path), "alpha": alpha}


def mb(n):
    return round(n / 1048576.0, 3)


def rgba_bytes(w, h, mip):
    b = w * h * 4
    if mip:
        b = b * 4 // 3
    return b


def bc_bytes(w, h, bpp, mip):
    b = w * h * bpp
    if mip:
        b = b * 4 // 3
    return int(b)


def premul_resize(im, size):
    arr = np.asarray(im.convert("RGBA")).astype(np.float32) / 255.0
    rgb = arr[:, :, :3] * arr[:, :, 3:4]
    a = arr[:, :, 3]
    rgb_im = Image.fromarray(np.clip(rgb * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGB").resize((size, size), Image.LANCZOS)
    a_im = Image.fromarray(np.clip(a * 255.0 + 0.5, 0, 255).astype(np.uint8), "L").resize((size, size), Image.LANCZOS)
    r = np.asarray(rgb_im).astype(np.float32) / 255.0
    aa = np.asarray(a_im).astype(np.float32) / 255.0
    out = np.zeros((size, size, 4), dtype=np.uint8)
    nz = aa > 1e-4
    r_un = np.zeros_like(r)
    r_un[nz] = np.clip(r[nz] / aa[nz, None], 0, 1)
    out[:, :, :3] = np.clip(r_un * 255.0 + 0.5, 0, 255).astype(np.uint8)
    out[:, :, 3] = np.clip(aa * 255.0 + 0.5, 0, 255).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def quality(im, size):
    cand = premul_resize(im, size)
    # compare at common 1200 grid
    back = premul_resize(cand, 1200)
    o = np.asarray(im.convert("RGBA")).astype(np.float32) / 255.0
    c = np.asarray(back).astype(np.float32) / 255.0
    oa, ca = o[:, :, 3], c[:, :, 3]
    alpha_mae = float(np.abs(oa - ca).mean() * 255)
    mask = (oa > 0.1) & (ca > 0.1)
    rgb_mae = float(np.abs(o[:, :, :3][mask] - c[:, :, :3][mask]).mean() * 255) if mask.any() else 0.0
    mass_delta = float((ca.sum() - oa.sum()) / max(1e-6, oa.sum()) * 100)
    cov_o = float((oa > 0.02).mean())
    cov_c = float((ca > 0.02).mean())
    # thin-line / semi-transparent mass
    semi_o = float(((oa > 0.05) & (oa < 0.95)).sum())
    semi_c = float(((ca > 0.05) & (ca < 0.95)).sum())
    return {
        "size": size, "alpha_mae_255": round(alpha_mae, 3), "rgb_mae_opaque_255": round(rgb_mae, 3),
        "alpha_mass_delta_pct": round(mass_delta, 3), "coverage_ratio": round(cov_c / max(1e-9, cov_o), 4),
        "semi_alpha_pixels_ratio": round(semi_c / max(1e-9, semi_o), 4),
    }


def checker_bg(w, h):
    yy, xx = np.mgrid[0:h, 0:w]
    chk = (((xx // 16) + (yy // 16)) % 2).astype(np.uint8)
    bg = np.zeros((h, w, 3), dtype=np.uint8)
    bg[chk == 0] = (206, 214, 200)
    bg[chk == 1] = (150, 188, 138)
    return Image.fromarray(bg, "RGB")


def contact_sheet(items, path):
    cell = 300
    label_h = 24
    W = cell * 3
    H = len(items) * (cell + label_h)
    canvas = Image.new("RGB", (W, H), (22, 22, 24))
    dr = ImageDraw.Draw(canvas)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 14)
    except Exception:
        font = ImageFont.load_default()
    for row, (name, variants) in enumerate(items):
        y = row * (cell + label_h)
        for col, (tag, im) in enumerate(variants):
            bg = checker_bg(cell, cell)
            t = im.convert("RGBA").resize((cell, cell), Image.LANCZOS)
            bg.paste(t, (0, 0), t)
            canvas.paste(bg, (col * cell, y + label_h))
            dr.text((col * cell + 6, y + 4), name + "  " + tag, fill=(240, 232, 220), font=font)
    canvas.save(path, quality=88)


def main():
    files = []
    for sub, kind in ((SPR, "sprite"), (ICONS, "icon")):
        for p in sorted(sub.glob("r61_*.png")):
            if kind == "icon" and p.parent != ICONS:
                continue
            if kind == "sprite" and p.parent != SPR:
                continue
            meta = parse_meta(str(p) + ".meta")
            info = png_info(p)
            files.append({"name": p.name, "kind": kind, "path": str(p.relative_to(ROOT)).replace("\\", "/"),
                          "meta": meta, **info})
    # classify sprite subtypes
    sprite_kinds = Counter()
    for f in files:
        if f["kind"] != "sprite":
            continue
        n = f["name"][:-4]
        if n.endswith("_o0"):
            sprite_kinds["o0"] += 1
        elif n.endswith("_o1"):
            sprite_kinds["o1"] += 1
        elif "_m" in n:
            sprite_kinds["mask" if not n.endswith("_y") else "mask_rotated"] += 1
        else:
            sprite_kinds["other"] += 1
    # totals per group
    groups = {}
    for kind in ("sprite", "icon"):
        fs = [f for f in files if f["kind"] == kind]
        w = fs[0]["width"] if fs else 0
        h = fs[0]["height"] if fs else 0
        dims = Counter((f["width"], f["height"]) for f in fs)
        mip = Counter(f["meta"]["enableMipMap"] for f in fs)
        readable = Counter(f["meta"]["isReadable"] for f in fs)
        comp = Counter((f["meta"]["platforms"].get("DefaultTexturePlatform", {}).get("textureCompression"),
                        f["meta"]["platforms"].get("DefaultTexturePlatform", {}).get("overridden"),
                        f["meta"]["platforms"].get("Standalone", {}).get("textureCompression"),
                        f["meta"]["platforms"].get("Standalone", {}).get("overridden")) for f in fs)
        groups[kind] = {
            "count": len(fs), "dims": {f"{k[0]}x{k[1]}": v for k, v in dims.items()},
            "png_bytes": sum(f["bytes"] for f in fs), "png_mb": round(sum(f["bytes"] for f in fs) / 1048576.0, 2),
            "enableMipMap": dict(mip), "isReadable": dict(readable),
            "default_and_standalone_compression_(defComp,defOver,saComp,saOver)": {str(k): v for k, v in comp.items()},
            "sprite_kinds": dict(sprite_kinds) if kind == "sprite" else None,
        }
    # memory math for sprite original 1200 RGBA32 mip (per actual dims)
    spr = [f for f in files if f["kind"] == "sprite"]
    ico = [f for f in files if f["kind"] == "icon"]
    for f in spr:
        f["rgba32_mip_mb"] = mb(rgba_bytes(f["width"], f["height"], True))
        f["rgba32_nomip_mb"] = mb(rgba_bytes(f["width"], f["height"], False))
        f["bc3_mip_mb"] = mb(bc_bytes(f["width"], f["height"], 1.0, True))
        f["bc3_nomip_mb"] = mb(bc_bytes(f["width"], f["height"], 1.0, False))
    all_spr_rgba_mip = sum(rgba_bytes(f["width"], f["height"], True) for f in spr)
    all_spr_rgba_nomip = sum(rgba_bytes(f["width"], f["height"], False) for f in spr)
    all_spr_bc3_mip = sum(bc_bytes(f["width"], f["height"], 1.0, True) for f in spr)
    all_spr_bc3_nomip = sum(bc_bytes(f["width"], f["height"], 1.0, False) for f in spr)
    ico_orig = sum(rgba_bytes(f["width"], f["height"], f["meta"]["enableMipMap"] == 1) for f in ico)
    # candidates
    primary32 = {}
    for f in spr:
        n = f["name"][:-4]
        if n.endswith("_o0") or (("_m" in n) and not n.endswith("_o1")):
            pass
    # count 32 primary: one per building (o0 or _m0), approximate observed from runtime report
    runtime = {}
    for rp in (ROOT / "_r6verify/r61_perf/run1/r61_perf_report.json", ROOT / "_r6verify/r61_perf/run2/r61_perf_report.json"):
        if rp.exists():
            try:
                d = json.loads(rp.read_text(encoding="utf-8-sig"))
                runtime[str(rp.relative_to(ROOT)).replace("\\", "/")] = {
                    k: {"textures": v.get("textures"), "total_allocated_mb": v.get("total_allocated_mb"),
                        "total_reserved_mb": v.get("total_reserved_mb"), "drawCallsMax": v.get("drawCallsMax")}
                    for k, v in (d.get("states") or {}).items() if isinstance(v, dict)
                }
            except Exception as e:
                runtime[str(rp)] = {"error": str(e)}
    candidates = {
        "A_original_1200_RGBA32_mip_readable": {"per_sprite_mb": mb(rgba_bytes(1200, 1200, True)), "all73_mb": mb(all_spr_rgba_mip), "32_loaded_est_mb": mb(all_spr_rgba_mip * 32 / max(1, len(spr))), "notes": "current import (Default platform uncompressed; Standalone override not overridden)"},
        "B_1024_RGBA32_nomip_unreadable": {"per_sprite_mb": mb(rgba_bytes(1024, 1024, False)), "all73_mb": mb(rgba_bytes(1024, 1024, False) * len(spr)), "32_loaded_est_mb": mb(rgba_bytes(1024, 1024, False) * 32), "notes": "maxTextureSize 1024, mip off, readable off; no codec loss"},
        "C_1024_BC3_DXT5_nomip": {"per_sprite_mb": mb(bc_bytes(1024, 1024, 1.0, False)), "all73_mb": mb(bc_bytes(1024, 1024, 1.0, False) * len(spr)), "32_loaded_est_mb": mb(bc_bytes(1024, 1024, 1.0, False) * 32), "notes": "standalone compressed normal (DXT5/BC3), mip off; estimate only, codec not simulated"},
        "D_1024_BC7_nomip": {"per_sprite_mb": mb(bc_bytes(1024, 1024, 1.0, False)), "all73_mb": mb(bc_bytes(1024, 1024, 1.0, False) * len(spr)), "32_loaded_est_mb": mb(bc_bytes(1024, 1024, 1.0, False) * 32), "notes": "BC7 high quality, mip off; estimate only"},
        "E_1200_BC3_mip": {"per_sprite_mb": mb(bc_bytes(1200, 1200, 1.0, True)), "all73_mb": mb(all_spr_bc3_mip), "32_loaded_est_mb": mb(all_spr_bc3_mip * 32 / max(1, len(spr))), "notes": "keep 1200, DXT5+miptexture; estimate only"},
        "F_512_BC3_nomip": {"per_sprite_mb": mb(bc_bytes(512, 512, 1.0, False)), "all73_mb": mb(bc_bytes(512, 512, 1.0, False) * len(spr)), "32_loaded_est_mb": mb(bc_bytes(512, 512, 1.0, False) * 32), "notes": "aggressive mobile/small size; quality risk on thin fences"},
        "G_1024_ASTC6x6_mobile_est": {"per_sprite_mb": mb(int(1024 * 1024 / (6 * 6) * 16 * 1.0)), "all73_mb": mb(int(1024 * 1024 / (6 * 6) * 16) * len(spr)), "32_loaded_est_mb": mb(int(1024 * 1024 / (6 * 6) * 16) * 32), "notes": "Android ASTC 6x6 reference estimate, not desktop"},
    }
    # quality checks + contact sheet
    qrows = []
    sheet_items = []
    for name in SAMPLE:
        p = SPR / (name + ".png")
        if not p.exists():
            continue
        im = Image.open(p).convert("RGBA")
        o = np.asarray(im)[:, :, 3].astype(np.float32) / 255.0
        q1024 = quality(im, 1024)
        q512 = quality(im, 512)
        entry = {"name": name, "width": im.width, "height": im.height, "alpha_coverage_pct": round(float((o > 0.02).mean() * 100), 2),
                 "transparent_pct": round(float((o < 0.03).mean() * 100), 2),
                 "semi_transparent_pct": round(float(((o >= 0.03) & (o < 0.97)).mean() * 100), 2),
                 "candidate_1024": q1024, "candidate_512": q512}
        if name == "r61_rose_arch_o0":
            # inner opening center sample around alpha 0 at center of arch (normalized)
            h, w = o.shape
            yy, xx = int(h * (1 - 0.52)), int(w * 0.55)
            reg = o[yy - 10:yy + 10, xx - 10:xx + 10]
            entry["arch_opening_alpha_mean"] = round(float(reg.mean()), 4)
            c1024 = np.asarray(premul_resize(im, 1024))[:, :, 3].astype(np.float32) / 255.0
            cy, cx = int(1024 * (1 - 0.52)), int(1024 * 0.55)
            entry["arch_opening_alpha_mean_1024"] = round(float(c1024[cy - 8:cy + 8, cx - 8:cx + 8].mean()), 4)
        qrows.append(entry)
        sheet_items.append((name, [("原图 1200", im), ("1024 预乘缩放", premul_resize(im, 1024)), ("512 预乘缩放", premul_resize(im, 512))]))
    contact = OUT / "r61_texture_candidates_contact.jpg"
    if sheet_items:
        contact_sheet(sheet_items, contact)
    report = {
        "schema": "r61-texture-audit-1",
        "files": files,
        "groups": groups,
        "sprite_kind_counts": dict(sprite_kinds),
        "memory_totals_mb": {
            "all_sprites_rgba32_mip": mb(all_spr_rgba_mip), "all_sprites_rgba32_nomip": mb(all_spr_rgba_nomip),
            "all_sprites_bc3_mip": mb(all_spr_bc3_mip), "all_sprites_bc3_nomip": mb(all_spr_bc3_nomip),
            "icons_default_rgba": mb(ico_orig), "png_file_total_mb": round(sum(f["bytes"] for f in files) / 1048576.0, 2),
        },
        "candidates": candidates,
        "quality_selected": qrows,
        "contact_sheet": str(contact.relative_to(ROOT)).replace("\\", "/") if contact.exists() else None,
        "runtime_observations": runtime,
        "notes": [
            "理论显存按 RGBA32（4 B/px）与 mipmap 4/3 计算；图标按 Default 平台实际设置计算。",
            "候选 C/D/E/F/G 的 BC3/BC7/ASTC 大小是格式估算，没有在 GPU 上实测像素误差；分辨率候选用预乘 alpha Lanczos 模拟。",
            "源 PNG 与 .meta 未修改；候选导入配置仅记录在文档中，可回退。",
        ],
    }
    (OUT / "audit.json").write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding="utf-8")
    summary = {
        "sprite_count": groups["sprite"]["count"], "sprite_kinds": dict(sprite_kinds),
        "sprite_png_mb": groups["sprite"]["png_mb"], "sprite_default_mip": groups["sprite"]["enableMipMap"],
        "sprite_default_readable": groups["sprite"]["isReadable"], "sprite_compression": groups["sprite"]["default_and_standalone_compression_(defComp,defOver,saComp,saOver)"],
        "icon_count": groups["icon"]["count"], "icon_png_mb": groups["icon"]["png_mb"],
        "icon_dims": groups["icon"]["dims"], "icon_mip": groups["icon"]["enableMipMap"], "icon_readable": groups["icon"]["isReadable"],
        "all_sprites_rgba32_mip_mb": mb(all_spr_rgba_mip), "candidate_1024_rgba_nomip_all_mb": candidates["B_1024_RGBA32_nomip_unreadable"]["all73_mb"],
        "candidate_1024_bc3_nomip_all_mb": candidates["C_1024_BC3_DXT5_nomip"]["all73_mb"],
        "contact_sheet": report["contact_sheet"],
    }
    print(json.dumps(summary, ensure_ascii=False, indent=1))


if __name__ == "__main__":
    main()
