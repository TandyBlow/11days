"""R2 assets: wide plate from 06/07, motion maps, flow mask v2.

Run: Tools/.venv/Scripts/python.exe Tools/waterline_r2_assets.py
"""
import importlib.util
import json
import os

import cv2
import numpy as np
from PIL import Image

PROJ = r'D:/others/TapTapGameJam/11days_2'
SRC = r'G:/我的云端硬盘/11days-review/MainMenu_Waterline_20261214'
R2 = os.path.join(SRC, 'R2_Waterline_20261214')
OUT = os.path.join(PROJ, 'Assets', 'Waterline', 'Resources', 'Waterline')
INSPECT = os.path.join(PROJ, '_simshots', 'waterline_r2', 'inspect')

spec = importlib.util.spec_from_file_location('wl1', os.path.join(PROJ, 'Tools', 'waterline_build_assets.py'))
wl1 = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wl1)

W, H = 1671, 941
LINE = 491.0
PLATE_W, PLATE_H = 2560, 1080
K = PLATE_H / H
X0 = (PLATE_W - int(round(W * K))) // 2
CHAR_CROP = (0, 250, W, 280)
TITLE_CROP = (874, 52, 738, 212)


def load_wide(name):
    return np.asarray(Image.open(os.path.join(R2, name + '.png')).convert('RGB'))[:PLATE_H, :PLATE_W]


def upscale_alpha(a):
    up = cv2.resize(a, (int(round(W * K)), PLATE_H), interpolation=cv2.INTER_LINEAR)
    full = np.zeros((PLATE_H, PLATE_W), np.float32)
    full[:, X0:X0 + up.shape[1]] = up
    return full


def build_plate():
    plate = load_wide('06_NoUI_2560x1080').astype(np.float32)
    empty = load_wide('07_Empty_2560x1080').astype(np.float32)
    _, a = wl1.build_above_water_mask()
    a_wide = upscale_alpha(a)

    # 人物上方用 07 空景填洞，羽毛压紧，减少补丁边
    f = cv2.GaussianBlur((a_wide > 0.01).astype(np.float32), (0, 0), 5)
    f = np.clip(f * 1.25, 0, 1)[..., None]
    plate = plate * (1 - f) + empty * f

    # 去掉烘焙水线亮带；跨人物处保留
    y0, y1 = 556, 573
    band = np.zeros((PLATE_H, PLATE_W), np.float32)
    band[y0:y1, :] = 1
    span = cv2.dilate((a_wide > 0.15).astype(np.uint8), np.ones((29, 29), np.uint8)).astype(np.float32)
    band *= 1 - cv2.GaussianBlur(span, (0, 0), 7)
    top = plate[y0 - 10:y0 - 3].mean(axis=0)
    bot = plate[y1 + 3:y1 + 10].mean(axis=0)
    for y in range(y0, y1):
        t = (y - y0) / float(y1 - y0)
        row = top * (1 - t) + bot * t
        plate[y] = plate[y] * (1 - band[y][:, None]) + row * band[y][:, None]
    return np.clip(plate, 0, 255).astype(np.uint8), a, a_wide


def noise(x, y, f1, f2, ph=0.0):
    v = 0.5 + 0.35 * np.sin(x * f1 + y * f2 * 0.6 + ph) + 0.15 * np.sin(x * f1 * 2.7 - y * f2 + ph * 1.7)
    return np.clip(v, 0, 1)


def build_motion(a, b):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    face = np.zeros((H, W), np.float32)
    cv2.ellipse(face, (452, 368), (58, 82), 0, 0, 360, 1.0, -1)
    d_face = cv2.distanceTransform((1 - face).astype(np.uint8), cv2.DIST_L2, 5)

    breath = np.zeros((H, W), np.float32)
    cv2.ellipse(breath, (650, 462), (150, 76), 0, 0, 360, 1.0, -1)
    breath = cv2.GaussianBlur(breath, (0, 0), 30)
    breath *= wl1.smoothstep(18, 55, d_face)

    lean = wl1.smoothstep(980, 430, xx) * 0.9
    lean *= wl1.smoothstep(LINE + 30, LINE - 10, yy)

    hair_ph = noise(xx, yy, 0.020, 0.034, 0.4)
    skirt_ph = noise(xx, yy, 0.016, 0.045, 2.3)
    leg_ph = noise(xx, yy, 0.024, 0.020, 4.1)

    w = np.zeros((H, W, 3), np.float32)
    hair_zone = np.zeros((H, W), np.float32)
    cv2.fillPoly(hair_zone, [np.array([[0, 478], [0, 285], [360, 285], [520, 330], [610, 395],
                                       [760, 430], [760, 478]], np.int32)], 1.0)
    cv2.fillPoly(hair_zone, [np.array([[700, 300], [980, 335], [1090, 385], [1080, 455],
                                       [950, 482], [760, 478]], np.int32)], 0.55)
    hair_w = wl1.smoothstep(25, 190, d_face) * hair_zone

    dress_zone = np.zeros((H, W), np.float32)
    cv2.fillPoly(dress_zone, [np.array([[760, 360], [900, 350], [1110, 360], [1300, 385],
                                        [1350, 470], [1250, 505], [1000, 510], [820, 505],
                                        [760, 470]], np.int32)], 1.0)
    waist = np.zeros((H, W), np.float32)
    cv2.ellipse(waist, (960, 455), (120, 55), 0, 0, 360, 1.0, -1)
    d_waist = cv2.distanceTransform((1 - waist).astype(np.uint8), cv2.DIST_L2, 5)
    skirt_w = wl1.smoothstep(20, 150, d_waist) * dress_zone * 0.85

    legs_zone = np.zeros((H, W), np.float32)
    cv2.fillPoly(legs_zone, [np.array([[1300, 390], [1671, 420], [1671, 530], [1400, 530],
                                       [1320, 490]], np.int32)], 1.0)
    legs_w = wl1.smoothstep(1260, 1580, xx) * legs_zone * 0.9

    r, g, bb = [b[..., i].astype(np.float32) for i in range(3)]
    skin = ((r - g) >= 4) & ((bb - r) <= 6) & (r > 170)
    skin = cv2.GaussianBlur(skin.astype(np.float32), (0, 0), 4)
    hair_w *= (1 - skin * 0.92)
    skirt_w *= (1 - skin * 0.92)
    legs_w *= (1 - skin * 0.35)

    w[..., 0] = np.clip(hair_w, 0, 1)
    w[..., 1] = np.clip(skirt_w, 0, 1)
    w[..., 2] = np.clip(legs_w, 0, 1)
    w = cv2.GaussianBlur(w, (0, 0), 6)
    w *= (a > 0.01)[..., None]

    motion = np.zeros((H, W, 3), np.float32)
    motion[..., 0] = np.clip(lean * (a > 0.01), 0, 1)
    motion[..., 1] = np.clip(hair_ph * (hair_w > 0.02), 0, 1)
    motion[..., 2] = np.clip(skirt_ph * (skirt_w > 0.02), 0, 1)

    x, y, cw, ch = CHAR_CROP
    out_w = (np.clip(w[y:y + ch, x:x + cw], 0, 1))
    out_m = np.zeros((ch, cw, 4), np.float32)
    out_m[..., 0] = np.clip(breath[y:y + ch, x:x + cw], 0, 1)
    out_m[..., 1] = motion[y:y + ch, x:x + cw, 0]
    out_m[..., 2] = motion[y:y + ch, x:x + cw, 1]
    out_m[..., 3] = motion[y:y + ch, x:x + cw, 2]
    return out_w, out_m, w


def build_flow():
    mask = np.zeros((H, W, 3), np.float32)
    hair = [np.array([[0, 492], [240, 480], [470, 500], [565, 545], [565, 690], [470, 805],
                      [290, 840], [110, 842], [0, 820]], np.int32)]
    dress = [np.array([[790, 492], [990, 478], [1265, 500], [1320, 580], [1290, 690],
                       [1190, 810], [1040, 862], [900, 840], [838, 720], [806, 600]], np.int32)]
    legs = [np.array([[1170, 498], [1585, 488], [1620, 585], [1540, 700], [1365, 730],
                      [1248, 660], [1195, 565]], np.int32)]
    yy = np.mgrid[0:H, 0:W][0].astype(np.float32)
    depth = wl1.smoothstep(LINE + 8, LINE + 120, yy)
    for polys, ch, gain in [(hair, 0, 0.8), (dress, 1, 0.8), (legs, 2, 0.95)]:
        m = np.zeros((H, W), np.float32)
        cv2.fillPoly(m, polys, 1.0)
        m = cv2.GaussianBlur(m, (0, 0), 18)
        mask[..., ch] = m * depth * gain
    mask = cv2.GaussianBlur(mask, (0, 0), 8)
    up = cv2.resize(mask, (int(round(W * K)), PLATE_H), interpolation=cv2.INTER_LINEAR)
    wide = np.zeros((PLATE_H, PLATE_W, 3), np.float32)
    wide[:, X0:X0 + up.shape[1]] = up
    return (np.clip(wide, 0, 1) * 255).astype(np.uint8)


def compose_preview(plate, a):
    """1920 16:9 preview with char + title composited."""
    plate_img = Image.fromarray(plate).convert('RGBA')
    x, y, cw, ch = CHAR_CROP
    char = np.asarray(Image.open(os.path.join(OUT, 'char_above.png')).convert('RGBA'))
    char_img = Image.fromarray(char).resize((int(round(cw * K)), int(round(ch * K))), Image.LANCZOS)
    title = Image.open(os.path.join(OUT, 'title.png')).convert('RGBA')
    title_img = title.resize((int(round(TITLE_CROP[2] * K)), int(round(TITLE_CROP[3] * K))), Image.LANCZOS)
    wide = plate_img.copy()
    wide.alpha_composite(char_img, (X0, int(round(y * K))))
    tx = int(round((X0 + TITLE_CROP[0] * K)))
    ty = int(round(TITLE_CROP[1] * K))
    wide.alpha_composite(title_img, (tx, ty))
    wide.convert('RGB').save(os.path.join(INSPECT, 'sim_wide.png'))
    crop = wide.crop((X0, 0, X0 + int(round(W * K)), PLATE_H))
    crop.convert('RGB').save(os.path.join(INSPECT, 'sim_16x9.png'))
    face = wide.crop((X0 + 250, 200, X0 + 1000, 650))
    face.convert('RGB').save(os.path.join(INSPECT, 'sim_face.png'))


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(INSPECT, exist_ok=True)
    plate, a, a_wide = build_plate()
    weights, motion, _ = build_motion(a, wl1.load('02_NoUI'))
    flow = build_flow()

    x, y, cw, ch = CHAR_CROP
    b, a2 = wl1.build_above_water_mask()
    char = np.dstack([b[y:y + ch, x:x + cw], (a2[y:y + ch, x:x + cw] * 255).astype(np.uint8)])
    char_pre = wl1.premultiply(char[..., :3], char[..., 3])

    Image.fromarray(plate).save(os.path.join(OUT, 'bg_wide.png'))
    Image.fromarray(char_pre).save(os.path.join(OUT, 'char_above.png'))
    Image.fromarray((weights * 255).astype(np.uint8)).save(os.path.join(OUT, 'char_above_weights.png'))
    Image.fromarray((motion * 255).astype(np.uint8)).save(os.path.join(OUT, 'char_motion.png'))
    Image.fromarray(flow).save(os.path.join(OUT, 'flow_mask.png'))
    Image.fromarray(wl1.build_title(plate)).save(os.path.join(OUT, 'title.png'))
    dot, ring = wl1.build_dot_and_ring()
    Image.fromarray(dot).save(os.path.join(OUT, 'dot_soft.png'))
    Image.fromarray(ring).save(os.path.join(OUT, 'ring_soft.png'))
    Image.fromarray(wl1.build_bubble_sprite()).save(os.path.join(OUT, 'bubble_small.png'))

    # 权重可视化
    vis = np.zeros((ch, cw, 3), np.uint8)
    vis[..., 0] = (weights[..., 0] * 255).astype(np.uint8)
    vis[..., 1] = (weights[..., 1] * 255).astype(np.uint8)
    vis[..., 2] = (weights[..., 2] * 255).astype(np.uint8)
    Image.fromarray(vis).save(os.path.join(INSPECT, 'weights_rgb.png'))
    mo = np.zeros((ch, cw, 3), np.uint8)
    mo[..., 0] = (motion[..., 0] * 255).astype(np.uint8)
    mo[..., 1] = (motion[..., 1] * 255).astype(np.uint8)
    mo[..., 2] = (motion[..., 2] * 255).astype(np.uint8)
    Image.fromarray(mo).save(os.path.join(INSPECT, 'motion_rgb.png'))
    compose_preview(plate, a)

    meta = {
        'source': {'w': W, 'h': H, 'lineY': LINE},
        'plate': {'w': PLATE_W, 'h': PLATE_H, 'scale': K, 'x0': X0},
        'char': {'x': x, 'y': y, 'w': cw, 'h': ch},
        'title': {'x': TITLE_CROP[0], 'y': TITLE_CROP[1], 'w': TITLE_CROP[2], 'h': TITLE_CROP[3]},
        'ui': {'continueY': 0.68, 'newGameY': 0.79, 'auxY': 0.89},
    }
    with open(os.path.join(OUT, 'geometry.json'), 'w', encoding='utf-8') as fh:
        json.dump(meta, fh, ensure_ascii=False, indent=2)
    print('written', OUT)


if __name__ == '__main__':
    main()
