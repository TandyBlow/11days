"""Produce a pair of explanatory overlays and a placement table. No project scene changes."""
from fit import (out,plane,all_cells,offsets,occupied,buildable,entries,
                 mesh,sample,dist,height,rock,origin,g)
import hashlib
import numpy as np
from PIL import Image,ImageDraw,ImageFont
import csv,json
from pathlib import Path
digest=str(mesh['sha256'])
if hashlib.sha256((out.parent/'Strata.blend').read_bytes()).hexdigest()!=digest:
    raise ValueError('Strata.blend changed. Run probe.py first.')
scale=.93
shift=np.array([-4.4,-4.8])
def world(ij):
    return plane(ij)*scale+shift
def test(cells):
    lattice=np.indices((8,8)).reshape(2,-1).T/7
    q=world(cells[:,None,:]+lattice)
    h=sample(height,q)
    cliff=sample(rock,q)
    blocked=sample(mesh['blocked'],q)
    flags=(abs(h-.75)>.04)|cliff|blocked
    return dict(cells=len(cells),conflictCells=int(flags.any(axis=1).sum()),
                rockCells=int(cliff.any(axis=1).sum()),hiddenCells=int(blocked.any(axis=1).sum()),
                minHeight=float(h.min()),maxHeight=float(h.max()),maxCellRelief=float(np.ptp(h,axis=1).max()),
                minMargin=float(sample(dist,q).min())),flags.any(axis=1)
# Save a compact 100x130 boolean occupancy array for Blender-side planting exclusions.
np.save(out/'buildable.npy',buildable)
stats,conflict=test(all_cells)
start,_=test(np.argwhere(occupied))
print(stats,start)
(out/'measure.json').write_text(json.dumps(dict(blendSHA256=digest,gridOrigin=origin.tolist(),
        gridStep=g['cellSize'],rotation=45,scale=scale,shift=shift.tolist(),gameplay=stats,initial=start),indent=2))
with (out/'placements.csv').open('w',newline='',encoding='utf-8') as f:
    rows=csv.writer(f)
    rows.writerow('asset gridX gridY width height anchorX anchorNorth centerX centerNorth minHeight maxHeight'.split())
    for asset,i,j,w,h in entries:
        inner=world([i,j]+np.indices((w*7+1,h*7+1)).reshape(2,-1).T/7)
        heights=sample(height,inner)
        coords=[*world(np.array([i,j])),*world(np.array([i+w/2,j+h/2])),heights.min(),heights.max()]
        rows.writerow([asset,i,j,w,h,*[round(float(x),6) for x in coords]])
items={'Road_01':('道路','#ffe9b2'),'FarmLand_01':('农田','#ffc02c'),'Resident_01':('住宅','#fc7248'),
       'Decoration_01':('树木','#167453'),'Decoration_02':('喷泉','#39cbf0')}
def font(size):
    for path in ['C:/Windows/Fonts/msyh.ttc','/System/Library/Fonts/PingFang.ttc','/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc']:
        if Path(path).exists(): return ImageFont.truetype(path,size)
    raise FileNotFoundError('A Chinese font is needed for the legend')
def make(day1):
    bg=Image.open(out/'day1.png' if day1 else out.parent/'colour.png').convert('RGBA')
    w,h=bg.size
    def uv(points):
        z=sample(height,points)
        if day1:
            delta=points-(shift+scale*np.array([1.97,.8]))
            dx=delta[...,0]
            dy=delta[...,1]*.5+(z-.75)*np.sqrt(.75)
            return np.array([w/2,h/2])+np.stack((dx,-dy),axis=-1)*h/(7.5*scale)
        return [674,583.5]+np.stack((points[...,0],-points[...,1]*.56-z*.8285),axis=-1)*32
    def polygon(points):
        return [tuple(p) for p in uv(points)]
    overlay=Image.new('RGBA',bg.size)
    d=ImageDraw.Draw(overlay)
    line=(249,255,206,210)
    for cell,bad in zip(all_cells,conflict):
        i,j=cell
        p=polygon(world(offsets+cell))
        d.polygon(p,fill=(246,33,65,180) if bad else (126,227,214,30))
        for k,(a,b) in enumerate([(i,j-1),(i+1,j),(i,j+1),(i-1,j)]):
            boundary=a<0 or b<0 or a>=buildable.shape[0] or b>=buildable.shape[1] or not buildable[a,b]
            if boundary or (day1 and ((a==i and max(b,j)%5==0) or (b==j and max(a,i)%5==0))):
                d.line([p[k],p[(k+1)%4]],line if boundary else (34,72,51,68),width=2 if boundary else 1)
    for asset,i,j,l,b in entries:
        p=polygon(world(offsets*[l,b]+[i,j]))
        d.polygon(p,fill=items[asset][1]+'e0',outline='#363224',width=2 if day1 else 1)
    if not day1:
        q=shift+scale*([1.97,.8]+(offsets-.5)*[7.5*16/9,15])
        # Orthographic ground intersection on the reference h=.75 plane.
        rect=[tuple(p) for p in [674,583.5]+q*[32,-32*.56]+[0,-32*.8285*.75]]
        d.line(rect+[rect[0]],fill='#fff2c3',width=3)
    final=Image.alpha_composite(bg,overlay).convert('RGB')
    card=Image.new('RGB',(w,h+112),'#122c32')
    card.paste(final)
    d=ImageDraw.Draw(card)
    d.text((28,h+12),'开局机位  ·  默认布局  /  16∶9  /  30°' if day1 else '概念机位  ·  浅绿为可建造格  /  矩形为开局视野',font=font(25),fill='#f4e7c7')
    d.text((w-305,h+15),f"{len(all_cells):,} 个格子  ·  {stats['conflictCells']} 处冲突",font=font(21),fill='#f4e7c7')
    for k,(key,(name,clr)) in enumerate(items.items()):
        x=int(k*w/5)+30
        d.rectangle((x,h+67,x+19,h+86),fill=clr)
        d.text((x+34,h+60),f'{name}  ×  {sum(t[0]==key for t in entries)}',font=font(22),fill='#f4e7c7')
    card.save(out/('gameplay.png' if day1 else 'buildable.png'))
make(False)
make(True)
