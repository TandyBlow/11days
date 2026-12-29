# -*- coding: utf-8 -*-
"""Builds the R12.3 construction-art original pack for residential/commercial buildings."""
import csv, hashlib, io, json, os, shutil, sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, '_r123delivery', 'R12.3_施工美术原图')

FONT_CN = r'C:\Windows\Fonts\msyh.ttc'
FONT_BOLD = r'C:\Windows\Fonts\msyhbd.ttc'

# id -> visual spec (prefab, pngs, variants, entranceRight, series)
SPECS = {
    'harbor_hut': dict(prefab='R54/Prefabs/r54_blue_house_6x6', series='R54 水彩住宅系列', files=['Assets/Resources/R54/Sprites/r54_blue_house_6x6.png']),
    'garden_cabin': dict(prefab='R54/Prefabs/r54_green_house_6x6', series='R54 水彩住宅系列', files=['Assets/Resources/R54/Sprites/r54_green_house_6x6.png']),
    'stone_house': dict(prefab='TownArt/Town_Resident_03', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Resident_03_01.png']),
    'stilt_house': dict(prefab='TownArt/Town_Resident_02', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Resident_02_01.png']),
    'courtyard_house': dict(prefab='R53/Prefabs/r53_warp04_8x8', series='R53 庭院住宅', files=['Assets/Resources/R53/Sprites/r53_warp04_8x8.png']),
    'row_house': dict(prefab='TownArt/Town_Resident_04', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Resident_04_01.png']),
    'villa': dict(prefab='R54/Prefabs/r54_garden_house_8x8', series='R54 水彩住宅系列', files=['Assets/Resources/R54/Sprites/r54_garden_house_8x8.png']),
    'apartment': dict(prefab='R116/Prefabs/apartment', series='R116 公寓', files=['Assets/Resources/R116/Sprites/apartment.png']),
    'stall': dict(prefab='TownArt/Town_Commercial_01', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Commercial_01_01.png']),
    'bakery': dict(prefab='R54/Prefabs/r54_bakery_6x6', series='R54 水彩商业系列', files=['Assets/Resources/R54/Sprites/r54_bakery_6x6.png']),
    'grocery': dict(prefab='R56/Prefabs/r56_grocery', series='R56 水彩商业街', r56='r56_grocery', variants=['基础原画', '赤陶窗板', '橄榄窗板'], entrance_right=True),
    'fish_shop': dict(prefab='R56/Prefabs/r56_fish_shop', series='R56 水彩商业街', r56='r56_fish_shop', variants=['基础原画', '翡翠暖帘', '茜色暖帘'], entrance_right=False),
    'flower_shop': dict(prefab='R56/Prefabs/r56_flower_shop', series='R56 水彩商业街', r56='r56_flower_shop', variants=['基础原画', '蓝紫花系', '暖红花系'], entrance_right=True),
    'cafe': dict(prefab='R56/Prefabs/r56_cafe', series='R56 水彩商业街', r56='r56_cafe', variants=['基础原画', '青绿条纹', '靛蓝条纹'], entrance_right=False),
    'pottery_shop': dict(prefab='TownArt/Town_Commercial_05', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Commercial_05_01.png']),
    'coastal_restaurant': dict(prefab='TownArt/Town_Commercial_06', series='TownArt 旧版水彩', files=['Assets/Art/TownArt/Sprite_Commercial_06_01.png']),
}

VISUAL_FP = {  # from Resources/EconomyR3/watercolor_building_map.json
    'harbor_hut': (6, 6), 'garden_cabin': (6, 6), 'villa': (8, 8), 'bakery': (6, 6), 'courtyard_house': (8, 8),
    'grocery': (4, 4), 'fish_shop': (4, 4), 'flower_shop': (5, 5), 'cafe': (4, 4),
}

PPU = 100.0
PREFAB_SCALE = 0.2
PIVOT = (0.5, 0.041666668)
IMG_PX = 1200
WORLD_SIZE = IMG_PX / PPU * PREFAB_SCALE   # 2.4
SCENE_ORTHO = 5.0
PX_PER_WORLD_1080 = 1080.0 / (2.0 * SCENE_ORTHO)   # 108 px/world


def stage_suggestion(w, h):
    area = w * h
    if area <= 16: return 2
    if area <= 24: return 3
    if area <= 36: return 4
    return 5


def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def load_font(size, bold=False):
    return ImageFont.truetype(FONT_BOLD if bold else FONT_CN, size)


def main():
    cfg = json.load(io.open(os.path.join(ROOT, 'Assets/Resources/EconomyR3/r2_rec_config.json'), encoding='utf-8'))
    by_id = {b['id']: b for b in cfg['buildings']}
    ids = ['harbor_hut', 'garden_cabin', 'stone_house', 'stilt_house', 'courtyard_house', 'row_house', 'villa', 'apartment',
           'stall', 'bakery', 'grocery', 'fish_shop', 'flower_shop', 'cafe', 'pottery_shop', 'coastal_restaurant']
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    for sub in ['originals', 'contact_sheets', 'footprint']:
        os.makedirs(os.path.join(OUT, sub), exist_ok=True)

    catalog_rows = []
    mapping_rows = []
    idx = 0
    thumb_items = []      # (number, id, name, png)
    r56_sheet_items = []
    footprint_jobs = []

    for bid in ids:
        idx += 1
        b = by_id[bid]
        sp = SPECS[bid]
        w, h = int(b['w']), int(b['h'])
        vw, vh = VISUAL_FP.get(bid, (w, h))
        stages = stage_suggestion(w, h)
        originals_dir = os.path.join(OUT, 'originals', bid)
        os.makedirs(originals_dir, exist_ok=True)
        cat_name = '住宅' if b['cat'] == 'residence' else '商业'

        if 'r56' in sp:
            prefix = sp['r56']
            first_png = None
            for v in range(3):
                for o in range(2):
                    fn = f'{prefix}_v{v}_o{o}.png'
                    src = os.path.join(ROOT, 'Assets/Resources/R56/Sprites', fn)
                    shutil.copy2(src, os.path.join(originals_dir, fn))
                    if first_png is None: first_png = src
                    catalog_rows.append(dict(
                        number=f'{idx:02d}', building_id=bid, name_cn=b['name'], category=cat_name,
                        logical_w=w, logical_h=h, visual_w=vw, visual_h=vh,
                        orientation=f'o{o}', orientation_note=('入口在右' if sp['entrance_right'] else '入口在左'),
                        variant=f'v{v}', variant_name=sp['variants'][v],
                        source_file=f'{bid}/{fn}', png_size='1200x1200',
                        pivot_x=round(PIVOT[0], 4), pivot_y=round(PIVOT[1], 6), ppu=int(PPU),
                        prefab_scale=PREFAB_SCALE, render_w_world=round(WORLD_SIZE, 3), render_h_world=round(WORLD_SIZE, 3),
                        render_px_1080p=round(WORLD_SIZE * PX_PER_WORLD_1080),
                        prefab=f'Assets/Resources/{sp["prefab"]}.prefab',
                        resource_path=f'R56/Sprites/{prefix}_v{v}_o{o}',
                        suggested_stages=stages,
                    ))
                    if v == 0 and o == 0:
                        thumb_items.append((f'{idx:02d}', bid, b['name'], src))
                        footprint_jobs.append((idx, bid, b['name'], cat_name, w, h, vw, vh, src, stages, sp['prefab']))
                    r56_sheet_items.append((idx, bid, b['name'], v, o, sp['variants'][v], src))
        else:
            src = os.path.join(ROOT, sp['files'][0])
            fn = os.path.basename(src)
            shutil.copy2(src, os.path.join(originals_dir, fn))
            res_path = 'Assets/' + src[len(os.path.join(ROOT, 'Assets')) + 1:]
            catalog_rows.append(dict(
                number=f'{idx:02d}', building_id=bid, name_cn=b['name'], category=cat_name,
                logical_w=w, logical_h=h, visual_w=vw, visual_h=vh,
                orientation='single', orientation_note='单一朝向（无翻转/无反向图）',
                variant='v0', variant_name='仅一款',
                source_file=f'{bid}/{fn}', png_size='1200x1200',
                pivot_x=round(PIVOT[0], 4), pivot_y=round(PIVOT[1], 6), ppu=int(PPU),
                prefab_scale=PREFAB_SCALE, render_w_world=round(WORLD_SIZE, 3), render_h_world=round(WORLD_SIZE, 3),
                render_px_1080p=round(WORLD_SIZE * PX_PER_WORLD_1080),
                prefab=f'Assets/Resources/{sp["prefab"]}.prefab' if sp['prefab'].startswith(('R',)) else f'Assets/Prefabs/{sp["prefab"]}.prefab',
                resource_path=res_path,
                suggested_stages=stages,
            ))
            thumb_items.append((f'{idx:02d}', bid, b['name'], src))
            footprint_jobs.append((idx, bid, b['name'], cat_name, w, h, vw, vh, src, stages, sp['prefab']))

        # construction mapping row
        if 'r56' in sp:
            mapping_rows.append(dict(
                building_id=bid, name_cn=b['name'], category=cat_name, series=sp['series'],
                sprite_count=6, orientation_count=2, variant_count=3,
                variant_kind='同建筑 3 款配色/帘幕变体 × 2 朝向独立绘制',
                shares_structure_with='同建筑 v0/v1/v2 共用主体结构（仅配色/细节变化）；o0 与 o1 为分别绘制，不是镜像',
                independent_sheet_needed='是（每栋独立；o0/o1 需分别给图，v1/v2 可由 v0 施工图改色）',
                notes=f'入口在{"右" if sp["entrance_right"] else "左"}；建议先按 {bid}_v0_o0 / {bid}_v0_o1 制作',
            ))
        else:
            mapping_rows.append(dict(
                building_id=bid, name_cn=b['name'], category=cat_name, series=sp['series'],
                sprite_count=1, orientation_count=1, variant_count=1,
                variant_kind='单一静态原画（无朝向/无配色变体）',
                shares_structure_with='无（与同系列其他建筑结构不同）',
                independent_sheet_needed='是（独立制作）',
                notes='单张 1200×1200 原画；施工阶段需保持同一底角与比例',
            ))

    # ---- catalog csv
    cat_fields = ['number', 'building_id', 'name_cn', 'category', 'logical_w', 'logical_h', 'visual_w', 'visual_h',
                  'orientation', 'orientation_note', 'variant', 'variant_name', 'source_file', 'png_size',
                  'pivot_x', 'pivot_y', 'ppu', 'prefab_scale', 'render_w_world', 'render_h_world', 'render_px_1080p',
                  'prefab', 'resource_path', 'suggested_stages']
    with io.open(os.path.join(OUT, 'building_catalog.csv'), 'w', encoding='utf-8-sig', newline='') as f:
        wri = csv.DictWriter(f, fieldnames=cat_fields)
        wri.writeheader()
        for r in catalog_rows:
            wri.writerow(r)

    map_fields = ['building_id', 'name_cn', 'category', 'series', 'sprite_count', 'orientation_count', 'variant_count',
                  'variant_kind', 'shares_structure_with', 'independent_sheet_needed', 'notes']
    with io.open(os.path.join(OUT, 'construction_mapping.csv'), 'w', encoding='utf-8-sig', newline='') as f:
        wri = csv.DictWriter(f, fieldnames=map_fields)
        wri.writeheader()
        for r in mapping_rows:
            wri.writerow(r)

    # ---- contact sheets
    def trim_thumb(path, box):
        im = Image.open(path).convert('RGBA')
        bbox = im.split()[3].getbbox()
        if bbox: im = im.crop(bbox)
        im.thumbnail((box, box), Image.LANCZOS)
        return im

    def draw_checker(draw, x, y, w, h, cs=12):
        c1 = (244, 241, 234); c2 = (236, 232, 223)
        for yy in range(0, h, cs):
            for xx in range(0, w, cs):
                draw.rectangle([x + xx, y + yy, x + min(xx + cs, w) - 1, y + min(yy + cs, h) - 1],
                               fill=c1 if ((xx // cs + yy // cs) % 2 == 0) else c2)

    def make_sheet(items, out_path, cols, title, tile=220, label_h=58, show_sub=False):
        # items: (num, id, name, sub, png)
        rows = (len(items) + cols - 1) // cols
        pad = 16
        W = pad + cols * (tile + pad)
        H = 70 + rows * (tile + label_h + pad) + pad
        img = Image.new('RGB', (W, H), (250, 248, 243))
        dr = ImageDraw.Draw(img)
        f_title = load_font(28, True); f_num = load_font(20, True); f_id = load_font(17); f_cn = load_font(17); f_sub = load_font(14)
        dr.text((pad, 18), title, font=f_title, fill=(38, 44, 52))
        for i, (num, bid, name, sub, png) in enumerate(items):
            r, c = divmod(i, cols)
            x = pad + c * (tile + pad); y = 70 + r * (tile + label_h + pad)
            draw_checker(dr, x, y, tile, tile)
            th = trim_thumb(png, tile - 16)
            img.paste(th, (x + (tile - th.width) // 2, y + tile - 8 - th.height), th)
            dr.rectangle([x, y, x + tile - 1, y + tile - 1], outline=(205, 198, 185))
            dr.text((x + 2, y + tile + 2), f'{num}', font=f_num, fill=(150, 70, 40))
            dr.text((x + 34, y + tile + 5), bid, font=f_id, fill=(32, 36, 42))
            dr.text((x + 2, y + tile + 27), name, font=f_cn, fill=(70, 76, 84))
            if show_sub and sub:
                dr.text((x + 2, y + tile + 45), sub, font=f_sub, fill=(110, 110, 110))
        img.save(out_path, quality=88, optimize=True)

    res_items = [t for t in thumb_items if by_id[t[1]]['cat'] == 'residence']
    com_items = [t for t in thumb_items if by_id[t[1]]['cat'] == 'commerce' and t[1] not in ('grocery', 'fish_shop', 'flower_shop', 'cafe')]
    make_sheet([(a, b, c, '', d) for a, b, c, d in res_items], os.path.join(OUT, 'contact_sheets', '01_residential.jpg'), 4, '住宅 8 种（编号对应 building_catalog.csv）')
    make_sheet([(a, b, c, '', d) for a, b, c, d in com_items], os.path.join(OUT, 'contact_sheets', '02_commercial_single.jpg'), 4, '商业 单图建筑 4 种')
    r56_items = []
    for (idx, bid, name, v, o, vname, src) in r56_sheet_items:
        r56_items.append((f'{idx:02d}', f'{bid}', f'{name} {vname} o{o}', f'{bid}_v{v}_o{o}', src))
    make_sheet(r56_items, os.path.join(OUT, 'contact_sheets', '03_r56_variants.jpg'), 6, 'R56 商业街：3 变体 × 2 朝向（每行一栋）', tile=180, label_h=66, show_sub=True)

    # ---- footprint calibration images
    def iso(dx, dy):
        return ((dx - dy) * 0.2 * 0.70710678, (dx + dy) * 0.2 * 0.70710678 * 0.5)

    for (idx, bid, name, cat_name, w, h, vw, vh, src, stages, prefab) in footprint_jobs:
        CW, CH = 1000, 760
        img = Image.new('RGB', (CW, CH), (248, 246, 240))
        dr = ImageDraw.Draw(img)
        S = 170.0
        cx, cy = CW // 2, 640.0
        def scr(dx, dy):
            wx, wy = iso(dx, dy)
            return (cx + wx * S, cy - wy * S)
        def poly(dx0, dy0, dw, dh, **kw):
            pts = [scr(dx0, dy0), scr(dx0 + dw, dy0), scr(dx0 + dw, dy0 + dh), scr(dx0, dy0 + dh)]
            dr.polygon(pts, **kw)
            return pts
        # grid cells (logical footprint, outline only so the transparent sprite shows the grid)
        for gy in range(h):
            for gx in range(w):
                pts = [scr(gx, gy), scr(gx + 1, gy), scr(gx + 1, gy + 1), scr(gx, gy + 1)]
                dr.line(pts + [pts[0]], fill=(120, 160, 200), width=1)
        # sprite
        sp = Image.open(src).convert('RGBA')
        size_px = int(round(WORLD_SIZE * S))
        sp = sp.resize((size_px, size_px), Image.LANCZOS)
        left = cx - PIVOT[0] * size_px
        top = cy - (1.0 - PIVOT[1]) * size_px
        img.paste(sp, (int(round(left)), int(round(top))), sp)
        # footprint borders on top
        pts_log = [scr(0, 0), scr(w, 0), scr(w, h), scr(0, h)]
        dr.line(pts_log + [pts_log[0]], fill=(30, 90, 160), width=3)
        if (vw, vh) != (w, h):
            pts_vis = [scr(0, 0), scr(vw, 0), scr(vw, vh), scr(0, vh)]
            dr.line(pts_vis + [pts_vis[0]], fill=(210, 110, 30), width=3)
        # pivot marker
        dr.line([cx - 10, cy, cx + 10, cy], fill=(220, 30, 30), width=2)
        dr.line([cx, cy - 10, cx, cy + 10], fill=(220, 30, 30), width=2)
        dr.ellipse([cx - 4, cy - 4, cx + 4, cy + 4], outline=(220, 30, 30), width=2)
        f1 = load_font(22, True); f2 = load_font(17); f3 = load_font(15)
        dr.text((20, 16), f'{idx:02d} {name}  ({bid})', font=f1, fill=(32, 36, 42))
        dr.text((20, 48), f'逻辑占地 {w}×{h} 蓝框  视觉占地 {vw}×{vh} 橙框(如不同)  红点=Pivot/预制体原点=网格({0},{0})角', font=f2, fill=(70, 76, 84))
        dr.text((20, 732), f'原图 {os.path.basename(src)} | 1200×1200 px | pivot(0.5,{PIVOT[1]:.6f}) | PPU 100 | 预制体缩放 0.2 | 世界尺寸 {WORLD_SIZE:.1f}×{WORLD_SIZE:.1f} | 建议施工阶段 {stages}', font=f3, fill=(100, 104, 110))
        img.save(os.path.join(OUT, 'footprint', f'footprint_{idx:02d}_{bid}.jpg'), quality=88, optimize=True)

    # ---- README
    readme = (README_TPL.replace('{n_orig}', str(sum(len(files) for _, _, files in os.walk(os.path.join(OUT, 'originals')))))
              .replace('{n_cat}', str(len(catalog_rows))).replace('{n_map}', str(len(mapping_rows))))
    with io.open(os.path.join(OUT, 'README.md'), 'w', encoding='utf-8') as f:
        f.write(readme)

    # ---- SHA256SUMS
    lines = []
    for base, _, files in os.walk(OUT):
        for fn in sorted(files):
            if fn == 'SHA256SUMS.txt': continue
            p = os.path.join(base, fn)
            rel = os.path.relpath(p, OUT).replace('\\', '/')
            lines.append(f'{sha256(p)}  {rel}')
    lines.sort(key=lambda s: s.split('  ', 1)[1])
    with io.open(os.path.join(OUT, 'SHA256SUMS.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    total = sum(os.path.getsize(os.path.join(b, fn)) for b, _, fs in os.walk(OUT) for fn in fs)
    print('OUT', OUT)
    print('files', len(lines) + 1, 'bytes', total)


README_TPL = u"""# R12.3 施工美术原图（住宅 + 商业）

本目录整理当前正式工程（分支 `experiment/r123-player-feedback`，基线 `4f268314`）中全部需要分阶段施工的住宅与商业建筑原始素材，供外部按建筑逐栋制作专属施工阶段图。共 16 种建筑（住宅 8 / 商业 8），原始透明 PNG {n_orig} 张（未做任何像素修改）。

## 目录

- `originals/<建筑ID>/`：正式工程中使用中的原始透明 PNG（1200×1200 RGBA）。R56 商业街每栋含 3 变体 × 2 朝向共 6 张。
- `building_catalog.csv`：逐张原图的编号、ID、中文名、分类、逻辑/视觉占地、朝向、外观变体、原图文件名、像素尺寸、Pivot、PPU、实际渲染尺寸、预制体与资源加载路径、建议施工阶段数（{n_cat} 行）。
- `contact_sheets/`：编号缩略图总览（住宅、单图商业、R56 变体×朝向）。
- `footprint/footprint_<编号>_<ID>.jpg`：按工程实际投影生成的占地校准图（非实机截图）：整图为 1200×1200 原画按 2.4 世界单位叠加在 45° + 父级 Y=0.5 压缩的等距格网上；蓝框为 `r2_rec_config.json` 的逻辑占地，橙框为 `watercolor_building_map.json` 的视觉占地（仅当与逻辑占地不同），红点为 SpriteRenderer pivot / 预制体原点，也就是网格起点 (x,y) 格角（占地菱形朝屏幕下方的顶点）。
- `construction_mapping.csv`：结构/配色/朝向关系与是否需要独立施工图的结论。
- `SHA256SUMS.txt`：全部文件 SHA-256。

## 正式工程渲染方式

- 建筑是 2D Sprite（非 3D 模型）：每张原画 1200×1200 px，`Sprite Mode = Single`、`Full Rect`、`Alpha Is Transparency`、`Pixels Per Unit = 100`、`Sprite Pivot = (0.5, 0.041666668)`（即距底边 50 px、水平居中）。
- 建筑预制体根节点：`localScale = (0.2, 0.2, 1)`、`localPosition = (0, 0, 0)`、`SortingOrder = 0`（运行时由 `IsometricSorter` 按占地底边重算）。
- 因此每栋建筑在场景中的可见包围为 **2.4 × 2.4 世界单位**（1200/100 × 0.2）；pivot 在脚下偏 0.5 本地单位 = **0.1 世界单位**（屏幕向下 0.1 世界单位）。SampleScene 主相机正交、`orthographic size = 5`，1080p 下每世界单位 = 108 px，即原画实际渲染约 **259 × 259 px**（相机可缩放，世界尺寸不变）。
- 地图格：`BuildManager` 网格 cell = 0.2 世界单位，父级 `GridProjection` Y 缩放 0.5，网格旋转 45°（2:1 等距）。建筑落位点 = `grid.GetWorldPosition(x, y)` = 占地 (0,0) 格角；预制体原点（pivot）精确放在此点。格 (dx,dy) 相对落位点的世界偏移 = `((dx-dy)·0.141421, (dx+dy)·0.070711)`。
- 网格/物理碰撞与施工贴图无关：占地由 `r2_rec_config.json` 的 `w/h` 决定，点击碰撞为预制体上的 `BoxCollider`。**不得修改正式建筑的碰撞、占地与经济规则来适应贴图；也不得用整张 PNG 的外接矩形推算占地。**

## 资源加载方式

- 运行时 `BuildingDatabaseR3` 的 `BuildingData.prefab` 先经 `WatercolorBuildingMap.ApplyDatabase` 替换为正式水彩预制体（映射见 `Assets/Resources/EconomyR3/watercolor_building_map.json`）：
  - R54：`Assets/Resources/R54/Prefabs/r54_*.prefab` → `Resources/R54/Sprites/r54_*.png`（单图）。
  - R53：`R53/Prefabs/r53_warp04_8x8` → `R53/Sprites/r53_warp04_8x8.png`（单图）。
  - R116：`R116/Prefabs/apartment` → `R116/Sprites/apartment.png`（单图）。
  - TownArt（未映射的 6 栋）：`Assets/Prefabs/TownArt/Town_*.prefab` → `Assets/Art/TownArt/Sprite_*_01.png`（单图）。
  - R56 商业街：`R56/Prefabs/r56_{grocery,fish_shop,flower_shop,cafe}.prefab` 带 `R56Storefront`（`spritePrefix`、`variantCount=3`、`sourceEntranceRight`）；运行时 `R56Storefront.Apply` 读取 `Resources.Load<Sprite>("R56/Sprites/{prefix}_v{variant}_o{orientation}")` 直接换整张精灵，不翻转。状态编码 `state = orientation + 2 * variant`，存档写入 `rotation`。
- 参考（非正式）：`R56/Sprites` 还有 `r56_fruit_shop`、`r56_bookstore` 以及 `R59`、`R60`、`R61` 等实验资源，不在正式目录与 `building_catalog.csv` 中；`TownArt/Sprite_Resident_01_01.png` 已被 `r54_blue_house_6x6.png` 取代。

## 朝向处理方式

- R56 四栋商业：`o0` / `o1` 是两张分别绘制的图（入口左右不同，`sourceEntranceRight` 只记录原画入口方向，不参与翻转），占地逻辑不随朝向交换（`R56Storefront.Footprint` 仅 R59/R61 实验模式交换）。
- 其余 12 栋：单一朝向静态图，无翻转、无变体；`R55Orientable` 只挂长椅等 R55 道具，不在这些建筑预制体上。

## 逻辑占地 vs 视觉占地

| 建筑 ID | 逻辑占地 (碰撞/经济) | 视觉占地 (水彩映射注记) |
|---|---|---|
| harbor_hut | 4×4 | 6×6（兼容映射） |
| fish_shop | 4×6 | 4×4（兼容映射） |
| flower_shop | 4×4 | 5×5（兼容映射） |
| cafe | 6×6 | 4×4（兼容映射） |
| 其余 12 栋 | 与逻辑一致 | 一致 |

## 建议施工阶段数规则（可逐栋覆盖）

按逻辑占地面积：≤16 格 → 2 阶段；≤24 → 3；≤36 → 4；>36 → 5。写入 `building_catalog.csv.suggested_stages`。实际阶段数按建筑 ID 独立配置，不写死在代码里。

## 施工贴图接入规范（R12.3.3）

- 每个建筑 ID 独立配置：阶段数量 `stageCount`、每阶段贴图资源路径、定位点（锚点像素 / pivot / 世界偏移）与缩放 `scale`；完工后切回本目录中的正式建筑原画，不使用统一完工外观。
- 推荐按美术 A 批 README 的锚点约定：外部给定施工图内的“前底角”像素 `(x, y)`（左上原点），Unity 自定义轴心取 `(x / width, 1 − y / height)`，与正式建筑共用 `PPU 100`、预制体缩放 `0.2`，使施工图底部菱形顶点与落位格角重合。长条建筑必须单独给锚点，不能按整图中心或外接矩形推算。
- 施工阶段图建议保持 1200×1200、透明背景、同一画布与同一下方顶点；长条建筑 o0/o1 或正反朝向按需分别出图。
- 在专属施工图交付前，运行时使用通用施工道具（木桩、砖块、材料堆、脚手架）作临时表现；`R123_Art.zip` 中的 `house_01–04` / `shop_01–04` 通用半成品房屋不接入正式游戏。

## 统计

- 原图：{n_orig} 张；catalog {n_cat} 行；mapping {n_map} 行。生成脚本：`Tools/r123/build_construction_art_pack.py`。
"""


if __name__ == '__main__':
    main()
