"""Read actual 2D placement data, then test against evaluated Blender surfaces."""
from pathlib import Path
import re
from collections import Counter
import numpy as np
import yaml
import cv2
from scipy.optimize import differential_evolution

out=Path(__file__).resolve().parent
assets=out.parents[2]/'Assets'
def read(p):
    return p.read_text(encoding='utf-8-sig')
def load(p):
    return yaml.safe_load(read(p).split('\n',3)[3])['MonoBehaviour']
sc=read(assets/'Scenes/SampleScene.unity')
def doc(fid):
    return yaml.safe_load(re.search(rf'^--- !u!\d+ &{fid}\n([\s\S]*?)(?=^--- |\Z)',sc,re.M)[1])
def xy(v):
    return np.array([v['x'],v['y']])
def assert_transform(fid,parent,scale=1,angle=0):
    t=doc(fid)['Transform']
    assert t['m_Father']['fileID']==parent and np.allclose(xy(t['m_LocalPosition']),0)
    assert np.allclose(xy(t['m_LocalScale']),[1,scale])
    q=t['m_LocalRotation']
    assert np.allclose([q['x'],q['y'],q['z'],q['w']],[0,0,np.sin(np.radians(angle/2)),np.cos(np.radians(angle/2))])
assert_transform(1599093220,212291467,angle=45)
assert_transform(212291467,1603390665,.5)
assert_transform(1603390665,0)
assert_transform(529922249,0)
g=doc(1599093219)['MonoBehaviour']
polygon=np.array([xy(p) for p in doc(g['buildableArea']['fileID'])['MonoBehaviour']['points']])
origin=xy(g['gridOrigin'])
dims=(g['gridWidth'],g['gridHeight'])
def plane(ij):
    return (ij*g['cellSize']+origin)@np.array([[1.,1.],[-1.,1.]])/np.sqrt(2)
ij=np.indices(dims).reshape(2,-1).T
x,y=(plane(ij+.5)*[1,.5]).T
inside=np.zeros(len(ij),bool)
for (a,b),(c,d) in zip(polygon,np.roll(polygon,-1,0)):
    if b!=d:
        inside ^= ((b>y)!=(d>y)) & (x < (c-a)*(y-b)/(d-b)+a)
cells=ij[inside]
buildable=inside.reshape(dims)
ids={re.search('guid: (\\w+)',read(p))[1]:p.with_suffix('') for p in (assets/'Data').glob('*.asset.meta')}
db={b['guid'] for b in load(assets/'Resources/BuildingDatabase.asset')['allBuildings']}
entries=[]
occupied=np.zeros_like(buildable)
for entry in load(assets/'Resources/InitialLayout.asset')['layoutEntries']:
    guid=entry['buildingData']['guid']
    assert guid in db
    b=load(ids[guid])
    i,j=xy(entry['gridPosition'])
    w,h=b['width'],b['height']
    assert not occupied[i:i+w,j:j+h].any()
    occupied[i:i+w,j:j+h]=True
    entries.append((b['m_Name'],i,j,w,h))
print('Buildable',len(cells),'Initial',occupied.sum(),'outside',(occupied&~buildable).sum(),Counter(t[0] for t in entries))
all_cells=np.argwhere(buildable|occupied)
offsets=np.array([[0,0],[1,0],[1,1],[0,1]])
def corners(c):
    return plane(c[:,None,:]+offsets)
raw=plane(all_cells+.5)
print(raw.min(axis=0),raw.max(axis=0))
mesh=np.load(out/'terrain.npz')
rate=int(mesh['rate'])
height,rock=mesh['h'],mesh['rock']
safe=(abs(height-.75)<.04)&~rock
dist=(cv2.distanceTransform(safe.astype('uint8'),2,5)-cv2.distanceTransform((~safe).astype('uint8'),2,5))/rate
def sample(data,points):
    uv=np.rint(points*rate).astype(int)+np.array(data.shape[::-1])//2
    return data[uv[...,1].clip(0,data.shape[0]-1),uv[...,0].clip(0,data.shape[1]-1)]
if __name__=='__main__':
    edge=np.argwhere((buildable|occupied)&~cv2.erode((buildable|occupied).astype('uint8'),np.ones((3,3),'uint8'),borderValue=0).astype(bool))
    edgepoints=np.unique(corners(edge).reshape(-1,2),axis=0)
    def cost(v):
        tx,ty,s=v
        margins=sample(dist,edgepoints*s+[tx,ty])
        return -s+max(0,.42-margins.min())+(.5-margins).clip(0).mean()
    result=differential_evolution(cost,[(-6,1),(-6,1),(.5,1.6)],seed=11,maxiter=65,popsize=12)
    print(result.x,result.fun)
    for v in [result.x,[-3,0,1]]:
        tx,ty,s=v
        margins=sample(dist,corners(all_cells)*s+[tx,ty])
        print('Margin min',margins.min(),'conflicts',(margins.min(axis=1)<0).sum())
