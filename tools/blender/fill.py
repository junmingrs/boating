"""Spreads leaf colour into the empty parts of a card, so distant mip levels never get dark edges. python fill.py <card.png>..."""
import sys
import numpy as np
from PIL import Image
for path in sys.argv[1:]:
    a = np.asarray(Image.open(path).convert("RGBA"), float) / 255; levels = [np.dstack([a[..., :3] * a[..., 3:], a[..., 3]])]
    while levels[-1].shape[0] > 1: p = levels[-1]; levels.append((p[::2, ::2] + p[1::2, ::2] + p[::2, 1::2] + p[1::2, 1::2]) / 4)
    fill = levels[-1][..., :3] / max(levels[-1][0, 0, 3], 1e-6)
    for p in levels[-2::-1]: fill = fill.repeat(2, 0).repeat(2, 1); w = np.clip(p[..., 3:], 0, 1); fill = fill * (1 - w) + p[..., :3]
    c = np.where(a[..., 3:] > .5, a[..., :3], fill); Image.fromarray((np.dstack([c, a[..., 3]]).clip(0, 1) * 255).round().astype(np.uint8), "RGBA").save(path)
    print(path, "covered", round(a[..., 3].mean(), 3), "colour", np.round(fill.mean((0, 1)), 3))
