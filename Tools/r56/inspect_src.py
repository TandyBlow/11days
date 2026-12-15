# -*- coding: utf-8 -*-
"""Inspect R56 source alpha, base contour and R56_grid reference."""
import json, os, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
sys.stdout.reconfigure(encoding="utf-8", errors="replace")
ROOT = Path(r"D:/others/TapTapGameJam/11days_2")
SRC = Path(r"G:/我的云端硬盘/11days-review/TownWatercolor_20261215/R56_商业街原画")
OUT = ROOT / "_simshots/r56_work/inspect"
OUT.mkdir(parents=True, exist_ok=True)
grid = json.loads((SRC / "R56_grid.json").read_text(encoding="utf-8"))
names = ["01_花店.png","02_咖啡馆.png","03_鱼店.png","04_水果店.png","05_杂货铺.png","06_书店.png"]
for i, row in enumerate(grid["rows"]):
    fn = row["name"]
    im = Image.open(SRC / fn).convert("RGBA")
    a = np.asarray(im)
    al = a[...,3]
    H,W = al.shape
    ys,xs = np.where(al>=128)
    bot = np.full(W,-1)
    for x in np.unique(xs):
        bot[x] = ys[xs==x].max()
    fx, fy = row["front_corner_px_top_left_origin"]
    # bottom contour around front corner
    print("===", fn, "size", im.size, "bbox", (xs.min(),ys.min(),xs.max(),ys.max()), "front", (fx,fy), "angles", row["base_angles_deg"])
    for dx in [-600,-500,-400,-300,-200,-100,-50,0,50,100,200,300,400,500,600]:
        x = int(round(fx+dx))
        if 0<=x<W:
            y = bot[x]
            target = fy - 0.5*abs(dx)
            print(f"  x={x} dx={dx:+d} bottom={y} dy_vs_grid={y-target:+.1f}" if y>=0 else f"  x={x} dx={dx:+d} empty")
    # annotated bottom-half
    bg = Image.new("RGBA", im.size, (92,124,84,255))
    comp = Image.alpha_composite(bg, im).convert("RGB")
    dr = ImageDraw.Draw(comp)
    # 2:1 ideal lines through measured front corner (green)
    for s in (-1,1):
        dr.line([(fx, fy), (fx + s*700, fy - 350)], fill=(0,255,80), width=2)
    dr.ellipse([fx-6,fy-6,fx+6,fy+6], outline=(255,0,0), width=2)
    # alpha contour bottom (blue)
    pts = [(x,int(bot[x])) for x in range(W) if bot[x]>=0 and bot[x] > 700]
    dr.line(pts, fill=(0,160,255), width=2)
    comp.crop((0, 600, W, H)).save(OUT / f"{i+1:02d}_bottom.jpg", quality=92)
