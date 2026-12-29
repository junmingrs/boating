"""Draws the tiling surface textures: colour with height in alpha, plus a bump map for each (_N).

python textures.py <output folder>
Bump maps keep their unnormalised length in mip levels, which the shader uses to dull distant shine.
"""
import sys, math
import numpy as np
from PIL import Image, ImageDraw

OUT, N = sys.argv[1], 1024
R = np.random.default_rng(11)
FY, FX = np.fft.fftfreq(N)[:, None] * N, np.fft.fftfreq(N)[None] * N
YY, XX = np.mgrid[0:N, 0:N].astype(np.float32)


def noise(beta=1.8, low=1, high=512, ax=1., ay=1.):
    """Tiling noise with mean 0 and deviation 1; ax/ay below 1 stretch it along that axis."""
    f = np.hypot(FX / ax, FY / ay)
    keep = np.where((f >= low) & (f <= high), 1 / np.maximum(f, 1) ** beta, 0)
    x = np.fft.ifft2(np.fft.fft2(R.standard_normal((N, N))) * keep).real
    return (x - x.mean()) / x.std()
def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): t = np.asarray(t)[..., None]; return np.asarray(a) * (1 - t) + np.asarray(b) * t
def norm(h): lo, hi = np.percentile(h, (.5, 99.5)); return np.clip((h - lo) / (hi - lo), 0, 1)

def save(name, rgb, h, slope):
    """slope: how steep a full height change across one texel would be."""
    h = np.clip(h, 0, 1)
    Image.fromarray((np.dstack([np.clip(rgb, 0, 1), h]) * 255).astype(np.uint8), "RGBA").save(f"{OUT}/{name}.png")
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) / 2 * slope, (np.roll(h, 1, 0) - np.roll(h, -1, 0)) / 2 * slope
    n = np.dstack([-dx, -dy, np.ones_like(h)]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).round().astype(np.uint8), "RGB").save(f"{OUT}/{name}_N.png")
    print(name, "mean colour", np.round(rgb.mean((0, 1)), 3), "steepest", round(float(np.degrees(np.arccos(np.percentile(n[..., 2], 2)))), 1))

def facets(count, warp, tilt):
    """Broken faces: every cell is its own tilted plane, with a thin gap at the borders."""
    p, g, base = R.random((count, 2)) * N, R.normal(size=(count, 2)) * tilt, R.random(count)
    x, y = XX + warp[0], YY + warp[1]
    d1 = np.full((N, N), 1e9, np.float32); d2 = d1.copy(); h = np.zeros((N, N)); tone = h.copy()
    for (px, py), (gx, gy), b in zip(p, g, base):
        dx, dy = (x - px + N / 2) % N - N / 2, (y - py + N / 2) % N - N / 2
        d = np.hypot(dx, dy); m = d < d1
        d2 = np.where(m, d1, np.minimum(d2, d)); d1 = np.where(m, d, d1)
        h = np.where(m, b + (gx * dx + gy * dy) / math.sqrt(N * N / count), h); tone = np.where(m, b, tone)
    return h, tone, d2 - d1

# ---------------------------------------------------------------- weathered rock
warp = (noise(1.9, 2, 90) * 26, noise(1.9, 2, 90) * 26)
h1, t1, e1 = facets(38, warp, .9)
h2, t2, e2 = facets(260, (warp[0] * 1.3, warp[1] * 1.3), .7)
strata = noise(1.5, 3, 260, .22, 1)
grit = noise(.9, 30)
h = h1 * .34 + h2 * .13 + noise(1.7) * .10 + strata * .07 + grit * .016
crack = (1 - step(0, 7, e1)) * step(-.6, .5, noise(1.6, 2, 30)); fine = (1 - step(0, 3.5, e2)) * step(0, 1.2, noise(1.5, 3, 40))
h = norm(h - crack * .22 - fine * .07)
cavity = np.clip((h - (np.roll(h, 9, 0) + np.roll(h, -9, 0) + np.roll(h, 9, 1) + np.roll(h, -9, 1)) / 4) * 5, -1, 1)
c = mix([.25, .245, .24], [.47, .455, .43], norm(strata * .5 + noise(1.5) * .8 + t1))
c = mix(c, [.40, .345, .28], step(.6, 2.2, noise(1.8, 2, 200)) * .55)                 # iron stain
c = mix(c, [.47, .48, .42], step(1.0, 1.7, noise(1.3, 12, 400)) * .55)               # pale lichen
c = c * (1 + .28 * cavity + .05 * grit)[..., None] * (1 - .5 * crack - .22 * fine)[..., None]
save("Rock", c, h, 34)

# ---------------------------------------------------------------- river pebbles
h = noise(1.2, 8) * .015; c = np.full((N, N, 3), [.17, .15, .125]) * (1 + .1 * noise(.6, 40))[..., None]
sizes = np.sort(np.concatenate([R.uniform(4, 9, 5200), R.uniform(9, 19, 1500), R.uniform(19, 36, 130)]))
hues = np.array([[.36, .345, .325], [.45, .425, .385], [.29, .285, .285], [.40, .34, .28], [.33, .35, .345], [.53, .51, .48]])
order = R.permutation(len(sizes))
for r0 in sizes[order]:
    px, py, a, squash, w = *(R.random(2) * N), R.random() * 3.14, R.uniform(.58, .95), int(r0 * 1.25) + 2
    iy, ix = np.mgrid[int(py) - w:int(py) + w, int(px) - w:int(px) + w]
    dx, dy = ix - px, iy - py
    u, v = (dx * math.cos(a) + dy * math.sin(a)) / r0, (dy * math.cos(a) - dx * math.sin(a)) / (r0 * squash)
    r = np.hypot(u, v) * (1 + .07 * np.sin(np.arctan2(v, u) * 3 + a * 9) + .04 * np.sin(np.arctan2(v, u) * 5 + a * 4))
    dome = np.sqrt(np.clip(1 - r ** 2.6, 0, 1)); base = R.uniform(-.05, .05)
    top = base + dome * r0 / 36 * .62 + (dx * R.normal() + dy * R.normal()) / r0 * .02
    jx, jy = ix % N, iy % N; m = (r < 1) & (top > h[jy, jx])
    colour = hues[R.integers(len(hues))] * R.uniform(.72, 1.18) * (1 + R.normal(0, .03, 3))
    shade = (.40 + .60 * np.clip(dome * 1.5, 0, 1))[..., None] * (1 + .05 * R.normal(size=dx.shape))[..., None]
    c[jy[m], jx[m]] = (colour * shade)[m]; h[jy[m], jx[m]] = top[m]
save("Gravel", c, norm(h), 26)

# ---------------------------------------------------------------- turf over soil
patch = noise(1.7, 2, 40)
h = norm(noise(1.4, 4)) * .22
c = mix([.105, .080, .055], [.20, .155, .105], norm(noise(1.2, 6)))
S = 2; blades = Image.new("RGBA", (N * S, N * S)); draw = ImageDraw.Draw(blades); lift = Image.new("L", (N * S, N * S)); up = ImageDraw.Draw(lift)
for i in range(52000):
    x, y = R.random(2) * N; layer = i / 52000
    if patch[int(y), int(x)] + R.normal(0, .45) < -.75: continue
    a, l, dry = R.random() * 6.283, R.uniform(9, 30), R.random() < .20
    s = .35 + .65 * layer * R.uniform(.75, 1.1)
    base = np.array([.44, .38, .22] if dry else [.235 + R.normal(0, .03), .315 + R.normal(0, .025), .115]) * s
    pts = [(x + math.cos(a + k * R.normal(0, .12)) * l * k / 3, y + math.sin(a + k * R.normal(0, .12)) * l * k / 3) for k in range(4)]
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            if -32 < x + ox < N + 32 and -32 < y + oy < N + 32:
                line = [((px + ox) * S, (py + oy) * S) for px, py in pts]
                draw.line(line, fill=(*[int(v * 255) for v in base.clip(0, 1)], 255), width=3); up.line(line, fill=int(70 + 180 * layer), width=3)
b = np.asarray(blades.resize((N, N), Image.BOX), float) / 255; g = np.asarray(lift.resize((N, N), Image.BOX), float) / 255
a = b[..., 3:]; c = c * (1 - a) + b[..., :3] * a; h = np.maximum(h, g * .85 * a[..., 0])
save("Ground", c * (1 + .10 * noise(1.8, 1, 12))[..., None], h, 5)

# ---------------------------------------------------------------- bark, wood and cloth: u runs along the length
plate = np.abs(noise(1.5, 4, 220, .30, 1)); h = norm(np.minimum(plate, 1.1) * .75 + noise(1.1, 25, 512, .4, 1) * .10)
save("Bark", mix([.085, .068, .055], [.36, .31, .265], h) * (1 + .07 * noise(1, 10))[..., None], h, 11)

rings = np.sin(YY / N * 6.283 * 9 + noise(2.2, 1, 14, .10, 1) * 2.6) * .5 + .5
grain = noise(.9, 20, 512, .02, 1); pores = step(1.6, 2.6, noise(.6, 60, 512, .035, 1))
h = norm(rings * .25 + grain * .16 - pores * .35)
c = mix([.33, .225, .14], [.52, .39, .265], np.clip(rings ** 2 * .55 + .25 + grain * .10, 0, 1))
save("Wood", c * (1 - .38 * pores + .05 * noise(1.8, 1, 10, .2, 1))[..., None], h, 5)

T = 96; u, v = XX / N * T, YY / N * T                                                 # twill, 96 threads each way
over = ((np.floor(u) + np.floor(v)) % 4) < 2
warp_, weft = np.sqrt(np.clip(1 - (2 * (u % 1) - 1) ** 2, 0, 1)), np.sqrt(np.clip(1 - (2 * (v % 1) - 1) ** 2, 0, 1))
h = np.clip(np.where(over, warp_ * .75 + .2, weft * .55 + .05) + .05 * noise(.5, 60), 0, 1)
save("Fabric", (np.array([.5, .5, .5]) * (.62 + .45 * h + .035 * noise(1.5, 2, 60))[..., None]), h, 2.6)
