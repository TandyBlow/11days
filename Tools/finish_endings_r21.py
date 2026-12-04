"""Round 21: final grade/upscale for the new good/true story illustrations; bad stays."""
from __future__ import annotations
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
ROOT=Path(__file__).resolve().parent.parent
OUT=ROOT/'Assets'/'Resources'/'Ending'
SRC=ROOT/'ArtSource'/'Props'/'gen_r21'/'endings'
BAD=OUT/'ending_bad_full.png'

def grade(path,mul,contrast,sat):
    im=Image.open(path).convert('RGB'); a=np.asarray(im,np.float32)
    a=a*np.array(mul,np.float32); a=(a-128)*contrast+128
    l=a@np.array([.299,.587,.114],np.float32); a=l[...,None]+(a-l[...,None])*sat
    h,w=a.shape[:2]; yy,xx=np.mgrid[0:h,0:w].astype(np.float32)
    d=np.sqrt(((xx-w/2)/(w/2))**2+((yy-h/2)/(h/2))**2); a*= (1-0.18*np.clip(d-0.55,0,1)**1.3)[...,None]
    rng=np.random.default_rng(77); a+=rng.normal(0,2.4,a.shape)
    out=Image.fromarray(np.clip(a,0,255).astype(np.uint8),'RGB').resize((1920,1080),Image.LANCZOS)
    return out.filter(ImageFilter.UnsharpMask(radius=1.4,percent=45,threshold=2))

def main():
    g=grade(ROOT/'ArtSource'/'Props'/'gen_r20'/'endings'/'ending_good_v1.png',(1.025,1.0,0.97),1.025,1.03); g.save(OUT/'ending_good_full.png'); g.save(ROOT/'_simshots'/'r21_ending_good_full.png')
    t=grade(ROOT/'ArtSource'/'Props'/'gen_r20'/'endings'/'ending_true_v1.png',(1.035,0.995,0.965),1.03,1.02); t.save(OUT/'ending_true_full.png'); t.save(ROOT/'_simshots'/'r21_ending_true_full.png')
    print('saved good/true; bad kept',BAD.exists())

if __name__=='__main__': main()
