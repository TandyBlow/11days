"""第 9 轮资产修复：去烘焙影子、清悬空件、暖色塔楼、农田 cel 化。

从 ArtSource/Day1/gen/raw 重新抠图，不依赖原始 ComfyUI 会话。
"""
import os, sys
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, 'Tools', 'artday1'))
from postcomfy import cutout, fit
from celify import celify

RAW = os.path.join(ROOT, 'ArtSource/Day1/gen/raw')
OUT = os.path.join(ROOT, 'ArtSource/Day1/gen/cut_ns')
SPR = os.path.join(ROOT, 'Assets/Sprites')
os.makedirs(OUT, exist_ok=True)

BATCH = {
    'resident01': ('ea0d81a8_000.png', 566), 'resident02': ('519d86ee_000.png', 566),
    'resident03': ('f9f26897_000.png', 566), 'resident04': ('49047be4_000.png', 566),
    'resident05': ('12e8a464_000.png', 565), 'resident06': ('f7598fc2_000.png', 568),
    'shop01': ('9a2a1e8c_000.png', 590), 'shop02': ('4b8e30d1_000.png', 567),
    'shop03': ('2da2dbf4_000.png', 564), 'shop04': ('5fc74e6d_000.png', 561),
    'shop05': ('4a8189c6_000.png', 569), 'shop06': ('256479a4_000.png', 568),
}
TARGET = {
    'resident01': 'Resident_01_final.png', 'resident02': 'Resident_02_final.png',
    'resident03': 'Resident_03_final.png', 'resident04': 'Resident_04_final.png',
    'resident05': 'Resident_05_final.png', 'resident06': 'Resident_07_final.png',
    'shop01': 'Shop_1.png', 'shop02': 'Shop_2.png', 'shop03': 'Shop_3.png',
    'shop04': 'Shop_4.png', 'shop05': 'Shop_5.png', 'shop06': 'Shop_6.png',
}


def drop_floating(im):
    a = np.array(im)
    alpha = a[..., 3] > 12
    labels, n = ndimage.label(alpha)
    if n <= 1:
        return im
    sizes = ndimage.sum(alpha, labels, range(1, n + 1))
    main = int(np.argmax(sizes)) + 1
    top = np.nonzero(labels == main)[0].min()
    keep = np.zeros(n + 1, bool)
    keep[main] = True
    for i in range(1, n + 1):
        if i == main:
            continue
        if np.nonzero(labels == i)[0].max() < top - 2:
            continue  # 完全悬在主体顶部之上
        keep[i] = True
    a[..., 3] = (a[..., 3] * keep[labels]).astype(np.uint8)
    return Image.fromarray(a, 'RGBA')


def main():
    for key, (raw, width) in BATCH.items():
        im = fit(drop_floating(cutout(Image.open(os.path.join(RAW, raw)))), width)
        im.save(os.path.join(OUT, key + '.png'))

    # 路边摊：屋顶上方悬空木桶
    p = os.path.join(OUT, 'shop01.png')
    a = np.array(Image.open(p)); a[0:90, 385:505, 3] = 0; Image.fromarray(a).save(p)

    # 小店：底部过亮白边压成暖石色
    p = os.path.join(OUT, 'shop02.png')
    a = np.array(Image.open(p)); rgb = a[..., :3].astype(np.float32); al = a[..., 3]
    h, w, _ = rgb.shape
    mx = rgb.max(axis=2); mn = rgb.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0); lum = rgb.mean(axis=2)
    ys, xs = np.nonzero((al > 0) & (lum > 205) & (sat < 0.14))
    band = ys > int(h * 0.78)
    rgb[ys[band], xs[band]] = np.array([186, 174, 156]) * 0.85 + rgb[ys[band], xs[band]] * 0.15
    a[..., :3] = np.clip(rgb, 0, 255).astype(np.uint8); Image.fromarray(a).save(p)

    # 塔楼：蓝灰石材转暖砂岩
    p = os.path.join(OUT, 'resident04.png')
    a = np.array(Image.open(p)); rgb = a[..., :3] / 255.0
    hsv = np.asarray(Image.fromarray((rgb * 255).astype(np.uint8)).convert('HSV')).astype(np.float32)
    hh, ss, vv = hsv[..., 0] / 255.0, hsv[..., 1] / 255.0, hsv[..., 2] / 255.0
    blue = (hh > 0.50) & (hh < 0.75) & (ss > 0.04)
    hh = np.where(blue, 0.095 + (hh - 0.095) * 0.15, hh)
    ss = np.where(blue, ss * 0.55, ss)
    vv = np.where(blue, np.clip(vv * 0.99 + 0.02, 0, 1), vv)
    rgb2 = np.asarray(Image.fromarray(np.dstack([hh * 255, ss * 255, vv * 255]).astype(np.uint8), 'HSV').convert('RGB')) / 255.0
    a[..., :3] = (rgb2 * 255).astype(np.uint8); Image.fromarray(a).save(p)

    for key, name in TARGET.items():
        Image.open(os.path.join(OUT, key + '.png')).save(os.path.join(SPR, name))

    # 农田统一 cel 描边
    for src, dst in [('Farmland_00_final.png', 'farm0_cel2.png'),
                     ('Farmland_02_final.png', 'farm1_cel2.png'),
                     ('Farmland_03_final.png', 'farm2_cel2.png')]:
        celify(src, dst, smooth=0, bands=4, outline=1.4, rim=1.4, shade=0.06)
        Image.open(os.path.join(ROOT, 'ArtSource/Day1/celified', dst)).save(os.path.join(SPR, src))
    print('round2 asset fixes written')


if __name__ == '__main__':
    main()
