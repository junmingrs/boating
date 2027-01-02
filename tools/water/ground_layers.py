# Packs four Poly Haven scans for the layered ground: colour + height in alpha, and plain (not packed) bumps.
# python ground_layers.py SRC OUT
import sys, numpy as np
from PIL import Image
SRC, OUT = sys.argv[1:]
SIZE = 2048
GREY = np.array([.2126, .7152, .0722])
def linear(x): return np.where(x <= .04045, x / 12.92, ((x + .055) / 1.055) ** 2.4)
def srgb(x): return np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
def blur(x, sigma):
    # Fourier blur: it wraps around, so the picture still tiles.
    f = np.fft.fftfreq(SIZE)[:, None] ** 2 + np.fft.rfftfreq(SIZE)[None] ** 2
    return np.fft.irfft2(np.fft.rfft2(x, axes=(0, 1)) * np.exp(-2 * (np.pi * sigma) ** 2 * f)[..., None], s=(SIZE, SIZE), axes=(0, 1))

# scan, name, blotch size (pixels), how much of the blotches goes, colour of green parts, colour of the rest,
# saturation left of the scan's own colours, contrast, mean colour of the result (sRGB 0..255)
LAYERS = (
    ('leafy_grass', 'Meadow', 110, .85, (.92, 1.0, .75), (.74, .86, .66), .60, 1.15, (67, 75, 40)),
    ('brown_mud_leaves_01', 'Soil', 150, .75, (.72, .80, .68), (.80, .92, 1.0), .62, 1.0, (58, 53, 37)),
    ('brown_mud_rocks_01', 'Mud', 120, .75, (.8, .9, .8), (1, 1, 1), .72, .85, (64, 57, 46)),
    ('rock_face_03', 'CliffRock', 230, .80, (1, 1, 1), (1, 1, 1), .42, 1.10, (124, 115, 101)),
)
for scan, name, size, clean, green, rest, colourful, contrast, mean in LAYERS:
    c = np.asarray(Image.open(f'{SRC}/{scan}_diff.jpg').convert('RGB')) / 255.
    h = np.asarray(Image.open(f'{SRC}/{scan}_disp.png')).astype(float)
    n = np.asarray(Image.open(f'{SRC}/{scan}_nor.png')).astype(float)
    assert c.shape == n.shape == (SIZE, SIZE, 3) and h.shape == (SIZE, SIZE), f'{scan}: expected {SIZE} px scans'

    lo, hi = np.percentile(h, (1, 99)); h = np.clip((h - lo) / (hi - lo), 0, 1)
    leaf = np.clip((c[..., 1] - c[..., 0]) * 9 + .35, 0, 1)[..., None] # before cleaning, while grass and litter still differ
    c = c * (c.mean((0, 1)) / np.maximum(blur(c, size), .02)) ** clean # dividing keeps cracks dark, where subtracting left a haze
    c = linear(np.clip(c, 0, 1)); grey = (c @ GREY)[..., None]
    c = np.maximum(grey + (c - grey) * colourful, 0) * (np.array(rest) * (1 - leaf) + np.array(green) * leaf)
    grey = (c @ GREY)[..., None]; c *= (grey / grey.mean() + 1e-4) ** (contrast - 1)
    goal = linear(np.array(mean) / 255)
    for _ in range(4): c = np.minimum(c * goal / c.mean((0, 1)), 1) # a few rounds, because the brightest spots clip
    c[..., 0] = np.maximum(c[..., 0], c[..., 1] * .52); c[..., 2] = np.maximum(c[..., 2], c[..., 1] * .18) # no neon leaves
    c = srgb(c)

    # A scan lying slightly tilted would light its two rotated copies differently.
    n = n / 127.5 - 1; n[..., :2] -= n[..., :2].mean((0, 1)); n /= np.linalg.norm(n, axis=-1, keepdims=True)

    Image.fromarray((np.dstack([c, h]) * 255 + .5).astype('u1')).save(f'{OUT}/{name}.png')
    Image.fromarray(((n + 1) * 127.5 + .5).astype('u1')).save(f'{OUT}/{name}_N.png')
    print(name, 'colour', (c.mean((0, 1)) * 255).round(), 'mean height', h.mean().round(3), 'mean bump', n.mean((0, 1)).round(3))
