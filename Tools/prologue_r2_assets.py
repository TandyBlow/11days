# R2 序章资源：干净底板/边缘去色/眼嘴贴片修复/权重与遮罩/UI 与立绘拷贝
# 用法: python -I -X utf8 Tools/prologue_r2_assets.py
import json
import os
import shutil

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

SRC = r"G:\我的云端硬盘\11days-review\Prologue_20261214"
R2 = os.path.join(SRC, r"R2_Dialogue_20261215\Dialogue_R2")
LAYERS = os.path.join(SRC, "_work", "KiraLayers", "Layers")
PROJ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJ, "Assets", "Prologue", "Resources", "Prologue")
CHECK = os.path.join(PROJ, "_simshots", "prologue", "r2", "assets_check")
os.makedirs(OUT, exist_ok=True)
os.makedirs(CHECK, exist_ok=True)

CGS = {"cg01": "CG01_Awake.png", "cg02": "CG02_Hand.png", "cg03": "CG03_Island.png"}
LNAME = {"cg01": "CG01", "cg02": "CG02", "cg03": "CG03"}
HAND_POLY = [(532, 665), (729, 610), (848, 670), (867, 755), (827, 868), (672, 930), (534, 904), (547, 832), (642, 711), (519, 700)]


def load_rgb(p):
    return np.asarray(Image.open(p).convert("RGB"), dtype=np.float32) / 255.0


def load_rgba(p):
    return np.asarray(Image.open(p).convert("RGBA"), dtype=np.float32) / 255.0


def save_rgb(arr, name, sub="", q=None):
    d = CHECK if sub == "check" else OUT
    os.makedirs(d, exist_ok=True)
    p = os.path.join(d, name)
    im = Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGB")
    if q:
        im.save(p, quality=q)
    else:
        im.save(p)


def save_rgba(arr, name, sub=""):
    d = CHECK if sub == "check" else OUT
    os.makedirs(d, exist_ok=True)
    Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(d, name))


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def blur(a, sigma):
    if a.ndim == 3:
        return np.stack([ndi.gaussian_filter(a[..., c], sigma) for c in range(a.shape[2])], axis=-1)
    return ndi.gaussian_filter(a, sigma)


def rgb_to_hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-5
    rm = m & (mx == r)
    gm = m & (mx == g) & ~rm
    bm = m & ~rm & ~gm
    h[rm] = ((g[rm] - b[rm]) / d[rm]) % 6.0
    h[gm] = (b[gm] - r[gm]) / d[gm] + 2.0
    h[bm] = (r[bm] - g[bm]) / d[bm] + 4.0
    h *= 60.0
    s = np.where(mx > 1e-5, d / np.maximum(mx, 1e-5), 0.0)
    return h, s, mx


def copy_r2_assets():
    for sub in ("UI", "Kira"):
        dst = os.path.join(OUT, sub)
        os.makedirs(dst, exist_ok=True)
        for fn in sorted(os.listdir(os.path.join(R2, sub))):
            if fn.lower().endswith(".png"):
                shutil.copyfile(os.path.join(R2, sub, fn), os.path.join(dst, fn))
    print("copied R2 UI/Kira")


def build_plate_band(orig, bg, alpha, band=32):
    outside = alpha <= 0.02
    idx = ndi.distance_transform_edt(~outside, return_distances=False, return_indices=True)
    near = orig[idx[0], idx[1]]
    dist_in = ndi.distance_transform_edt(~outside)
    band_mask = (~outside) & (dist_in <= band)
    fill = near.copy()
    # 边界内扩散出干净背景延展，避免把人物颜色带进底板
    for _ in range(90):
        acc = np.zeros_like(fill)
        cnt = np.zeros(alpha.shape, dtype=np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(fill, (dy, dx), axis=(0, 1))
            acc += sh
            cnt += 1.0
        upd = band_mask.copy()
        avg = acc / 4.0
        fill[upd] = fill[upd] * 0.35 + avg[upd] * 0.65
    plate = orig.copy()
    deep = (~outside) & (dist_in > band * 0.72)
    w_band = smoothstep(0.0, band * 0.72, dist_in)
    deep_mix = bg * w_band[..., None] + fill * (1.0 - w_band[..., None])
    plate = np.where((~outside)[..., None], deep_mix, orig)
    return plate, outside, dist_in


def clean_kira(orig, plate, kira, alpha_smooth=0.0):
    a = kira[..., 3].copy()
    rgb = orig.copy()
    band = (a > 0.02) & (a < 0.98)
    solid = a >= 0.9
    idx = ndi.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    bleed = orig[idx[0], idx[1]]
    f_solve = np.clip((orig - plate * (1.0 - a[..., None])) / np.maximum(a[..., None], 0.04), 0.0, 1.0)
    w = smoothstep(0.22, 0.55, a)[..., None]
    f = f_solve * w + bleed * (1.0 - w)
    rgb = np.where(band[..., None], f, rgb)
    # 透明区域也填充前景色，避免采样位移时双线性混入黑边
    vis = a > 0.02
    idx2 = ndi.distance_transform_edt(~vis, return_distances=False, return_indices=True)
    rgb = np.where(vis[..., None], rgb, rgb[idx2[0], idx2[1]])
    a = np.where(vis, a, 0.0)
    if alpha_smooth > 0:
        a2 = ndi.gaussian_filter(a, alpha_smooth)
        a = np.where((a > 0.02) & (a < 0.98), a2, a)
    out = np.zeros_like(kira)
    out[..., :3] = rgb
    out[..., 3] = a
    return out


def hair_mask(orig):
    h, s, v = rgb_to_hsv(orig)
    return (h > 215.0) & (h < 258.0) & (s > 0.14) & (s < 0.48) & (v > 0.55)


def restore_hair(orig, box, pm, pad=96):
    left, top, w, h = box
    full = np.zeros(orig.shape[:2], dtype=bool)
    full[top:top + h, left:left + w] = pm
    ys, xs = np.where(full)
    if len(xs) == 0:
        return np.zeros((h, w), dtype=np.float32)
    H, W = orig.shape[:2]
    y0, y1 = max(0, int(ys.min()) - pad), min(H, int(ys.max()) + pad)
    x0, x1 = max(0, int(xs.min()) - pad), min(W, int(xs.max()) + pad)
    sub = orig[y0:y1, x0:x1]
    pmw = full[y0:y1, x0:x1]
    hl = hair_mask(sub)
    grow = hl & ~pmw
    inner = hl & pmw
    # 只沿发丝从补丁外向内生长，避免整片头发被连通吞入
    for _ in range(72):
        nxt = ndi.binary_dilation(grow, structure=np.ones((3, 3))) & inner & ~grow
        if not nxt.any():
            break
        grow |= nxt
    keep = (grow & pmw).astype(np.uint8) * 255
    if keep.max() == 0:
        return np.zeros((h, w), dtype=np.float32)
    keep = ndi.binary_closing(keep > 0, structure=np.ones((3, 3)), iterations=1)
    keep = ndi.binary_dilation(keep, iterations=1)
    soft = ndi.gaussian_filter(keep.astype(np.float32), 0.9)
    soft = np.clip(soft * 1.2, 0.0, 1.0)
    out = np.zeros((h, w), dtype=np.float32)
    out[:, :] = soft[top - y0:top - y0 + h, left - x0:left - x0 + w]
    return out


def clean_patch_skin(rgb, pm, cores):
    h, w = pm.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    inside = np.zeros((h, w), dtype=bool)
    for (cx, cy, rx, ry) in cores:
        e = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        inside |= e < 0.95
    L = rgb @ np.array([0.3, 0.59, 0.11], dtype=np.float32)
    Lm = ndi.gaussian_filter(L, 1.2)
    L2 = ndi.gaussian_filter(L * L, 1.2)
    std = np.sqrt(np.maximum(L2 - Lm * Lm, 0.0))
    bad = pm & inside & (L > 0.40) & (std > 0.020)
    bad = ndi.binary_opening(bad, structure=np.ones((3, 3)))
    bad = ndi.binary_dilation(bad, structure=np.ones((3, 3)), iterations=2)
    bad &= pm & inside
    lab, n = ndi.label(bad)
    keep = np.zeros_like(bad)
    for i in range(1, n + 1):
        comp = lab == i
        if comp.sum() >= 12:
            keep |= comp
    if not keep.any():
        return rgb
    out = rgb.copy()
    src = pm & ~keep
    fixed = src.copy()
    out[~src] = 0.0
    for _ in range(260):
        acc = np.zeros_like(out)
        cnt = np.zeros((h, w), dtype=np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(out, (dy, dx), axis=(0, 1))
            cnt += np.roll(fixed, (dy, dx), axis=(0, 1)).astype(np.float32)
        upd = ~fixed & (cnt >= 1.0)
        if not upd.any():
            break
        out[upd] = acc[upd] / cnt[upd][..., None]
        fixed |= upd
    return out


def rebuild_patch(orig, patch_rgba, box, feather, cores=None, hair=True, clean=False, name=""):
    left, top, w, h = box
    o = orig[top:top + h, left:left + w]
    p = patch_rgba[top:top + h, left:left + w].copy()
    src_a = p[..., 3].copy()
    pm = src_a > 0.95
    if not pm.any():
        return p
    dist = ndi.distance_transform_edt(pm)
    rgb = p[..., :3].copy()
    if clean and cores and False:
        rgb = clean_patch_skin(rgb, pm, cores)
    a_src = smoothstep(0.82, 0.985, src_a)
    # 边界肤色偏移向补丁内部扩散，去除贴片色差
    ring = (dist > 0.5) & (dist <= 3.5)
    ho, so, vo = rgb_to_hsv(o)
    hp, sp, vp = rgb_to_hsv(rgb)
    skin_o = (ho > 252.0) & (ho < 295.0) & (so < 0.30) & (vo > 0.55)
    skin_p = (hp > 252.0) & (hp < 295.0) & (sp < 0.30) & (vp > 0.55)
    valid = ring & pm & skin_o & skin_p
    offv = np.zeros_like(rgb)
    if valid.sum() > 20:
        offv[valid] = np.clip(o[valid] - rgb[valid], -0.18, 0.18)
        idxn = ndi.distance_transform_edt(~valid, return_distances=False, return_indices=True)
        near = offv[idxn[0], idxn[1]]
        near = ndi.gaussian_filter(near, (7.0, 7.0, 0.0))
        fall = np.exp(-np.maximum(0.0, dist - 2.0) / 18.0)
        wgt = np.where(skin_p, 1.0, 0.0) * fall * (src_a > 0.9)
        rgb = np.clip(rgb + near * wgt[..., None], 0.0, 1.0)
    o_full = orig[top:top + h, left:left + w]
    a = a_src
    if hair:
        hs = restore_hair(orig, box, pm)
        if hs.mean() > 0.02:
            print(f"  patch {name} box {box} hair_cover={hs.mean():.3f}")
        rgb = rgb * (1.0 - hs[..., None]) + o_full * hs[..., None]
        a = np.maximum(a, hs)
    if cores:
        yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
        wc = np.zeros((h, w), dtype=np.float32)
        for (cx, cy, rx, ry) in cores:
            e = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
            wc = np.maximum(wc, smoothstep(1.06, 0.86, e))
        a = np.minimum(a, wc)
    a = np.where(a > 0.02, a, 0.0)
    out = np.zeros_like(p)
    out[..., :3] = rgb
    out[..., 3] = a
    return out


def weight_masks(orig, kira, cg, layout):
    a = kira[..., 3]
    h, w = a.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    hue, sat, val = rgb_to_hsv(np.where((a > 0.5)[..., None], orig, 0.5))
    hair = (hue > 205.0) & (hue < 257.0) & (sat > 0.15) & (sat < 0.68) & (val > 0.45) & (a > 0.5)
    hair_f = blur(hair.astype(np.float32), 4.0)
    face = layout["face"]
    fdist = np.sqrt((xx - face[0]) ** 2 + (yy - face[1]) ** 2)
    face_keep = smoothstep(face[2], face[3], fdist)
    hair_f *= face_keep
    for p in layout["patches"]:
        if p["name"] in ("EyesHalf", "EyesClosed"):
            m = 26
            x0, y0 = max(0, p["left"] - m), max(0, p["top"] - m)
            x1, y1 = min(w, p["left"] + p["width"] + m), min(h, p["top"] + p["height"] + m)
            hair_f[y0:y1, x0:x1] = 0.0
    if cg == "cg02":
        hand = np.zeros((h, w), dtype=np.float32)
        hand[560:941, 500:940] = 1.0
        hand = blur(hand, 26.0)
        hair_f *= 1.0 - np.clip(hand * 1.6, 0.0, 1.0)
    dist_edge = ndi.distance_transform_edt(a > 0.5)
    edge_fade = smoothstep(0.0, 2.0, dist_edge)
    hair_f = np.clip(hair_f * edge_fade * 0.92 * a, 0.0, 1.0)

    # 裙摆：冷白偏蓝布料 + 下摆渐变
    dress = ((orig[..., 2] - orig[..., 0]) > 0.09) & ((orig[..., 2] - orig[..., 1]) > 0.045) & \
            ((orig[..., 1] - orig[..., 0]) < 0.05) & (orig[..., 0] > 0.52) & (orig[..., 2] > 0.68)
    if cg == "cg01":
        prior = smoothstep(1080, 1200, xx) * smoothstep(520, 640, yy)
        y_lo, y_hi = 560.0, 900.0
    elif cg == "cg02":
        prior = smoothstep(1140, 1260, xx) * smoothstep(620, 730, yy)
        y_lo, y_hi = 650.0, 920.0
    else:
        prior = smoothstep(1080, 1200, xx) * smoothstep(520, 640, yy)
        y_lo, y_hi = 560.0, 900.0
    dress_f = dress.astype(np.float32) * prior
    hem = 0.35 + 0.65 * smoothstep(y_lo, y_hi, yy)
    dress_f = blur(dress_f, 9.0) * a * hem
    for p in layout["patches"]:
        if p["name"] == "MouthWide":
            m = 16
            dress_f[max(0, p["top"] - m):min(h, p["top"] + p["height"] + m),
                    max(0, p["left"] - m):min(w, p["left"] + p["width"] + m)] = 0.0
    if cg == "cg02":
        hand = np.zeros((h, w), dtype=np.float32)
        hand[560:941, 500:960] = 1.0
        hand = blur(hand, 30.0)
        dress_f *= 1.0 - np.clip(hand * 1.5, 0.0, 1.0)
    dress_f = np.clip(dress_f * edge_fade * 0.92, 0.0, 1.0)

    # 呼吸：胸肩区域
    if cg == "cg01":
        cx, cy, rx, ry = 1270.0, 560.0, 290.0, 240.0
        y0, y1 = 390.0, 860.0
    elif cg == "cg02":
        cx, cy, rx, ry = 1250.0, 590.0, 280.0, 250.0
        y0, y1 = 400.0, 900.0
    else:
        cx, cy, rx, ry = 1210.0, 520.0, 200.0, 190.0
        y0, y1 = 360.0, 740.0
    ell = 1.0 - smoothstep(0.72, 1.0, np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2))
    ell *= smoothstep(y0 - 40, y0 + 40, yy) * (1.0 - smoothstep(y1 - 40, y1 + 40, yy))
    breath = ell * face_keep * a
    if cg == "cg02":
        breath *= 1.0 - np.clip(hand * 1.5, 0.0, 1.0)
    breath = np.clip(blur(breath, 14.0) * 0.88, 0.0, 1.0)
    wts = np.stack([hair_f, dress_f, breath], axis=-1)
    if cg == "cg02":
        hm = Image.new("L", (w, h), 0)
        ImageDraw.Draw(hm).polygon(HAND_POLY, fill=255)
        hand_poly = ndi.binary_dilation(np.asarray(hm) > 127, iterations=14).astype(np.float32)
        hand_poly = ndi.gaussian_filter(hand_poly, 10.0)
        excl = 1.0 - np.clip(hand_poly * 1.4, 0.0, 1.0)
        wts *= excl[..., None]
    return wts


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
    return np.clip(m * 1.15, 0.0, 1.0)


def sea_mask(plate, cg):
    h, w = plate.shape[:2]
    if cg != "cg03":
        return np.zeros((h, w), dtype=np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    xn, yn = xx / w, yy / h
    r, g, b = plate[..., 0], plate[..., 1], plate[..., 2]
    color = ((b - r) > 0.16) & ((g - r) > 0.08) & (b > 0.55)
    prior = (xn < 0.44) & (yn > 0.42) & (yn < 0.94)
    core = (color & prior).astype(np.float32)
    grown = ndi.binary_dilation(core > 0.5, iterations=3).astype(np.float32)
    grown *= smoothstep(0.46, 0.34, xn) * smoothstep(0.40, 0.47, yn) * (1.0 - smoothstep(0.92, 0.98, yn))
    return np.clip(blur(grown, 8.0), 0.0, 1.0)


def sun_mask(orig):
    h, w = orig.shape[:2]
    lum = orig[..., 0] * 0.3 + orig[..., 1] * 0.59 + orig[..., 2] * 0.11
    lb = blur(lum, 18.0)
    region = lb[: int(h * 0.45), : int(w * 0.45)]
    iy, ix = np.unravel_index(np.argmax(region), region.shape)
    cx, cy = float(ix), float(iy)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d2 = (xx - cx) ** 2 + (yy - cy) ** 2
    m = np.exp(-d2 / (2.0 * 70.0 ** 2)) + 0.35 * np.exp(-d2 / (2.0 * 210.0 ** 2))
    return np.clip(m, 0.0, 1.0)


def patch_crops():
    return {
        "cg01": {"keep": [(0, 1, 2, 3)], "feather_eye": 2.5, "feather_mouth": 1.8,
                 "face": (1000.0, 340.0, 170.0, 320.0)},
        "cg02": {"keep": [], "feather_eye": 2.5, "feather_mouth": 1.8,
                 "face": (1035.0, 290.0, 160.0, 300.0)},
        "cg03": {"keep": [], "feather_eye": 2.0, "feather_mouth": 1.4,
                 "face": (1209.0, 247.0, 110.0, 230.0)},
    }


def process_cg(cg):
    cfg = patch_crops()[cg] if False else None
    params = {
        "cg01": dict(feather_eye=2.5, feather_mouth=1.8, face=(1000.0, 340.0, 170.0, 320.0),
                     eye_cores=[(138.0, 54.0, 40.0, 46.0), (46.0, 180.0, 44.0, 52.0)], eye_hair=False, eye_clean=True),
        "cg02": dict(feather_eye=2.5, feather_mouth=1.8, face=(1035.0, 290.0, 160.0, 300.0),
                     eye_cores=None, eye_hair=False, eye_clean=False),
        "cg03": dict(feather_eye=2.0, feather_mouth=1.4, face=(1209.0, 247.0, 110.0, 230.0),
                     eye_cores=None, eye_hair=False, eye_clean=False),
    }[cg]
    orig = load_rgb(os.path.join(SRC, CGS[cg]))
    d = os.path.join(LAYERS, LNAME[cg])
    kira = load_rgba(os.path.join(d, "Kira.png"))
    bg = load_rgb(os.path.join(d, "Background.png"))
    layout = json.load(open(os.path.join(d, "layout.json"), encoding="utf-8"))
    layout["face"] = params["face"]

    plate, outside, dist_in = build_plate_band(orig, bg, kira[..., 3])
    kira_clean = clean_kira(orig, plate, kira)
    comp = kira_clean[..., :3] * kira_clean[..., 3:4] + plate * (1.0 - kira_clean[..., 3:4])
    diff = np.abs(comp - orig)
    rim = (kira_clean[..., 3] > 0.02) & (kira_clean[..., 3] < 0.98)
    print(f"{cg} comp-orig mean={diff.mean():.5f} rim_mean={diff[rim].mean() if rim.any() else 0:.5f} "
          f"rim_p99={np.percentile(diff[rim], 99) if rim.any() else 0:.4f} max={diff.max():.4f}")

    save_rgb(orig, cg + ".png")
    save_rgb(plate, cg + "_plate.png")
    save_rgba(kira_clean, cg + "_kira.png")

    masks_out = {}
    for p in layout["patches"]:
        nm = p["name"]
        key = {"EyesHalf": "eyes_half", "EyesClosed": "eyes_closed", "MouthRest": "mouth_rest",
               "MouthSmall": "mouth_small", "MouthWide": "mouth_wide", "MouthRound": "mouth_round"}.get(nm)
        if key is None:
            continue
        im = load_rgba(os.path.join(d, nm + ".png"))
        box = (p["left"], p["top"], p["width"], p["height"])
        is_eye = nm.startswith("Eyes")
        fth = params["feather_eye"] if is_eye else params["feather_mouth"]
        out = rebuild_patch(orig, im, box, fth, cores=params["eye_cores"] if is_eye else None,
                            hair=params["eye_hair"] if is_eye else False,
                            clean=params["eye_clean"] if is_eye else False, name=nm)
        save_rgba(out, f"{cg}_{key}.png")
        masks_out[key] = out
        masks_out[key + "_pos"] = (p["left"], p["top"])
        # 检查图：合成在原始 CG 上
        chk = orig.copy()[p["top"]:p["top"] + p["height"], p["left"]:p["left"] + p["width"]]
        chk = out[..., :3] * out[..., 3:4] + chk * (1.0 - out[..., 3:4])
        masks_out[key + "_comp"] = chk

    wts = weight_masks(orig, kira_clean, cg, layout)
    save_rgb(wts, cg + "_weights.png")
    cm = cloud_mask(plate, cg)
    sm = sea_mask(plate, cg)
    sun = sun_mask(orig)
    save_rgb(np.stack([cm, sm, sun], axis=-1), cg + "_mask.png")
    print(f"  weights hair={wts[...,0].mean():.3f} skirt={wts[...,1].mean():.3f} breath={wts[...,2].mean():.3f}; "
          f"mask cloud={cm.mean():.3f} sea={sm.mean():.3f} sun={sun.mean():.3f}")

    # 检查图
    bg_im = Image.fromarray((comp * 255).astype(np.uint8), "RGB")
    bg_im.save(os.path.join(CHECK, cg + "_comp_clean.jpg"), quality=90)
    ov = orig * (1 - 0.45 * cm[..., None] * np.array([1, 0.25, 0.25])) \
             * (1 - 0.45 * sm[..., None] * np.array([0.2, 0.9, 0.3])) \
             * (1 - 0.30 * sun[..., None] * np.array([0.3, 0.8, 1.0]))
    save_rgb(ov, cg + "_mask_overlay.jpg", sub="check", q=88)
    wv = comp * (1 - 0.50 * wts[..., 0:1] * np.array([1.0, 0.2, 0.2])) \
             * (1 - 0.50 * wts[..., 1:2] * np.array([0.2, 0.9, 0.3])) \
             * (1 - 0.50 * wts[..., 2:3] * np.array([0.2, 0.4, 1.0]))
    save_rgb(wv, cg + "_weights_overlay.jpg", sub="check", q=88)
    # 运动露出测试：Kira 左右平移 3px 后的合成
    for dx in (-3, 3):
        sh = np.roll(kira_clean, dx, axis=1)
        if dx > 0:
            sh[:, :dx] = 0
        else:
            sh[:, dx:] = 0
        comp_m = sh[..., :3] * sh[..., 3:4] + plate * (1.0 - sh[..., 3:4])
        save_rgb(comp_m, f"{cg}_shift{dx:+d}.jpg", sub="check", q=90)
    return orig, plate, kira_clean, masks_out, {k: masks_out[k + "_pos"] for k in masks_out if not k.endswith("_pos") and not k.endswith("_comp")}


def make_check_sheets(results):
    boxes = {
        "cg01": {"eye": (880, 205, 1090, 470), "mouth": (1020, 340, 1140, 450)},
        "cg02": {"eye": (910, 165, 1160, 370), "mouth": (1040, 300, 1160, 405), "hand": (570, 570, 930, 870)},
        "cg03": {"eye": (1135, 185, 1285, 285), "mouth": (1185, 250, 1255, 310), "hair": (1330, 360, 1672, 700)},
    }
    for cg, (orig, plate, kira, masks, _pos) in results.items():
        # 眼嘴三态
        for kind, names in (("eye", ["EyesHalf", "EyesClosed"]), ("mouth", ["MouthRest", "MouthSmall", "MouthWide", "MouthRound"])):
            box = boxes[cg][kind]
            x0, y0, x1, y1 = box
            zoom = 3 if cg != "cg03" or kind == "mouth" else 4
            tiles = [("open", orig[y0:y1, x0:x1])]
            for nm in names:
                k = {"EyesHalf": "eyes_half", "EyesClosed": "eyes_closed", "MouthRest": "mouth_rest",
                     "MouthSmall": "mouth_small", "MouthWide": "mouth_wide", "MouthRound": "mouth_round"}[nm]
                if k + "_comp" in masks:
                    base = orig[y0:y1, x0:x1].copy()
                    pc = masks[k + "_comp"]
                    ph, pw = pc.shape[:2]
                    oy, ox = results[cg][4][k][0] - y0, results[cg][4][k][1] - x0
                    ys0, xs0 = max(0, oy), max(0, ox)
                    ys1, xs1 = min(base.shape[0], oy + ph), min(base.shape[1], ox + pw)
                    base[ys0:ys1, xs0:xs1] = pc[ys0 - oy:ys1 - oy, xs0 - ox:xs1 - ox]
                    tiles.append((nm, base))
            w = (x1 - x0) * zoom
            h = (y1 - y0) * zoom
            sheet = Image.new("RGB", (w * len(tiles), h + 18), (20, 20, 20))
            dr = ImageDraw.Draw(sheet)
            for i, (nm, arr) in enumerate(tiles):
                im = Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)
                dr.text((i * w + 4, 2), f"{cg} {nm}", fill=(255, 255, 120))
                sheet.paste(im, (i * w, 18))
            sheet.save(os.path.join(CHECK, f"check_{cg}_{kind}.jpg"), quality=92)
        # 边缘与运动露出
        for kind in ("hand", "hair"):
            if kind not in boxes[cg]:
                continue
            x0, y0, x1, y1 = boxes[cg][kind]
            zoom = 2
            w = (x1 - x0) * zoom
            h = (y1 - y0) * zoom
            tiles = [("orig", orig), ("comp_clean", None), ("shift-3", None), ("shift+3", None)]
            im0 = Image.open(os.path.join(CHECK, cg + "_comp_clean.jpg")).convert("RGB")
            im_m = Image.open(os.path.join(CHECK, cg + "_shift-3.jpg")).convert("RGB")
            im_p = Image.open(os.path.join(CHECK, cg + "_shift+3.jpg")).convert("RGB")
            ims = [Image.fromarray((orig[y0:y1, x0:x1] * 255).astype(np.uint8)),
                   im0.crop((x0, y0, x1, y1)), im_m.crop((x0, y0, x1, y1)), im_p.crop((x0, y0, x1, y1))]
            sheet = Image.new("RGB", (w * 4, h + 18), (20, 20, 20))
            dr = ImageDraw.Draw(sheet)
            for i, im in enumerate(ims):
                dr.text((i * w + 4, 2), f"{cg} {kind} {tiles[i][0]}", fill=(255, 255, 120))
                sheet.paste(im.resize((w, h), Image.LANCZOS), (i * w, 18))
            sheet.save(os.path.join(CHECK, f"check_{cg}_{kind}.jpg"), quality=92)
    print("check sheets written")


def main():
    copy_r2_assets()
    results = {}
    for cg in ("cg01", "cg02", "cg03"):
        print("==", cg)
        results[cg] = process_cg(cg)
    make_check_sheets(results)
    print("done")


if __name__ == "__main__":
    main()
