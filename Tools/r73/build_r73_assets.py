# -*- coding: utf-8 -*-
"""R7.3 aligned housing overlays: warp pack diff layers (01-19) onto official 1200 canvas, custom overlays for 20."""
import json, os, sys, numpy as np, cv2
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG = os.path.join(ROOT, "_r73work", "pkg", "Stages")
FIT = os.path.join(ROOT, "Tools", "r73", "align_fit.json")
ART01 = os.path.join(ROOT, "Assets", "Resources", "Day10R7", "art01_world_manifest.json")
OUT = os.path.join(ROOT, "Assets", "StreamingAssets", "Day10R7", "R73")
QA = os.path.join(ROOT, "_r73work", "qa")
STATES = ["warn", "hit1", "leak1", "hit2", "leak2", "open"]
W = H = 1200

MAP = {}
for i in range(1, 17):
    MAP[i] = (None, None)
MAP[17] = ("base_r54_blue_house", "Assets/Resources/R54/Sprites/r54_blue_house_6x6.png")
MAP[18] = ("base_r54_green_house", "Assets/Resources/R54/Sprites/r54_green_house_6x6.png")
MAP[19] = ("base_r54_garden_house", "Assets/Resources/R54/Sprites/r54_garden_house_8x8.png")
MAP[20] = ("base_ta_resident_02", "Assets/Art/TownArt/Sprite_Resident_02_01.png")


def load(p):
    return np.array(Image.open(p).convert("RGBA"))


def save_png(path, rgba):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    Image.fromarray(rgba, "RGBA").save(path)


def trim_alpha(rgba, thresh=1):
    ys, xs = np.where(rgba[:, :, 3] >= thresh)
    if len(xs) == 0:
        return None, None
    x0, x1, y0, y1 = int(xs.min()), int(xs.max()) + 1, int(ys.min()), int(ys.max()) + 1
    return rgba[y0:y1, x0:x1].copy(), [x0, y0, x1 - x0, y1 - y0]


# ---------------------------------------------------------------- houses 1-19: warp pack diff layers
def warp_layer(layer, fx, fy, M):
    """Warp straight-alpha layer crop placed at (fx,fy) in pack canvas into 1200 official canvas (premultiplied)."""
    a = layer[:, :, 3:4].astype(np.float32) / 255.0
    pm = np.concatenate([layer[:, :, :3].astype(np.float32) * a, layer[:, :, 3:4].astype(np.float32)], axis=2)
    M2 = M.copy()
    M2[0, 2] = M[0, 0] * fx + M[0, 1] * fy + M[0, 2]
    M2[1, 2] = M[1, 0] * fx + M[1, 1] * fy + M[1, 2]
    out = cv2.warpAffine(pm, M2, (W, H), flags=cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))
    al = np.clip(out[:, :, 3] / 255.0, 0, 1)
    rgb = np.where(al[:, :, None] > 1e-4, out[:, :, :3] / np.maximum(al[:, :, None], 1e-4), 0)
    a8 = np.clip(np.round(al * 255.0), 0, 255)
    a8[a8 < 6] = 0
    rgba = np.zeros((H, W, 4), np.uint8)
    rgba[:, :, :3] = np.clip(np.round(rgb), 0, 255).astype(np.uint8)
    rgba[:, :, 3] = a8.astype(np.uint8)
    rgba[rgba[:, :, 3] == 0] = 0
    return rgba


# ---------------------------------------------------------------- house 20: custom on official art
WARN_ROIS = [(660, 436, 710, 520), (428, 608, 485, 730), (512, 644, 580, 772), (596, 652, 660, 774),
             (704, 604, 764, 718), (598, 848, 661, 984), (698, 808, 766, 960), (426, 828, 490, 970)]


def recolor_red(off):
    out = off.copy()
    mask = np.zeros((H, W), bool)
    for (x0, y0, x1, y1) in WARN_ROIS:
        sub = off[y0:y1, x0:x1].astype(int)
        R0, G0, B0 = sub[:, :, 0], sub[:, :, 1], sub[:, :, 2]
        L0 = 0.3 * R0 + 0.45 * G0 + 0.25 * B0
        ok = (L0 > 50) & (B0 >= R0 - 5) & (B0 > 88) & ~((G0 > R0 + 16) & (B0 < G0))
        mask[y0:y1, x0:x1] |= ok
    px = off[mask].astype(np.float32)
    L = 0.3 * px[:, 0] + 0.45 * px[:, 1] + 0.25 * px[:, 2]
    t = np.clip((L - 35) / 200.0, 0, 1)
    c0 = np.array([84, 10, 16]); c1 = np.array([176, 26, 34]); c2 = np.array([230, 58, 50]); c3 = np.array([255, 190, 170])
    t1 = np.clip(t / 0.45, 0, 1); t2 = np.clip((t - 0.45) / 0.45, 0, 1); t3 = np.clip((t - 0.93) / 0.07, 0, 1)
    col = c0[None, :] * (1 - t1[:, None]) + c1[None, :] * t1[:, None]
    col = col * (1 - t2[:, None]) + c2[None, :] * t2[:, None]
    col = col * (1 - t3[:, None]) + c3[None, :] * t3[:, None]
    out[mask, :3] = np.clip(col, 0, 255).astype(np.uint8)
    out[mask, 3] = 255
    return out


def build_house20(off, pk, h):
    """Offline official #20 (blue tower): 6 overlays on official canvas; pack used only for door mask + blood pool source."""
    R, G, B = off[:, :, 0].astype(int), off[:, :, 1].astype(int), off[:, :, 2].astype(int)
    roi = np.zeros((H, W), bool); roi[842:1031, 508:579] = True
    mm = ((R > G + 7) & (B > G) & (R < 125) & (G < 75) & (B < 120) & roi).astype(np.uint8)
    mm = cv2.morphologyEx(mm, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    mm = cv2.morphologyEx(mm, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    mm = cv2.morphologyEx(mm, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    n, lab, st, cen = cv2.connectedComponentsWithStats(mm, 8)
    best = max(range(1, n), key=lambda i: st[i][4])
    dmask = lab == best
    dy, dx = np.where(dmask)
    dbox = [int(dx.min()), int(dy.min()), int(dx.max()), int(dy.max())]

    base = pk["base"]
    def asm(state):
        px = base.copy()
        fr = pk["frames"][state]
        L = load(os.path.join(PKG, fr["file"]))
        reg = px[fr["y"]:fr["y"] + fr["h"], fr["x"]:fr["x"] + fr["w"]]
        nz = L[:, :, 3] != 0
        reg[nz] = L[nz]
        return px

    def pool_patch(src_state, scale, center):
        x0, y0, x1, y1 = 242, 936, 390, 1016
        f = asm(src_state)[y0:y1, x0:x1]
        b = base[y0:y1, x0:x1]
        d = np.abs(f.astype(int) - b.astype(int)).max(axis=2) > 4
        patch = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
        patch[:, :, :3] = f[:, :, :3]
        patch[:, :, 3] = np.where(d, 255, 0)
        tw, th = max(1, int(round((x1 - x0) * scale))), max(1, int(round((y1 - y0) * scale)))
        s = cv2.resize(patch, (tw, th), interpolation=cv2.INTER_AREA)
        tx = int(round(center[0] - tw * 0.5))
        ty = int(round(center[1] - th * 0.5))
        return s, tx, ty

    def place(dst, s, tx, ty):
        th, tw = s.shape[:2]
        tx = min(max(0, tx), W - tw); ty = min(max(0, ty), H - th)
        reg = dst[ty:ty + th, tx:tx + tw]
        al = s[:, :, 3:4].astype(np.float32) / 255.0
        reg[:, :, :3] = (s[:, :, :3].astype(np.float32) * al + reg[:, :, :3].astype(np.float32) * (1 - al)).astype(np.uint8)
        return dst

    red = recolor_red(off)

    def knock(dx_, dy_):
        dst = red.copy()
        yy = (np.arange(H)[:, None] - 850) / 200.0
        dark = np.zeros_like(off)
        dark[:, :, 0] = np.clip(30 + 22 * yy, 24, 70); dark[:, :, 1] = 9
        dark[:, :, 2] = np.clip(20 + 14 * yy, 16, 48); dark[:, :, 3] = 255
        dst[dmask] = dark[dmask]
        ys2, xs2 = np.where(dmask); ty_, tx_ = ys2 + dy_, xs2 + dx_
        ok = (ty_ >= 0) & (ty_ < H) & (tx_ >= 0) & (tx_ < W)
        dst[ty_[ok], tx_[ok]] = off[ys2[ok], xs2[ok]]
        cov = np.zeros_like(dmask); cov[ty_[ok], tx_[ok]] = True
        gap = dmask & ~cov
        below = np.zeros_like(gap); below[:-1] = gap[1:]
        edge = gap & ~below
        if edge.any():
            dst[edge] = np.array([165, 26, 36, 255], dtype=np.uint8)
        return dst

    states = {"base": off, "warn": red, "hit1": knock(-4, -6), "hit2": knock(-7, -11)}
    s, tx, ty = pool_patch("leak2", 0.55, (538, 1030))
    states["leak1"] = place(red.copy(), s, tx, ty)
    s, tx, ty = pool_patch("leak2", 0.78, (538, 1034))
    states["leak2"] = place(red.copy(), s, tx, ty)
    # open: dark doorway gradient with red glow rising from threshold + larger pool spilling out
    dst = red.copy()
    yy = (np.arange(H)[:, None] - 845) / 185.0
    dark = np.zeros_like(off)
    dark[:, :, 0] = np.clip(10 + 26 * yy, 8, 60); dark[:, :, 1] = 8
    dark[:, :, 2] = np.clip(12 + 6 * yy, 8, 26); dark[:, :, 3] = 255
    dst[dmask] = dark[dmask]
    ys2, xs2 = np.where(dmask)
    glow = np.clip((ys2 - 935) / 95.0, 0, 1)
    gcol = np.stack([np.clip(20 + 104 * glow, 0, 255), np.clip(8 + 12 * glow, 0, 255), np.clip(14 + 10 * glow, 0, 255)], axis=1)
    dst[ys2, xs2, :3] = gcol.astype(np.uint8)
    s, tx, ty = pool_patch("leak2", 1.05, (538, 1036))
    dst = place(dst, s, tx, ty)
    states["open"] = dst
    door_x = (dbox[0] + dbox[2]) / 2.0
    door = [door_x / W, 1.0 - (dbox[3] + 1) / H]
    door_w = (dbox[2] - dbox[0] + 1) / W
    print("house20 leaf bbox", dbox, "door", door, "w", door_w)
    return states, {"dbox": dbox, "door": door, "doorW": door_w, "doors": [[door[0], door[1], door_w]]}


# ---------------------------------------------------------------- main
def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(QA, exist_ok=True)
    pkg = json.load(open(os.path.join(PKG, "manifest.json"), encoding="utf-8"))
    fit = json.load(open(FIT))
    art01 = json.load(open(ART01, encoding="utf-8"))["houses"]
    out = {"schema": "r73-houses-1", "base": "Day10R7/R73/houses", "houses": {}}
    metrics = {}
    comps = {}
    for i, h in enumerate(pkg["houses"], 1):
        key, off_rel = MAP[i]
        if key is None:
            key = h["id"]
            off_rel = "Assets/Resources/R59/Sprites/%s_o0.png" % key
        off = load(os.path.join(ROOT, off_rel))
        assert off.shape[0] == H and off.shape[1] == W, (key, off.shape)
        ys, xs = np.where(off[:, :, 3] > 10)
        body = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1]
        entry = {"idx": i, "body": body, "states": {}}
        states_img = {"base": off}
        if i <= 19:
            M = np.array(fit[str(i)]["M"], dtype=np.float64)
            doors = []
            for d in h["doors"]:
                px, py = d["x"] * h["width"], (1.0 - d["y"]) * h["height"]
                ox = M[0, 0] * px + M[0, 1] * py + M[0, 2]
                oy = M[1, 0] * px + M[1, 1] * py + M[1, 2]
                wpx = d["width"] * h["width"] * M[0, 0]
                doors.append([ox / W, 1.0 - oy / H, wpx / W])
            sock = art01.get(key, {}).get("sockets", {}).get("SE", {}).get("door", [0.5, 0.2])
            prim = min(doors, key=lambda d: abs(d[0] - sock[0]))
            entry["door"] = [prim[0], prim[1]]
            entry["doorW"] = prim[2]
            entry["doors"] = doors
            for st in STATES:
                fr = [f for f in h["frames"] if f["state"] == st][0]
                layer = load(os.path.join(PKG, fr["file"]))
                assert layer.shape[1] == fr["w"] and layer.shape[0] == fr["h"], (key, st, layer.shape)
                warped = warp_layer(layer, fr["x"], fr["y"], M)
                crop, rect = trim_alpha(warped)
                if crop is None:
                    entry["states"][st] = None
                    continue
                save_png(os.path.join(OUT, "houses", "%02d" % i, st + ".png"), crop)
                entry["states"][st] = rect
                comp = off.copy()
                reg = comp[rect[1]:rect[1] + rect[3], rect[0]:rect[0] + rect[2]]
                nz = crop[:, :, 3] != 0
                reg[nz] = crop[nz]
                states_img[st] = comp
        else:
            pk = {"base": load(os.path.join(PKG, h["base"])), "frames": {f["state"]: f for f in h["frames"]}}
            st_im, info = build_house20(off, pk, h)
            entry["door"] = info["door"]; entry["doorW"] = info["doorW"]; entry["doors"] = info["doors"]
            entry["_dbox"] = info["dbox"]
            for st in STATES:
                s = st_im[st]
                diff = (np.abs(s.astype(int) - off.astype(int)).max(axis=2) > 1) | ((s[:, :, 3] != 0) & (off[:, :, 3] == 0))
                ov = np.zeros((H, W, 4), np.uint8)
                ov[:, :, :3] = s[:, :, :3]
                ov[:, :, 3] = np.where(diff, 255, 0)
                crop, rect = trim_alpha(ov)
                if crop is None:
                    entry["states"][st] = None
                    continue
                save_png(os.path.join(OUT, "houses", "%02d" % i, st + ".png"), crop)
                entry["states"][st] = rect
                states_img[st] = s
        door = entry["door"]; dw = entry["doorW"]
        entry["flow"] = [door[0] * W - dw * W * 0.45, (1.0 - door[1]) * H - 4.0]
        entry["flowScale"] = round(min(0.40, max(0.14, dw * W * 2.2 / 627.0)), 4)
        comps[i] = (states_img, body)
        m = {"key": key, "body": body, "door": entry["door"], "doorW": entry["doorW"], "doors": entry["doors"],
             "flow": entry["flow"], "flowScale": entry["flowScale"], "states": {}}
        for st in STATES:
            rect = entry["states"][st]
            if rect is None:
                m["states"][st] = None; continue
            crop = load(os.path.join(OUT, "houses", "%02d" % i, st + ".png"))
            inside = off[rect[1]:rect[1] + rect[3], rect[0]:rect[0] + rect[2], 3] > 16
            nzp = crop[:, :, 3] != 0
            m["states"][st] = {"rect": rect, "px": int(nzp.sum()), "outFrac": round(float((nzp & ~inside).sum()) / max(1, int(nzp.sum())), 3)}
        metrics[key] = m
        out["houses"][key] = entry
    json.dump(out, open(os.path.join(OUT, "houses.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    json.dump(metrics, open(os.path.join(QA, "metrics.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    # QA contact sheets: 5 houses x 7 states, cropped to body
    cell = 280
    order = ["base"] + STATES
    keys = list(out["houses"].keys())
    for s0 in range(0, 20, 5):
        sheet = Image.new("RGB", (cell * len(order), cell * 5), (46, 48, 60))
        for r, i in enumerate(range(s0 + 1, s0 + 6)):
            states_img, body = comps[i]
            bx0 = max(0, body[0] - 30); by0 = max(0, body[1] - 30); bx1 = min(W, body[2] + 30); by1 = min(H, body[3] + 30)
            side = max(bx1 - bx0, by1 - by0)
            cx, cy = (bx0 + bx1) // 2, (by0 + by1) // 2
            x0 = max(0, min(W - side, cx - side // 2)); y0 = max(0, min(H - side, cy - side // 2))
            for c, st in enumerate(order):
                im = Image.fromarray(states_img[st][y0:y0 + side, x0:x0 + side]).resize((cell, cell), Image.LANCZOS)
                bg = Image.new("RGBA", (cell, cell), (46, 48, 60, 255)); bg.alpha_composite(im)
                sheet.paste(bg.convert("RGB"), (c * cell, r * cell))
        sheet.save(os.path.join(QA, "sheet_%02d_%02d.jpg" % (s0 + 1, s0 + 5)), quality=86)
    print("houses:", len(out["houses"]))
    for k, v in metrics.items():
        print(k, "body", v["body"], "door", [round(x, 4) for x in v["door"]], "flowS", v["flowScale"],
              " ".join("%s:%s" % (s[:4], (v["states"][s]["px"] if v["states"][s] else 0)) for s in STATES))


if __name__ == "__main__":
    main()
