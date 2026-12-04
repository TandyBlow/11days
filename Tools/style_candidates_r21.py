"""Push cel/book island cutouts apart stylistically while preserving alpha."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage
ROOT=Path(__file__).resolve().parent.parent
P=ROOT/'Assets'/'Resources'/'IslandR21'

def main():
    # cel: posterize + hard edge ink
    p=P/'island_cel.png'; im=Image.open(p).convert('RGBA'); a=np.asarray(im)
    rgb=a[...,:3].astype(np.float32); alpha=a[...,3].copy()
    q=np.clip(np.floor(rgb/30.0)*30.0+15.0,0,255)
    lum=q@np.array([.299,.587,.114],np.float32)
    sx=ndimage.sobel(lum,axis=1); sy=ndimage.sobel(lum,axis=0)
    edge=np.clip(np.sqrt(sx*sx+sy*sy)/260.0,0,1); edge=edge**0.7
    q=q*(1-edge[...,None]*0.82)+np.array([27,31,38],np.float32)*(edge[...,None]*0.82)
    Image.fromarray(np.dstack([np.clip(q,0,255).astype(np.uint8),alpha]),'RGBA').save(p)
    # book: pastel wash + paper grain
    p=P/'island_book.png'; im=Image.open(p).convert('RGBA'); a=np.asarray(im)
    rgb=a[...,:3].astype(np.float32); alpha=a[...,3].copy()
    rgb=rgb*0.72+np.array([250,244,232],np.float32)*0.28
    rgb=(rgb-128)*0.92+128
    rng=np.random.default_rng(5); rgb+=rng.normal(0,4.5,rgb.shape)
    out=Image.fromarray(np.dstack([np.clip(rgb,0,255).astype(np.uint8),alpha]),'RGBA').filter(ImageFilter.GaussianBlur(0.6))
    out.save(p)
    print('cel/book restyled')

if __name__=='__main__': main()
