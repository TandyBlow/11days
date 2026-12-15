# -*- coding: utf-8 -*-
"""Build editable layered source (OpenRaster .ora + layer PNGs) for the A+C corrected courtyard house."""
from pathlib import Path
import io, json, zipfile
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
from xml.etree import ElementTree as ET

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
WORK = ROOT / "_simshots/r53_work"
OUT = ROOT / "_simshots/r53/source"
OUT.mkdir(parents=True, exist_ok=True)
AX, AY = 626.8552, 1156.1325
LX, RX, CY = 40.6710, 1209.6572, 793.5
TARGET_CY = AY - (RX - LX) / 4.0
HOUSE_DY = 38.0
HOUSE_POLY = [
    (213, 388), (240, 348), (280, 285), (320, 224), (360, 170), (398, 124),
    (505, 146), (520, 191), (560, 210), (600, 230), (640, 251), (680, 270),
    (720, 289), (760, 309), (800, 328), (840, 335), (880, 353), (920, 377),
    (960, 401), (1000, 425), (1032, 452), (1006, 472), (1002, 702),
    (725, 813), (528, 813), (528, 764), (392, 813), (392, 729), (255, 690),
    (248, 470), (232, 430),
]


def main():
    warped = Image.open(WORK / "ref04_warp_v1.png").convert("RGBA")
    W, H = warped.size
    w_arr = np.array(warped)
    # house mask shifted down by HOUSE_DY from source-space polygon
    pm = Image.new("L", (W, H), 0)
    ImageDraw.Draw(pm).polygon(HOUSE_POLY, fill=255)
    mask_src = np.array(pm) > 127
    mask_src = ndi.binary_dilation(mask_src, iterations=4)
    shift = int(round(HOUSE_DY))
    mask_out = np.zeros_like(mask_src)
    mask_out[shift:, :] = mask_src[:-shift, :]
    a_out = w_arr[..., 3] > 0
    mask_out &= a_out

    house = np.zeros_like(w_arr); house[mask_out] = w_arr[mask_out]
    yard = np.zeros_like(w_arr); yard[a_out & ~mask_out] = w_arr[a_out & ~mask_out]
    house_im = Image.fromarray(house, "RGBA")
    yard_im = Image.fromarray(yard, "RGBA")

    # guide layer: target 2:1 diamond, 8-cell grid, anchor cross
    guide = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(guide)
    L = (LX, TARGET_CY); B = (AX, AY); R = (RX, TARGET_CY)
    T = (AX, TARGET_CY - (RX - LX) / 4.0)
    gd.line([L, B, R], fill=(0, 220, 90, 210), width=2)
    gd.line([L, T, R], fill=(0, 220, 90, 120), width=2)
    for i in range(1, 8):
        t = i / 8.0
        gd.line([(L[0] + (T[0] - L[0]) * t, L[1] + (T[1] - L[1]) * t), (B[0] + (R[0] - B[0]) * t, B[1] + (R[1] - B[1]) * t)], fill=(0, 220, 90, 90), width=1)
        gd.line([(T[0] + (R[0] - T[0]) * t, T[1] + (R[1] - T[1]) * t), (L[0] + (B[0] - L[0]) * t, L[1] + (B[1] - L[1]) * t)], fill=(0, 220, 90, 90), width=1)
    for p in (L, B, R, T):
        gd.ellipse([p[0] - 5, p[1] - 5, p[0] + 5, p[1] + 5], outline=(255, 230, 60, 255), width=2)
    gd.line([(AX - 16, AY), (AX + 16, AY)], fill=(255, 255, 255, 255), width=2)
    gd.line([(AX, AY - 16), (AX, AY + 16)], fill=(255, 255, 255, 255), width=2)

    ref_im = Image.open(WORK / "ref04_clean_alpha.png").convert("RGBA")

    layers = [
        ("guide_grid_2to1", "网格导引 2:1 菱形 + 8×8 格 + 锚点", guide, True, 1.0),
        ("house_rigid", "住宅主体（刚性平移 +38px，保留手绘像素）", house_im, True, 1.0),
        ("yard_warped", "庭院/围栏/植被（谐波垂直位移场）", yard_im, True, 1.0),
        ("reference_clean", "参考原图（去彩边，隐藏对照层）", ref_im, False, 1.0),
    ]
    for name, _, im, _, _ in layers:
        im.save(OUT / (name + ".png"))

    composite = Image.alpha_composite(yard_im, house_im)
    composite.save(OUT / "composite_check.png")
    # verify exact partition
    diff = np.abs(np.array(composite).astype(int) - w_arr.astype(int))
    valid = (w_arr[..., 3] > 0) | (np.array(composite)[..., 3] > 0)
    print("composite max diff", int(diff[valid].max()), "alpha diff", int(np.abs(np.array(composite)[..., 3].astype(int) - w_arr[..., 3].astype(int)).max()))

    # stack.xml (top-first)
    image = ET.Element("image", {"version": "0.0.3", "w": str(W), "h": str(H), "name": "R53 courtyard house A+C"})
    stack = ET.SubElement(image, "stack")
    for name, label, im, visible, opacity in layers:
        ET.SubElement(stack, "layer", {"name": label, "src": f"data/{name}.png", "x": "0", "y": "0",
                                       "opacity": str(opacity), "visibility": "visible" if visible else "hidden",
                                       "composite-op": "svg:src-over"})
    xml = ET.tostring(image, encoding="utf-8")
    thumb = composite.copy(); thumb.thumbnail((256, 256))
    buf = io.BytesIO(); thumb.save(buf, format="PNG")

    def png_bytes(im):
        b = io.BytesIO(); im.save(b, format="PNG"); return b.getvalue()

    ora = OUT / "r53_courtyard_house_layers.ora"
    with zipfile.ZipFile(ora, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("mimetype", "image/openraster", compress_type=zipfile.ZIP_STORED)
        z.writestr("stack.xml", xml)
        z.writestr("mergedimage.png", png_bytes(composite))
        z.writestr("Thumbnails/thumbnail.png", buf.getvalue())
        for name, _, im, _, _ in layers:
            z.writestr(f"data/{name}.png", png_bytes(im))
    print("ora", ora.stat().st_size, "bytes; layers", [l[0] for l in layers])
    (OUT / "layers_info.json").write_text(json.dumps({
        "canvas": [W, H], "anchor": [AX, AY], "house_dy": HOUSE_DY, "target_corner_y": TARGET_CY,
        "layers_top_to_bottom": [{"file": n + ".png", "label": lab, "visible": vis} for n, lab, _, vis, _ in layers],
    }, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
