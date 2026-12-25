# -*- coding: utf-8 -*-
import io
p = 'D:/others/TapTapGameJam/11days_U6_R11/Tools/r116/perf_static.py'
s = io.open(p, encoding='utf-8').read()
s = s.replace("ppu=has('spritePixelsPerUnit')", "ppu=has('spritePixelsToUnits')")
old = """    normal = [r for r in rows if r['mode'] == 'normal']
    by_res = {}
    for r in normal:
        rid = r['resource_id']
        if rid not in by_res:
            by_res[rid] = r
    new_ids = {r['resource_id'] for r in normal if r['source'] == 'R116_new'}
    # unique sprite paths referenced (normal)
    sprites = sorted({r['sprite_path'] for r in by_res.values() if r.get('sprite_path')})
    info = {}
    for sp in sprites:
        info[sp] = png_info(sp)
"""
new = """    normal = [r for r in rows if r['mode'] == 'normal']
    by_res = {}
    for r in normal:
        rid = r['resource_id']
        if rid not in by_res:
            by_res[rid] = r
    new_ids = {r['resource_id'] for r in normal if r['source'] == 'R116_new'}
    # unique sprite paths referenced across all normal states
    sprites = sorted({r['sprite_path'] for r in normal if r.get('sprite_path')})
    new_paths = {r['sprite_path'] for r in normal if r['source'] == 'R116_new' and r.get('sprite_path')}
    info = {}
    for sp in sprites:
        info[sp] = png_info(sp)
"""
assert old in s
s = s.replace(old, new)
old2 = """    before_mb = 0.0
    before_detail = []
    for sp in sprites:
        i = info[sp]
        new_hit = any(by_res[rid].get('sprite_path') == sp and rid in new_ids for rid in by_res)
        if new_hit:
            b = git_blob(sp)
            if b:
                before_mb += b['w'] * b['h'] * 4 * (4.0 / 3.0) / 1048576.0
                before_detail.append(dict(path=sp, before=b, after=i))
                continue
        before_mb += est_mb(i, True)
"""
new2 = """    # before (R11.5): in-place replacements (R59/R60/R56/TownArt/R55) were 1200x1200; D ids used r3_placeholder (256x256, no mip)
    old_cat = json.load(open(ROOT / '_r115/runs/catalog/r114_catalog_shots.json', encoding='utf-8'))
    placeholder_sprites = sorted({r['sprite'] for r in old_cat['rows'] if r['status'] == 'missing_art'})
    placeholder_items = sorted({r['id'] for r in old_cat['rows'] if r['status'] == 'missing_art' and not r.get('isTrue')})
    before_mb = 0.0
    before_detail = []
    for sp in sprites:
        i = info[sp]
        if sp in new_paths:
            if sp.startswith('Assets/Resources/R116/'):
                before_mb += 256 * 256 * 4 / 1048576.0
                before_detail.append(dict(path=sp, before=dict(kind='placeholder', w=256, h=256, sprites=placeholder_sprites, items=placeholder_items), after_w=i['w'], after_h=i['h']))
            else:
                before_mb += 1200 * 1200 * 4 * (4.0 / 3.0) / 1048576.0
                before_detail.append(dict(path=sp, before=dict(kind='old_art_assumed_1200x1200'), after_w=i['w'], after_h=i['h']))
            continue
        before_mb += est_mb(i, True)
"""
assert old2 in s
s = s.replace(old2, new2)
old3 = "        before_detail=[dict(path=d['path'], before=d['before'], after_w=d['after']['w'], after_h=d['after']['h']) for d in before_detail],"
new3 = "        before_detail=before_detail,\n        placeholder_items_before=placeholder_items, placeholder_sprites_before=placeholder_sprites,"
assert old3 in s
s = s.replace(old3, new3)
io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('ok')
