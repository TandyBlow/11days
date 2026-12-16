# 生成序章资源：修正干净底板、眼嘴裁切、云/海/光遮罩、人物动态权重
# 用法: python -I -X utf8 Tools/prologue_assets.py <素材目录>
import json
import os
import shutil
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as ndi

SRC = sys.argv[1] if len(sys.argv) > 1 else r"G:\我的云端硬盘\11days-review\Prologue_20261214"
KIT = os.path.join(SRC, "_work", "PrologueKit")
LAYERS = os.path.join(SRC, "_work", "KiraLayers", "Layers")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Prologue", "Resources", "Prologue")
CHECK = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "_simshots", "prologue", "assets_check")
os.makedirs(OUT, exist_ok=True)
os.makedirs(os.path.join(OUT, "Shaders"), exist_ok=True)
os.makedirs(os.path.join(OUT, "Audio"), exist_ok=True)
os.makedirs(CHECK, exist_ok=True)

CGS = {"cg01": "CG01_Awake.png", "cg02": "CG02_Hand.png", "cg03": "CG03_Island.png"}
LNAME = {"cg01": "CG01", "cg02": "CG02", "cg03": "CG03"}


def load_rgb(path):
    return np.asarray(Image.open(path).convert("RGB"), dtype=np.float32) / 255.0


def load_rgba(path):
    return np.asarray(Image.open(path).convert("RGBA"), dtype=np.float32) / 255.0


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def blur(a, sigma):
    if a.ndim == 3:
        return np.stack([ndi.gaussian_filter(a[..., c], sigma) for c in range(a.shape[2])], axis=-1)
    return ndi.gaussian_filter(a, sigma)


def save_rgb(arr, name):
    Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name))


def save_rgba(arr, name):
    Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name))


def small_jpg(arr, name, width=960):
    im = Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8))
    im.thumbnail((width, width), Image.LANCZOS)
    im.convert("RGB").save(os.path.join(CHECK, name), quality=88)


def clean_plate(orig, bg, kira):
    a = kira[..., 3]
    inside = a > 0.0
    outside = ~inside
    dist_in = ndi.distance_transform_edt(outside)
    ring = outside & (dist_in <= 7.0)
    diff = orig - bg
    off = np.zeros_like(orig)
    off[ring] = diff[ring]
    fixed = ring.copy()
    # 边界色差向内扩散，修正补绘背景在人物边缘的色偏
    for _ in range(90):
        acc = np.zeros_like(off)
        cnt = np.zeros(a.shape, dtype=np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(off, (dy, dx), axis=(0, 1))
            shf = np.roll(fixed, (dy, dx), axis=(0, 1))
            acc += sh
            cnt += shf.astype(np.float32)
        upd = inside & (cnt >= 1.0)
        off[upd] = acc[upd] / np.maximum(1.0, cnt[upd])[..., None]
        off = np.clip(off, -0.25, 0.25)
    inner = np.clip(bg + off, 0.0, 1.0)
    # 半透明描边像素直接反解原画底图，保证合成与原画逐像素一致
    semi = (a > 0.0) & (a <= 0.985)
    matte = np.clip((orig - kira[..., :3] * a[..., None]) / np.maximum(1e-4, 1.0 - a[..., None]), 0.0, 1.0)
    blend = np.clip((0.985 - a) / 0.06, 0.0, 1.0)[..., None]
    plate_in = np.where(semi[..., None], np.clip(matte * blend + inner * (1.0 - blend), 0.0, 1.0), inner)
    plate = np.where(inside[..., None], plate_in, orig)
    comp = kira[..., :3] * a[..., None] + plate * (1.0 - a[..., None])
    d = np.abs(comp - orig)
    rim = (a > 0.004) & (a < 0.996)
    print(f"  plate composite: mean={d.mean():.5f} p99={np.percentile(d, 99):.5f} max={d.max():.4f} "
          f"rim_mean={d[rim].mean() if rim.any() else 0:.5f} interior_mean={d[a > 0.996].mean():.5f}")
    dout = np.abs(plate - orig)[outside]
    print(f"  outside plate==orig: max={dout.max():.5f}")
    return plate, comp


def cloud_mask(plate, cg):
    r, g, b = plate[..., 0], plate[..., 1], plate[..., 2]
    minc = np.minimum(np.minimum(r, g), b)
    maxc = np.maximum(np.maximum(r, g), b)
    spread = maxc - minc
    white = smoothstep(0.62, 0.82, minc) * (1.0 - smoothstep(0.14, 0.34, spread))
    blue = ((b - r) > 0.18) & (b > 0.55)
    blue_ctx = blur(blue.astype(np.float32), 26.0)
    m = white * smoothstep(0.04, 0.42, blue_ctx)
    if cg == "cg03":
        h = plate.shape[0]
        yy = np.arange(h, dtype=np.float32)[:, None] / h
        m *= 1.0 - smoothstep(0.34, 0.44, yy)
    m = blur(m, 11.0)
    m = np.clip(m * 1.15, 0.0, 1.0)
    # 防止整片饱和：轻微保留结构
    return m


def sea_mask(plate, cg):
    h, w = plate.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    xn = xx / w
    yn = yy / h
    if cg == "cg03":
        r, g, b = plate[..., 0], plate[..., 1], plate[..., 2]
        color = ((b - r) > 0.16) & ((g - r) > 0.08) & (b > 0.55)
        prior = (xn < 0.44) & (yn > 0.42) & (yn < 0.94)
        core = (color & prior).astype(np.float32)
        grown = ndi.binary_dilation(core > 0.5, iterations=3).astype(np.float32)
        # 只保留左侧海域，别蔓延到天空
        grown *= smoothstep(0.46, 0.34, xn) * smoothstep(0.40, 0.47, yn) * (1.0 - smoothstep(0.92, 0.98, yn))
        m = blur(grown, 8.0)
        return np.clip(m, 0.0, 1.0)
    # CG01/02 没有海面，仅底部海平线之外无浪
    return np.zeros((h, w), dtype=np.float32)


def sun_mask(orig, cg):
    h, w = orig.shape[:2]
    lum = orig[..., 0] * 0.3 + orig[..., 1] * 0.59 + orig[..., 2] * 0.11
    lb = blur(lum, 18.0)
    region = lb[: int(h * 0.45), : int(w * 0.45)]
    iy, ix = np.unravel_index(np.argmax(region), region.shape)
    cx, cy = float(ix), float(iy)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d2 = (xx - cx) ** 2 + (yy - cy) ** 2
    m = np.exp(-d2 / (2.0 * 70.0 ** 2)) + 0.35 * np.exp(-d2 / (2.0 * 210.0 ** 2))
    print(f"  sun center=({cx:.0f},{cy:.0f})")
    return np.clip(m, 0.0, 1.0)


def weight_masks(kira, cg, layout):
    h, w = kira.shape[:2]
    r, g, b, a = kira[..., 0], kira[..., 1], kira[..., 2], kira[..., 3]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # 头发：蓝紫高饱和，排除皮肤/裙
    hair = ((b - r) > 0.20) & ((g - r) > 0.025) & (b > 0.66) & (r < 0.76)
    hair_f = hair.astype(np.float32)
    # 脸部五官保护框
    for p in layout["patches"]:
        if p["name"] in ("EyesClosed", "MouthRest"):
            m = 10
            x0, y0 = int(p["left"] - m), int(p["top"] - m)
            x1, y1 = int(p["left"] + p["width"] + m), int(p["top"] + p["height"] + m)
            hair_f[y0:y1, x0:x1] = 0.0
    face_box = next(p for p in layout["patches"] if p["name"] == "EyesClosed")
    fcx = face_box["left"] + face_box["width"] * 0.5
    fcy = face_box["top"] + face_box["height"] * 0.5
    rdist = np.sqrt((xx - fcx) ** 2 + (yy - fcy) ** 2)
    falloff = 0.16 + 0.84 * smoothstep(120.0, 360.0, rdist)
    hair_f = blur(hair_f, 5.0) * a * falloff
    hair_f = np.clip(hair_f * 0.95, 0.0, 1.0)
    # 裙摆：冷白偏蓝布料，限制在下半身区域
    if cg == "cg01":
        prior = smoothstep(1100, 1180, xx) * smoothstep(540, 620, yy)
    elif cg == "cg02":
        prior = smoothstep(1150, 1240, xx) * smoothstep(640, 720, yy)
    else:
        prior = smoothstep(1120, 1200, xx) * smoothstep(540, 620, yy)
    dress = ((b - r) > 0.09) & ((b - g) > 0.055) & ((g - r) < 0.045) & (r > 0.55) & (b > 0.72)
    dress_f = dress.astype(np.float32) * prior
    dress_f = blur(dress_f, 9.0) * a
    dress_f = np.clip(dress_f * 0.95, 0.0, 1.0)
    return hair_f, dress_f


def main():
    j = json.load(open(os.path.join(KIT, "Prologue.json"), encoding="utf-8"))
    # 资源拷贝
    for fn in ("Dive.wav", "ShoreLoop.wav", "Rise.wav", "Cloud.wav", "Dawn.wav"):
        shutil.copyfile(os.path.join(KIT, "Audio", fn), os.path.join(OUT, "Audio", fn))
    shutil.copyfile(os.path.join(KIT, "Prologue.json"), os.path.join(OUT, "Prologue.json"))
    shutil.copyfile(os.path.join(SRC, "_work", "PrologueKit", "PrologueVeil.shader"),
                    os.path.join(OUT, "Shaders", "PrologueVeil.shader"))

    for cg, fname in CGS.items():
        print("==", cg)
        orig = load_rgb(os.path.join(SRC, fname))
        kira = load_rgba(os.path.join(LAYERS, LNAME[cg], "Kira.png"))
        bg = load_rgb(os.path.join(LAYERS, LNAME[cg], "Background.png"))
        layout = json.load(open(os.path.join(LAYERS, LNAME[cg], "layout.json"), encoding="utf-8"))
        save_rgb(orig, cg + ".png")
        save_rgba(kira, cg + "_kira.png")
        plate, comp = clean_plate(orig, bg, kira)
        save_rgb(plate, cg + "_plate.png")
        small_jpg(comp, cg + "_comp.jpg", 640)
        # 眼嘴裁切
        for p in layout["patches"]:
            im = Image.open(os.path.join(LAYERS, LNAME[cg], p["name"] + ".png")).convert("RGBA")
            box = (p["left"], p["top"], p["left"] + p["width"], p["top"] + p["height"])
            crop = im.crop(box)
            nm = p["name"]
            key = {"EyesHalf": "eyes_half", "EyesClosed": "eyes_closed", "MouthRest": "mouth_rest",
                   "MouthSmall": "mouth_small", "MouthWide": "mouth_wide", "MouthRound": "mouth_round"}[nm]
            crop.save(os.path.join(OUT, f"{cg}_{key}.png"))
        # 遮罩
        cm = cloud_mask(plate, cg)
        sm = sea_mask(plate, cg)
        sun = sun_mask(orig, cg)
        mask = np.stack([cm, sm, sun], axis=-1)
        save_rgb(mask, cg + "_mask.png")
        ov = orig * (1.0 - 0.55 * cm[..., None] * np.array([1, 0.25, 0.25])) \
            * (1.0 - 0.55 * sm[..., None] * np.array([0.2, 0.9, 0.3])) \
            * (1.0 - 0.35 * sun[..., None] * np.array([0.3, 0.8, 1.0]))
        small_jpg(ov, cg + "_mask_overlay.jpg", 640)
        # 权重
        hair, dress = weight_masks(kira, cg, layout)
        wts = np.stack([hair, dress, np.zeros_like(hair)], axis=-1)
        save_rgb(wts, cg + "_weights.png")
        comp_w = comp.copy()
        comp_w = comp_w * (1.0 - 0.5 * hair[..., None] * np.array([1.0, 0.2, 0.2])) \
            * (1.0 - 0.5 * dress[..., None] * np.array([0.2, 0.9, 0.3]))
        small_jpg(comp_w, cg + "_weights_overlay.jpg", 640)
        print(f"  mask means cloud={cm.mean():.3f} sea={sm.mean():.3f} sun={sun.mean():.3f} "
              f"hair={hair[..., None].mean():.3f} dress={dress.mean():.3f}")
    print("done")


if __name__ == "__main__":
    main()
