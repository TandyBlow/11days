# -*- coding: utf-8 -*-
"""R52 island plate: warp ESRGAN x4 concept-01 onto the hand_2x island canvas (5476x4740),
build sea/shore/foam masks, mirror-extended backdrop, and preview sheets."""
import json
import sys
from pathlib import Path
import numpy as np
import cv2
from PIL import Image

ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
OUT = ROOT / "_simshots/r52/island"
AUD = ROOT / "_simshots/r52/audit"

W, H = 5476, 4740
S = 0.9854451573010039
THETA = -0.5312100312461937
T = (75.95823843174285, 106.01753807547793)  # = 2 * t_handhalf * ... see align json: 2*handfull offset


def transform():
    r = np.deg2rad(THETA)
    a, b = S * np.cos(r), S * np.sin(r)
    return np.array([[a, -b, T[0]], [b, a, T[1]]], dtype=np.float64)


def sea_land_masks(rgb_bgr):
    hsv = cv2.cvtColor(rgb_bgr, cv2.COLOR_BGR2HSV)
    h, s, v = hsv[:, :, 0], hsv[:, :, 1], hsv[:, :, 2]
    b, g, r = rgb_bgr[:, :, 0].astype(np.int16), rgb_bgr[:, :, 1].astype(np.int16), rgb_bgr[:, :, 2].astype(np.int16)
    blue = ((h >= 84) & (h <= 132) & (s >= 55) & (v >= 70)) | ((b > r + 18) & (b > g - 6))
    bright = (v >= 185) & (s <= 80)
    sea = blue | bright
    sea_u8 = sea.astype(np.uint8)
    # remove tiny bright non-sea (rocks highlights) by requiring blue support nearby
    blue_near = cv2.dilate(blue.astype(np.uint8), np.ones((25, 25), np.uint8))
    sea_u8 = ((sea_u8 > 0) & (blue_near > 0)).astype(np.uint8)
    sea_u8 = cv2.morphologyEx(sea_u8, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    sea_u8 = cv2.morphologyEx(sea_u8, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    # keep sea connected to frame border
    n, lab = cv2.connectedComponents(sea_u8)
    border_labs = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]])))
    border_labs.discard(0)
    sea_conn = np.isin(lab, list(border_labs)).astype(np.uint8)
    land = 1 - sea_conn
    land = cv2.morphologyEx(land, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    # largest land component only
    n2, lab2, stats, _ = cv2.connectedComponentsWithStats(land, 8)
    if n2 > 1:
        best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
        land = (lab2 == best).astype(np.uint8)
    sea = (1 - land).astype(np.uint8)
    return sea, land


def build_masks(scale=4, out_w=None, out_h=None):
    ref = cv2.imread(str(OUT / "ref01.png"))
    sea, land = sea_land_masks(ref)
    dist_land = cv2.distanceTransform((1 - land).astype(np.uint8), cv2.DIST_L2, 5)  # sea dist to land
    dist_sea = cv2.distanceTransform(land, cv2.DIST_L2, 5)
    shore_band = ((dist_land > 0) & (dist_land < 55) & (dist_sea < 40)).astype(np.uint8)
    # foam: bright low-sat sea pixels (streaks/foam)
    hsv = cv2.cvtColor(ref, cv2.COLOR_BGR2HSV)
    v, s = hsv[:, :, 2], hsv[:, :, 1]
    foam = ((sea > 0) & (v >= 200) & (s <= 90)).astype(np.uint8)
    foam = cv2.morphologyEx(foam, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))
    open_sea = ((sea > 0) & (dist_land >= 55)).astype(np.uint8)
    shore_prox = np.clip(1.0 - dist_land / 160.0, 0, 1)
    shore_prox[land > 0] = 0
    r = cv2.resize(open_sea * 255, (ref.shape[1], ref.shape[0]))
    g = cv2.resize((shore_prox * 255).astype(np.uint8), (ref.shape[1], ref.shape[0]))
    b = foam * 255
    a = land * 255
    m = np.dstack([r, g, b, a])
    return m


def make_backdrop_quilt(plate, mask, out_w=2738, out_h=2370, P=176, O=60, K=18, seed=7):
    """Tile sea-only patches from the plate into a 54.8x47.4 world ocean backdrop."""
    small = cv2.resize(plate, (W // 4, H // 4), interpolation=cv2.INTER_AREA)  # 50 px/world
    land = (cv2.resize(mask[:, :, 3], (W // 4, H // 4), interpolation=cv2.INTER_AREA) > 30).astype(np.uint8)
    land = cv2.dilate(land, np.ones((15, 15), np.uint8))
    ok = (1 - land).astype(np.uint8)
    ii = cv2.integral(ok)
    rng = np.random.RandomState(seed)
    sh, sw = small.shape[:2]
    cands = []
    tries = 0
    while len(cands) < 400 and tries < 40000:
        tries += 1
        x = rng.randint(0, sw - P)
        y = rng.randint(0, sh - P)
        s = ii[y + P, x + P] - ii[y, x + P] - ii[y + P, x] + ii[y, x]
        if s == P * P:
            cands.append((x, y))
    if len(cands) < 8:
        raise RuntimeError("not enough sea-only patches")
    pool = small
    step = P - O
    ramp = (0.5 - 0.5 * np.cos(np.linspace(0, np.pi, O))).astype(np.float32)[None, :]
    ramp_y = ramp.T
    out = np.zeros((out_h + P, out_w + P, 3), np.float32)
    filled = np.zeros((out_h + P, out_w + P), bool)
    for gy in range(0, out_h, step):
        for gx in range(0, out_w, step):
            pick = None
            best = 1e18
            for _ in range(K):
                ci = rng.randint(0, len(cands))
                x, y = cands[ci]
                patch = pool[y:y + P, x:x + P].astype(np.float32)
                cost = 0.0
                if gx > 0 and filled[gy + O // 2, gx + 2]:
                    cost += float(np.abs(patch[:, :O] - out[gy:gy + P, gx:gx + O]).mean())
                if gy > 0 and filled[gy + 2, gx + O // 2]:
                    cost += float(np.abs(patch[:O, :] - out[gy:gy + O, gx:gx + P]).mean())
                if cost < best:
                    best = cost
                    pick = (patch, ci)
            patch = pick[0]
            w = np.ones((P, P), np.float32)
            if gx > 0:
                w[:, :O] *= ramp
            if gy > 0:
                w[:O, :] *= ramp_y
            w3 = w[:, :, None]
            region = out[gy:gy + P, gx:gx + P]
            out[gy:gy + P, gx:gx + P] = patch * w3 + region * (1 - w3)
            filled[gy:gy + P, gx:gx + P] = True
    out = np.clip(out[:out_h, :out_w], 0, 255).astype(np.uint8)
    # slight softening to hide patch texture boundaries at far zoom
    out = cv2.GaussianBlur(out, (0, 0), 0.6)
    return out


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    x4 = cv2.imread(str(OUT / "c01_x4_anime.png"))
    M = transform()
    plate = cv2.warpAffine(x4, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT_101)
    cv2.imwrite(str(OUT / "island_r52_plate.png"), plate)

    # masks in concept space → warp to plate space at quarter res
    m01 = build_masks()
    mw, mh = W // 4, H // 4
    Ms = M.copy()
    Ms[0, 2], Ms[1, 2] = M[0, 2] / 4.0, M[1, 2] / 4.0
    mask = cv2.warpAffine(m01, Ms, (mw, mh), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    cv2.imwrite(str(OUT / "island_r52_mask.png"), mask)

    backdrop = make_backdrop_quilt(plate, mask)
    cv2.imwrite(str(OUT / "island_r52_backdrop.png"), backdrop)

    # registration check against hand alpha
    hand = cv2.imread(str(ROOT / "Assets/Resources/IslandR21/island_hand.png"), cv2.IMREAD_UNCHANGED)
    ha = cv2.resize(hand[:, :, 3], (W // 2, H // 2), interpolation=cv2.INTER_AREA) > 128
    land_p = cv2.resize(mask[:, :, 3], (W // 2, H // 2), interpolation=cv2.INTER_AREA) > 128
    inter = np.logical_and(ha, land_p).sum()
    union = np.logical_or(ha, land_p).sum()
    iou = float(inter) / float(union)
    print("hand-land IoU:", round(iou, 4))

    # previews
    pv = OUT / "preview"
    pv.mkdir(exist_ok=True)
    Image.fromarray(cv2.cvtColor(cv2.resize(plate, (W // 4, H // 4), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)).save(pv / "plate_quarter.jpg", quality=90)
    Image.fromarray(cv2.cvtColor(cv2.resize(backdrop, (W // 4, H // 4), interpolation=cv2.INTER_AREA), cv2.COLOR_BGR2RGB)).save(pv / "backdrop_quarter.jpg", quality=90)
    mm = cv2.resize(mask, (W // 4, H // 4))
    Image.fromarray(cv2.cvtColor(mm, cv2.COLOR_BGRA2RGBA), "RGBA").save(pv / "mask_quarter.png")
    # blend check: hand alpha edge (red) over plate
    ov = cv2.resize(plate, (W // 2, H // 2))
    edge = cv2.morphologyEx(ha.astype(np.uint8) * 255, cv2.MORPH_GRADIENT, np.ones((5, 5), np.uint8)) > 0
    ov[edge] = (0, 0, 255)
    Image.fromarray(cv2.cvtColor(cv2.resize(ov, (W // 4, H // 4)), cv2.COLOR_BGR2RGB)).save(pv / "reg_check.jpg", quality=88)
    # 1:1 crop zoom for quality check (center grass + top cliffs + right shore)
    for name, (cx, cy) in {"crop_center": (0.5, 0.55), "crop_topleft": (0.28, 0.2), "crop_right": (0.8, 0.55), "crop_bottom": (0.5, 0.82)}.items():
        x, y = int(W * cx), int(H * cy)
        c = plate[max(0, y - 500):y + 500, max(0, x - 700):x + 700]
        Image.fromarray(cv2.cvtColor(c, cv2.COLOR_BGR2RGB)).save(pv / (name + ".jpg"), quality=90)
    with open(OUT / "island_build_info.json", "w", encoding="utf-8") as f:
        json.dump({"size": [W, H], "s": S, "theta_deg": THETA, "t": T, "hand_iou": iou,
                   "mask_size": [mw, mh], "backdrop_size": [W // 2, H // 2]}, f, indent=1)
    print("done")


if __name__ == "__main__":
    main()
