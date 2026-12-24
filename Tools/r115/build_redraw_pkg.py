# -*- coding: utf-8 -*-
"""Build R11.5 art redraw input package from R115 audit JSON + catalog shots."""
import json, os, sys, shutil, math, argparse
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
C = 70.71067811865476
HW = C / 2.0
W = H = 1200
ANCHOR = (600.0, 1150.0)
GREEN = (46, 204, 113)
CYAN = (0, 200, 220)
RED = (230, 70, 60)
YELLOW = (245, 200, 40)
WHITE = (255, 255, 255)

def font(size):
    for p in [r'C:\Windows\Fonts\msyh.ttc', r'C:\Windows\Fonts\simhei.ttf', r'C:\Windows\Fonts\simsun.ttc']:
        if os.path.exists(p):
            try: return ImageFont.truetype(p, size)
            except Exception: pass
    return ImageFont.load_default()

def to_px(u, v):
    return (ANCHOR[0] + (u - v) * C, ANCHOR[1] - (u + v) * HW)

def corners(w, d):
    return {'front': to_px(0, 0), 'right': to_px(w, 0), 'back': to_px(w, d), 'left': to_px(0, d)}

def rect_poly(w, d):
    return [[0, 0], [w, 0], [w, d], [0, d]]

def poly_px(poly):
    return [to_px(p[0], p[1]) for p in poly]

KEEP = {
    'stone_house': ['石砌墙面与暖灰/蓝灰坡屋顶', '木门、木窗与烟囱（烟囱可高于占地，不参与接地）', '小屋单层比例与石阶'],
    'row_house': ['连续两户联排立面与成排门窗', '连贯坡屋顶与屋脊走向', '横向 8 格长的街屋体量感'],
    'fish_shop': ['鱼招牌/渔网等渔铺识别物', '蓝白条纹雨棚与木箱陈列', '三种外观变体（v0/v1/v2）的配色区别'],
    'flower_shop': ['门外花架、花箱与花盆', '条纹雨棚与花店招牌', '三种外观变体的花色区别'],
    'cafe': ['落地大窗与暖色立面', '门口遮阳伞/桌椅（属于接地轮廓，不可超出目标菱形）', '三种外观变体的咖啡店气质'],
    'pottery_shop': ['陶罐陶器陈列', '窑炉烟囱与土红色屋顶', '木门与工坊橱窗'],
    'coastal_restaurant': ['蓝白海滨配色与二层餐厅立面', '临街露台/台阶（计入接地，需落在目标菱形内）', '海鲜餐厅招牌'],
    'bench': ['木质椅面与铁艺扶手', '仅椅脚/椅腿着地（接地轮廓可不填满 2×1 菱形，但两端椅脚须落在菱形对角附近，IoU≥90% 且不越界）'],
    'r59_flower_vine_cabin': ['爬满藤蔓与花朵的木屋墙面', '木屋顶与小烟囱', '暖木门与花箱'],
    'r59_color_terrace': ['彩色联排立面（多色墙板）', '阶梯状/错落屋顶', '成排门窗与街屋节奏'],
    'r59_white_stone_cottage': ['白色石墙与浅蓝屋顶', '小烟囱与蓝白门窗', '海滨小屋的轻体量'],
    'r60_flower_cart': ['带棚花车与花桶/花束', '车轮与车架（接地实体）', '摊位前缘保持开放（无铺地延伸）'],
    'r60_vegetable_stall': ['蔬果箱筐与绿色棚架', '木架/麻布摊位', '摊位前缘保持开放（无铺地延伸）'],
    'r60_ice_cream': ['粉色条纹棚与甜筒招牌', '明亮奶油色立面与售卖窗', '冰淇淋店活力配色'],
    'r60_dessert_house': ['奶油色/马卡龙色立面', '蛋糕甜点橱窗与招牌', '温馨小体量甜点屋'],
    'r60_clock_shop': ['醒目的大钟/挂钟招牌', '钟表橱窗与木质门面', '深色金属与暖木配色'],
    'r60_instrument_shop': ['提琴/吉他等乐器元素', '乐谱/音符招牌与橱窗', '暖木色工坊立面'],
    'r60_wine_bar': ['酒桶、葡萄藤与暖木门', '深红/深木色酒馆立面', '户外小桌或酒架（接地须在菱形内）'],
    'r60_seafood_restaurant': ['渔获/龙虾/贝壳招牌', '临海露台与蓝白立面', '大进深 8×6 的餐厅体量'],
}

NAME_EN = {}

STYLE_NOTE = ('水彩手绘小镇风格：柔和自然光（左上方主光）、低饱和暖色与清爽蓝绿点缀、水彩纸纹与柔和边缘、'
              '固定 2:1 等距视角（45° 旋转 + 纵向 0.5 压缩），2× 屏幕像素（PPU 100，根缩放 0.2，1 格 = 70.71px 水平 / 35.36px 垂直）。'
              '不改美术方向；请对照《风格参考/》中已验证通过的现有建筑。')

def load_font(size):
    return font(size)

def draw_text_box(d, xy, lines, f, pad=10, fill=(20, 24, 30, 200), color=(255, 255, 255, 255), line_gap=4):
    x, y = xy
    tw = max(f.getbbox(s)[2] for s in lines)
    th = sum(f.getbbox(s)[3] + line_gap for s in lines)
    box = [x, y, x + tw + pad * 2, y + th + pad * 2 - line_gap]
    d.rectangle(box, fill=fill)
    cy = y + pad
    for s in lines:
        d.text((x + pad, cy), s, font=f, fill=color)
        cy += f.getbbox(s)[3] + line_gap
    return box

def grid_layer(poly_target, w, dep, size=W, alpha_fill=45):
    """RGBA target grid layer."""
    im = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im, 'RGBA')
    tp = poly_px(poly_target)
    dr.polygon(tp, fill=(GREEN[0], GREEN[1], GREEN[2], alpha_fill))
    for i in range(1, int(round(w))):
        p0 = to_px(i, 0); p1 = to_px(i, dep)
        dr.line([p0, p1], fill=(GREEN[0], GREEN[1], GREEN[2], 110), width=1)
    for j in range(1, int(round(dep))):
        p0 = to_px(0, j); p1 = to_px(w, j)
        dr.line([p0, p1], fill=(GREEN[0], GREEN[1], GREEN[2], 110), width=1)
    dr.line(tp + [tp[0]], fill=(GREEN[0], GREEN[1], GREEN[2], 255), width=3)
    return im

def draw_corner_marks(d, w, dep, f):
    cs = corners(w, dep)
    labels = [('front', 'P0 前角 锚点 (0,0)', (12, 10)), ('right', 'P1 (w,0)', (0, -34)),
              ('back', 'P2 后角 (w,d)', (-70, -36)), ('left', 'P3 (0,d)', (-130, -34))]
    for k, lab, off in labels:
        x, y = cs[k]
        d.ellipse([x - 6, y - 6, x + 6, y + 6], fill=(230, 80, 60, 255), outline=(255, 255, 255, 255), width=2)
        tw = f.getbbox(lab)[2] - f.getbbox(lab)[0]
        lx = max(4, min(W - tw - 6, x + off[0]))
        ly = max(4, min(H - 30, y + off[1]))
        d.text((lx, ly), lab, font=f, fill=(20, 20, 20, 255))
    ax, ay = ANCHOR
    d.line([ax - 14, ay, ax + 14, ay], fill=(230, 80, 60, 255), width=2)
    d.line([ax, ay - 14, ax, ay + 14], fill=(230, 80, 60, 255), width=2)

def make_target_grid(w, dep, title, path):
    im = grid_layer(rect_poly(w, dep), w, dep, alpha_fill=40)
    d = ImageDraw.Draw(im, 'RGBA')
    f = font(24); fs = font(18)
    draw_corner_marks(d, w, dep, fs)
    top = min(p[1] for p in poly_px(rect_poly(w, dep)))
    d.line([(60, 30), (60, 1150)], fill=(255, 255, 255, 120), width=1)
    d.line([(60, top), (W - 60, top)], fill=(120, 160, 255, 90), width=1)
    d.text((70, 34), f'可用建筑高度区域: y 30-{int(top)}px（背面角点 y={int(top)} 以上可画墙体/屋顶，可越出接地菱形）', font=fs, fill=(30, 30, 30, 255))
    d.text((70, 62), '底座接地部分（墙脚/台阶/露台/栏杆）必须落在绿色菱形内且不越界', font=fs, fill=(20, 90, 40, 255))
    draw_text_box(d, (60, 112), [f'{title}  目标占地 {w:g}x{dep:g} 格', f'画布 {W}x{H} 透明底  锚点(上原点) {int(ANCHOR[0])},{int(ANCHOR[1])}  1格=71px/35px'], f, fill=(15, 20, 25, 190))
    im.save(path)

def mask_of(poly, size=W):
    import cv2
    m = np.zeros((size, size), np.uint8)
    pts = np.array([[int(round(x)), int(round(y))] for x, y in poly_px(poly)], np.int32)
    cv2.fillPoly(m, [pts], 255)
    return m

def make_annotation(orig_path, poly, w, dep, out_px, title, extra_lines):
    base = Image.open(orig_path).convert('RGBA')
    if base.size != (W, H): base = base.resize((W, H), Image.LANCZOS)
    canvas = base.copy()
    target = mask_of(rect_poly(w, dep))
    actual = mask_of(poly)
    arr = np.array(canvas)
    red = (actual > 0) & (target == 0)
    yel = (target > 0) & (actual == 0)
    cy = (actual > 0)
    def tint(mask, rgb, a):
        for i in range(3):
            arr[..., i] = np.where(mask, arr[..., i] * (1 - a) + rgb[i] * a, arr[..., i]).astype(np.uint8)
    tint(cy, CYAN, 0.28)
    tint(yel, YELLOW, 0.55)
    tint(red, RED, 0.55)
    canvas = Image.fromarray(arr, 'RGBA')
    d = ImageDraw.Draw(canvas, 'RGBA')
    tp = poly_px(rect_poly(w, dep))
    ap = poly_px(poly)
    d.line(tp + [tp[0]], fill=GREEN + (255,), width=3)
    d.line(ap + [ap[0]], fill=CYAN + (255,), width=3)
    for x, y in ap: d.ellipse([x - 3, y - 3, x + 3, y + 3], fill=CYAN + (255,))
    acx = sum(p[0] for p in ap) / len(ap); acy = sum(p[1] for p in ap) / len(ap)
    tcx, tcy = to_px(w / 2, dep / 2)
    d.ellipse([tcx - 6, tcy - 6, tcx + 6, tcy + 6], outline=WHITE + (255,), width=3)
    d.ellipse([acx - 5, acy - 5, acx + 5, acy + 5], fill=CYAN + (255,), outline=WHITE + (255,))
    fs = font(17)
    lines = [title] + extra_lines + ['绿=目标占地  青=实测接地轮廓  红=越界(实际超出目标)  黄=缺失(目标未覆盖)']
    draw_text_box(d, (24, 18), lines, fs)
    if canvas.size != (960, 960): canvas = canvas.resize((960, 960), Image.LANCZOS)
    canvas.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.FLOYDSTEINBERG).save(out_px, optimize=True)

def make_overlay(orig_path, poly, w, dep, out_px, title):
    base = Image.open(orig_path).convert('RGBA')
    if base.size != (W, H): base = base.resize((W, H), Image.LANCZOS)
    gl = grid_layer(rect_poly(w, dep), w, dep, alpha_fill=55)
    base.alpha_composite(gl)
    d = ImageDraw.Draw(base, 'RGBA')
    ap = poly_px(poly)
    d.line(ap + [ap[0]], fill=CYAN + (255,), width=3)
    fs = font(17)
    draw_corner_marks(d, w, dep, fs)
    draw_text_box(d, (24, 18), [title, '绿=目标占地菱形(需重绘到此处)  青=当前实测接地轮廓  红点=目标四角  十字=锚点'], fs)
    if base.size != (960, 960): base = base.resize((960, 960), Image.LANCZOS)
    base.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.FLOYDSTEINBERG).save(out_px, optimize=True)

def metrics_line(fit, orient):
    if orient == 0:
        return (f'朝向0: 逻辑 {fit["logicalW"]}×{fit["logicalH"]} 格, 实测接地 {fit["rawW"]:.3f}×{fit["rawH"]:.3f} 格, '
                f'宽误差 {fit["werr"]*100:+.2f}% 深误差 {fit["derr"]*100:+.2f}% 中心偏移 {fit["centerErr"]:.3f} 格 '
                f'最大越界 {fit["overflow"]:.3f} 格 IoU {fit["iou"]:.3f}')
    if fit.get('rawW1', 0) <= 0 and fit.get('werr1', 0) == 0:
        return None
    return (f'朝向1: 逻辑 {fit["logicalW1"]}×{fit["logicalH1"]} 格, 实测接地 {fit["rawW1"]:.3f}×{fit["rawH1"]:.3f} 格, '
            f'宽误差 {fit["werr1"]*100:+.2f}% 深误差 {fit["derr1"]*100:+.2f}% 中心偏移 {fit["centerErr1"]:.3f} 格 '
            f'最大越界 {fit["overflow1"]:.3f} 格 IoU {fit["iou1"]:.3f}')

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', default=os.path.join(ROOT, '_r115', 'redraw', 'R11.5_美术重绘输入包'))
    ap.add_argument('--catalog', default=os.path.join(ROOT, '_r114', 'catalog_after'))
    args = ap.parse_args()
    out = args.out
    if os.path.isdir(out): shutil.rmtree(out)
    os.makedirs(out)
    vf = json.load(open(os.path.join(ROOT, 'Tools/r115/out/R115_visual_fit.json'), encoding='utf-8'))['entries']
    anns = json.load(open(os.path.join(ROOT, 'Tools/r115/out/R115_ground_annotations.json'), encoding='utf-8'))['assets']
    ann_by = {}
    for a in anns: ann_by.setdefault(a['id'], []).append(a)
    shots_path = os.path.join(args.catalog, 'r114_catalog_shots.json')
    shot_rows = json.load(open(shots_path, encoding='utf-8'))['rows'] if os.path.exists(shots_path) else []
    def find_shot(id_, orient, variant=0, true=False):
        for r in shot_rows:
            if r['id'] == id_ and bool(r.get('isTrue')) == true and r.get('orient') == orient and r.get('variant', 0) == variant:
                return r
        return None
    def shot_abs(rel):
        if not rel: return None
        p = os.path.join(args.catalog, rel)
        return p if os.path.exists(p) else None
    def save_webp(src_png, dst, max_side=1280, q=82):
        im = Image.open(src_png).convert('RGB')
        if max(im.size) > max_side:
            s = max_side / max(im.size); im = im.resize((int(im.size[0] * s), int(im.size[1] * s)), Image.LANCZOS)
        im.save(dst, 'WEBP', quality=q, method=6)
    def save_webp_rgba(src_png, dst, q=82, max_side=960):
        im = Image.open(src_png).convert('RGBA')
        if max(im.size) > max_side:
            s = max_side / max(im.size); im = im.resize((int(im.size[0] * s), int(im.size[1] * s)), Image.LANCZOS)
        im.save(dst, 'WEBP', quality=q, method=6, exact=False)

    day10_dirs = os.path.join(ROOT, 'Assets/StreamingAssets/Day10R7')
    man_p = os.path.join(ROOT, 'Assets/Resources/Day10R7/art01_manifest.json')
    man = json.load(open(man_p, encoding='utf-8'))['buildings']
    col_p = os.path.join(ROOT, 'Assets/Resources/Day10R7/collapse_manifest.json')
    col = json.load(open(col_p, encoding='utf-8'))

    groups = {
        'residence': ('01_住宅', []),
        'commerce': ('02_商铺', []),
        'scenery': ('03_公共与装饰', []),
    }
    index_rows = []
    day10_index = {}
    for e in vf:
        if e['status'] != 'needs_redraw': continue
        id_ = e['id']; w = int(e['logicalW']); d = int(e['logicalH'])
        gdir, lst = groups.get(e['category'], ('02_商铺', []))
        ddir = os.path.join(out, gdir, id_)
        os.makedirs(ddir)
        lst.append(id_)
        A = ann_by[id_]
        a0 = next((a for a in A if a['orientation'] == 0 and a['variant'] == 0), A[0])
        a1 = next((a for a in A if a['orientation'] == 1 and a['variant'] == 0), None)
        orig0 = os.path.join(ROOT, a0['file'])
        shutil.copy2(orig0, os.path.join(ddir, 'original.png'))
        if a1:
            shutil.copy2(os.path.join(ROOT, a1['file']), os.path.join(ddir, 'original_other_orientation.png'))
        extra = sorted(set(a['file'] for a in A) - {a0['file']} - ({a1['file']} if a1 else set()))
        if extra:
            os.makedirs(os.path.join(ddir, 'variants'))
            for rel in extra:
                shutil.copy2(os.path.join(ROOT, rel), os.path.join(ddir, 'variants', os.path.basename(rel)))
        # reference shots
        s0 = find_shot(id_, 0, 0)
        gp = shot_abs(s0.get('gridPng')) if s0 else None
        cp = shot_abs(s0.get('cleanPng')) if s0 else None
        if cp: save_webp(cp, os.path.join(ddir, 'reference_ingame.webp'))
        if gp: save_webp(gp, os.path.join(ddir, 'reference_grid.webp'))
        if a1:
            s1 = find_shot(id_, 1, 0)
            cp1 = shot_abs(s1.get('cleanPng')) if s1 else None
            if cp1: save_webp(cp1, os.path.join(ddir, 'reference_ingame_o1.webp'))
        # images
        make_target_grid(w, d, id_, os.path.join(ddir, 'target_grid.png'))
        mlines = [x for x in [metrics_line(e, 0), metrics_line(e, 1)] if x]
        poly0 = a0['groundVerticesCells']
        make_annotation(orig0, poly0, w, d, os.path.join(ddir, 'ground_annotation.png'),
                        f'{id_} {e["name"]}  当前实测（朝向0）', mlines)
        if a1:
            tmp_o1 = os.path.join(ddir, '_o1_tmp.png')
            make_annotation(os.path.join(ROOT, a1['file']), a1['groundVerticesCells'], w, d,
                            tmp_o1, f'{id_} {e["name"]}  当前实测（朝向1）', mlines)
            save_webp_rgba(tmp_o1, os.path.join(ddir, 'ground_annotation_o1.webp'))
            os.remove(tmp_o1)
        make_overlay(orig0, poly0, w, d, os.path.join(ddir, 'target_overlay.png'),
                     f'{id_} {e["name"]}  目标 {w}×{d} 格')
        cs = {k: [round(v[0], 2), round(v[1], 2)] for k, v in corners(w, d).items()}
        cs_b = {k: [round(v[0], 2), round(H - v[1], 2)] for k, v in corners(w, d).items()}
        fits = [{'orientation': 0, 'logicalW': e['logicalW'], 'logicalH': e['logicalH'], 'rawW': round(e['rawW'], 3), 'rawD': round(e['rawH'], 3),
                 'widthErr': round(e['werr'], 4), 'depthErr': round(e['derr'], 4), 'centerOffset': round(e['centerErr'], 4),
                 'overflow': round(e['overflow'], 4), 'iou': round(e['iou'], 4), 'iouMin': e['iouMin'],
                 'confidence': e['confidence'], 'occlusion': e['occlusion'],
                 'groundShape': e['groundShape'], 'basis': e['basis'], 'groundPoly': e.get('groundPoly0'),
                 'files': [a['file'] for a in A if a['orientation'] == 0]}]
        if a1 or e.get('rawW1', 0) > 0:
            fits.append({'orientation': 1, 'logicalW': e['logicalW1'], 'logicalH': e['logicalH1'], 'rawW': round(e['rawW1'], 3), 'rawD': round(e['rawH1'], 3),
                         'widthErr': round(e['werr1'], 4), 'depthErr': round(e['derr1'], 4), 'centerOffset': round(e['centerErr1'], 4),
                         'overflow': round(e['overflow1'], 4), 'iou': round(e['iou1'], 4), 'iouMin': e['iouMin1'],
                         'groundShape': e['groundShape'], 'groundPoly': e.get('groundPoly1'),
                         'files': [a['file'] for a in A if a['orientation'] == 1]})
        # day10 assets
        d10 = {'states': [], 'collapse': []}
        keys = [id_]
        if id_ == 'fish_shop': keys = ['r56_fish_shop_v0', 'r56_fish_shop_v1', 'r56_fish_shop_v2']
        elif id_ == 'flower_shop': keys = ['r56_flower_shop_v0', 'r56_flower_shop_v1', 'r56_flower_shop_v2']
        elif id_ == 'cafe': keys = ['r56_cafe_v0', 'r56_cafe_v1', 'r56_cafe_v2']
        for k in keys:
            if k in man:
                st = man[k]['states'].get('SE', {})
                for sn in ['damaged', 'critical', 'ruin', 'ruin_smolder']:
                    rel = st.get(sn)
                    if isinstance(rel, str):
                        p = os.path.join(day10_dirs, 'Art01', rel)
                        d10['states'].append({'key': k, 'state': sn, 'direction': 'SE', 'path': 'Assets/StreamingAssets/Day10R7/Art01/' + rel,
                                              'exists': os.path.exists(p), 'abs': p})
            for scope in [col.get('sequences', {}), col.get('residenceSequences', {})]:
                if k in scope and 'SE' in scope[k]:
                    sq = scope[k]['SE']
                    fr = sq.get('frames', [])
                    f0 = fr[0]['file'] if fr else None
                    if f0:
                        p = os.path.join(day10_dirs, 'Art03', f0)
                        d10['collapse'].append({'key': k, 'direction': 'SE', 'frameCount': sq.get('frameCount'), 'firstFrame': 'Assets/StreamingAssets/Day10R7/Art03/' + f0,
                                                'exists': os.path.exists(p), 'abs': p, 'note': sq.get('note', '')})
        # copy first frame refs (small webp)
        if d10['states']:
            dmg = next((x for x in d10['states'] if x['key'] == keys[0] and x['state'] == 'damaged' and x['exists']), None)
            ruin = next((x for x in d10['states'] if x['key'] == keys[0] and x['state'] == 'ruin' and x['exists']), None)
            if dmg: save_webp_rgba(dmg['abs'], os.path.join(ddir, 'day10_damaged_ref.webp'), max_side=600)
            if ruin: save_webp_rgba(ruin['abs'], os.path.join(ddir, 'day10_ruin_ref.webp'), max_side=600)
        if d10['collapse']:
            c0 = next((x for x in d10['collapse'] if x['exists']), None)
            if c0: save_webp_rgba(c0['abs'], os.path.join(ddir, 'day10_collapse_first_frame.webp'), max_side=600)
        day10_index[id_] = {
            'damageStates': [{k: x[k] for k in ('key', 'state', 'direction', 'path', 'exists')} for x in d10['states']],
            'collapse': [{k: x[k] for k in ('key', 'direction', 'frameCount', 'firstFrame', 'exists')} for x in d10['collapse']],
            'refs': [f for f in ['day10_damaged_ref.webp', 'day10_ruin_ref.webp', 'day10_collapse_first_frame.webp'] if os.path.exists(os.path.join(ddir, f))],
        }
        spec = {
            'schema': 'r115-redraw-spec-1',
            'id': id_, 'name': e['name'], 'category': e['category'], 'className': e['cls'], 'kind': e['kind'],
            'status': 'needs_redraw',
            'reason': e.get('note', ''),
            'logicalFootprint': {'w': w, 'd': d},
            'targetGrid': {
                'canvas': [W, H], 'suggestedOutputResolution': [W, H],
                'anchorPxTopOrigin': [int(ANCHOR[0]), int(ANCHOR[1])], 'anchorPxBottomOrigin': [int(ANCHOR[0]), H - int(ANCHOR[1])],
                'spritePivotNormalized': [0.5, round((H - ANCHOR[1]) / H, 6)], 'spritePpu': 100, 'rootScale': 0.2,
                'cellPx': round(C, 6), 'halfCellPx': round(HW, 6),
                'formulaTopOrigin': {'x': '600 + (u - v) * 70.710678', 'y': '1150 - (u + v) * 35.355339'},
                'cornersPxTopOrigin': cs, 'cornersPxBottomOrigin': cs_b,
                'gridDiamondTopPx': round(min(v[1] for v in cs.values()), 2),
                'headroomPx': round(min(v[1] for v in cs.values()), 2),
                'notes': ['透明底 PNG，整图 1200×1200，保持锚点 (600,1150)px（上原点）不变',
                          '墙脚/台阶/露台/围栏/庭院/接地附属设施必须落入绿色目标菱形（4 个角点见 cornersPxTopOrigin）',
                          '屋顶/烟囱/招牌/树冠/雨棚可高出菱形，但不得让接地部分越界；不得整张等比缩放到与逻辑占地不符'],
            },
            'orientations': fits,
            'currentOrientation': '0' + (' 与 1' if a1 else ''),
            'targetOrientation': '与当前一致：0' + (' 与 1（朝向1为另一朝向/水平镜像，接地轮廓同目标菱形）' if a1 else '（单朝向）'),
            'variants': sorted(set(a['variant'] for a in A)),
            'variantNote': ('三外观变体 v0/v1/v2 均需重绘，每个变体 × 朝向独立出图，原图见 variants/ 与原画同名文件' if len(set(a['variant'] for a in A)) > 1 else ''),
            'styleNotes': STYLE_NOTE,
            'featuresToKeep': KEEP.get(id_, []),
            'measuredErrors': {('o%d' % f['orientation']): {k: f[k] for k in ('widthErr', 'depthErr', 'centerOffset', 'overflow', 'iou')} for f in fits},
            'acceptance': {'widthErrMax': 0.05, 'depthErrMax': 0.05, 'centerOffsetMaxCells': 0.15, 'overflowMaxCells': 0.0 if e['cls'] == 'building' else 0.15,
                           'iouMin': e['iouMin'], 'note': 'building 类别要求零越界以保证相邻建筑重叠为 0；open stall 允许 25% 留白开放前缘'},
            'day10': {'hasDamageStates': len(d10['states']) > 0, 'hasCollapseSequence': len(d10['collapse']) > 0,
                      'note': 'Day10 受损/倒塌/废墟素材为程序化生成，重绘后需同步更新（见 day10 索引）'},
            'derivedFrom': ['Tools/r115/out/R115_visual_fit.json', 'Tools/r115/out/R115_ground_annotations.json'],
        }
        json.dump(spec, open(os.path.join(ddir, 'spec.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
        # brief.md
        lines = []
        lines.append(f'# {id_} · {e["name"]} 重绘需求书\n')
        lines.append(f'- 类别：{e["category"]} / {e["cls"]} / {e["kind"]}')
        lines.append(f'- 状态：needs_redraw（当前不能通过 R11.5 接地验收）')
        lines.append(f'- 逻辑占地：**{w}×{d} 格**（不得更改；本轮不改逻辑占地/经济/存档）')
        lines.append(f'- 当前原画：`original.png`（朝向 0），' + ('`original_other_orientation.png`（朝向 1）' if a1 else '无其他朝向') + ('；另有外观变体见 `variants/`' if extra else ''))
        lines.append(f'- 判定依据：{e.get("note", "")}')
        lines.append(f'- 标注可信度：{e["confidence"]}；遮挡推测：{e.get("occlusion", 0)}\n')
        lines.append('## 当前实测 vs 目标\n')
        lines.append('| 朝向 | 逻辑占地 | 当前实测接地 | 宽误差 | 深误差 | 中心偏移(格) | 最大越界(格) | IoU |')
        lines.append('|---|---|---|---|---|---|---|---|')
        for f in fits:
            lines.append(f'| o{f["orientation"]} | {f["logicalW"]}×{f["logicalH"]} | {f["rawW"]:.3f}×{f["rawD"]:.3f} | {f["widthErr"]*100:+.2f}% | {f["depthErr"]*100:+.2f}% | {f["centerOffset"]:.3f} | {f["overflow"]:.3f} | {f["iou"]:.3f} |')
        lines.append('\n验收线：宽/深相对误差 ≤5%、中心偏移 ≤0.15 格、任意一侧越界 ≤0.15 格（building 类别工程侧按 0 越界执行，保证相邻地块重叠 0）、IoU ≥90%（open stall 为 75%）。\n')
        lines.append('## 画布与投影（必须严格遵守）\n')
        lines.append(f'- 输出：**1200×1200 透明底 PNG**，保持原画布尺寸与锚点不变。')
        lines.append(f'- 锚点：上原点 **(600, 1150)px**（Unity 底原点 (600, 50)px，pivot 0.5/0.041667，PPU 100，根缩放 0.2）。')
        lines.append(f'- 等距投影：`x = 600 + (u - v) * 70.710678`，`y = 1150 - (u + v) * 35.355339`（u 向屏幕右下，v 向屏幕左下）。')
        lines.append(f'- 目标菱形四角（上原点像素）：前 P0(0,0)=({cs["front"][0]}, {cs["front"][1]})、右 P1(w,0)=({cs["right"][0]}, {cs["right"][1]})、后 P2(w,d)=({cs["back"][0]}, {cs["back"][1]})、左 P3(0,d)=({cs["left"][0]}, {cs["left"][1]})。')
        lines.append(f'- 1 格 = 水平 70.71px / 垂直 35.36px；目标菱形最高点在 y={spec["targetGrid"]["gridDiamondTopPx"]}px，其上为建筑高度区域（屋顶/烟囱/招牌可占用，可超菱形；接地部分不可超）。')
        lines.append(f'- 参考模板：`target_grid.png`（透明底网格模板）、`target_overlay.png`（当前原画叠加目标网格）、`ground_annotation.png`（当前接地实测与目标差异）。\n')
        lines.append('## 需要重绘成什么样\n')
        lines.append(f'- **接地部分**（墙脚、台阶、入口门廊、露台、围栏、庭院地坪、摊位车轮/货架等已接地的附属物）的平面投影必须等于 {w}×{d} 格目标菱形（或 open stall 的合理开放形状，按 IoU 规则），中心对准菱形中心，不能越界。')
        lines.append('- 高度方向、屋顶、烟囱、招牌、树冠、雨棚可以伸出菱形上方；**不要**用整张图等比缩放来“凑”菱形宽度。')
        lines.append('- 视角与风格保持不变：2:1 等距、水彩小镇、固定光源左上、柔和边缘；参考 `风格参考/` 中通过验收的现有建筑。')
        lines.append(f'- 朝向：' + ('o0 与 o1 两个朝向都要（o1 可与 o0 水平镜像，但需检查入口/招牌方向与接地一致）。' if a1 else '单朝向 o0。'))
        if len(set(a['variant'] for a in A)) > 1:
            lines.append('- 外观变体：v0/v1/v2 三套均需重绘，保持同一占地与锚点，仅配色/装饰不同。')
        lines.append('\n## 必须保留的识别特征\n')
        for k in KEEP.get(id_, []): lines.append(f'- {k}')
        lines.append('\n## 自检清单\n')
        lines.append('- [ ] 画布 1200×1200，透明背景，锚点未变')
        lines.append(f'- [ ] 接地轮廓落在绿色目标菱形内（越界 0 格）且贴近四角，IoU ≥ {int(e["iouMin"]*100)}%')
        lines.append('- [ ] 宽/深相对误差 ≤5%，中心偏移 ≤0.15 格')
        lines.append('- [ ] 与相邻建筑同屏拼接无穿插、不悬浮、入口方向正确（use `参考 in-game` 与 `reference_grid.webp`）')
        if d10['states'] or d10['collapse']:
            lines.append('- [ ] 如制作受损/倒塌素材：沿用同一锚点与画布（详见 day10 索引）')
        lines.append('\n## 附件\n')
        for fn, desc in [('original.png', '原始无损透明立绘（朝向0）'),
                         ('original_other_orientation.png', '另一朝向原始立绘（如有）'),
                         ('reference_ingame.webp', '实机截图（当前版本，含当前拟合缩放）'),
                         ('reference_ingame_o1.webp', '朝向1 实机截图（如有）'),
                         ('reference_grid.webp', '实机截图叠加逻辑网格'),
                         ('ground_annotation.png', '当前接地轮廓 vs 目标占地'),
                         ('ground_annotation_o1.webp', '朝向1 接地轮廓（如有）'),
                         ('target_grid.png', '透明底目标网格模板（1200×1200）'),
                         ('target_overlay.png', '原画 + 目标网格叠加'),
                         ('day10_damaged_ref.webp', '第十日受损首帧参考（如有）'),
                         ('day10_ruin_ref.webp', '第十日废墟首帧参考（如有）'),
                         ('day10_collapse_first_frame.webp', '第十日倒塌序列首帧参考（如有）'),
                         ('variants', '其余外观变体原始 PNG（如有）'), ('spec.json', '机器可读规格')]:
            if fn != 'spec.json' and not os.path.exists(os.path.join(ddir, fn)): continue
            lines.append(f'- `{fn}`：{desc}')
        open(os.path.join(ddir, 'brief.md'), 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
        index_rows.append((gdir, id_, e['name'], f'{w}×{d}', ' / '.join(f'o{f["orientation"]}: 宽{f["widthErr"]*100:+.1f}% 深{f["depthErr"]*100:+.1f}% IoU {f["iou"]:.2f}' for f in fits), e.get('note', '')))

    # missing art (8)
    miss_dir = os.path.join(out, '90_缺失美术_无原画')
    os.makedirs(miss_dir)
    missing = []
    for e in vf:
        if e['status'] != 'missing_art': continue
        id_ = e['id']; w = int(e['logicalW']); d = int(e['logicalH'])
        disp = id_.replace('_True', '')
        ddir = os.path.join(miss_dir, disp); os.makedirs(ddir, exist_ok=True)
        make_target_grid(w, d, disp, os.path.join(ddir, 'target_grid.png'))
        A = [a for a in anns if a['id'] == id_]
        ph = os.path.join(ROOT, A[0]['file']) if A else None
        if ph and os.path.exists(ph): shutil.copy2(ph, os.path.join(ddir, 'placeholder_current.png'))
        cs = {k: [round(v[0], 2), round(v[1], 2)] for k, v in corners(w, d).items()}
        spec = {'schema': 'r115-missing-art-spec-1', 'id': disp, 'name': e['name'], 'category': e['category'], 'status': 'missing_art',
                'logicalFootprint': {'w': w, 'd': d}, 'reason': '正式目录 96 项中仅此 8 项无正式美术，运行时为 R3 程序化菱形占位（见 R115_placeholder_audit.md）',
                'targetGrid': {'canvas': [W, H], 'suggestedOutputResolution': [W, H], 'anchorPxTopOrigin': [int(ANCHOR[0]), int(ANCHOR[1])],
                               'anchorPxBottomOrigin': [int(ANCHOR[0]), H - int(ANCHOR[1])], 'spritePivotNormalized': [0.5, round((H - ANCHOR[1]) / H, 6)],
                               'spritePpu': 100, 'rootScale': 0.2, 'cellPx': round(C, 6), 'halfCellPx': round(HW, 6),
                               'cornersPxTopOrigin': cs, 'gridDiamondTopPx': round(min(v[1] for v in cs.values()), 2)},
                'styleNotes': STYLE_NOTE, 'acceptance': {'widthErrMax': 0.05, 'depthErrMax': 0.05, 'centerOffsetMaxCells': 0.15, 'overflowMaxCells': 0.0, 'iouMin': 0.9},
                'featuresToKeep': [], 'measuredErrors': {}, 'day10': {'note': '第十日战斗中为占位菱形参与防御定位，需新美术后接入'}}
        json.dump(spec, open(os.path.join(ddir, 'spec.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
        brief = (f'# {disp} · {e["name"]} 缺失美术规格（无原画，需全新设计）\n\n'
                 f'- 逻辑占地：**{w}×{d} 格**（不得更改）\n- 当前状态：正式目录条目无正式美术，运行时显示 64×32 程序化菱形占位（`placeholder_current.png` 为当前占位示意）\n'
                 f'- 输出：1200×1200 透明底 PNG，锚点 (600,1150)px（上原点），pivot 0.5/0.041667，PPU 100，根缩放 0.2\n'
                 f'- 等距投影：`x = 600 + (u - v) * 70.710678`，`y = 1150 - (u + v) * 35.355339`；1 格 = 70.71×35.36px\n'
                 f'- 目标菱形四角（上原点）：前 P0(0,0)=({cs["front"][0]}, {cs["front"][1]})、右 P1(w,0)=({cs["right"][0]}, {cs["right"][1]})、后 P2(w,d)=({cs["back"][0]}, {cs["back"][1]})、左 P3(0,d)=({cs["left"][0]}, {cs["left"][1]})；最高点 y={spec["targetGrid"]["gridDiamondTopPx"]}px，以上为建筑高度区域\n'
                 f'- 风格：{STYLE_NOTE}\n- 模板：`target_grid.png`；验收：宽/深误差 ≤5%、中心偏移 ≤0.15 格、零越界、IoU ≥90%。\n'
                 f'- 关联：该建筑在 R8–R10 历史存档、第十日战斗与 R3 经济配置中已在使用；新美术替换占位 prefab 即可接入。\n')
        open(os.path.join(ddir, 'brief.md'), 'w', encoding='utf-8').write(brief)
        missing.append((disp, e['name'], f'{w}×{d}'))

    # style exemplars
    ex_root = os.path.join(out, '风格参考')
    os.makedirs(ex_root, exist_ok=True)
    exemplars = ['harbor_hut', 'garden_cabin', 'r59_grape_courtyard', 'r60_barber', 'bakery']
    ex_lines = ['# 风格参考（已验证符合 R11.5 占地标准且风格统一的现有建筑）\n',
                '以下 5 栋均已通过/修复并通过 R11.5 验收，可作为目标画风、笔触、光影、体量与时序参考。\n']
    for ex in exemplars:
        e = next((x for x in vf if x['id'] == ex), None)
        if not e: continue
        ed = os.path.join(ex_root, ex); os.makedirs(ed, exist_ok=True)
        A = ann_by.get(ex, [])
        a0 = next((a for a in A if a['orientation'] == 0), A[0] if A else None)
        if a0: shutil.copy2(os.path.join(ROOT, a0['file']), os.path.join(ed, 'original.png'))
        s0 = find_shot(ex, 0, 0)
        cp = shot_abs(s0.get('cleanPng')) if s0 else None; gp = shot_abs(s0.get('gridPng')) if s0 else None
        if cp: save_webp(cp, os.path.join(ed, 'reference_ingame.webp'))
        if gp: save_webp(gp, os.path.join(ed, 'reference_grid.webp'))
        w, d = int(e['logicalW']), int(e['logicalH'])
        open(os.path.join(ed, 'note.md'), 'w', encoding='utf-8').write(
            f'# {ex} · {e["name"]}\n\n- 类别：{e["category"]}\n- 逻辑占地：{w}×{d} 格\n- 状态：{e["status"]}（宽误差 {e["werr"]*100:+.2f}%，深误差 {e["derr"]*100:+.2f}%，IoU {e["iou"]:.3f}）\n'
            f'- 参考点：1200×1200 画布、锚点 (600,1150)、接地贴合目标菱形、屋顶/烟囱高出菱形但不影响接地。\n')
        ex_lines.append(f'- `{ex}/` · {e["name"]}（{w}×{d}）：original.png / reference_ingame.webp / reference_grid.webp / note.md')

    # proportion reference sheet
    pr = os.path.join(out, '比例参考'); os.makedirs(pr, exist_ok=True)
    sheet = Image.new('RGB', (1800, 1500), (245, 244, 240))
    sd = ImageDraw.Draw(sheet)
    f24 = font(30); f18 = font(20)
    sd.text((30, 16), '比例参考：5 栋已验证建筑（同画布 1200×1200、同锚点 (600,1150)、1 格 = 70.71×35.36px）', font=f24, fill=(30, 30, 30))
    for i, ex in enumerate(exemplars):
        A = ann_by.get(ex, [])
        a0 = next((a for a in A if a['orientation'] == 0), None)
        e = next((x for x in vf if x['id'] == ex), None)
        if not a0 or not e: continue
        base = Image.open(os.path.join(ROOT, a0['file'])).convert('RGBA')
        gl = grid_layer(rect_poly(int(e['logicalW']), int(e['logicalH'])), int(e['logicalW']), int(e['logicalH']), alpha_fill=35)
        base.alpha_composite(gl)
        sm = base.resize((600, 600), Image.LANCZOS)
        col = i % 3; row = i // 3
        x = 30 + col * 590; y = 80 + row * 630
        bg = Image.new('RGB', (600, 600), (238, 236, 230)); bg.paste(sm, (0, 0), sm)
        sheet.paste(bg, (x, y))
        sd.text((x, y + 604), f'{ex} ({e["name"]}) {int(e["logicalW"])}×{int(e["logicalH"])}', font=f18, fill=(30, 30, 30))
    sd.text((30, 1400), '对比要点：同一格网下门高约占 1.2–1.5 格、单层层高约占 2–2.5 格、屋顶坡向与门窗朝向跟随 2:1 等距投影；以范例实际比例为准。', font=f18, fill=(30, 30, 30))
    sheet.save(os.path.join(pr, '比例总览.webp'), 'WEBP', quality=88, method=6)
    open(os.path.join(pr, '比例参考说明.md'), 'w', encoding='utf-8').write(
        '# 比例参考说明\n\n'
        '- 所有建筑共享 1200×1200 透明画布，锚点 (600,1150)px（上原点），PPU 100，根缩放 0.2；1 格 = 水平 70.71px / 垂直 35.36px。\n'
        '- `比例总览.webp` 把 5 栋已验证建筑放在同一画布尺寸与同一格网下并排对比（绿色为各自逻辑占地菱形）。\n'
        '- 门窗、层高、人物/招牌的小大关系请直接以范例为准；不要按旧待重绘图（如 4×4 画 6×6 或 8×4 画 4×4 的旧图）的比例临摹。\n'
        '- 同一类别内保持楼层高度、门宽、窗高一致：住宅单层/双层、商铺单层带招牌、公共建筑可更高但仍须接地不越界。\n'
        '- 各类别原始 PNG 亦附于本目录，便于取色和笔触参考。\n')

    # day10 index
    json.dump({'schema': 'r115-day10-art-index-1',
               'note': '第十日受损/倒塌/废墟素材索引（仅索引与首帧参考，不上传完整序列；原文件在本地工程 Assets/StreamingAssets/Day10R7/）',
               'assets': day10_index}, open(os.path.join(out, 'day10_art_index.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=2)

    # top index
    L = []
    L.append('# R11.5 美术重绘输入包 · 总索引\n')
    L.append('本包含 R11.5 接地验收判定为 `needs_redraw` 的 19 栋建筑（按原画比例/分辨率与逻辑占地冲突，工程侧无法在不失真/不越界的前提下修复），'
             '以及 8 项 `missing_art`（正式目录中仅有程序化菱形占位的建筑，附目标网格模板）。')
    L.append('\n每栋子目录含：`original.png`、`original_other_orientation.png`（有另一朝向）、`variants/`（其余变体原图）、`reference_ingame.webp`、'
             '`reference_grid.webp`、`ground_annotation.png`（另附 o1 webp）、`target_grid.png`（透明底模板）、`target_overlay.png`、`spec.json`、`brief.md`；'
             '有第十日素材的另附首帧参考 webp。\n')
    L.append('画布/锚点/投影：1200×1200 透明 PNG；锚点 (600,1150)px（上原点）=(600,50)px（下原点）；pivot 0.5/0.041667；PPU 100；根缩放 0.2；'
             '`x = 600 + (u - v) * 70.710678`，`y = 1150 - (u + v) * 35.355339`。\n')
    L.append('美术方向不变：水彩手绘小镇、固定 2:1 等距视角。比例与画风请对照 `风格参考/` 与 `比例参考/`。\n')
    for gdir, _ in groups.values():
        L.append(f'\n## {gdir}\n')
        L.append('| 资源 ID | 中文名 | 目标占地 | 当前实测误差（朝向） | 结论 | 目录 |')
        L.append('|---|---|---|---|---|---|')
        for g, id_, name, wh, err, note in index_rows:
            if g != gdir: continue
            short = note.split('；')[0].replace('|', '/')
            L.append(f'| `{id_}` | {name} | {wh} | {err} | {short} | `{gdir}/{id_}/` |')
    L.append('\n## 90_缺失美术_无原画\n')
    L.append('以下 8 项正式目录条目运行时仅为 64×32 程序化菱形占位（无原画），此处仅提供 `target_grid.png` + `spec.json` + `brief.md`；'
             '调查见云盘 `06_占位建筑调查/R115_placeholder_audit.md`。\n')
    L.append('| 资源 ID | 中文名 | 逻辑占地 | 目录 |')
    L.append('|---|---|---|---|')
    for disp, name, wh in missing:
        L.append(f'| `{disp}` | {name} | {wh} | `90_缺失美术_无原画/{disp}/` |')
    L.append('\n## 风格参考与比例参考\n')
    L.extend(ex_lines)
    L.append('- `比例参考/比例总览.webp`、`比例参考/比例参考说明.md`：5 栋范例同格网并排对比，统一门窗/层高/人物比例。')
    L.append('\n## 第十日受损/倒塌/废墟素材\n')
    L.append('索引见 `day10_art_index.json`。11 项已在 Day10 manifest 中有 damaged/critical/ruin 状态（r59 3 项、r60 8 项；r56 三店按变体键 `r56_*_v0..v2`），'
             '首帧参考 webp 放在对应建筑目录；`stone_house, row_house, pottery_shop, coastal_restaurant, bench` 暂无专属受损素材。'
             '重绘后需同步更新受损/废墟/倒塌序列（本轮不上传完整序列）。\n')
    L.append('## 验收线\n')
    L.append('- 宽/深相对误差 ≤5%；中心偏移 ≤0.15 格；任意一侧越界 ≤0.15 格（工程按 0 越界执行使相邻建筑重叠为 0）；IoU ≥90%（`r60_flower_cart / r60_vegetable_stall` 开放摊位 IoU ≥75%）。\n')
    L.append('- 新图落位须仍是 1200×1200 画布+原锚点，工程侧无需再缩放；替换后应能通过 `Assets/Tests/EditMode/BuildSpecTests.cs`。\n')
    open(os.path.join(out, '索引.md'), 'w', encoding='utf-8').write('\n'.join(L) + '\n')
    # count
    nfiles = sum(len(f) for _, _, f in os.walk(out)); nbytes = sum(os.path.getsize(os.path.join(dp, f)) for dp, _, fs in os.walk(out) for f in fs)
    print('built', out, 'files', nfiles, 'bytes', nbytes)

if __name__ == '__main__':
    main()
