# -*- coding: utf-8 -*-
"""Python preview: simulate R57 road tiles in a real R56 layout at the R56 camera (fast look-dev)."""
import sys, json, re, glob, math
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from PIL import Image
from config import ROOT, SRC_WORK, TEX_DIR, ROAD_DIR, OV_DIR, MASK_DIR, OV_MASK_DIR, PX_CELL, HY_CELL, CX, CY, W, H, PAD

EX = (0.1414, 0.0707)
EY = (-0.1414, 0.0707)
ORIGIN = (-0.1966, -0.3967)
GRASS = np.array([146, 172, 64], np.float32)

ROAD_DIR = ROOT / "Assets/Resources/R57/Road"
ROAD_MASK = ROOT / "Assets/Resources/R57/RoadMasks"
OV_DIR = ROOT / "Assets/Resources/R57/Overlays"
OV_MASK = ROOT / "Assets/Resources/R57/OverlayMasks"


def load_sizes():
    m = {}
    for pat in ["Assets/Resources/*/Buildings/*.asset"]:
        for f in glob.glob(str(ROOT / pat)):
            txt = open(f, encoding="utf-8", errors="ignore").read()
            w = re.search(r"width:\s*(\d+)", txt)
            h = re.search(r"height:\s*(\d+)", txt)
            if w and h:
                m[Path(f).stem] = (int(w.group(1)), int(h.group(1)))
    return m


SIZES = load_sizes()
SIZES.setdefault("Road_01", (2, 2))
SIZES.setdefault("r56_flower_shop", (5, 5))
SIZES.setdefault("r56_cafe", (4, 4))
SIZES.setdefault("r56_fish_shop", (4, 4))
SIZES.setdefault("r56_fruit_shop", (4, 4))
SIZES.setdefault("r56_grocery", (4, 4))
SIZES.setdefault("r56_bookstore", (4, 4))
SIZES.setdefault("Decoration_02", (8, 8))


def world(gx, gy):
    dx, dy = gx - 17.0, gy - 60.0
    return (ORIGIN[0] + dx * EX[0] + dy * EY[0], ORIGIN[1] + dx * EX[1] + dy * EY[1])


def layout_bbox(items, margin=(0.45, 0.45, 0.25, 1.25)):
    xs, ys = [], []
    for b in items:
        w, h = SIZES.get(b["buildingName"], (2, 2))
        x, y = b["gridX"], b["gridY"]
        for cx, cy in ((x, y), (x + w, y), (x, y + h), (x + w, y + h)):
            wx, wy = world(cx, cy)
            xs.append(wx); ys.append(wy)
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    x0 -= margin[0]; x1 += margin[1]; y0 -= margin[2]; y1 += margin[3]
    return x0, x1, y0, y1


def fit_cam(items, min_ortho=1.1, margin=1.10, extra_top=1.25):
    x0, x1, y0, y1 = layout_bbox(items, (0.45, 0.45, 0.25, extra_top))
    w, h = x1 - x0, y1 - y0
    ortho = max(min_ortho, w / (2 * 16 / 9), h / 2) * margin
    return (x0 + x1) / 2, (y0 + y1) / 2, ortho


_tex_cache = {}
def load_rgba(path):
    if path not in _tex_cache:
        _tex_cache[path] = Image.open(path).convert("RGBA")
    return _tex_cache[path]


def sample_tex(tex, u, v):
    th, tw = tex.shape[:2]
    x = (u % 1.0) * tw - 0.5
    y = (v % 1.0) * th - 0.5
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    fx = (x - x0)[..., None]; fy = (y - y0)[..., None]
    x1 = (x0 + 1) % tw; y1 = (y0 + 1) % th
    x0 %= tw; y0 %= th
    c00 = tex[y0, x0].astype(np.float32); c10 = tex[y0, x1].astype(np.float32)
    c01 = tex[y1, x0].astype(np.float32); c11 = tex[y1, x1].astype(np.float32)
    return (c00 * (1 - fx) + c10 * fx) * (1 - fy) + (c01 * (1 - fx) + c11 * fx) * fy


def tile_render(mask_m, spr_arr, surf_tex, tile_u, tile_v, gx_global, gy_global):
    """Shader sim: sprite rgb/a + world-space surface where mask>0."""
    m = mask_m[..., 0:1] / 255.0
    surf = sample_tex(surf_tex, gx_global / tile_u, gy_global / tile_v)[..., :3]
    rgb = spr_arr[..., :3] * (1 - m) + surf * m
    a = spr_arr[..., 3:4]
    return np.concatenate([np.clip(rgb, 0, 255), np.clip(a, 0, 255)], axis=-1)


def render(layout_path, cam=None, ortho=None, out="preview.jpg", schemes="C", style="round", w=1920, h=1080, bg_tex=None):
    d = json.loads(Path(layout_path).read_text(encoding="utf-8"))
    items = d["buildings"]
    if cam is None or ortho is None:
        cam = fit_cam(items)[0:2]; ortho = fit_cam(items)[2]
    camX, camY = cam
    S = h / (2.0 * ortho)
    xs = np.arange(w, dtype=np.float32)
    ys = np.arange(h, dtype=np.float32)
    px, py = np.meshgrid(xs, ys)
    wx = (px - w / 2) / S + camX
    wy = (h / 2 - py) / S + camY
    # world -> global grid
    A = (wx * 0.70710678 + wy * 1.41421356) * 0.5
    B = (wy * 1.41421356 - wx * 0.70710678) * 0.5
    ggx = (A + 4.10) / 0.2
    ggy = (B + 12.42) / 0.2
    rng = np.random.RandomState(3)
    bg = GRASS[None, None, :] + rng.normal(0, 4, (h, w, 1)).astype(np.float32)
    bg += (np.sin(wx * 9.0) * np.cos(wy * 11.0) * 4.0)[..., None]
    out_img = np.clip(bg, 0, 255).astype(np.float32)

    road_tex = np.asarray(Image.open(TEX_DIR / "road_ivory.png").convert("RGB"), np.float32)
    side_tex = np.asarray(Image.open(TEX_DIR / "sidewalk_tex.png" if False else TEX_DIR / "sidewalk_slab.png").convert("RGB"), np.float32)

    # occupancy / frontage
    road_tiles = {}
    occ = {}
    frontage_types = ("r56_", "r54_", "r53_", "Decoration_02")
    for b in items:
        nm = b["buildingName"]; x, y = b["gridX"], b["gridY"]
        bw, bh = SIZES.get(nm, (2, 2))
        if nm == "Road_01":
            road_tiles[(x, y)] = b
        for cx in range(x, x + bw):
            for cy in range(y, y + bh):
                occ[(cx, cy)] = nm
    road_dir = ROAD_DIR if style == "round" else ROOT / "Assets/Resources/R57/RoadChamfer"
    mask_dir = ROAD_MASK if style == "round" else ROOT / "Assets/Resources/R57/RoadMasksChamfer"

    def has_building(cells):
        for c in cells:
            nm = occ.get(c)
            if nm and (nm.startswith(frontage_types)):
                if "tree" in nm or "hedge" in nm or "planter" in nm:
                    continue
                return True
        return False

    front = {}
    for (tx, ty) in road_tiles:
        f = set()
        if has_building([(tx, ty + 2), (tx + 1, ty + 2)]): f.add(1)
        if has_building([(tx + 2, ty), (tx + 2, ty + 1)]): f.add(0)
        if has_building([(tx, ty - 1), (tx + 1, ty - 1)]): f.add(3)
        if has_building([(tx - 1, ty), (tx - 1, ty + 1)]): f.add(2)
        front[(tx, ty)] = f
    dirs = {0: (2, 0), 1: (0, 2), 2: (-2, 0), 3: (0, -2)}
    prev_of = {0: 3, 1: 2, 2: 3, 3: 2}
    next_of = {0: 1, 1: 0, 2: 1, 3: 0}

    # draw list (road tiles and buildings) sorted by unity-like order
    draw = []
    for (tx, ty), b in road_tiles.items():
        ay = world(tx, ty)[1]
        draw.append((-(ay - 0.072), "road", (tx, ty)))
    for b in items:
        nm = b["buildingName"]
        if nm == "Road_01":
            continue
        bx, by = b["gridX"], b["gridY"]
        ay = world(bx, by)[1]
        draw.append((-(ay - 0.1), "b", b))
    draw.sort(key=lambda t: t[0])

    def blit(arr_rgba, x0, y0, tw, th, screen_scale):
        # arr_rgba is HxWx4 in sprite space; target rect on screen
        sw = max(1, int(round(tw * screen_scale)))
        sh = max(1, int(round(th * screen_scale)))
        im = Image.fromarray(np.clip(arr_rgba, 0, 255).astype(np.uint8), "RGBA").resize((sw, sh), Image.LANCZOS)
        a = np.asarray(im).astype(np.float32)
        ix, iy = int(round(x0)), int(round(y0))
        x1, y1 = ix + sw, iy + sh
        cx0, cy0 = max(0, ix), max(0, iy)
        cx1, cy1 = min(w, x1), min(h, y1)
        if cx1 <= cx0 or cy1 <= cy0:
            return
        sub = a[cy0 - iy:cy1 - iy, cx0 - ix:cx1 - ix]
        al = sub[..., 3:4] / 255.0
        out_img[cy0:cy1, cx0:cx1] = out_img[cy0:cy1, cx0:cx1] * (1 - al) + sub[..., :3] * al

    k = 0.001 * S  # screen px per road-canvas px
    for key, kind, obj in draw:
        if kind == "road":
            tx, ty = obj
            variant = (((tx * 73856093) ^ (ty * 19349663)) & 0x7fffffff) % 3
            mask = 0
            for s, bit in ((0, 1), (1, 2), (2, 4), (3, 8)):
                dx, dy = dirs[s]
                if (tx + dx, ty + dy) in road_tiles:
                    mask |= bit
            spr = np.asarray(load_rgba(road_dir / f"road_{mask:02d}_{variant}.png"), np.float32)
            mtex = np.asarray(Image.open(mask_dir / f"road_{mask:02d}_{variant}.png").convert("RGB"), np.float32)
            # global grid coords for this tile's canvas pixels
            pxs = np.arange(W, dtype=np.float32); pys = np.arange(H, dtype=np.float32)
            cpx, cpy = np.meshgrid(pxs, pys)
            A2 = (cpx - CX) / PX_CELL; B2 = (CY - cpy) / HY_CELL
            lgx = (A2 + B2) * 0.5 + tx; lgy = (B2 - A2) * 0.5 + ty
            tile_arr = tile_render(mtex[..., 0:1], spr, road_tex, 8.0, 8.0, lgx, lgy)
            wx0, wy0 = world(tx, ty)
            sx = (wx0 - camX) * S + w / 2 + (-CX) * 0.001 * S
            sy = (h / 2 - (wy0 - camY) * S) + (-CY) * 0.001 * S
            blit(tile_arr, sx, sy, W, H, k)
            if "C" in schemes:
                f = front[(tx, ty)]
                for s in sorted(f):
                    lo_n = (tx + dirs[prev_of[s]][0], ty + dirs[prev_of[s]][1])
                    hi_n = (tx + dirs[next_of[s]][0], ty + dirs[next_of[s]][1])
                    lo = 1 if (lo_n in road_tiles and s in front.get(lo_n, ())) else 0
                    hi = 1 if (hi_n in road_tiles and s in front.get(hi_n, ())) else 0
                    ospr = np.asarray(load_rgba(OV_DIR / f"ov_{s}_{lo}{hi}.png"), np.float32)
                    omask = np.asarray(Image.open(OV_MASK_DIR / f"ov_{s}_{lo}{hi}.png").convert("RGB"), np.float32)
                    oarr = tile_render(omask[..., 0:1], ospr, side_tex, 6.0, 6.0, lgx, lgy)
                    blit(oarr, sx, sy, W, H, k)
        else:
            b = obj
            nm = b["buildingName"]; bx, by = b["gridX"], b["gridY"]
            rot = b.get("rotation", 0)
            sp = None
            if nm.startswith("r56_"):
                v = (rot >> 1) % 3; o = rot & 1
                sp = ROOT / f"Assets/Resources/R56/Sprites/{nm}_v{v}_o{o}.png"
            elif nm.startswith("r54_") and "tree" not in nm:
                sp = ROOT / f"Assets/Resources/R54/Sprites/{nm}.png"
            elif nm.startswith("r53_"):
                sp = ROOT / f"Assets/Resources/R53/Sprites/{nm}.png"
            elif nm == "Decoration_02":
                sp = ROOT / "Assets/Resources/R55/Fountain/r55_fountain_base.png"
            elif nm.startswith("r55_"):
                cands = [ROOT / f"Assets/Resources/R55/Sprites/{nm}.png",
                         ROOT / f"Assets/Resources/R55/TreeSprites/{nm}.png",
                         ROOT / f"Assets/Resources/R55/TreeSprites/{nm}_0.png"]
                sp = next((p for p in cands if p.exists()), None)
            if sp is None or not sp.exists():
                continue
            im = np.asarray(load_rgba(sp), np.float32)
            wx0, wy0 = world(bx, by)
            # canvas px -> world: 0.002; anchor (600,1150)
            sx = (wx0 - camX) * S + w / 2 + (0 - 600) * 0.002 * S
            sy = (h / 2 - (wy0 - camY) * S) + (0 - 1150) * 0.002 * S
            blit(im, sx, sy, im.shape[1], im.shape[0], 0.002 * S)
    Image.fromarray(np.clip(out_img, 0, 255).astype(np.uint8)).save(out, quality=90)
    return out


if __name__ == "__main__":
    lay = sys.argv[1] if len(sys.argv) > 1 else str(ROOT / "_simshots/r56/layouts/street_straight.json")
    out = sys.argv[2] if len(sys.argv) > 2 else str(ROOT / "_simshots/r57/view/preview_street.jpg")
    schemes = sys.argv[3] if len(sys.argv) > 3 else "C"
    style = sys.argv[4] if len(sys.argv) > 4 else "round"
    if "street_straight" in lay:
        render(lay, cam=(4.7524, 1.2345), ortho=2.458, out=out, schemes=schemes, style=style)
    else:
        render(lay, out=out, schemes=schemes, style=style)
    print("preview ->", out)
