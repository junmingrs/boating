# Packs a Poly Haven scan the way the ground shader reads it: colour + height in alpha, and plain bumps.
import sys, numpy as np
from PIL import Image
SRC, OUT = sys.argv[1:]
for a, name in (('ganges_river_pebbles', 'Pebbles'),):
    d = np.asarray(Image.open(f'{SRC}/{a}_diff.jpg').convert('RGB')) / 255; h = np.asarray(Image.open(f'{SRC}/{a}_disp.png')).astype(float); h = h if h.ndim == 2 else h[..., 0]; lo, hi = np.percentile(h, (1, 99)); h = np.clip((h - lo) / (hi - lo), 0, 1)
    n = Image.open(f'{SRC}/{a}_nor.png'); n = np.asarray(n); n = (n / 257 if n.dtype == np.uint16 else n)[..., :3]
    Image.fromarray((np.dstack([d, h]) * 255).astype('u1')).save(f'{OUT}/{name}.png'); Image.fromarray(n.astype('u1')).save(f'{OUT}/{name}_N.png'); print(name, d.mean((0, 1)).round(2), n.mean((0, 1)).round(0), n.shape)
