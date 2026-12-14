"""Build MainMenu_Waterline layered assets from the reference paintings.

Input : G:/我的云端硬盘/11days-review/MainMenu_Waterline_20261214
Output: Assets/Waterline/Resources/Waterline
"""
import json
import os
import cv2
import numpy as np
from PIL import Image

SRC = r'G:/我的云端硬盘/11days-review/MainMenu_Waterline_20261214'
PROJ = r'D:/others/TapTapGameJam/11days_2'
OUT = os.path.join(PROJ, 'Assets', 'Waterline', 'Resources', 'Waterline')
TMP = os.path.join(PROJ, '_research_tmp', 'waterline_src')

W, H = 1671, 941
LINE = 491.0
PLATE_W, PLATE_H = 2560, 1080
K = PLATE_H / H

CHAR_CROP = (0, 250, W, 280)          # x, y, w, h
TITLE_CROP = (874, 52, 738, 212)      # margin around the extracted glyphs


def load(name):
    return np.asarray(Image.open(os.path.join(SRC, name + '.png')).convert('RGB'))[:H, :W]


def premultiply(rgb, alpha):
    a = alpha.astype(np.float32)[..., None] / 255.0
    out = rgb.astype(np.float32) * a
    return np.dstack([np.clip(out, 0, 255).astype(np.uint8), alpha])


def smoothstep(lo, hi, x):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def build_above_water_mask():
    b = load('02_NoUI')
    isnet_path = os.path.join(TMP, 'rembg', '02_isnet_soft.png')
    if not os.path.exists(isnet_path):
        from rembg import new_session, remove
        im = Image.open(os.path.join(SRC, '02_NoUI.png')).convert('RGB')
        remove(im, session=new_session('isnet-general-use'), post_process_mask=False).save(isnet_path)
    isnet = np.asarray(Image.open(isnet_path))[..., 3]
    isnet = isnet.astype(np.float32)[:, :W] / 255.0

    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    fade = 1.0 - smoothstep(LINE - 3, LINE + 15, yy)
    a = np.clip(isnet * fade, 0, 1)

    # 移除零星噪点
    core = (a > 0.22).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(core, 8)
    keep = np.zeros_like(core)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 28:
            keep[lab == i] = 1
    keep = cv2.dilate(keep, np.ones((5, 5), np.uint8)).astype(np.float32)
    a *= keep

    # 半透明裙褶里的洞：封闭区域补 0.3 的薄纱
    pad = 8
    solid = (a > 0.12).astype(np.uint8)
    padded = cv2.copyMakeBorder(solid, pad, pad, pad, pad, cv2.BORDER_CONSTANT, value=0)
    flood = padded.copy()
    ff_mask = np.zeros((flood.shape[0] + 2, flood.shape[1] + 2), np.uint8)
    cv2.floodFill(flood, ff_mask, (0, 0), 2)
    holes = ((flood == 0) & (padded == 0)).astype(np.uint8)[pad:-pad, pad:-pad]
    holes = cv2.GaussianBlur(holes.astype(np.float32), (0, 0), 2.0)
    a = np.maximum(a, holes * 0.30 * smoothstep(LINE + 6, LINE - 30, yy))
    return b, np.clip(a, 0, 1)


def title_alpha():
    """Full-size rembg alpha of the title glyphs."""
    crop_rgba = np.asarray(Image.open(os.path.join(TMP, 'rembg', 'title_crop_isnet.png')))
    gx, gy, gw, gh = TITLE_CROP
    sub = crop_rgba[gy:gy + gh, (gx - 800):(gx - 800) + gw]
    alpha = sub[..., 3].astype(np.float32) / 255.0
    m = (alpha > 0.024).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 12:
            keep[lab == i] = 1
    keep = cv2.dilate(keep, np.ones((3, 3), np.uint8))
    full = np.zeros((H, W), np.float32)
    full[gy:gy + gh, gx:gx + gw] = alpha * keep
    return full


def build_plate(b, a):
    # 03 补人物上方的洞
    c = load('03_Environment')
    gb = cv2.cvtColor(b, cv2.COLOR_RGB2GRAY)
    gc = cv2.cvtColor(c, cv2.COLOR_RGB2GRAY)
    s = 0.5
    warp = np.array([[1, 0, 0], [0, 1, 0]], np.float32)
    crit = (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 300, 1e-6)
    _, warp = cv2.findTransformECC(cv2.resize(gb, None, fx=s, fy=s), cv2.resize(gc, None, fx=s, fy=s),
                                   warp, cv2.MOTION_AFFINE, crit, None, 5)
    c_al = cv2.warpAffine(c, warp, (W, H), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP,
                          borderMode=cv2.BORDER_REFLECT)
    f = cv2.GaussianBlur((a > 0.02).astype(np.float32), (0, 0), 10)
    f = np.clip(f * 1.8, 0, 1)[..., None]
    plate = b.astype(np.float32) * (1 - f) + c_al.astype(np.float32) * f

    # 去掉烘焙水线亮带（人物跨线处保留）
    band = np.zeros((H, W), np.float32)
    y0, y1 = int(LINE) - 5, int(LINE) + 6
    band[y0:y1, :] = 1
    span = cv2.dilate((a > 0.15).astype(np.uint8), np.ones((13, 13), np.uint8)).astype(np.float32)
    band *= 1 - cv2.GaussianBlur(span, (0, 0), 3)
    top = plate[int(LINE) - 9:int(LINE) - 2].mean(axis=0)
    bot = plate[int(LINE) + 3:int(LINE) + 10].mean(axis=0)
    for y in range(y0, y1):
        t = (y - y0) / float(y1 - y0)
        row = top * (1 - t) + bot * t
        plate[y] = plate[y] * (1 - band[y][:, None]) + row * band[y][:, None]
    # 01 标题区多一层白色柔光，按差值补回底板
    t = load('01_Target').astype(np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    win = smoothstep(430, 300, yy) * smoothstep(500, 650, xx)
    valid = (title_alpha() < 0.03).astype(np.float32) * win
    wgt = cv2.GaussianBlur(valid, (0, 0), 30)
    add = cv2.GaussianBlur((t - plate) * valid[..., None], (0, 0), 30) / np.maximum(wgt, 1e-3)[..., None]
    plate += add * win[..., None] * (wgt > 0.05)[..., None]
    return np.clip(plate, 0, 255).astype(np.uint8)


def extend_wide(plate):
    up = cv2.resize(plate, (int(round(W * K)), PLATE_H), interpolation=cv2.INTER_LANCZOS4)
    uw, uh = up.shape[1], up.shape[0]
    x0 = (PLATE_W - uw) // 2
    wide = np.zeros((PLATE_H, PLATE_W, 3), np.uint8)
    wide[:, x0:x0 + uw] = up

    def side_strip(img, left, width=160):
        strip = img[:, :width] if left else img[:, -width:]
        strip = cv2.resize(strip, (x0, PLATE_H), interpolation=cv2.INTER_CUBIC)
        strip = strip[:, ::-1] if not left else strip[:, ::-1]
        return strip

    left = side_strip(up, True)
    right = side_strip(up, False)
    # 轻微模糊后与边缘混合，避免镜像硬缝
    left = cv2.GaussianBlur(left, (0, 0), 1.2)
    right = cv2.GaussianBlur(right, (0, 0), 1.2)
    blend = np.linspace(0.0, 1.0, x0).astype(np.float32)[None, :, None]
    edge = up[:, 0:1].astype(np.float32)
    wide[:, :x0] = (left.astype(np.float32) * blend + edge * (1 - blend))
    edge = up[:, -1:].astype(np.float32)
    wide[:, x0 + uw:] = (right.astype(np.float32) * blend[:, ::-1] + edge * (1 - blend[:, ::-1]))
    return wide


def build_flow_mask():
    mask = np.zeros((H, W, 3), np.float32)
    hair = [np.array([[0, 492], [240, 480], [470, 500], [565, 545], [565, 690], [470, 805],
                      [290, 840], [110, 842], [0, 820]], np.int32)]
    dress = [np.array([[790, 492], [990, 478], [1265, 500], [1320, 580], [1290, 690],
                       [1190, 810], [1040, 862], [900, 840], [838, 720], [806, 600]], np.int32)]
    legs = [np.array([[1170, 498], [1585, 488], [1595, 585], [1500, 655], [1365, 680],
                      [1248, 640], [1195, 565]], np.int32)]
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    depth = smoothstep(LINE + 8, LINE + 120, yy)
    for polys, ch, gain in [(hair, 0, 1.0), (dress, 1, 0.95), (legs, 2, 0.45)]:
        m = np.zeros((H, W), np.float32)
        cv2.fillPoly(m, polys, 1.0)
        m = cv2.GaussianBlur(m, (0, 0), 18)
        mask[..., ch] = m * depth * gain
    mask = cv2.GaussianBlur(mask, (0, 0), 8)
    # 扩到宽板尺寸
    up = cv2.resize(mask, (int(round(W * K)), PLATE_H), interpolation=cv2.INTER_LINEAR)
    wide = np.zeros((PLATE_H, PLATE_W, 3), np.float32)
    x0 = (PLATE_W - up.shape[1]) // 2
    wide[:, x0:x0 + up.shape[1]] = up
    return (np.clip(wide, 0, 1) * 255).astype(np.uint8)


def build_char_weights(a, b):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    w = np.zeros((H, W, 3), np.float32)

    hair_zone = np.zeros((H, W), np.float32)
    cv2.fillPoly(hair_zone, [np.array([[0, 478], [0, 285], [360, 285], [520, 330], [610, 395],
                                       [760, 430], [760, 478]], np.int32)], 1.0)
    face = np.zeros((H, W), np.float32)
    cv2.ellipse(face, (452, 368), (58, 82), 0, 0, 360, 1.0, -1)
    d_face = cv2.distanceTransform((1 - face).astype(np.uint8), cv2.DIST_L2, 5)
    hair_w = smoothstep(25, 190, d_face) * hair_zone

    dress_zone = np.zeros((H, W), np.float32)
    cv2.fillPoly(dress_zone, [np.array([[760, 360], [900, 350], [1110, 360], [1300, 385],
                                        [1330, 470], [1240, 500], [1000, 505], [820, 500],
                                        [760, 470]], np.int32)], 1.0)
    waist = np.zeros((H, W), np.float32)
    cv2.ellipse(waist, (960, 455), (120, 55), 0, 0, 360, 1.0, -1)
    d_waist = cv2.distanceTransform((1 - waist).astype(np.uint8), cv2.DIST_L2, 5)
    dress_w = smoothstep(20, 150, d_waist) * dress_zone * 0.85

    r, g, bb = [b[..., i].astype(np.float32) for i in range(3)]
    skin = ((r - g) >= 4) & ((bb - r) <= 6) & (r > 170)
    skin = cv2.GaussianBlur(skin.astype(np.float32), (0, 0), 4)
    hair_w *= (1 - skin * 0.92)
    dress_w *= (1 - skin * 0.92)
    legs_w = np.zeros((H, W), np.float32)

    w[..., 0] = np.clip(hair_w, 0, 1)
    w[..., 1] = np.clip(dress_w, 0, 1)
    w[..., 2] = np.clip(legs_w, 0, 1)
    w = cv2.GaussianBlur(w, (0, 0), 6)
    w *= (a > 0.01)[..., None]
    x, y, cw, ch = CHAR_CROP
    return (np.clip(w[y:y + ch, x:x + cw], 0, 1) * 255).astype(np.uint8)


def build_title(plate):
    """Cut the title from 01 with rembg alpha, keep original paint density."""
    crop_rgba = np.asarray(Image.open(os.path.join(TMP, 'rembg', 'title_crop_isnet.png')))
    gx, gy, gw, gh = TITLE_CROP
    x0, y0 = gx - 800, gy
    sub = crop_rgba[y0:y0 + gh, x0:x0 + gw]
    alpha = sub[..., 3].astype(np.float32) / 255.0
    m = (alpha > 0.024).astype(np.uint8)
    n, lab, stats, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = np.zeros_like(m)
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] >= 12:
            keep[lab == i] = 1
    keep = cv2.dilate(keep, np.ones((3, 3), np.uint8))
    alpha *= keep

    t = load('01_Target')[gy:gy + gh, gx:gx + gw]
    out = premultiply(t, (alpha * 255).astype(np.uint8))
    out[alpha < 0.01] = 0
    return out


def build_bubble_sprite():
    s = 64
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    d = np.sqrt((xx - s / 2 + 0.5) ** 2 + (yy - s / 2 + 0.5) ** 2)
    rim = np.exp(-((d - 23.5) ** 2) / 3.2)
    inner = np.exp(-(d * d) / (28.0 * 28.0)) * 0.06
    hi = np.exp(-(((xx - 24.0) ** 2 + (yy - 21.0) ** 2)) / 22.0) * 0.85
    alpha = np.clip(rim * 0.85 + inner + hi, 0, 1)
    out = np.zeros((s, s, 4), np.uint8)
    out[..., :3] = 255
    out[..., 3] = (alpha * 255).astype(np.uint8)
    return out


def build_dot_and_ring():
    s = 64
    yy, xx = np.mgrid[0:s, 0:s].astype(np.float32)
    d = np.sqrt((xx - s / 2 + 0.5) ** 2 + (yy - s / 2 + 0.5) ** 2) / (s / 2)
    dot = np.zeros((s, s, 4), np.uint8)
    dot[..., :3] = 255
    dot[..., 3] = (np.clip(1 - d, 0, 1) ** 2 * 255).astype(np.uint8)

    s2 = 256
    yy, xx = np.mgrid[0:s2, 0:s2].astype(np.float32)
    d = np.sqrt((xx - s2 / 2 + 0.5) ** 2 + (yy - s2 / 2 + 0.5) ** 2) / (s2 / 2)
    ring = np.zeros((s2, s2, 4), np.uint8)
    ring[..., :3] = 255
    ring[..., 3] = (np.exp(-((d - 0.82) ** 2) / 0.0025) * 255).astype(np.uint8)
    return dot, ring


def main():
    os.makedirs(OUT, exist_ok=True)
    b, a = build_above_water_mask()
    plate = build_plate(b, a)
    wide = extend_wide(plate)
    flow = build_flow_mask()
    weights = build_char_weights(a, b)
    title = build_title(plate)

    x, y, cw, ch = CHAR_CROP
    char = np.dstack([b[y:y + ch, x:x + cw], (a[y:y + ch, x:x + cw] * 255).astype(np.uint8)])
    char_pre = premultiply(char[..., :3], char[..., 3])

    Image.fromarray(wide).save(os.path.join(OUT, 'bg_wide.png'))
    Image.fromarray(char_pre).save(os.path.join(OUT, 'char_above.png'))
    Image.fromarray(weights).save(os.path.join(OUT, 'char_above_weights.png'))
    Image.fromarray(flow).save(os.path.join(OUT, 'flow_mask.png'))
    Image.fromarray(title).save(os.path.join(OUT, 'title.png'))
    dot, ring = build_dot_and_ring()
    bubble = build_bubble_sprite()
    Image.fromarray(dot).save(os.path.join(OUT, 'dot_soft.png'))
    Image.fromarray(ring).save(os.path.join(OUT, 'ring_soft.png'))
    Image.fromarray(bubble).save(os.path.join(OUT, 'bubble_small.png'))

    meta = {
        'source': {'w': W, 'h': H, 'lineY': LINE},
        'plate': {'w': PLATE_W, 'h': PLATE_H, 'scale': K, 'x0': (PLATE_W - int(round(W * K))) // 2},
        'char': {'x': x, 'y': y, 'w': cw, 'h': ch},
        'title': {'x': TITLE_CROP[0], 'y': TITLE_CROP[1], 'w': TITLE_CROP[2], 'h': TITLE_CROP[3]},
        'ui': {'continueY': 0.68, 'newGameY': 0.79, 'auxY': 0.89},
    }
    with open(os.path.join(OUT, 'geometry.json'), 'w', encoding='utf-8') as fh:
        json.dump(meta, fh, ensure_ascii=False, indent=2)
    print('written', OUT)
    print(json.dumps(meta, ensure_ascii=False))


if __name__ == '__main__':
    main()
