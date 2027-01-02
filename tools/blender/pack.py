# Joins the grass and far-tree pictures into shared sheets. python pack.py OUTDIR
import sys, os, numpy as np
from PIL import Image
O = sys.argv[1]
def bleed(rgb, al):
    c = np.dstack([rgb * al[..., None], al]); st = [c]
    while min(st[-1].shape[:2]) > 1: a = st[-1]; st.append((a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4)
    f = st[-1][..., :3] / np.maximum(st[-1][..., 3:], 1e-4)
    for s in st[-2::-1]: f = f.repeat(2, 0).repeat(2, 1); k = np.clip(s[..., 3:] * 1.5, 0, 1); f = f * (1 - k) + k * s[..., :3] / np.maximum(s[..., 3:], 1e-4)
    return f
def sheet(name, files, cols, rows, size, tint=(1, 1, 1), gain=None):
    w, h = size[0] // cols, size[1] // rows; C = np.zeros((size[1], size[0], 4)); N = np.zeros((size[1], size[0], 3)); N[:] = (.5, .5, 1)
    for i, f in files:
        x, y = i % cols * w, size[1] - (i // cols + 1) * h
        C[y:y + h, x:x + w] = np.array(Image.open(f'{O}/{f}_colour.png').convert('RGBA').resize((w, h))) / 255; C[y:y + h, x:x + w, :3] *= gain[i] if gain else 1; N[y:y + h, x:x + w] = np.array(Image.open(f'{O}/{f}_facing.png').convert('RGB').resize((w, h))) / 255
    al = C[..., 3]; save = lambda n, a: Image.fromarray((np.clip(a, 0, 1) * 255).round().astype('u1')).save(f'{O}/{n}.png')
    save(name, np.dstack([bleed(C[..., :3], al) * tint, al])); Image.fromarray((np.clip(bleed(N, al), 0, 1) * 255).astype('u1')).resize((size[0] // 2, size[1] // 2)).save(f'{O}/{name}_N.png')
GAIN = [1.25, 1.25, .70, .70]  # deep green and straw brought closer together
sheet('Grass_Leaf', list(enumerate(['Grass_a0', 'Grass_a1', 'Grass_b0', 'Grass_b1'])), 2, 2, (2048, 2048), gain=GAIN)
sheet('Far_Leaf', [(i, f'Far_{i:02d}') for i in range(32) if os.path.exists(f'{O}/Far_{i:02d}_colour.png')], 8, 4, (2048, 2048))
