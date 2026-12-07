from pathlib import Path
from PIL import Image
import numpy as np
p=Path(__file__).resolve().parent
root=p.parent
base=np.asarray(Image.open(root/'11days_npr/C6_day.png').convert('RGBA'))
files=[p/'C7_surface_0001.png',p/'C8_bleed_0001.png',p/'C9_day.png',p/'C9_night.png',p/'C10_day.png',p/'C10_night.png']
prev=base
for f in files:
    v=np.asarray(Image.open(f).convert('RGBA'))
    assert v.shape==base.shape==(1200,1200,4)
    dif=np.count_nonzero(base[:,:,3]!=v[:,:,3])
    assert dif==0, (str(f),dif)
    print(f.name, 'alpha differing pixels:',dif)
for a,b in zip([root/'11days_npr/C6_day.png',*files[:2],p/'C9_day.png'],[*files[:3],p/'C10_day.png']):
    x=np.asarray(Image.open(a));y=np.asarray(Image.open(b));mask=(x[:,:,3]==255)&(y[:,:,3]==255)
    d=np.abs(x[:,:,:3].astype(float)-y[:,:,:3].astype(float))[mask]
    print(a.name,'->',b.name,'RGB-MAE',round(d.mean(),3),'pixels with any channel diff >5 (%):',round((d.max(axis=1)>5).mean()*100,2))
