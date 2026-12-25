# -*- coding: utf-8 -*-
"""R11.6 static resource/perf audit: texture sizes, memory estimate, duplicates, Android import settings."""
import csv, hashlib, io, json, os, subprocess, sys
from collections import defaultdict
from pathlib import Path
from PIL import Image

ROOT = Path(r'D:/others/TapTapGameJam/11days_U6_R11')
OUT = ROOT / 'Tools/r116/out'


def png_info(path):
    p = ROOT / path
    if not p.exists():
        return None
    im = Image.open(p)
    st = p.stat().st_size
    h = hashlib.sha256(p.read_bytes()).hexdigest()
    meta = (ROOT / (path + '.meta')).read_text(encoding='utf-8', errors='replace')
    def has(k, v=None):
        for line in meta.splitlines():
            if k in line and (v is None or v in line):
                return line.strip()
        return ''
    return dict(w=im.width, h=im.height, mode=im.mode, file_bytes=st, sha=h,
                ppu=has('spritePixelsToUnits'), max_size=has('maxTextureSize'),
                compression=has('textureCompression'), mipmap=has('enableMipMap'),
                readable=has('isReadable'), npot=has('nPOTScale'), filter=has('filterMode'),
                platform_android=[l.strip() for l in meta.splitlines() if 'Android' in l or 'android' in l][:6])


def git_blob(path):
    try:
        r = subprocess.run(['git', 'show', 'HEAD:' + path], cwd=str(ROOT), capture_output=True)
        if r.returncode != 0 or not r.stdout:
            return None
        im = Image.open(io.BytesIO(r.stdout))
        return dict(w=im.width, h=im.height, file_bytes=len(r.stdout), sha=hashlib.sha256(r.stdout).hexdigest())
    except Exception:
        return None


def main():
    rows = list(csv.DictReader(open(OUT / 'R116_asset_manifest.csv', encoding='utf-8-sig')))
    normal = [r for r in rows if r['mode'] == 'normal']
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
    # duplicates by sha
    by_sha = defaultdict(list)
    for sp, i in info.items():
        if i:
            by_sha[i['sha']].append(sp)
    dups = {k: v for k, v in by_sha.items() if len(v) > 1}
    # icons referenced
    wm = json.load(open(ROOT / 'Assets/Resources/EconomyR3/watercolor_building_map.json', encoding='utf-8'))
    icon_paths = sorted({e['icon'] + '.png' for e in wm['entries'] if e.get('icon')})
    icons = {}
    for ip in icon_paths:
        i = png_info('Assets/Resources/' + ip)
        if i:
            icons[ip] = i
    # memory estimate: decoded RGBA32 (+mipmaps 4/3) for building sprites, RGBA (no mip) for icons
    def est_mb(i, mip):
        if not i:
            return 0.0
        return i['w'] * i['h'] * 4 * (4.0 / 3.0 if mip else 1.0) / 1048576.0
    after_sprite_mb = sum(est_mb(i, True) for i in info.values())
    after_icon_mb = sum(est_mb(i, False) for i in icons.values())
    # before: for new ids use git HEAD version (old sprite or placeholder); other ids same file
    # before (R11.5): in-place replacements (R59/R60/R56/TownArt/R55) were 1200x1200; D ids used r3_placeholder (256x256, no mip)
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
    # new 53 sprites detailed
    new_files = sorted({r['sprite_path'] for r in normal if r['source'] == 'R116_new' and r.get('sprite_path')})
    new_info = []
    for sp in new_files:
        i = info.get(sp) or png_info(sp)
        new_info.append(dict(path=sp, **i))
    # duplicate check within new sprites vs all Resources
    all_res_png = []
    for f in (ROOT / 'Assets/Resources').rglob('*.png'):
        all_res_png.append(f)
    res_sha = defaultdict(list)
    for f in all_res_png:
        res_sha[hashlib.sha256(f.read_bytes()).hexdigest()].append(str(f.relative_to(ROOT)).replace('\\', '/'))
    new_dups = {}
    for ni in new_info:
        sh = ni['sha']
        others = [p for p in res_sha.get(sh, []) if p != ni['path']]
        if others:
            new_dups[ni['path']] = others
    summary = dict(
        schema='r116-perf-static-1',
        normal_items=len(by_res), unique_normal_sprites=len(sprites),
        total_normal_sprite_mb_after=round(after_sprite_mb, 2),
        total_normal_sprite_mb_before=round(before_mb, 2),
        delta_mb=round(after_sprite_mb - before_mb, 2),
        icon_count=len(icons), icon_mb=round(after_icon_mb, 2),
        duplicate_sprite_paths=len(dups),
        new_sprites=len(new_info),
        new_sprite_mb=round(sum(est_mb(i, True) for i in new_info), 2),
        new_sprite_file_bytes=sum(i['file_bytes'] for i in new_info),
        new_sprite_dups=new_dups,
        new_sprite_sizes=sorted({(i['w'], i['h']) for i in new_info}),
        new_sprite_meta=dict(
            ppu=sorted({i['ppu'] for i in new_info}), max_size=sorted({i['max_size'] for i in new_info}),
            compression=sorted({i['compression'] for i in new_info}), mipmap=sorted({i['mipmap'] for i in new_info}),
            readable=sorted({i['readable'] for i in new_info}), android={},
        ),
        icon_sizes=sorted({(i['w'], i['h']) for i in icons.values()}),
        new_icon_meta=dict(max_size=sorted({i['max_size'] for i in icons.values()}),
                           compression=sorted({i['compression'] for i in icons.values()}),
                           mipmap=sorted({i['mipmap'] for i in icons.values()})),
        before_detail=before_detail,
        placeholder_items_before=placeholder_items, placeholder_sprites_before=placeholder_sprites,
        new_sprite_list=[dict(path=i['path'], w=i['w'], h=i['h'], file_bytes=i['file_bytes'], mb=round(est_mb(i, True), 3),
                              ppu=i['ppu'], max_size=i['max_size'], compression=i['compression'], mipmap=i['mipmap'], readable=i['readable'])
                         for i in new_info],
    )
    json.dump(summary, open(OUT / 'perf_static.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(json.dumps({k: v for k, v in summary.items() if k not in ('new_sprite_list', 'before_detail', 'new_sprite_dups')}, ensure_ascii=False))
    print('before_detail count', len(before_detail), 'new dups', len(new_dups))


if __name__ == '__main__':
    main()
