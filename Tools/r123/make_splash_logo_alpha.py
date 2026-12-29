# Generates a transparent-background splash logo from the opaque black-bg original.
import sys
from PIL import Image
import numpy as np

src, dst = sys.argv[1], sys.argv[2]
im = np.asarray(Image.open(src).convert('RGB')).astype(np.float32) / 255.0
m = im.max(axis=2)
a = np.clip(m, 0.0, 1.0)
safe = np.maximum(a, 1e-4)
rgb = np.clip(im / safe[..., None], 0.0, 1.0)
rgba = np.dstack([rgb, a])
out = Image.fromarray((rgba * 255.0 + 0.5).astype(np.uint8), 'RGBA')
out.save(dst, optimize=True)
print('saved', dst, out.size)

# preview composite over Unity splash grey
bg = np.array([0.13725491, 0.12156863, 0.1254902], dtype=np.float32)
comp = rgb * a[..., None] + bg * (1.0 - a[..., None])
Image.fromarray((np.clip(comp, 0, 1) * 255).astype(np.uint8)).resize((960, 540)).save(sys.argv[3])
