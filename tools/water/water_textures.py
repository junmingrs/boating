# Makes the water's own tiling pictures: two ripple maps, foam and caustics. python water_textures.py OUTDIR
import sys, numpy as np
from PIL import Image
O = sys.argv[1]; N = 1024; rng = np.random.default_rng(5)
k = np.fft.fftfreq(N, 1 / N); KX, KY = np.meshgrid(k, k); K = np.hypot(KX, KY); K[0, 0] = 1
def field(low, high, fall, wind=None, spread=2):
    # Random waves with a real wind-wave spectrum. Whole numbers of waves per side, so it always tiles.
    a = K ** -fall * np.exp(-(low / K) ** 4 - (K / high) ** 2)
    if wind is not None: a *= .12 + np.abs((KX * np.cos(wind) + KY * np.sin(wind)) / K) ** spread
    h = np.fft.ifft2(a * np.exp(2j * np.pi * rng.random((N, N)))).real; return h / h.std()
def slope(h): f = np.fft.fft2(h); return np.fft.ifft2(1j * KX * f).real, np.fft.ifft2(1j * KY * f).real
def save(name, a): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype('u1')).save(f'{O}/{name}.png')
for name, low, high, fall, wind, tilt in (('RipplesBroad', 3, 60, 2.3, .4, .30), ('RipplesFine', 9, 170, 2.05, 1.3, .30)):
    x, y = slope(field(low, high, fall, wind)); s = tilt / np.sqrt((x * x + y * y).mean() / 2); n = np.dstack([-x * s, -y * s, np.ones_like(x)]); n /= np.linalg.norm(n, axis=2, keepdims=True); save(name, n * .5 + .5)
# Caustics: send sunlight through a rippled surface and count where it lands on the bed.
M = 4; c = np.zeros((3, N, N)); x, y = slope(field(3, 22, 2.6)); s = 1 / np.sqrt((x * x + y * y).mean())
big = np.linspace(0, N, N * M, endpoint=False); gx, gy = np.meshgrid(big, big)
def up(a): i = np.floor(big).astype(int); f = big - i; j = (i + 1) % N; a = a[i] * (1 - f)[:, None] + a[j] * f[:, None]; return a[:, i] * (1 - f) + a[:, j] * f
X, Y = up(x * s), up(y * s)
for ch, bend in enumerate((22.0, 22.7, 23.4)):  # blue bends a little more than red
    px, py = (gx + X * bend) % N, (gy + Y * bend) % N; ix, iy = px.astype(int), py.astype(int); fx, fy = px - ix, py - iy; tot = np.zeros(N * N)
    for dx, dy, w in ((0, 0, (1 - fx) * (1 - fy)), (1, 0, fx * (1 - fy)), (0, 1, (1 - fx) * fy), (1, 1, fx * fy)): tot += np.bincount((((iy + dy) % N) * N + (ix + dx) % N).ravel(), w.ravel(), N * N)
    c[ch] = tot.reshape(N, N) / M ** 2
save('Caustics', np.moveaxis(np.sqrt(c / 6), 0, 2))  # squared again in the shader; 6 is the brightest
# Foam: many bubbles of many sizes, joined in rafts and threads.
raft = field(4, 26, 1.7); net = np.exp(-np.abs(field(5, 40, 1.8)) * 3.2); cover = np.clip(.45 * net + .28 * raft + .18, 0, 1); bub = np.zeros((N, N)); yy, xx = np.mgrid[-14:15, -14:15]
for _ in range(26000):
    r = min(1.4 / rng.random() ** .55, 11); px, py = rng.integers(0, N, 2)
    if cover[py, px] < rng.random() * .75: continue
    d = np.hypot(xx, yy) / r; b = np.where(d < 1, .35 + .65 * d ** 4, 0); q = np.ix_((py + yy[:, 0]) % N, (px + xx[0]) % N); bub[q] = np.maximum(bub[q], b)
save('Foam', np.dstack([bub * (.55 + .45 * cover), cover, np.clip(net, 0, 1)]))
